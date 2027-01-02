using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DEFLATE_custom_chart.Core.Bms
{
    /// <summary>
    /// BMS (.bms, .bme, .bml) 차트 파서 뼈대 클래스 (개선판)
    /// </summary>
    public partial class BmsParser
    {
        // 1마디 당 표준 틱 수 (예: 4박자 x 960 = 3840 틱)
        public const int TicksPerMeasure = 3840;

        // 4분음표 1박 틱 수 (라인바 박자선 간격)
        public const int TicksPerBeat = TicksPerMeasure / 4;

        // 기본 기준 샘플레이트 (게임/차트에 유효한 값이 없을 때의 폴백)
        public const int DefaultSampleRate = 44100;

        // 비정상 #XXX02 마디 배율로 GenerateBarLines가 무한 루프/OOM에 빠지는 것을 막는 상한
        private const float MaxMeasureLengthMultiplier = 64f;

        // 전각 공백(일본어·한국어 입력)과 줄바꿈 없는 공백(웹에서 복사)도 이름과 값 사이의 빈칸이다
        private static readonly char[] WhitespaceChars = { ' ', '\t', '\u3000', '\u00A0' };

        /// <summary>
        /// 이 곡의 BGM 파일 이름(경로도 됨). 지정하면 노트 채널에 놓인 BGM 오브젝트를 노트로 만들지 않고,
        /// BGM이 0초가 아닌 곳에 놓였으면 경고합니다(<see cref="HandleBgmObjects"/>).
        /// </summary>
        public string BgmFileName { get; set; }

        private static bool IsAsciiAlphaNum(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static bool IsAllAsciiAlphaNum(string text, int start, int length)
        {
            for (int i = 0; i < length; i++)
            {
                if (!IsAsciiAlphaNum(text[start + i])) return false;
            }
            return true;
        }

        private static string ToUpperInvariantIfNeeded(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 'a' && c <= 'z') return s.ToUpperInvariant();
            }
            return s;
        }

        internal static int SecondsToSample(double timeSeconds, int sampleRate)
        {
            if (!double.IsFinite(timeSeconds) || timeSeconds <= 0.0 || sampleRate <= 0) return 0;
            double scaled = Math.Round(timeSeconds * sampleRate);
            if (scaled >= int.MaxValue) return int.MaxValue;
            return (int)scaled;
        }

        /// <summary>
        /// BMS 숫자 값(<c>#BPM</c>, <c>#BPMxx</c>, <c>#STOP</c>, <c>#STOPxx</c>, <c>#TOTAL</c>, <c>#xxx02</c>)을 해석합니다.
        /// <para>
        /// 예전에는 <see cref="NumberStyles.Any"/>로 읽어 천 단위 구분자·통화 기호·괄호 음수까지 받아들였고, 유럽식 소수점 콤마로
        /// 쓴 <c>#BPM 145,5</c>가 <b>1455</b> BPM(10배 빠른 차트)으로 조용히 해석됐습니다(v1.1.29 수정).
        /// 이제 부동소수점 형식(앞뒤 공백·부호·소수점·지수)만 받고, 콤마가 정확히 하나이며 마침표가 없을 때만 소수점 콤마로 보고 다시 읽습니다.
        /// 값 양끝의 따옴표는 벗기며, 무한대·NaN·그 밖의 문자는 실패입니다.
        /// </para>
        /// </summary>
        private static ReadOnlySpan<char> TrimQuotesSpan(ReadOnlySpan<char> span)
        {
            span = span.Trim();
            while (span.Length > 0 && (span[0] == '"' || span[0] == '\'')) span = span.Slice(1);
            while (span.Length > 0 && (span[span.Length - 1] == '"' || span[span.Length - 1] == '\'')) span = span.Slice(0, span.Length - 1);
            return span.Trim();
        }

        internal static bool TryParseBmsDouble(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            ReadOnlySpan<char> span = TrimQuotesSpan(text.AsSpan());
            if (span.Length == 0) return false;

            if (double.TryParse(span, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed))
            {
                value = parsed;
                return true;
            }

            int comma = span.IndexOf(',');
            if (comma > 0 && comma == span.LastIndexOf(',') && span.IndexOf('.') < 0)
            {
                string replaced = span.ToString().Replace(',', '.');
                if (double.TryParse(replaced, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && double.IsFinite(parsed))
                {
                    value = parsed;
                    return true;
                }
            }
            return false;
        }

        /// <summary><see cref="TryParseBmsDouble"/>의 float 버전 (float 범위를 넘으면 실패).</summary>
        internal static bool TryParseBmsFloat(string text, out float value)
        {
            value = 0f;
            if (!TryParseBmsDouble(text, out double parsed)) return false;
            float narrowed = (float)parsed;
            if (!float.IsFinite(narrowed)) return false;
            value = narrowed;
            return true;
        }

        private static bool IsAllZeros(string data, int start, int length)
        {
            for (int i = 0; i < length; i++)
            {
                if (data[start + i] != '0') return false;
            }
            return true;
        }

        private static bool TryParse3Digits(string line, int startIndex, out int value)
        {
            value = 0;
            if (line == null || startIndex + 3 > line.Length) return false;
            int d0 = line[startIndex] - '0';
            int d1 = line[startIndex + 1] - '0';
            int d2 = line[startIndex + 2] - '0';
            if ((uint)d0 > 9 || (uint)d1 > 9 || (uint)d2 > 9) return false;
            value = d0 * 100 + d1 * 10 + d2;
            return true;
        }

        /// <summary>
        /// 파일 경로로부터 BMS 데이터를 파싱합니다.
        /// </summary>
        public BmsChart ParseFile(string filePath, int targetSampleRate = 44100)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException($"BMS 파일을 찾을 수 없습니다: {filePath}");
            }

            // UTF-8 고정으로 읽으면 Shift-JIS/CP949 BMS의 제목·#WAV 키음 이름이 깨진다 → 인코딩 자동 판별.
            string content = TextDecoder.ReadAllText(filePath, TextDecoder.Preference.Chart, out string encodingName);
            if (!encodingName.StartsWith("utf-", StringComparison.Ordinal))
            {
                ModLog.Verbose($"[BMS 파싱] {Path.GetFileName(filePath)} 인코딩: {encodingName}");
            }
            return Parse(content, targetSampleRate);
        }

        /// <summary>번호를 붙이는 지시어의 종류. 값이 올바른 정의만 번호 폭을 정하는 데 쓴다.</summary>
        private enum SlotKind { None, Wav, Table }

        /// <summary>
        /// 파일 전체를 먼저 훑어 번호 글자 수(2 또는 3)를 정합니다.
        /// 노트 폭은 <c>#WAV</c> 정의를 따르고, <c>#WAV</c>가 없는 무키음 차트만 3자리 <c>#BPMxxx</c>·<c>#STOPxxx</c>를 따릅니다.
        /// 표(<c>#BPM</c>·<c>#STOP</c>) 폭은 따로 셉니다: <c>#WAV01</c> 차트에 <c>#BPM001</c>이 섞이면 전에는 노트까지 3자리로 읽어 모두 사라졌습니다.
        /// </summary>
        internal static (int Note, int Table) DetectIdWidths(string bmsContent)
        {
            if (string.IsNullOrEmpty(bmsContent)) return (2, 2);

            int wavWidth = 0, tableWidth = 0;
            using (var reader = new StringReader(bmsContent))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    SlotKind kind = ReadSlotDefinition(line, out int keyLength);
                    if (kind == SlotKind.Wav) wavWidth = Math.Max(wavWidth, keyLength);
                    else if (kind == SlotKind.Table) tableWidth = Math.Max(tableWidth, keyLength);
                }
            }

            int noteWidth = Math.Max(2, wavWidth > 0 ? wavWidth : tableWidth);
            return (noteWidth, Math.Max(noteWidth, tableWidth));
        }

        /// <summary><c>#WAVxx</c>·<c>#BPMxx</c>·<c>#STOPxx</c> 정의 줄이면 종류와 번호 글자 수(2·3)를 돌려줍니다. 값이 없거나 틀린 줄은 정의로 보지 않습니다.</summary>
        private static SlotKind ReadSlotDefinition(string line, out int keyLength)
        {
            keyLength = 0;
            int start = 0;
            while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
            if (line.Length - start < 5 || line[start] != '#') return SlotKind.None;

            int keyStart = start + MatchSlotPrefix(line, start, out bool isWav, out bool isStop);
            if (keyStart == start) return SlotKind.None;

            int keyEnd = line.IndexOfAny(WhitespaceChars, keyStart);
            if (keyEnd < 0) return SlotKind.None; // 값 없는 줄(#WAVXYZ/#BPMFOO/#STOPPER 등)은 정의로 보지 않는다
            keyLength = keyEnd - keyStart;
            if (keyLength is not (2 or 3) || !IsAllAsciiAlphaNum(line, keyStart, keyLength)) return SlotKind.None;

            string value = line.Substring(keyEnd).Trim();
            if (value.Length == 0) return SlotKind.None;
            if (isWav) return SlotKind.Wav;
            bool valid = isStop ? TryParsePositiveDouble(value, out _) : TryParsePositiveFloat(value, out _);
            return valid ? SlotKind.Table : SlotKind.None;
        }

        /// <summary>번호가 붙는 지시어의 이름 길이(아니면 0). 이름만 비슷한 <c>#WAVCMD</c>·<c>#BPMMAX</c>와 번호 없는 <c>#BPM 150</c>은 뺀다.</summary>
        private static int MatchSlotPrefix(string line, int start, out bool isWav, out bool isStop)
        {
            isWav = isStop = false;
            if (string.Compare(line, start, "#WAV", 0, 4, StringComparison.OrdinalIgnoreCase) == 0)
            {
                isWav = true;
                return IsNonSlotWavDirective(line, start) ? 0 : 4;
            }
            if (string.Compare(line, start, "#BPM", 0, 4, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return char.IsWhiteSpace(line[start + 4]) || IsBpmRangeDirective(line, start) ? 0 : 4;
            }
            if (string.Compare(line, start, "#STOP", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)
            {
                isStop = true;
                return line.Length <= start + 5 || char.IsWhiteSpace(line[start + 5]) ? 0 : 5;
            }
            return 0;
        }

        /// <summary>
        /// BMS 문자열 내용을 파싱하여 BmsChart 객체로 반환합니다.
        /// </summary>
        public BmsChart Parse(string bmsContent, int targetSampleRate = 44100)
        {
            int safeSampleRate = targetSampleRate > 0 ? targetSampleRate : 44100;
            var chart = new BmsChart { SampleRate = safeSampleRate };
            if (string.IsNullOrEmpty(bmsContent)) return chart;

            // #RANDOM/#IF·#SWITCH 갈래: 풀지 않으면 모든 갈래의 노트가 겹쳐 나온다. 늘 같은 갈래 하나만 남긴다.
            bmsContent = BmsControlFlow.Apply(bmsContent, out var branches);

            (int noteWidth, int tableWidth) = DetectIdWidths(bmsContent);
            chart.Header.NoteValueWidth = noteWidth;
            chart.Header.TableKeyWidth = tableWidth;

            var rawChannelData = new List<RawMeasureChannel>();
            var measureLengths = new Dictionary<int, float>();
            int maxMeasure = 0;
            var diagnostics = new BmsDiagnostics();
            // BGM 시작 위치 확인용 01 채널 줄. BGM을 알 때만 모은다(줄 문자열 참조만 들고 있어 추가 할당 없음).
            List<(int Measure, string Line)> bgmChannelLines = string.IsNullOrWhiteSpace(BgmFileName) ? null : new List<(int, string)>();

            // 1차 스캔: 헤더 및 마디/채널 데이터 수집
            ScanLines(bmsContent, chart, rawChannelData, measureLengths, noteWidth, diagnostics, bgmChannelLines, ref maxMeasure);

            AppendBranchWarnings(chart, branches);

            // 마디별 시작 틱 위치 계산 (마디 배율 #XXX02 적용)
            var measureStartTicks = CalculateMeasureStartTicks(measureLengths, maxMeasure);

            // BPM 변경 및 STOP 이벤트 목록 수집 및 틱 순서 정렬 (타임라인 통합 계산)
            BuildBpmTimeline(chart, rawChannelData, measureStartTicks, tableWidth, diagnostics);
            diagnostics.AppendTo(chart);

            // 마디선 / 박자선 위치 계산 (인게임 라인바 주입용)
            GenerateBarLines(chart, measureStartTicks, safeSampleRate);

            // 노트 생성 및 틱/시간(Seconds)/샘플위치 계산
            GenerateNotes(chart, rawChannelData, measureStartTicks, noteWidth, safeSampleRate);

            HandleBgmObjects(chart, bgmChannelLines, measureStartTicks, noteWidth);

            FinalizeNotes(chart);

            return chart;
        }

        private void ScanLines(
            string bmsContent,
            BmsChart chart,
            List<RawMeasureChannel> rawChannelData,
            Dictionary<int, float> measureLengths,
            int noteWidth,
            BmsDiagnostics diagnostics,
            List<(int Measure, string Line)> bgmChannelLines,
            ref int maxMeasure)
        {
            using (var reader = new StringReader(bmsContent))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line) || line[0] != '#') continue;

                    if (bgmChannelLines != null && IsBgmChannelLine(line, out int bgmMeasure)) bgmChannelLines.Add((bgmMeasure, line));
                    ParseLine(line, chart, rawChannelData, measureLengths, noteWidth, diagnostics, ref maxMeasure);
                }
            }
        }

        private static void AppendBranchWarnings(BmsChart chart, BmsControlFlow.Report branches)
        {
            if (branches.UnpinnedBlocks > 0)
            {
                chart.Warnings.Add("#RANDOM/#SWITCH 분기가 있어 1번 분기(#IF 1, #CASE 1)만 읽었습니다 (무작위 선택은 지원하지 않음)");
            }
            if (branches.UnclosedBlocks > 0)
            {
                chart.Warnings.Add($"닫히지 않은 #IF 분기 {branches.UnclosedBlocks}개가 있어 파일 끝까지 활성 상태로 간주함");
            }
        }

        private void FinalizeNotes(BmsChart chart)
        {
            // 이후 페어링 및 출력에서 정렬 재사용이 가능하도록 (Tick, Channel) 순으로 1회 인플레이스 정렬
            chart.Notes.Sort(CompareNotesByTickThenChannel);

            // 똑같은 줄이 두 번 들어간 차트: 시작·끝이 두 개씩이면 LN 채널 짝짓기가 시작끼리 묶여 깨지므로 짝짓기 전에 합친다.
            var overlaps = new List<BmsNote>();
            RemoveRepeatedObjects(chart, overlaps);

            // 표준 LN 채널(5x/6x) Head-Tail 페어링 처리
            PairLongNotesFromLnChannels(chart);

            // 롱노트(LN) Head-Tail 페어링 처리 (#LNOBJ)
            PairLongNotes(chart);

            // 키음 이름("홀드 시작"/"홀드 끝") 기반 홀드 페어링 (GRC2 / sxtg2와 동일한 매칭 시맨틱)
            PairHoldNotesByKeysound(chart);

            // 짝을 못 찾은 홀드 Head는 단타로 강등 (EndSample이 StartSample보다 앞서는 유령 노트 방지)
            SanitizeUnpairedLongNotes(chart);

            // 다른 채널(1P/2P·단타/롱노트)에서 같은 레인 같은 자리로 모인 노트를 하나로 합친다.
            MergeOverlappingNotes(chart, overlaps);

            // 인게임 O(1) 조회용 레인별 노트 인덱스 구축
            chart.RebuildLaneIndex();
        }

        private static int CompareNotesByTickThenChannel(BmsNote a, BmsNote b)
        {
            int cmp = a.Tick.CompareTo(b.Tick);
            if (cmp != 0) return cmp;
            cmp = string.CompareOrdinal(a.Channel, b.Channel);
            if (cmp != 0) return cmp;
            // List.Sort는 같은 값의 순서를 보장하지 않는다. 길이 0 마디처럼 한 채널의 노트가 한 자리에 모이면 롱노트 짝이 실행 조건에 따라
            // 달라질 수 있어 마디 → 읽은 순서로 고정한다(v1.1.80).
            cmp = a.Measure.CompareTo(b.Measure);
            return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
        }

        private class RawMeasureChannel
        {
            public int Measure { get; set; }
            public string Channel { get; set; } = string.Empty;
            public string Data { get; set; } = string.Empty;
        }
    }
}
