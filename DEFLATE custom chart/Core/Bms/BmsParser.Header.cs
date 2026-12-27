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
                    if (TryExtractIndexedHeaderKeyValue(line, 5, noteWidth, out string stopKey, out string stopStr))
                    {
                        if (TryParseBmsDouble(stopStr, out double exStop) && double.IsFinite(exStop) && exStop > 0)
                        {
                            diagnostics.StopKeyWidths.Add(RawKeyLength(line, 5));
                            chart.Header.StopTable[stopKey] = exStop;
                        }
                        else
                        {
                            diagnostics.IgnoredStopKeys.Add(stopKey);
                            chart.Warnings.Add($"#STOP{stopKey}: 정지 값 '{stopStr}'이 올바르지 않아 무시됨");
                        }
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
                    else if (!string.IsNullOrEmpty(stopStr))
                    {
                        diagnostics.IgnoredStopKeys.Add("01".PadLeft(noteWidth, '0'));
                        chart.Warnings.Add($"#STOP: 정지 값 '{stopStr}'이 올바르지 않아 무시됨");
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
            else if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) && line.Length > 4 && !char.IsWhiteSpace(line[4])
                && !IsBpmRangeDirective(line, 0))
            {
                // "#BPMxx 150" ➔ 확장 BPM 테이블 (08 채널용)
                if (TryExtractIndexedHeaderKeyValue(line, 4, noteWidth, out string bpmKey, out string bpmStr))
                {
                    if (TryParseBmsFloat(bpmStr, out float exBpm) && float.IsFinite(exBpm) && exBpm > 0f)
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
    }
}
