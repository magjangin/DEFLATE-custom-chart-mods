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

        // 비정상 #XXX02 마디 배율로 GenerateBarLines가 무한 루프/OOM에 빠지는 것을 막는 상한
        private const float MaxMeasureLengthMultiplier = 64f;

        private static readonly char[] WhitespaceChars = { ' ', '\t' };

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

        /// <summary>
        /// BMS 파일 전체 내용을 사전 스캔하여 노트 Value 폭(2글자 vs 3글자 확장)을 자동 감지합니다.
        /// #WAV 외에도 무키음 차트의 3자리 #BPMxxx / #STOPxxx 정의가 있으면 3자리 확장 폭으로 인식합니다.
        /// </summary>
        public int DetectNoteValueWidth(string bmsContent)
        {
            if (string.IsNullOrEmpty(bmsContent)) return 2;

            using (var reader = new StringReader(bmsContent))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    int start = 0;
                    while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
                    if (line.Length - start < 5 || line[start] != '#') continue;

                    int prefixLen = 0;
                    bool isBpmDirective = false;
                    bool isStopDirective = false;
                    if (string.Compare(line, start, "#WAV", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 && !IsNonSlotWavDirective(line, start))
                    {
                        prefixLen = 4;
                    }
                    else if (string.Compare(line, start, "#BPM", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 &&
                        line.Length > start + 4 && !char.IsWhiteSpace(line[start + 4]) && !IsBpmRangeDirective(line, start))
                    {
                        prefixLen = 4;
                        isBpmDirective = true;
                    }
                    else if (string.Compare(line, start, "#STOP", 0, 5, StringComparison.OrdinalIgnoreCase) == 0 &&
                        line.Length > start + 5 && !char.IsWhiteSpace(line[start + 5]))
                    {
                        prefixLen = 5;
                        isStopDirective = true;
                    }
                    else
                    {
                        continue;
                    }

                    int keyStart = start + prefixLen;
                    int spaceIdx = line.IndexOfAny(WhitespaceChars, keyStart);
                    if (spaceIdx < 0) continue; // 값 없는 줄(#WAVXYZ/#BPMFOO/#STOPPER 등)은 3자리 정의로 보지 않는다
                    int keyEnd = spaceIdx;
                    if (keyEnd - keyStart == 3 && IsAllAsciiAlphaNum(line, keyStart, 3))
                    {
                        int valStart = spaceIdx;
                        while (valStart < line.Length && char.IsWhiteSpace(line[valStart])) valStart++;
                        if (valStart < line.Length)
                        {
                            if (isBpmDirective)
                            {
                                if (TryParseBmsFloat(line.Substring(valStart), out float exBpm) && float.IsFinite(exBpm) && exBpm > 0f)
                                {
                                    return 3;
                                }
                                continue;
                            }
                            if (isStopDirective)
                            {
                                if (TryParseBmsDouble(line.Substring(valStart), out double exStop) && double.IsFinite(exStop) && exStop > 0.0)
                                {
                                    return 3;
                                }
                                continue;
                            }
                            return 3; // 확장 3글자 ID 감지
                        }
                    }
                }
            }

            return 2; // 기본 2글자 ID
        }

        /// <summary>
        /// BMS 문자열 내용을 파싱하여 BmsChart 객체로 반환합니다.
        /// </summary>
        public BmsChart Parse(string bmsContent, int targetSampleRate = 44100)
        {
            int safeSampleRate = targetSampleRate > 0 ? targetSampleRate : 44100;
            var chart = new BmsChart { SampleRate = safeSampleRate };
            if (string.IsNullOrEmpty(bmsContent)) return chart;

            int noteWidth = DetectNoteValueWidth(bmsContent);
            chart.Header.NoteValueWidth = noteWidth;

            var rawChannelData = new List<RawMeasureChannel>();
            var measureLengths = new Dictionary<int, float>();
            int maxMeasure = 0;
            var diagnostics = new BmsDiagnostics();
            // BGM 시작 위치 확인용 01 채널 줄. BGM을 알 때만 모은다(줄 문자열 참조만 들고 있어 추가 할당 없음).
            List<(int Measure, string Line)> bgmChannelLines = string.IsNullOrWhiteSpace(BgmFileName) ? null : new List<(int, string)>();

            // 1차 스캔: 헤더 및 마디/채널 데이터 수집
            var branches = new BranchState();
            using (var reader = new StringReader(bmsContent))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (string.IsNullOrEmpty(line) || line[0] != '#') continue;

                    // #RANDOM/#IF 분기: 예전에는 모든 분기의 노트를 한꺼번에 읽어 노트가 겹쳐 나왔다. 1번 분기로 고정한다.
                    if (branches.TryHandleControlLine(line)) continue;
                    if (!branches.IsActive) continue;

                    if (bgmChannelLines != null && IsBgmChannelLine(line, out int bgmMeasure)) bgmChannelLines.Add((bgmMeasure, line));
                    ParseLine(line, chart, rawChannelData, measureLengths, noteWidth, diagnostics, ref maxMeasure);
                }
            }

            if (branches.SawRandom)
            {
                chart.Warnings.Add("#RANDOM 분기가 있어 1번 분기(#IF 1)만 읽었습니다 (무작위 선택은 지원하지 않음)");
            }
            if (branches.HasUnclosedFrames)
            {
                chart.Warnings.Add($"닫히지 않은 #IF 분기 {branches.UnclosedFrameCount}개가 있어 파일 끝까지 활성 상태로 간주함");
            }

            // 마디별 시작 틱 위치 계산 (마디 배율 #XXX02 적용)
            var measureStartTicks = CalculateMeasureStartTicks(measureLengths, maxMeasure);

            // BPM 변경 및 STOP 이벤트 목록 수집 및 틱 순서 정렬 (타임라인 통합 계산)
            BuildBpmTimeline(chart, rawChannelData, measureStartTicks, noteWidth, diagnostics);
            diagnostics.AppendTo(chart);

            // 마디선 / 박자선 위치 계산 (인게임 라인바 주입용)
            GenerateBarLines(chart, measureStartTicks, safeSampleRate);

            // 노트 생성 및 틱/시간(Seconds)/샘플위치 계산
            GenerateNotes(chart, rawChannelData, measureStartTicks, noteWidth, safeSampleRate);

            HandleBgmObjects(chart, bgmChannelLines, measureStartTicks, noteWidth);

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

            return chart;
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

        /// <summary>
        /// #RANDOM / #SETRANDOM / #IF / #ELSEIF / #ELSE / #ENDIF 처리. 무작위 값은 항상 1로 보고(#SETRANDOM이면 그 값),
        /// 조건이 맞는 분기의 줄만 남깁니다. 중첩 분기도 부모 분기가 활성일 때만 활성입니다.
        /// </summary>
        internal sealed class BranchState
        {
            private sealed class Frame
            {
                public bool ParentActive;
                public bool Active;
                public bool Taken;
            }

            private readonly Stack<Frame> _frames = new Stack<Frame>();
            private readonly Stack<int> _randomValues = new Stack<int>();

            public bool SawRandom { get; private set; }

            public bool HasUnclosedFrames => _frames.Count > 0;

            public int UnclosedFrameCount => _frames.Count;

            public bool IsActive => _frames.Count == 0 || _frames.Peek().Active;

            private int CurrentRandom => _randomValues.Count > 0 ? _randomValues.Peek() : 1;

            public bool TryHandleControlLine(string line)
            {
                // 채널 줄(#00111:...)과 대부분의 헤더는 첫 글자로 바로 거른다(줄마다 문자열 할당 방지).
                if (line.Length < 3) return false;
                char c = char.ToUpperInvariant(line[1]);
                if (c != 'R' && c != 'S' && c != 'I' && c != 'E') return false;

                string keyword = ReadKeyword(line, out string arg);
                switch (keyword)
                {
                    case "#RANDOM":
                    case "#SETRANDOM":
                        if (IsActive)
                        {
                            int value = 1;
                            if (keyword == "#SETRANDOM" && int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fixedValue)) value = fixedValue;
                            if (keyword == "#RANDOM") SawRandom = true;
                            _randomValues.Push(value);
                        }
                        return true;
                    case "#ENDRANDOM":
                        if (IsActive && _randomValues.Count > 0) _randomValues.Pop();
                        return true;
                    case "#IF":
                    {
                        bool parentActive = IsActive;
                        bool match = parentActive && ParseIntOr(arg, int.MinValue) == CurrentRandom;
                        _frames.Push(new Frame { ParentActive = parentActive, Active = match, Taken = match });
                        return true;
                    }
                    case "#ELSEIF":
                    {
                        if (_frames.Count == 0) return true;
                        var frame = _frames.Peek();
                        bool match = frame.ParentActive && !frame.Taken && ParseIntOr(arg, int.MinValue) == CurrentRandom;
                        frame.Active = match;
                        frame.Taken |= match;
                        return true;
                    }
                    case "#ELSE":
                    {
                        if (_frames.Count == 0) return true;
                        var frame = _frames.Peek();
                        frame.Active = frame.ParentActive && !frame.Taken;
                        frame.Taken = true;
                        return true;
                    }
                    case "#ENDIF":
                    case "#END":
                        if (_frames.Count > 0) _frames.Pop();
                        return true;
                    default:
                        return false;
                }
            }

            private static int ParseIntOr(string text, int fallback)
            {
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
            }

            /// <summary>줄의 첫 단어(대문자)와 나머지를 돌려줍니다. 채널 줄(#00111:...)은 콜론 앞까지가 단어라 제어문과 겹치지 않습니다.</summary>
            private static string ReadKeyword(string line, out string arg)
            {
                int end = 0;
                while (end < line.Length && !char.IsWhiteSpace(line[end])) end++;
                arg = end < line.Length ? line.Substring(end).Trim() : string.Empty;
                return ToUpperInvariantIfNeeded(line.Substring(0, end));
            }
        }

        private class RawMeasureChannel
        {
            public int Measure { get; set; }
            public string Channel { get; set; } = string.Empty;
            public string Data { get; set; } = string.Empty;
        }
    }
}
