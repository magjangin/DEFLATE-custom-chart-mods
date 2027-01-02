using System;
using System.Collections.Generic;
using System.Globalization;

namespace DEFLATE_custom_chart.Core.Bms
{
    public partial class BmsParser
    {
        private static bool IsNonSlotWavDirective(string line, int hashIndex)
        {
            if (string.Compare(line, hashIndex, "#WAVVOL", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return true;
            }
            if (string.Compare(line, hashIndex, "#WAVCMD", 0, 7, StringComparison.OrdinalIgnoreCase) == 0
                || string.Compare(line, hashIndex, "#WAVPAN", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return line.Length == hashIndex + 7 || char.IsWhiteSpace(line[hashIndex + 7]);
            }
            return false;
        }

        /// <summary><c>#BPMMAX</c>/<c>#BPMMIN</c>: 화면 표시용 BPM 범위라 3자리 <c>#BPMxxx</c> 정의가 아니다(뒤가 빈칸일 때만).</summary>
        private static bool IsBpmRangeDirective(string line, int hashIndex)
        {
            return (string.Compare(line, hashIndex, "#BPMMAX", 0, 7, StringComparison.OrdinalIgnoreCase) == 0
                    || string.Compare(line, hashIndex, "#BPMMIN", 0, 7, StringComparison.OrdinalIgnoreCase) == 0)
                && (line.Length == hashIndex + 7 || char.IsWhiteSpace(line[hashIndex + 7]));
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

            string rawKey = ToUpperInvariantIfNeeded(line.Substring(prefixLength, keyLen));
            key = keyLen < noteWidth ? rawKey.PadLeft(noteWidth, '0') : rawKey;
            value = TrimQuotesSpan(line.AsSpan(spaceIdx)).ToString();
            return true;
        }

        /// <summary>0으로 채우기 전, 파일에 적힌 정의 이름(<c>#BPM01</c>의 "01")의 글자 수.</summary>
        private static int RawKeyLength(string line, int prefixLength)
        {
            int end = line.IndexOfAny(WhitespaceChars, prefixLength);
            return (end < 0 ? line.Length : end) - prefixLength;
        }

        private static bool MatchesHeaderDirective(string line, string directive)
        {
            return line.StartsWith(directive, StringComparison.OrdinalIgnoreCase)
                && (line.Length == directive.Length || char.IsWhiteSpace(line[directive.Length]));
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
                ParseChannelLine(line, measure, chart, rawChannelData, measureLengths, noteWidth, diagnostics);
            }
            else if (!TryParseSongHeader(line, chart.Header, noteWidth, diagnostics))
            {
                ParseTableHeader(line, chart, noteWidth, diagnostics);
            }
        }

        private static void ParseChannelLine(
            string line,
            int measure,
            BmsChart chart,
            List<RawMeasureChannel> rawChannelData,
            Dictionary<int, float> measureLengths,
            int noteWidth,
            BmsDiagnostics diagnostics)
        {
            string channel = ToUpperInvariantIfNeeded(line.Substring(4, 2));

            // #XXX02: 마디 길이 변형 (배율 float 지정)
            if (channel == "02")
            {
                string data = line.Substring(7).Trim();
                if (!TryParseBmsFloat(data, out float lenMult) || !float.IsFinite(lenMult) || lenMult < 0f)
                {
                    diagnostics.AddBadMeasureLength(measure, data);
                    return;
                }
                if (lenMult > MaxMeasureLengthMultiplier)
                {
                    lenMult = MaxMeasureLengthMultiplier;
                    chart.Warnings.Add($"#{measure:D3}02: 마디 배율 {data}이 상한({MaxMeasureLengthMultiplier})을 넘어 {MaxMeasureLengthMultiplier}로 제한됨");
                }
                measureLengths[measure] = lenMult;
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
        }

        /// <summary>곡 정보 한 줄(#TITLE·#ARTIST·#BPM 150 …). 여기 속한 지시어면 값이 틀렸어도 true.</summary>
        private bool TryParseSongHeader(string line, BmsHeader header, int noteWidth, BmsDiagnostics diagnostics)
        {
            if (MatchesHeaderDirective(line, "#TITLE"))
            {
                header.Title = ExtractHeaderValue(line, "#TITLE");
            }
            else if (MatchesHeaderDirective(line, "#SUBTITLE"))
            {
                header.SubTitle = ExtractHeaderValue(line, "#SUBTITLE");
            }
            else if (MatchesHeaderDirective(line, "#ARTIST"))
            {
                header.Artist = ExtractHeaderValue(line, "#ARTIST");
            }
            else if (MatchesHeaderDirective(line, "#GENRE"))
            {
                header.Genre = ExtractHeaderValue(line, "#GENRE");
            }
            else if (MatchesHeaderDirective(line, "#BPM") && line.Length > 4)
            {
                // "#BPM 150" / "#BPM\t150" (공백·탭 모두) ➔ 초기 BPM
                string bpmText = ExtractHeaderValue(line, "#BPM");
                if (TryParsePositiveFloat(bpmText, out float bpm))
                {
                    header.InitialBpm = bpm;
                    diagnostics.SawInitialBpm = true;
                }
                else
                {
                    diagnostics.BadInitialBpm = bpmText;
                }
            }
            else if (MatchesHeaderDirective(line, "#PLAYLEVEL"))
            {
                if (TryParseHeaderInt(line, "#PLAYLEVEL", out int level)) header.PlayLevel = level;
            }
            else if (MatchesHeaderDirective(line, "#TOTAL"))
            {
                if (TryParsePositiveFloat(ExtractHeaderValue(line, "#TOTAL"), out float total)) header.Total = total;
            }
            else if (MatchesHeaderDirective(line, "#PLAYER"))
            {
                if (TryParseHeaderInt(line, "#PLAYER", out int player)) header.Player = player;
            }
            else if (MatchesHeaderDirective(line, "#LNTYPE"))
            {
                if (TryParseHeaderInt(line, "#LNTYPE", out int lnType)) header.LnType = lnType;
            }
            else if (MatchesHeaderDirective(line, "#LNOBJ"))
            {
                string rawLnObj = ExtractHeaderValue(line, "#LNOBJ").Trim('\"', '\'').Trim().ToUpperInvariant();
                if (rawLnObj.Length == 2 && noteWidth == 3 && IsAllAsciiAlphaNum(rawLnObj, 0, 2))
                {
                    rawLnObj = rawLnObj.PadLeft(noteWidth, '0');
                }
                header.LnObj = rawLnObj;
            }
            else
            {
                return false;
            }
            return true;
        }

        /// <summary>번호가 붙은 정의 한 줄(#STOPxx·#WAVxx·#BPMxx).</summary>
        private void ParseTableHeader(string line, BmsChart chart, int noteWidth, BmsDiagnostics diagnostics)
        {
            if (line.StartsWith("#STOP", StringComparison.OrdinalIgnoreCase))
            {
                ParseStopHeader(line, chart, chart.Header.TableKeyWidth, diagnostics);
            }
            else if (line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase) && !IsNonSlotWavDirective(line, 0))
            {
                if (TryExtractIndexedHeaderKeyValue(line, 4, noteWidth, out string wavKey, out string wavFile))
                {
                    chart.Header.WavTable[wavKey] = wavFile;
                }
            }
            // "#BPMxx 150" ➔ 확장 BPM 테이블 (08 채널용)
            else if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) && !IsBpmRangeDirective(line, 0)
                && TryExtractIndexedHeaderKeyValue(line, 4, chart.Header.TableKeyWidth, out string bpmKey, out string bpmStr))
            {
                if (TryParsePositiveFloat(bpmStr, out float exBpm))
                {
                    diagnostics.BpmKeyWidths.Add(RawKeyLength(line, 4));
                    chart.Header.BpmTable[bpmKey] = exBpm;
                }
                else
                {
                    chart.Warnings.Add($"#BPM{bpmKey}: BPM 값 '{bpmStr}'이 올바르지 않아 무시됨");
                }
            }
        }

