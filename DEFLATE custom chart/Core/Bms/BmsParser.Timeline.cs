using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DEFLATE_custom_chart.Core.Bms
{
    public partial class BmsParser
    {
        // 비정상 #STOPxx 값으로 타임라인이 수억 초~Infinity로 밀려 모든 후속 노트가 int.MaxValue에 포화되는 것을 막는 상한(초)
        private const double MaxStopDurationSeconds = 3600.0;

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
                // 08/09 채널은 3자리 #WAV 차트라도 표준 2자리 #BPMxx/#STOPxx를 쓰는 경우가 많아 유연하게 폭을 결정한다.
                int width = ResolveTimelineChannelWidth(raw.Channel, raw.Data, noteWidth, diagnostics);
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
                        // 08 채널: #BPMxx 확장 테이블의 지정 BPM (width=2이면서 noteWidth=3이면 헤더 테이블 키와 맞춰 0-패딩)
                        string key = ToUpperInvariantIfNeeded(val);
                        if (key.Length < noteWidth) key = key.PadLeft(noteWidth, '0');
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
                        if (key.Length < noteWidth) key = key.PadLeft(noteWidth, '0');
                        double stopVal = 0.0;
                        if (chart.Header.StopTable.TryGetValue(key, out double tblVal))
                        {
                            stopVal = tblVal;
                        }
                        else if (!diagnostics.IgnoredStopKeys.Contains(key))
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
                double deltaTick = double.IsFinite(anchor.Tick) ? Math.Max(0.0, anchor.Tick - prevTick) : 0.0;
                double safeBpm = currentBpm > 0f && float.IsFinite(currentBpm) ? currentBpm : 130.0;
                double deltaTime = deltaTick * 240.0 / (safeBpm * TicksPerMeasure);
                if (double.IsFinite(prevTime + deltaTime)) prevTime += deltaTime;
                if (double.IsFinite(anchor.Tick)) prevTick = anchor.Tick;

                if (anchor.StopValue.HasValue)
                {
                    double preStopTime = prevTime;
                    // STOP 계산: 192 = 1마디 정지 = 4박 정지 = 240 / bpm 초
                    double stopSec = (anchor.StopValue.Value / 192.0) * (240.0 / safeBpm);
                    if (double.IsNaN(stopSec) || stopSec < 0.0)
                    {
                        stopSec = 0.0;
                    }
                    else if (double.IsPositiveInfinity(stopSec) || stopSec > MaxStopDurationSeconds)
                    {
                        string rawDesc = double.IsFinite(stopSec) ? stopSec.ToString("G6", CultureInfo.InvariantCulture) : "Infinity";
                        chart.Warnings.Add($"#{anchor.Measure:D3}09: 정지 시간 {rawDesc}초가 상한({MaxStopDurationSeconds.ToString(CultureInfo.InvariantCulture)}초)을 넘어 {MaxStopDurationSeconds.ToString(CultureInfo.InvariantCulture)}초로 제한됨");
                        stopSec = MaxStopDurationSeconds;
                    }
                    int stopOrder = eventOrder++;
                    chart.StopEvents.Add(new BmsStopEvent
                    {
                        OrderIndex = stopOrder,
                        Tick = anchor.Tick,
                        StopValue = anchor.StopValue.Value,
                        DurationSeconds = stopSec
                    });
                    if (double.IsFinite(prevTime + stopSec)) prevTime += stopSec;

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
        /// 3자리 #WAV 차트에서 08/09 줄의 오브젝트 폭. 파일에 적힌 #BPMxx/#STOPxx 이름이 전부 2자리면 데이터도 2자리다
        /// (iBMSC 계열 편집기는 #WAV001 차트에서도 03/08/09를 늘 2자리로 저장한다). 길이가 6의 배수인 줄은 3자리로도 나눠떨어져
        /// 길이만 보면 변속·정지가 엉뚱한 자리로 읽히고 그 뒤 싱크가 통째로 밀렸다(v1.3.5).
        /// </summary>
        private static int ResolveTimelineChannelWidth(string channel, string data, int noteWidth, BmsDiagnostics diagnostics)
        {
            if (channel == "03" || noteWidth <= 2) return 2;
            var keyWidths = channel == "08" ? diagnostics.BpmKeyWidths : diagnostics.StopKeyWidths;
            if (data.Length % 2 == 0 && keyWidths.Contains(2) && !keyWidths.Contains(noteWidth)) return 2;
            if (data.Length % noteWidth != 0 && data.Length % 2 == 0) return 2;
            return noteWidth;
        }

        private static bool IsConstantBpmTimeline(List<BmsBpmEvent> bpmEvents, out double constantBpm)
        {
            constantBpm = 130.0;
            if (bpmEvents == null || bpmEvents.Count == 0) return true;
            if (bpmEvents[0].PreStopTimeSeconds.HasValue) return false;

            float baseBpm = bpmEvents[0].Bpm;
            constantBpm = baseBpm > 0f && float.IsFinite(baseBpm) ? baseBpm : 130.0;
            for (int i = 1; i < bpmEvents.Count; i++)
            {
                if (bpmEvents[i].PreStopTimeSeconds.HasValue || bpmEvents[i].Bpm != baseBpm)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 주어진 Tick 위치에 대한 시간(초)을 구합니다.
        /// 호출측에서 <see cref="IsConstantBpmTimeline"/> 결과를 미리 계산해 <paramref name="constantBpm"/>으로 넘기면
        /// 매 노트·바라인마다 타임라인을 재스캔하지 않고 O(1) 고정 공식으로 직행합니다.
        /// </summary>
        private double CalculateTimeAtTick(double tick, List<BmsBpmEvent> bpmEvents)
        {
            double? constantBpm = IsConstantBpmTimeline(bpmEvents, out double cBpm) ? cBpm : (double?)null;
            return CalculateTimeAtTickCore(tick, bpmEvents, constantBpm);
        }

        private double CalculateTimeAtTickCore(double tick, List<BmsBpmEvent> bpmEvents, double? constantBpm)
        {
            if (bpmEvents == null || bpmEvents.Count == 0) return 0.0;
            if (!double.IsFinite(tick) || tick <= 0.0) return 0.0;

            if (constantBpm.HasValue)
            {
                double safeConst = constantBpm.Value > 0.0 && double.IsFinite(constantBpm.Value) ? constantBpm.Value : 130.0;
                double result = tick * 240.0 / (safeConst * TicksPerMeasure);
                return double.IsFinite(result) && result > 0.0 ? result : 0.0;
            }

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
                    return double.IsFinite(earliestPreStop.Value) && earliestPreStop.Value > 0.0 ? earliestPreStop.Value : 0.0;
                }
            }

            double safeBpm = currentEvent.Bpm > 0f && float.IsFinite(currentEvent.Bpm) ? currentEvent.Bpm : 130.0;
            double deltaTick = tick - currentEvent.Tick;
            double deltaTime = deltaTick * 240.0 / (safeBpm * TicksPerMeasure);
            double totalTime = currentEvent.TimeSeconds + deltaTime;
            return double.IsFinite(totalTime) && totalTime > 0.0 ? totalTime : 0.0;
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

            double? constantBpm = IsConstantBpmTimeline(chart.BpmEvents, out double cBpm) ? cBpm : (double?)null;

            int estimated = measureStartTicks.Length * 4;
            if (chart.BarLines.Capacity < estimated) chart.BarLines.Capacity = estimated;

            int lastMeasure = measureStartTicks.Length - 1;
            for (int m = 0; m <= lastMeasure; m++)
            {
                double measureStart = measureStartTicks[m];
                AddBarLine(chart, measureStart, true, sampleRate, constantBpm);
                if (m == lastMeasure) break; // 마지막 키는 곡을 닫는 마디선 자리

                double measureEnd = measureStartTicks[m + 1];
                for (double tick = measureStart + TicksPerBeat; tick < measureEnd - 0.5; tick += TicksPerBeat)
                {
                    AddBarLine(chart, tick, false, sampleRate, constantBpm);
                }
            }
        }

        private void AddBarLine(BmsChart chart, double tick, bool isMeasureStart, int sampleRate, double? constantBpm)
        {
            if (!double.IsFinite(tick)) return;
            // 길이 0 마디(#XXX02:0 등)로 같은 자리에 선이 겹치면 하나만 남긴다.
            if (chart.BarLines.Count > 0 && chart.BarLines[chart.BarLines.Count - 1].Tick >= tick) return;

            double timeSec = CalculateTimeAtTickCore(tick, chart.BpmEvents, constantBpm);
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

            double? constantBpm = IsConstantBpmTimeline(chart.BpmEvents, out double cBpm) ? cBpm : (double?)null;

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
                    double timeSec = CalculateTimeAtTickCore(noteTick, chart.BpmEvents, constantBpm);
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
            string bgmStem = FileStem(TextNormalizer.Compose(BgmFileName));
            if (bgmStem.Length == 0) return;

            HashSet<string> bgmKeys = null;
            foreach (var kv in chart.Header.WavTable)
            {
                if (string.Equals(FileStem(TextNormalizer.Compose(kv.Value)), bgmStem, StringComparison.OrdinalIgnoreCase))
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

            if (bgmStart > BgmStartToleranceSeconds && double.IsFinite(bgmStart))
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
    }
}
