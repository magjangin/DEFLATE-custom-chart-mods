using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DEFLATE_custom_chart.Core.Bms
{
    /// <summary>
    /// BMS (.bms, .bme, .bml) 차트 파서 뼈대 클래스 (개선판)
    /// </summary>
    public class BmsParser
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

        private static bool IsNonSlotWavDirective(string line, int hashIndex)
        {
            if (string.Compare(line, hashIndex, "#WAVVOL", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return true;
            }
            if (string.Compare(line, hashIndex, "#WAVCMD", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return line.Length == hashIndex + 7 || char.IsWhiteSpace(line[hashIndex + 7]);
            }
            return false;
        }

        private static bool TryExtractIndexedHeaderKeyValue(string line, int prefixLength, int noteWidth, out string key, out string value)
        {
            key = null;
            value = null;
            if (line == null || line.Length <= prefixLength) return false;

            int spaceIdx = line.IndexOfAny(WhitespaceChars, prefixLength);
            if (spaceIdx < 0) return false;

            int keyLen = spaceIdx - prefixLength;
            if (keyLen < 2 || keyLen > noteWidth || !IsAllAsciiAlphaNum(line, prefixLength, keyLen))
            {
                return false;
            }

            string rawKey = line.Substring(prefixLength, keyLen).ToUpperInvariant();
            key = keyLen < noteWidth ? rawKey.PadLeft(noteWidth, '0') : rawKey;
            value = line.Substring(spaceIdx).Trim().Trim('\"', '\'').Trim();
            return true;
        }

        private static bool MatchesHeaderDirective(string line, string directive)
        {
            return line.StartsWith(directive, StringComparison.OrdinalIgnoreCase)
                && (line.Length == directive.Length || char.IsWhiteSpace(line[directive.Length]));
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
        internal static bool TryParseBmsDouble(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim().Trim('\"', '\'').Trim();
            if (s.Length == 0) return false;

            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed))
            {
                value = parsed;
                return true;
            }

            int comma = s.IndexOf(',');
            if (comma > 0 && comma == s.LastIndexOf(',') && s.IndexOf('.') < 0 &&
                double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && double.IsFinite(parsed))
            {
                value = parsed;
                return true;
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
                    if (string.Compare(line, start, "#WAV", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 && !IsNonSlotWavDirective(line, start))
                    {
                        prefixLen = 4;
                    }
                    else if (string.Compare(line, start, "#BPM", 0, 4, StringComparison.OrdinalIgnoreCase) == 0 &&
                        line.Length > start + 4 && !char.IsWhiteSpace(line[start + 4]))
                    {
                        prefixLen = 4;
                    }
                    else if (string.Compare(line, start, "#STOP", 0, 5, StringComparison.OrdinalIgnoreCase) == 0 &&
                        line.Length > start + 5 && !char.IsWhiteSpace(line[start + 5]))
                    {
                        prefixLen = 5;
                    }
                    else
                    {
                        continue;
                    }

                    int keyStart = start + prefixLen;
                    int spaceIdx = line.IndexOfAny(WhitespaceChars, keyStart);
                    int keyEnd = spaceIdx > 0 ? spaceIdx : line.Length;
                    if (keyEnd - keyStart == 3 && IsAllAsciiAlphaNum(line, keyStart, 3))
                    {
                        return 3; // 확장 3글자 ID 감지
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

        // 같은 분수 위치를 다른 분해능(1/2, 2/4)으로 적어도 같은 자리로 본다.
        private const double SameTickTolerance = 1e-6;

        /// <summary>
        /// 같은 채널·같은 자리·같은 번호의 오브젝트를 하나로 줄입니다(호출 시점에 (Tick, Channel) 순 정렬).
        /// 번호가 다르면 건드리지 않습니다: 한 롱노트의 끝과 다음 롱노트의 시작이 같은 자리에 놓인 차트가 있을 수 있습니다.
        /// </summary>
        private static void RemoveRepeatedObjects(BmsChart chart, List<BmsNote> removed)
        {
            HashSet<BmsNote> toRemove = null;
            var notes = chart.Notes;
            for (int i = 1; i < notes.Count; i++)
            {
                for (int j = i - 1; j >= 0 && notes[i].Tick - notes[j].Tick < SameTickTolerance; j--)
                {
                    if (notes[i].Channel != notes[j].Channel || notes[i].NoteValue != notes[j].NoteValue) continue;
                    (toRemove ??= new HashSet<BmsNote>()).Add(notes[i]);
                    removed.Add(notes[i]);
                    break;
                }
            }
            if (toRemove != null) notes.RemoveAll(n => toRemove.Contains(n));
        }

        /// <summary>
        /// 같은 게임 레인의 같은 자리에 겹친 노트를 하나만 남깁니다. 레인 하나는 키 하나라 겹친 둘을 모두 칠 방법이 없어,
        /// 그대로 주입하면 반드시 미스가 하나 생깁니다. 롱노트를 우선하고, 둘 다 롱노트면 더 긴 쪽을 남깁니다(v1.1.79).
        /// </summary>
        private static void MergeOverlappingNotes(BmsChart chart, List<BmsNote> removed)
        {
            HashSet<BmsNote> toRemove = null;
            var lastByLane = new Dictionary<string, BmsNote>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in chart.Notes)
            {
                string lane = BmsLaneMapper.ResolveNoteLane(note);
                if (string.IsNullOrEmpty(lane)) continue;
                if (!lastByLane.TryGetValue(lane, out var kept) || note.Tick - kept.Tick >= SameTickTolerance)
                {
                    lastByLane[lane] = note;
                    continue;
                }

                bool preferNew = note.IsLongNote && (!kept.IsLongNote || note.LongNoteEndTick > kept.LongNoteEndTick);
                BmsNote loser = preferNew ? kept : note;
                if (preferNew) lastByLane[lane] = note;
                (toRemove ??= new HashSet<BmsNote>()).Add(loser);
                removed.Add(loser);
            }
            if (toRemove != null) chart.Notes.RemoveAll(n => toRemove.Contains(n));

            if (removed.Count == 0) return;
            chart.OverlappingNoteCount = removed.Count;
            BmsNote first = removed[0];
            foreach (var note in removed)
            {
                if (note.Tick < first.Tick) first = note;
            }
            chart.Warnings.Add($"같은 레인 같은 자리에 겹친 노트 {removed.Count}개를 뺌 (처음: {first.Measure.ToString(CultureInfo.InvariantCulture)}마디 {first.Channel}채널, {first.TimeSeconds.ToString("F3", CultureInfo.InvariantCulture)}초)");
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

        private void ParseLine(
            string line,
            BmsChart chart,
            List<RawMeasureChannel> rawChannelData,
            Dictionary<int, float> measureLengths,
            int noteWidth,
            BmsDiagnostics diagnostics,
            ref int maxMeasure)
        {
            // BMS 본문의 대다수를 차지하는 #XXXYY:ZZZZ 채널 라인을 헤더 StartsWith 체인보다 먼저 판별한다.
            if (line.Length >= 7 && line[6] == ':' && TryParse3Digits(line, 1, out int measure))
            {
                if (measure > maxMeasure) maxMeasure = measure;
                string channel = ToUpperInvariantIfNeeded(line.Substring(4, 2));

                // #XXX02: 마디 길이 변형 (배율 float 지정)
                if (channel == "02")
                {
                    string data = line.Substring(7).Trim();
                    if (TryParseBmsFloat(data, out float lenMult) && float.IsFinite(lenMult) && lenMult >= 0f)
                    {
                        if (lenMult > MaxMeasureLengthMultiplier)
                        {
                            lenMult = MaxMeasureLengthMultiplier;
                            chart.Warnings.Add($"#{measure:D3}02: 마디 배율 {data}이 상한({MaxMeasureLengthMultiplier})을 넘어 {MaxMeasureLengthMultiplier}로 제한됨");
                        }
                        measureLengths[measure] = lenMult;
                    }
                    else
                    {
                        diagnostics.AddBadMeasureLength(measure, data);
                    }
                }
                else if (channel == "03" || channel == "08" || channel == "09" || BmsLaneMapper.IsNoteChannel(channel))
                {
                    // 사용하지 않는 BGM(01)/BGA(04) 등 수백 줄의 채널 데이터 객체 할당을 생략한다.
                    rawChannelData.Add(new RawMeasureChannel
                    {
                        Measure = measure,
                        Channel = channel,
                        Data = line.Substring(7).Trim()
                    });
                }
                else if (BmsDiagnostics.IsUnsupportedNoteChannel(channel))
                {
                    diagnostics.AddIgnoredNotes(channel, line, 7, noteWidth);
                }
                return;
            }

            // 헤더 처리
            if (MatchesHeaderDirective(line, "#TITLE"))
            {
                chart.Header.Title = ExtractHeaderValue(line, "#TITLE");
            }
            else if (MatchesHeaderDirective(line, "#SUBTITLE"))
            {
                chart.Header.SubTitle = ExtractHeaderValue(line, "#SUBTITLE");
            }
            else if (MatchesHeaderDirective(line, "#ARTIST"))
            {
                chart.Header.Artist = ExtractHeaderValue(line, "#ARTIST");
            }
            else if (MatchesHeaderDirective(line, "#GENRE"))
            {
                chart.Header.Genre = ExtractHeaderValue(line, "#GENRE");
            }
            else if (MatchesHeaderDirective(line, "#BPM") && line.Length > 4 && char.IsWhiteSpace(line[4]))
            {
                // "#BPM 150" / "#BPM\t150" (공백·탭 모두) ➔ 초기 BPM
                string bpmText = ExtractHeaderValue(line, "#BPM");
                if (TryParseBmsFloat(bpmText, out float bpm) && float.IsFinite(bpm) && bpm > 0f)
                {
                    chart.Header.InitialBpm = bpm;
                    diagnostics.SawInitialBpm = true;
                }
                else
                {
                    diagnostics.BadInitialBpm = bpmText;
                }
            }
            else if (MatchesHeaderDirective(line, "#PLAYLEVEL"))
            {
                if (int.TryParse(ExtractHeaderValue(line, "#PLAYLEVEL"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level))
                {
                    chart.Header.PlayLevel = level;
                }
            }
            else if (MatchesHeaderDirective(line, "#TOTAL"))
            {
                if (TryParseBmsFloat(ExtractHeaderValue(line, "#TOTAL"), out float total) && float.IsFinite(total) && total > 0f)
                {
                    chart.Header.Total = total;
                }
            }
            else if (MatchesHeaderDirective(line, "#PLAYER"))
            {
                if (int.TryParse(ExtractHeaderValue(line, "#PLAYER"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int player))
                {
                    chart.Header.Player = player;
                }
            }
            else if (MatchesHeaderDirective(line, "#LNTYPE"))
            {
                if (int.TryParse(ExtractHeaderValue(line, "#LNTYPE"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lntype))
                {
                    chart.Header.LnType = lntype;
                }
            }
            else if (MatchesHeaderDirective(line, "#LNOBJ"))
            {
                string rawLnObj = ExtractHeaderValue(line, "#LNOBJ").Trim('\"', '\'').Trim().ToUpperInvariant();
                if (rawLnObj.Length == 2 && noteWidth == 3 && IsAllAsciiAlphaNum(rawLnObj, 0, 2))
                {
                    rawLnObj = rawLnObj.PadLeft(noteWidth, '0');
                }
                chart.Header.LnObj = rawLnObj;
            }
            else if (line.StartsWith("#STOP", StringComparison.OrdinalIgnoreCase))
            {
                if (line.Length > 5 && !char.IsWhiteSpace(line[5]))
                {
                    // "#STOPxx 192" ➔ 확장 STOP 테이블 (09 채널용)
                    if (TryExtractIndexedHeaderKeyValue(line, 5, noteWidth, out string stopKey, out string stopStr) &&
                        TryParseBmsDouble(stopStr, out double exStop) &&
                        double.IsFinite(exStop) && exStop > 0)
                    {
                        chart.Header.StopTable[stopKey] = exStop;
                    }
                }
                else
                {
                    // "#STOP 192" 단일 기본 정지값 (01 / 001 키로 등록)
                    string stopStr = ExtractHeaderValue(line, "#STOP").Trim('\"', '\'').Trim();
                    if (TryParseBmsDouble(stopStr, out double defStop) && double.IsFinite(defStop) && defStop > 0)
                    {
                        chart.Header.StopTable["01".PadLeft(noteWidth, '0')] = defStop;
                    }
                }
            }
            else if (line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase) && !IsNonSlotWavDirective(line, 0))
            {
                if (TryExtractIndexedHeaderKeyValue(line, 4, noteWidth, out string wavKey, out string wavFile))
                {
                    chart.Header.WavTable[wavKey] = wavFile;
                }
            }
            else if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) && line.Length > 4 && !char.IsWhiteSpace(line[4]))
            {
                // "#BPMxx 150" ➔ 확장 BPM 테이블 (08 채널용)
                if (TryExtractIndexedHeaderKeyValue(line, 4, noteWidth, out string bpmKey, out string bpmStr) &&
                    TryParseBmsFloat(bpmStr, out float exBpm) &&
                    float.IsFinite(exBpm) && exBpm > 0f)
                {
                    chart.Header.BpmTable[bpmKey] = exBpm;
                }
            }
        }

        private string ExtractHeaderValue(string line, string prefix)
        {
            if (line.Length <= prefix.Length) return string.Empty;
            string val = line.Substring(prefix.Length).Trim();
            if (val.Length >= 2 && ((val[0] == '"' && val[val.Length - 1] == '"') || (val[0] == '\'' && val[val.Length - 1] == '\'')))
            {
                val = val.Substring(1, val.Length - 2).Trim();
            }
            return val;
        }

        /// <summary>
        /// 데이터 길이가 오브젝트 폭의 배수가 아니면 오브젝트 위치를 나눌 수 없으므로 그 줄 전체를 건너뛴다.
        /// 조용히 노트가 사라지지 않도록 경고를 남긴다.
        /// </summary>
        private void WarnMisalignedData(BmsChart chart, RawMeasureChannel raw, int noteWidth)
        {
            chart.Warnings.Add($"#{raw.Measure:D3}{raw.Channel}: 데이터 길이 {raw.Data.Length}가 오브젝트 폭 {noteWidth}의 배수가 아니라 이 줄을 건너뜀");
        }

        /// <summary>
        /// 변박자(#XXX02)를 고려하여 각 마디의 시작 Tick 위치를 구합니다.
        /// 연속 정수 마디 인덱스(0..maxMeasure+1)를 배열로 반환해 후속 패스의 해시 조회를 제거합니다.
        /// </summary>
        private double[] CalculateMeasureStartTicks(Dictionary<int, float> measureLengths, int maxMeasure)
        {
            var startTicks = new double[maxMeasure + 2];
            double currentTick = 0.0;

            for (int m = 0; m <= maxMeasure + 1; m++)
            {
                startTicks[m] = currentTick;
                float multiplier = measureLengths.TryGetValue(m, out float lenMult) ? lenMult : 1.0f;
                currentTick += TicksPerMeasure * multiplier;
            }

            return startTicks;
        }

        private struct TimelineAnchor
        {
            public double Tick;
            public int OrderIndex;
            /// <summary>길이 0 마디가 있으면 서로 다른 마디의 이벤트가 같은 Tick에 모인다 — 앞 마디 것을 먼저 적용한다.</summary>
            public int Measure;
            /// <summary>같은 자리에서의 적용 순서: 0 = 헤더·03 채널 BPM, 1 = 08 채널 BPM, 2 = 정지.</summary>
            public int Rank;
            public float? NewBpm;
            public double? StopValue;
        }

        /// <summary>
        /// 초기 BPM, 03/08 채널의 BPM 변경 및 09 채널의 STOP 이벤트를 타임라인 틱 순으로 통합 구성합니다.
        /// STOP 이벤트 발생 시 해당 틱 이후의 타임라인에 정지 시간(초)이 누적 반영됩니다.
        /// </summary>
        private void BuildBpmTimeline(
            BmsChart chart,
            List<RawMeasureChannel> rawChannels,
            double[] measureStartTicks,
            int noteWidth,
            BmsDiagnostics diagnostics)
        {
            chart.BpmEvents.Clear();
            chart.StopEvents.Clear();
            int order = 0;

            var anchors = new List<TimelineAnchor>();

            // 0번 Tick에 초기 BPM 설정
            anchors.Add(new TimelineAnchor
            {
                Tick = 0,
                OrderIndex = order++,
                NewBpm = chart.Header.InitialBpm,
                StopValue = null
            });

            foreach (var raw in rawChannels)
            {
                if (raw.Channel != "03" && raw.Channel != "08" && raw.Channel != "09") continue;
                if (string.IsNullOrEmpty(raw.Data)) continue;

                // 03 채널 값은 오브젝트 ID가 아니라 BPM 자체(16진 00~FF)라서 3자리 확장 ID 파일에서도 항상 2자리다.
                int width = raw.Channel == "03" ? 2 : noteWidth;
                if (raw.Data.Length % width != 0)
                {
                    WarnMisalignedData(chart, raw, width);
                    continue;
                }

                int objectCount = raw.Data.Length / width;
                double mStartTick = raw.Measure >= 0 && raw.Measure < measureStartTicks.Length ? measureStartTicks[raw.Measure] : raw.Measure * TicksPerMeasure;
                double mLengthTicks = (raw.Measure >= 0 && raw.Measure + 1 < measureStartTicks.Length ? measureStartTicks[raw.Measure + 1] : (raw.Measure + 1) * TicksPerMeasure) - mStartTick;

                for (int i = 0; i < objectCount; i++)
                {
                    int startIdx = i * width;
                    if (IsAllZeros(raw.Data, startIdx, width)) continue;

                    string val = raw.Data.Substring(startIdx, width);
                    double eventTick = mStartTick + ((double)i / objectCount) * mLengthTicks;

                    if (raw.Channel == "03")
                    {
                        // 03 채널: 16진수 직접 지정 BPM
                        if (byte.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte hexBpm) && hexBpm > 0)
                        {
                            anchors.Add(new TimelineAnchor { Tick = eventTick, Measure = raw.Measure, OrderIndex = order++, NewBpm = (float)hexBpm, StopValue = null });
                        }
                    }
                    else if (raw.Channel == "08")
                    {
                        // 08 채널: #BPMxx 확장 테이블의 지정 BPM
                        string key = ToUpperInvariantIfNeeded(val);
                        if (chart.Header.BpmTable.TryGetValue(key, out float tableBpm) && tableBpm > 0f)
                        {
                            anchors.Add(new TimelineAnchor { Tick = eventTick, Measure = raw.Measure, OrderIndex = order++, Rank = 1, NewBpm = tableBpm, StopValue = null });
                        }
                        else
                        {
                            diagnostics.AddUndefinedBpm(key);
                        }
                    }
                    else if (raw.Channel == "09")
                    {
                        // 09 채널: STOP 이벤트 (#STOPxx 테이블 또는 16진수)
                        string key = ToUpperInvariantIfNeeded(val);
                        double stopVal = 0.0;
                        if (chart.Header.StopTable.TryGetValue(key, out double tblVal))
                        {
                            stopVal = tblVal;
                        }
                        else
                        {
                            diagnostics.AddUndefinedStop(key);
                            if (byte.TryParse(val, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte hexStop)) stopVal = hexStop;
                        }

                        if (stopVal > 0)
                        {
                            anchors.Add(new TimelineAnchor { Tick = eventTick, Measure = raw.Measure, OrderIndex = order++, Rank = 2, NewBpm = null, StopValue = stopVal });
                        }
                    }
                }
            }

            // Tick 순서대로 정렬. 같은 자리에서는 03 → 08 → STOP(09) 순으로 적용하고, 같은 종류는 출현 순서(OrderIndex)를 지킨다.
            // 03과 08이 같은 자리에서 다른 BPM을 정하면 소수까지 적을 수 있는 08이 이긴다. 예전에는 파일의 줄 순서로 갈려,
            // 같은 차트도 편집기가 줄을 다시 정렬하면 그 뒤 싱크가 통째로 달라졌다(v1.1.80, 무작위 시험에서 발견).
            anchors.Sort((a, b) =>
            {
                int cmp = a.Tick.CompareTo(b.Tick);
                if (cmp != 0) return cmp;
                cmp = a.Measure.CompareTo(b.Measure);
                if (cmp != 0) return cmp;
                cmp = a.Rank.CompareTo(b.Rank);
                return cmp != 0 ? cmp : a.OrderIndex.CompareTo(b.OrderIndex);
            });

            double prevTick = 0.0;
            double prevTime = 0.0;
            float currentBpm = chart.Header.InitialBpm > 0f ? chart.Header.InitialBpm : 130.0f;
            int eventOrder = 0;

            foreach (var anchor in anchors)
            {
                double deltaTick = Math.Max(0.0, anchor.Tick - prevTick);
                double safeBpm = currentBpm > 0f ? currentBpm : 130.0;
                double deltaTime = deltaTick * 240.0 / (safeBpm * TicksPerMeasure);
                prevTime += deltaTime;
                prevTick = anchor.Tick;

                if (anchor.StopValue.HasValue)
                {
                    double preStopTime = prevTime;
                    // STOP 계산: 192 = 1마디 정지 = 4박 정지 = 240 / bpm 초
                    double stopSec = (anchor.StopValue.Value / 192.0) * (240.0 / safeBpm);
                    int stopOrder = eventOrder++;
                    chart.StopEvents.Add(new BmsStopEvent
                    {
                        OrderIndex = stopOrder,
                        Tick = anchor.Tick,
                        StopValue = anchor.StopValue.Value,
                        DurationSeconds = stopSec
                    });
                    prevTime += stopSec;

                    chart.BpmEvents.Add(new BmsBpmEvent
                    {
                        OrderIndex = stopOrder,
                        Tick = anchor.Tick,
                        Bpm = currentBpm,
                        TimeSeconds = prevTime,
                        PreStopTimeSeconds = preStopTime
                    });
                }

                if (anchor.NewBpm.HasValue)
                {
                    currentBpm = anchor.NewBpm.Value;
                    chart.BpmEvents.Add(new BmsBpmEvent
                    {
                        OrderIndex = eventOrder++,
                        Tick = anchor.Tick,
                        Bpm = currentBpm,
                        TimeSeconds = prevTime
                    });
                }
            }

            // 동일 Tick에 여러 BpmEvent가 생성되었을 수 있으므로 결정적 안정 정렬 재보장
            chart.BpmEvents.Sort(CompareBpmEventsByTick);
        }

        private static int CompareBpmEventsByTick(BmsBpmEvent a, BmsBpmEvent b)
        {
            int cmp = a.Tick.CompareTo(b.Tick);
            return cmp != 0 ? cmp : a.OrderIndex.CompareTo(b.OrderIndex);
        }

        /// <summary>
        /// 주어진 Tick 위치에 대한 정확한 시간(초)을 타임라인을 기초하여 이진 탐색으로 구합니다.
        /// 공식: time = prevTime + (tick - prevTick) * 240 / (bpm * TicksPerMeasure)
        /// </summary>
        private double CalculateTimeAtTick(double tick, List<BmsBpmEvent> bpmEvents)
        {
            if (bpmEvents == null || bpmEvents.Count == 0) return 0.0;
            if (tick <= 0.0) return 0.0;

            int lo = 0;
            int hi = bpmEvents.Count - 1;
            int bestIdx = 0;

            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                if (bpmEvents[mid].Tick <= tick)
                {
                    bestIdx = mid;
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            // 부동소수점 오차로 tick과 거의 같은 다음 이벤트가 바로 뒤에 있으면 동일 틱 STOP 역추적을 위해 마지막 동일 틱 이벤트까지 전진
            while (bestIdx + 1 < bpmEvents.Count && Math.Abs(bpmEvents[bestIdx + 1].Tick - tick) < 1e-6)
            {
                bestIdx++;
            }

            BmsBpmEvent currentEvent = bpmEvents[bestIdx];
            if (Math.Abs(tick - currentEvent.Tick) < 1e-6)
            {
                // 동일 틱에 STOP 이벤트가 여러 개 겹치더라도 가장 이른 정지 시작 시점(PreStopTime)으로 판정
                double? earliestPreStop = null;
                for (int i = bestIdx; i >= 0 && Math.Abs(bpmEvents[i].Tick - tick) < 1e-6; i--)
                {
                    if (bpmEvents[i].PreStopTimeSeconds.HasValue)
                    {
                        double candidate = bpmEvents[i].PreStopTimeSeconds.Value;
                        earliestPreStop = earliestPreStop.HasValue ? Math.Min(earliestPreStop.Value, candidate) : candidate;
                    }
                }
                if (earliestPreStop.HasValue)
                {
                    return Math.Max(0.0, earliestPreStop.Value);
                }
            }

            double safeBpm = currentEvent.Bpm > 0f ? currentEvent.Bpm : 130.0;
            double deltaTick = tick - currentEvent.Tick;
            double deltaTime = deltaTick * 240.0 / (safeBpm * TicksPerMeasure);
            return Math.Max(0.0, currentEvent.TimeSeconds + deltaTime);
        }

        /// <summary>
        /// 인게임 라인바로 쓸 마디선/박자선을 만듭니다.
        /// 마디 시작마다 마디선 하나, 그 마디 안에서는 4분음표(960틱)마다 박자선 하나.
        /// 변박자(#XXX02) 마디는 길이만큼만 박자선이 들어가고, 마지막 마디 뒤에 곡을 닫는 마디선이 하나 더 붙습니다.
        /// </summary>
        private void GenerateBarLines(BmsChart chart, double[] measureStartTicks, int sampleRate)
        {
            chart.BarLines.Clear();
            if (measureStartTicks.Length == 0) return;

            int estimated = measureStartTicks.Length * 4;
            if (chart.BarLines.Capacity < estimated) chart.BarLines.Capacity = estimated;

            int lastMeasure = measureStartTicks.Length - 1;
            for (int m = 0; m <= lastMeasure; m++)
            {
                double measureStart = measureStartTicks[m];
                AddBarLine(chart, measureStart, true, sampleRate);
                if (m == lastMeasure) break; // 마지막 키는 곡을 닫는 마디선 자리

                double measureEnd = measureStartTicks[m + 1];
                for (double tick = measureStart + TicksPerBeat; tick < measureEnd - 0.5; tick += TicksPerBeat)
                {
                    AddBarLine(chart, tick, false, sampleRate);
                }
            }
        }

        private void AddBarLine(BmsChart chart, double tick, bool isMeasureStart, int sampleRate)
        {
            // 길이 0 마디(#XXX02:0 등)로 같은 자리에 선이 겹치면 하나만 남긴다.
            if (chart.BarLines.Count > 0 && chart.BarLines[chart.BarLines.Count - 1].Tick >= tick) return;

            double timeSec = CalculateTimeAtTick(tick, chart.BpmEvents);
            chart.BarLines.Add(new BmsBarLine
            {
                Tick = tick,
                TimeSeconds = timeSec,
                SamplePosition = SecondsToSample(timeSec, sampleRate),
                IsMeasureStart = isMeasureStart
            });
        }

        /// <summary>
        /// 일반 노트 및 롱노트를 파싱하여 생성합니다.
        /// </summary>
        private void GenerateNotes(
            BmsChart chart,
            List<RawMeasureChannel> rawChannels,
            double[] measureStartTicks,
            int noteWidth,
            int sampleRate)
        {
            chart.Notes.Clear();
            int estimatedNoteChannels = 0;
            foreach (var raw in rawChannels)
            {
                if (BmsLaneMapper.IsNoteChannel(raw.Channel)) estimatedNoteChannels++;
            }
            if (chart.Notes.Capacity < estimatedNoteChannels * 4)
            {
                chart.Notes.Capacity = estimatedNoteChannels * 4;
            }

            // #WAV 테이블 단위로 키음 킥·스네어 여부 및 레인 힌트를 1회 사전 계산해 노트 루프에서의 파일명 파싱/키워드 반복 제거
            Dictionary<string, (bool IsKickSnare, string HintLane)> wavTraits = null;
            if (chart.Header.WavTable.Count > 0)
            {
                wavTraits = new Dictionary<string, (bool, string)>(chart.Header.WavTable.Count, StringComparer.Ordinal);
                foreach (var kv in chart.Header.WavTable)
                {
                    wavTraits[kv.Key] = (
                        BmsLaneMapper.IsKickSnareKeysound(kv.Value),
                        BmsLaneMapper.FindKickSnareLaneHint(kv.Value));
                }
            }

            foreach (var raw in rawChannels)
            {
                // 노트 채널 여부 확인: BmsLaneMapper가 아는 레인 채널(16/11/12/13/14)만 노트로 취급.
                if (!BmsLaneMapper.IsNoteChannel(raw.Channel)) continue;
                if (string.IsNullOrEmpty(raw.Data)) continue;
                if (raw.Data.Length % noteWidth != 0)
                {
                    WarnMisalignedData(chart, raw, noteWidth);
                    continue;
                }

                int objectCount = raw.Data.Length / noteWidth;
                double mStartTick = raw.Measure >= 0 && raw.Measure < measureStartTicks.Length ? measureStartTicks[raw.Measure] : raw.Measure * TicksPerMeasure;
                double mEndTick = raw.Measure >= 0 && raw.Measure + 1 < measureStartTicks.Length ? measureStartTicks[raw.Measure + 1] : (raw.Measure + 1) * TicksPerMeasure;
                double mLengthTicks = mEndTick - mStartTick;

                for (int i = 0; i < objectCount; i++)
                {
                    int startIdx = i * noteWidth;
                    if (IsAllZeros(raw.Data, startIdx, noteWidth)) continue;

                    string val = ToUpperInvariantIfNeeded(raw.Data.Substring(startIdx, noteWidth));
                    // 열은 채널, 하이햇/킥·스네어는 키음 파일명으로 정해 노트 하나를 정확히 한 게임 레인에 배치한다.
                    bool isKickSnare = false;
                    string hintLane = null;
                    if (wavTraits != null && wavTraits.TryGetValue(val, out var trait))
                    {
                        isKickSnare = trait.IsKickSnare;
                        hintLane = trait.HintLane;
                    }
                    string resolvedLane = BmsLaneMapper.ResolveGameLane(raw.Channel, isKickSnare);
                    if (resolvedLane == null) continue;
                    if (hintLane != null && !string.Equals(hintLane, resolvedLane, StringComparison.OrdinalIgnoreCase))
                    {
                        chart.KeysoundLaneMismatchCount++;
                    }

                    double noteTick = mStartTick + ((double)i / objectCount) * mLengthTicks;
                    double timeSec = CalculateTimeAtTick(noteTick, chart.BpmEvents);
                    int samplePos = SecondsToSample(timeSec, sampleRate);

                    chart.Notes.Add(new BmsNote
                    {
                        Measure = raw.Measure,
                        Order = chart.Notes.Count,
                        Tick = noteTick,
                        TimeSeconds = timeSec,
                        SamplePosition = samplePos,
                        Channel = raw.Channel,
                        NoteValue = val,
                        ResolvedLane = resolvedLane
                        // IsLongNote는 여기서 정하지 않는다. 아래 #LNOBJ 처리와
                        // 키음("홀드 시작"/"홀드 끝") 매칭 단계에서 확정된다.
                    });
                }
            }
        }

        /// <summary>
        /// 노트 채널에 놓인 BGM 오브젝트를 뺍니다. 2P 채널(<c>#00021:016</c>, <c>#WAV016 music.ogg</c>)을 BGM 자리로 쓰는 차트가 있는데,
        /// 2P를 노트로 받기 시작한 v1.1.8부터 0초 자리에 칠 수 없는 가짜 노트가 하나씩 생겼습니다(v1.1.77 수정, 실제 배포 곡에서 확인).
        /// <para>
        /// 오디오가 키음뿐인 폴더에서는 가장 큰 키음이 BGM으로 뽑힐 수 있으므로, 이름에 BGM 키워드(music/bgm…)가 없는 파일은
        /// 차트에 <b>한 번만</b> 나올 때만 BGM으로 봅니다 — 여러 번 쓰인 키음의 노트를 지우지 않기 위함입니다.
        /// 확장자는 비교하지 않습니다(BMS에는 <c>music.wav</c>, 폴더에는 <c>music.ogg</c>인 경우가 흔함).
        /// </para>
        /// <para>
        /// 게임은 BGM을 늘 0초부터 재생합니다. 차트가 BGM을 뒤(예: 1마디)에 놓았으면 노트가 그만큼 늦게 나오므로 시작 위치를 알려 줍니다(v1.1.78~).
        /// </para>
        /// </summary>
        private void HandleBgmObjects(BmsChart chart, List<(int Measure, string Line)> bgmChannelLines, double[] measureStartTicks, int noteWidth)
        {
            // 맥에서 압축한 곡은 폴더의 파일 이름이 자모 분리(NFD) 상태라, 차트(읽을 때 합쳐짐)와 같은 꼴로 맞춰 비교한다.
            string bgmStem = FileStem(TextDecoder.ComposeHangul(BgmFileName));
            if (bgmStem.Length == 0) return;

            HashSet<string> bgmKeys = null;
            foreach (var kv in chart.Header.WavTable)
            {
                if (string.Equals(FileStem(kv.Value), bgmStem, StringComparison.OrdinalIgnoreCase))
                {
                    (bgmKeys ??= new HashSet<string>(StringComparer.Ordinal)).Add(kv.Key);
                }
            }
            if (bgmKeys == null) return;

            double bgmStart = double.PositiveInfinity;
            int count = 0;
            foreach (var note in chart.Notes)
            {
                if (bgmKeys.Contains(note.NoteValue)) count++;
            }
            if (count == 1 || (count > 1 && SongAssetRules.HasBgmKeyword(bgmStem)))
            {
                foreach (var note in chart.Notes)
                {
                    if (bgmKeys.Contains(note.NoteValue)) bgmStart = Math.Min(bgmStart, note.TimeSeconds);
                }
                chart.Notes.RemoveAll(n => bgmKeys.Contains(n.NoteValue));
                chart.BgmObjectCount = count;
            }

            if (bgmChannelLines != null)
            {
                foreach (var (measure, line) in bgmChannelLines)
                {
                    double tick = FirstObjectTick(line, measure, bgmKeys, measureStartTicks, noteWidth);
                    if (tick >= 0.0) bgmStart = Math.Min(bgmStart, CalculateTimeAtTick(tick, chart.BpmEvents));
                }
            }

            if (bgmStart > BgmStartToleranceSeconds && !double.IsPositiveInfinity(bgmStart))
            {
                chart.Warnings.Add($"BGM({Path.GetFileName(BgmFileName.Trim().Replace('\\', '/'))})이 {bgmStart.ToString("F3", CultureInfo.InvariantCulture)}초에 놓여 있지만 게임은 곡을 0초부터 재생함 — 노트가 그만큼 늦게 나옴(BGM을 #000 마디 맨 앞에 두거나 노트를 앞당길 것)");
            }
        }

        /// <summary>이보다 짧은 BGM 시작 지연은 알리지 않습니다(판정 오차보다 작음).</summary>
        private const double BgmStartToleranceSeconds = 0.010;

        private static bool IsBgmChannelLine(string line, out int measure)
        {
            measure = 0;
            return line.Length > 7 && line[6] == ':' && line[4] == '0' && line[5] == '1' && TryParse3Digits(line, 1, out measure);
        }

        /// <summary>01 채널 한 줄에서 주어진 번호가 처음 나오는 틱. 없으면 -1.</summary>
        private static double FirstObjectTick(string line, int measure, HashSet<string> keys, double[] measureStartTicks, int noteWidth)
        {
            string data = line.Substring(7).Trim();
            if (data.Length == 0 || data.Length % noteWidth != 0 || measure + 1 >= measureStartTicks.Length) return -1.0;
            int objectCount = data.Length / noteWidth;
            for (int i = 0; i < objectCount; i++)
            {
                if (IsAllZeros(data, i * noteWidth, noteWidth)) continue;
                if (!keys.Contains(ToUpperInvariantIfNeeded(data.Substring(i * noteWidth, noteWidth)))) continue;
                double start = measureStartTicks[measure];
                return start + (measureStartTicks[measure + 1] - start) * i / objectCount;
            }
            return -1.0;
        }

        private static string FileStem(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFileNameWithoutExtension(path.Trim().Replace('\\', '/'));
        }

        private static Dictionary<string, List<BmsNote>> GroupSortedNotesByChannel(List<BmsNote> sortedNotes)
        {
            var grouped = new Dictionary<string, List<BmsNote>>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in sortedNotes)
            {
                if (!grouped.TryGetValue(note.Channel, out var list))
                {
                    list = new List<BmsNote>();
                    grouped[note.Channel] = list;
                }
                list.Add(note);
            }
            return grouped;
        }

        private static Dictionary<string, List<BmsNote>> GroupSortedNotesByResolvedLane(List<BmsNote> sortedNotes)
        {
            var grouped = new Dictionary<string, List<BmsNote>>(StringComparer.OrdinalIgnoreCase);
            foreach (var note in sortedNotes)
            {
                string lane = BmsLaneMapper.ResolveNoteLane(note);
                if (string.IsNullOrEmpty(lane)) continue;
                if (!grouped.TryGetValue(lane, out var list))
                {
                    list = new List<BmsNote>();
                    grouped[lane] = list;
                }
                list.Add(note);
            }
            return grouped;
        }

        /// <summary>
        /// 표준 BMS 롱노트 채널(5x / 6x)의 노트들을 Tick 순으로 2개씩 짝지어(Head ~ Tail) 롱노트로 변환합니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        /// </summary>
        private void PairLongNotesFromLnChannels(BmsChart chart)
        {
            if (chart.Notes.Count == 0) return;

            bool hasLnChannel = false;
            foreach (var note in chart.Notes)
            {
                if (BmsLaneMapper.IsLnChannel(note.Channel))
                {
                    hasLnChannel = true;
                    break;
                }
            }
            if (!hasLnChannel) return;

            HashSet<BmsNote> toRemove = null;
            var notesByChannel = GroupSortedNotesByChannel(chart.Notes);
            int paired = 0, orphan = 0;

            foreach (var kvp in notesByChannel)
            {
                string channel = kvp.Key;
                if (!BmsLaneMapper.IsLnChannel(channel)) continue;

                var ordered = kvp.Value;
                for (int i = 0; i < ordered.Count; i += 2)
                {
                    var head = ordered[i];
                    if (i + 1 < ordered.Count)
                    {
                        var tail = ordered[i + 1];
                        if (tail.Tick <= head.Tick)
                        {
                            head.IsLongNote = false;
                            (toRemove ??= new HashSet<BmsNote>()).Add(tail);
                            orphan++;
                        }
                        else
                        {
                            head.IsLongNote = true;
                            head.LongNoteEndTick = tail.Tick;
                            head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                            head.LongNoteEndSamplePosition = tail.SamplePosition;
                            (toRemove ??= new HashSet<BmsNote>()).Add(tail);
                            paired++;
                        }
                    }
                    else
                    {
                        head.IsLongNote = false;
                        orphan++;
                    }
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanHeadCount += orphan;
        }

        /// <summary>
        /// #LNOBJ로 지정된 롱노트 종단 오브젝트의 Head-Tail 짝을 맞춰 롱노트 종단 정보를 갱신합니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        /// </summary>
        private void PairLongNotes(BmsChart chart)
        {
            string lnObjKey = chart.Header.LnObj;
            if (string.IsNullOrEmpty(lnObjKey) || chart.Notes.Count == 0) return;

            HashSet<BmsNote> toRemove = null;
            var notesByChannel = GroupSortedNotesByChannel(chart.Notes);
            int paired = 0, orphanTails = 0;

            foreach (var kvp in notesByChannel)
            {
                // 5x/6x LN 채널에서 이미 페어링된 Head가 우연히 #LNOBJ와 같은 NoteValue를 써도 고아 Tail로 삭제하지 않는다.
                if (BmsLaneMapper.IsLnChannel(kvp.Key)) continue;

                var orderedNotes = kvp.Value;
                for (int i = 0; i < orderedNotes.Count; i++)
                {
                    var tail = orderedNotes[i];
                    if (tail.NoteValue != lnObjKey) continue;

                    // Tail 전용 LNOBJ 개체는 항상 단타로 남기지 않고 제거한다.
                    (toRemove ??= new HashSet<BmsNote>()).Add(tail);

                    // 바로 앞 노트가 없거나 이미 Tail로 소비되었거나 이미 롱노트인 경우 고아 Tail로 처리한다.
                    if (i == 0 || (toRemove != null && toRemove.Contains(orderedNotes[i - 1])) || orderedNotes[i - 1].IsLongNote || tail.Tick <= orderedNotes[i - 1].Tick)
                    {
                        orphanTails++;
                        continue;
                    }

                    var head = orderedNotes[i - 1];
                    head.IsLongNote = true;
                    head.LongNoteEndTick = tail.Tick;
                    head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                    head.LongNoteEndSamplePosition = tail.SamplePosition;
                    paired++;
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanTailCount += orphanTails;
        }

        // =====================================================================
        // 키음 이름 기반 홀드 시작/끝 매칭
        // =====================================================================

        private static readonly string[] HoldStartKeywords = { "홀드 시작", "홀드시작", "hold start", "holdstart", "hold_start", "ln start", "lnstart" };
        private static readonly string[] HoldEndKeywords = { "홀드 끝", "홀드끝", "hold end", "holdend", "hold_end", "ln end", "lnend" };

        private static bool ContainsAny(string text, string[] keywords)
        {
            foreach (var kw in keywords)
            {
                if (text.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// #WAV 키음 파일명이 "홀드 시작" / "홀드 끝"인 노트를 Head / Tail로 보고 짝을 맞춥니다.
        /// (호출 시점에 chart.Notes는 이미 Tick 순으로 정렬되어 있어야 합니다.)
        ///
        /// 매칭 규칙 (GRC2 <c>HoldNoteProcessor.MatchHoldNotes</c> / sxtg2 <c>CalculateHoldNoteLengths</c>와 동일):
        ///   - 레인(<see cref="BmsNote.ResolvedLane"/>)이 같고, Head보다 뒤에 있는 Tail 중 **가장 가까운 것** 하나와 짝
        ///   - 한 번 소비된 Tail은 다른 Head가 다시 가져가지 못함
        ///   - 짝이 맞은 Tail은 차트에서 제거 (안 그러면 홀드 끝 지점에 유령 단타가 하나 더 생김)
        ///   - 짝을 못 찾은 Head는 단타로 강등, 고아 Tail은 제거
        /// </summary>
        private void PairHoldNotesByKeysound(BmsChart chart)
        {
            var wavTable = chart.Header.WavTable;
            if (wavTable.Count == 0 || chart.Notes.Count == 0) return;

            // 0. #WAV 테이블 단위로 홀드 시작(1)/끝(2) 여부를 1회 사전 분류 (노트 수천 개마다 14개 키워드 IndexOf 스캔 제거)
            Dictionary<string, byte> wavHoldKinds = null;
            foreach (var kv in wavTable)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                if (ContainsAny(kv.Value, HoldEndKeywords))
                {
                    (wavHoldKinds ??= new Dictionary<string, byte>(StringComparer.Ordinal))[kv.Key] = 2;
                }
                else if (ContainsAny(kv.Value, HoldStartKeywords))
                {
                    (wavHoldKinds ??= new Dictionary<string, byte>(StringComparer.Ordinal))[kv.Key] = 1;
                }
            }

            // 1. 키음 파일명 매핑 및 Head / Tail 분류
            int startCount = 0, endCount = 0;
            foreach (var note in chart.Notes)
            {
                if (string.IsNullOrEmpty(note.NoteValue)) continue;
                if (!wavTable.TryGetValue(note.NoteValue, out string wavFile) || string.IsNullOrEmpty(wavFile)) continue;

                note.KeysoundFile = wavFile;

                if (wavHoldKinds == null || note.IsLongNote) continue; // 이미 5x/6x LN 또는 #LNOBJ로 확정된 롱노트는 키음 Tail로 소비하지 않는다.
                if (wavHoldKinds.TryGetValue(note.NoteValue, out byte holdKind))
                {
                    if (holdKind == 2) { note.IsHoldEnd = true; endCount++; }
                    else if (holdKind == 1) { note.IsHoldStart = true; startCount++; }
                }
            }

            if (startCount == 0 && endCount == 0) return;

            // 2. 게임 레인(ResolvedLane)별로 Head ➔ 가장 가까운 Tail 매칭 (chart.Notes는 이미 Tick 순)
            var consumedTails = new HashSet<BmsNote>();
            HashSet<BmsNote> toRemove = null;
            int paired = 0, orphanHeads = 0, orphanTails = 0;

            foreach (var ordered in GroupSortedNotesByResolvedLane(chart.Notes).Values)
            {
                int tailSearchIdx = 0;

                for (int i = 0; i < ordered.Count; i++)
                {
                    var head = ordered[i];
                    if (!head.IsHoldStart) continue;

                    // 이미 LN 채널 / #LNOBJ 로 짝이 맞은 노트는 그대로 둔다.
                    if (head.LongNoteEndSamplePosition > head.SamplePosition) continue;

                    if (tailSearchIdx <= i) tailSearchIdx = i + 1;

                    BmsNote tail = null;
                    while (tailSearchIdx < ordered.Count)
                    {
                        var candidate = ordered[tailSearchIdx];
                        if (!candidate.IsHoldEnd || candidate.IsLongNote || consumedTails.Contains(candidate) || candidate.Tick <= head.Tick)
                        {
                            tailSearchIdx++;
                            continue;
                        }
                        tail = candidate; // ordered 정렬이므로 첫 후보가 가장 가까운 Tail
                        tailSearchIdx++;
                        break;
                    }

                    if (tail == null)
                    {
                        head.IsLongNote = false;
                        orphanHeads++;
                        continue;
                    }

                    consumedTails.Add(tail);
                    (toRemove ??= new HashSet<BmsNote>()).Add(tail);

                    head.IsLongNote = true;
                    head.LongNoteEndTick = tail.Tick;
                    head.LongNoteEndTimeSeconds = tail.TimeSeconds;
                    head.LongNoteEndSamplePosition = tail.SamplePosition;
                    paired++;
                }

                // 짝 없는 Tail은 남겨두면 단타로 스폰되므로 제거한다.
                foreach (var note in ordered)
                {
                    if (note.IsHoldEnd && !consumedTails.Contains(note))
                    {
                        (toRemove ??= new HashSet<BmsNote>()).Add(note);
                        orphanTails++;
                    }
                }
            }

            if (toRemove != null && toRemove.Count > 0)
            {
                chart.Notes.RemoveAll(n => toRemove.Contains(n));
            }

            chart.HoldPairedCount += paired;
            chart.HoldOrphanHeadCount += orphanHeads;
            chart.HoldOrphanTailCount += orphanTails;
        }

        /// <summary>
        /// 짝을 못 찾아 종단 정보가 없는 롱노트(LN 채널 홀수 개 등)를 단타로 강등시킵니다.
        /// (EndSample이 0으로 남아 StartSample보다 앞서는 노트가 주입되는 것을 방지)
        /// </summary>
        private void SanitizeUnpairedLongNotes(BmsChart chart)
        {
            foreach (var note in chart.Notes)
            {
                if (!note.IsLongNote) continue;
                if (note.LongNoteEndSamplePosition > note.SamplePosition) continue;

                note.IsLongNote = false;
                note.LongNoteEndTick = 0;
                note.LongNoteEndTimeSeconds = 0;
                note.LongNoteEndSamplePosition = 0;
            }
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
                return line.Substring(0, end).ToUpperInvariant();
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