        private void ParseStopHeader(string line, BmsChart chart, int keyWidth, BmsDiagnostics diagnostics)
        {
            if (line.Length > 5 && !char.IsWhiteSpace(line[5]))
            {
                // "#STOPxx 192" ➔ 확장 STOP 테이블 (09 채널용)
                if (!TryExtractIndexedHeaderKeyValue(line, 5, keyWidth, out string stopKey, out string stopStr)) return;
                if (TryParsePositiveDouble(stopStr, out double exStop))
                {
                    diagnostics.StopKeyWidths.Add(RawKeyLength(line, 5));
                    chart.Header.StopTable[stopKey] = exStop;
                }
                else
                {
                    diagnostics.IgnoredStopKeys.Add(stopKey);
                    chart.Warnings.Add($"#STOP{stopKey}: 정지 값 '{stopStr}'이 올바르지 않아 무시됨");
                }
                return;
            }

            // "#STOP 192" 단일 기본 정지값 (01 / 001 키로 등록)
            string defaultKey = "01".PadLeft(keyWidth, '0');
            string defaultStr = ExtractHeaderValue(line, "#STOP").Trim('\"', '\'').Trim();
            if (TryParsePositiveDouble(defaultStr, out double defStop))
            {
                chart.Header.StopTable[defaultKey] = defStop;
            }
            else if (!string.IsNullOrEmpty(defaultStr))
            {
                diagnostics.IgnoredStopKeys.Add(defaultKey);
                chart.Warnings.Add($"#STOP: 정지 값 '{defaultStr}'이 올바르지 않아 무시됨");
            }
        }

        private static bool TryParsePositiveFloat(string text, out float value) =>
            TryParseBmsFloat(text, out value) && float.IsFinite(value) && value > 0f;

        private static bool TryParsePositiveDouble(string text, out double value) =>
            TryParseBmsDouble(text, out value) && double.IsFinite(value) && value > 0;

        private bool TryParseHeaderInt(string line, string directive, out int value) =>
            int.TryParse(ExtractHeaderValue(line, directive), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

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

        /// <summary>마디의 시작 Tick과 길이. 표 밖의 마디는 4/4로 본다.</summary>
        private static (double Start, double Length) MeasureSpan(int measure, double[] measureStartTicks)
        {
            double start = measure >= 0 && measure < measureStartTicks.Length ? measureStartTicks[measure] : measure * TicksPerMeasure;
            double end = measure >= 0 && measure + 1 < measureStartTicks.Length ? measureStartTicks[measure + 1] : (measure + 1) * TicksPerMeasure;
            return (start, end - start);
        }
    }
}
