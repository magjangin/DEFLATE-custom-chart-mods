using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using Il2CppSonicBloom.Koreo;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static partial class InGameRhythmHooks
    {
        private static Il2CppSystem.Collections.Generic.List<KoreographyEvent> BuildBmsLaneEvents(
            RhythmGameController instance,
            string trackID,
            LaneController lane,
            string source)
        {
            if (lane == null) return null;

            EnsureActiveTrackFromGameData(instance);

            if (!HwaAssetManager.IsTargetTrackActive) return null;

            var events = new Il2CppSystem.Collections.Generic.List<KoreographyEvent>();
            // BMS 경로는 Koreography가 없어도 된다(샘플레이트는 TimelineSampleRate가 커스텀 클립·차트로 대체).
            // 예전에는 playingKoreo가 아직 null인 레인 로드에서 빈 리스트를 돌려줘, BMS 노트 대신 레인이 통째로 비워졌다.
            var koreo = instance != null ? instance.playingKoreo : null;
            int before = ModLog.IsVerbose && lane.laneEvents != null ? lane.laneEvents.Count : -1;
            var bmsChart = GetActiveChartForGame(instance);

            if (bmsChart != null && bmsChart.Notes != null && bmsChart.Notes.Count > 0)
            {
                // =========================================================
                // 1. 사용자 지정 규격 BMS ➔ DEFLATE 레인 노트 변환 주입 (O(1) 레인 인덱스 조회)
                // =========================================================
                string targetLane = BmsLaneMapper.ResolveLaneId(trackID, ReadLaneTypeValue(lane));

                if (targetLane != null)
                {
                    var laneNotes = bmsChart.GetNotesForLane(targetLane);
                    if (laneNotes.Count > 0) events.Capacity = laneNotes.Count;
                    int holdCount = 0;
                    int targetSampleRate = TimelineSampleRate(koreo, bmsChart);
                    int tapDurationSamples = (int)(targetSampleRate * 0.1f);

                    for (int i = 0; i < laneNotes.Count; i++)
                    {
                        var bmsNote = laneNotes[i];
                        int startSample = ResolveSamplePosition(bmsNote.TimeSeconds, bmsNote.SamplePosition, bmsChart.SampleRate, targetSampleRate);
                        if (startSample < 0) startSample = 0;
                        int endSample = bmsNote.IsLongNote
                            ? ResolveSamplePosition(bmsNote.LongNoteEndTimeSeconds, bmsNote.LongNoteEndSamplePosition, bmsChart.SampleRate, targetSampleRate)
                            : startSample + tapDurationSamples;
                        if (endSample < startSample) endSample = startSample;

                        var newEvt = new KoreographyEvent();
                        newEvt.StartSample = startSample;
                        newEvt.EndSample = endSample;
                        events.Add(newEvt);
                        if (bmsNote.IsLongNote) holdCount++;
                    }

                    _summaryLaneCounts[targetLane] = events.Count;
                    _summaryTimelineRate = targetSampleRate;
                    ModLog.Verbose($"[★ HWA BMS 노트 주입 ★] ({source}) 레인: '{trackID}'(lane {targetLane}) | {before}개 ➔ {events.Count}개 주입 완료 (홀드 {holdCount}개)");
                }
                else
                {
                    ModLog.Verbose($"[BMS 레인 비움] ({source}) 레인: '{trackID}' | 지정 매핑 없음 ➔ 0개");
                }

                return events;
            }

            // =========================================================
            // 2. BMS 파일이 없을 경우: 테스트 롱노트 10연발 주입 (숙주 Koreography 기준)
            // =========================================================
            AppendFallbackTestLongNotes(koreo, trackID, lane, events, before, source);
            return events;
        }

        private static void AppendFallbackTestLongNotes(
            Koreography koreo,
            string trackID,
            LaneController lane,
            Il2CppSystem.Collections.Generic.List<KoreographyEvent> events,
            int before,
            string source)
        {
            if (koreo == null || koreo.Tracks == null) return;

            int globalFirstStart = FindFirstTrackEventSample(koreo);
            bool isTargetLane = string.Equals(trackID, "hihat_3", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ReadLaneTypeValue(lane)?.ToString(), "HiHat_3", StringComparison.OrdinalIgnoreCase);

            if (isTargetLane && globalFirstStart != int.MaxValue)
            {
                int longNoteDuration = (int)(koreo.SampleRate * 1.5f);
                int intervalSamples = koreo.SampleRate * 5;

                for (int copy = 0; copy < 10; copy++)
                {
                    int start = globalFirstStart + intervalSamples * copy;
                    var newEvt = new KoreographyEvent();
                    newEvt.StartSample = start;
                    newEvt.EndSample = start + longNoteDuration;
                    events.Add(newEvt);
                }

                ModLog.Verbose($"[★ hihat_3 커스텀 롱노트 10연발 주입 ★] ({source}) 레인: '{trackID}' | StartSample={globalFirstStart}, 1.5초 롱노트 | {before}개 -> {events.Count}개");
            }
            else
            {
                ModLog.Verbose($"[커스텀 테스트 주입] ({source}) 레인: '{trackID}' | 비움 (0개)");
            }
        }

        private static int FindFirstTrackEventSample(Koreography koreo)
        {
            int globalFirstStart = int.MaxValue;
            for (int i = 0; i < koreo.Tracks.Count; i++)
            {
                var trk = koreo.Tracks[i];
                if (trk == null || trk.EventID == "beat" || trk.mEventList == null) continue;
                for (int j = 0; j < trk.mEventList.Count; j++)
                {
                    var ev = trk.mEventList[j];
                    if (ev != null && ev.StartSample > 0 && ev.StartSample < globalFirstStart)
                    {
                        globalFirstStart = ev.StartSample;
                    }
                }
            }
            return globalFirstStart;
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.LoadKoreographyEvents))]
        public static class RhythmGameController_LoadKoreographyEvents_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.LoadKoreographyEvents));

            // 파라미터 이름 비의존(__args 타입 바인딩): 게임이 trackID/lane 이름을 바꿔도 BMS 주입 훅이 빠지지 않게 한다(HookArgs 참고).
            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LaneController>(__args);
                try
                {
                    if (lane == null) return;

                    ChartDiagnostics.RecordOriginalLane(trackID, lane);
                    var events = BuildBmsLaneEvents(__instance, trackID, lane, "LoadKoreographyEvents");
                    if (events == null) return;

                    lane.laneEvents = events;
                    lane.pendingEventIdx = 0;
                    SmokeTest.RecordLaneInjection(events.Count);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[LoadKoreographyEvents] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}\n{ex.StackTrace}");
                }
            }
        }

        // 재시작/배속/드럼 모드 전환 등 레인 이벤트 재로드 경로에서 원본 차트로 되돌아가는 것을 방지한다.
        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLaneEventsFromTrack))]
        public static class RhythmGameController_ReplaceLaneEventsFromTrack_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLaneEventsFromTrack));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LaneController>(__args);
                try
                {
                    if (lane == null) return;
                    var events = BuildBmsLaneEvents(__instance, trackID, lane, "ReplaceLaneEventsFromTrack");
                    if (events == null) return;

                    lane.ReplaceEvents(events, ResolveCurrentSample(__instance, null));
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[ReplaceLaneEventsFromTrack] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLaneEventsFromTrackAtSample))]
        public static class RhythmGameController_ReplaceLaneEventsFromTrackAtSample_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLaneEventsFromTrackAtSample));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LaneController>(__args);
                try
                {
                    if (lane == null) return;
                    var events = BuildBmsLaneEvents(__instance, trackID, lane, "ReplaceLaneEventsFromTrackAtSample");
                    if (events == null) return;

                    lane.ReplaceEvents(events, ResolveCurrentSample(__instance, __args));
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[ReplaceLaneEventsFromTrackAtSample] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}");
                }
            }
        }

        // =========================================================================
        // 라인바(마디선) — BMS 마디/박자 위치로 교체
        // =========================================================================

        /// <summary>
        /// 커스텀 BMS 곡이면 라인바 이벤트를 BMS 마디선/박자선 위치로 만든 새 리스트를 돌려줍니다. 교체 대상이 아니면 null.
        ///
        /// 라인바는 원래 Koreography의 beat 트랙(= 복제 원본 곡의 박자)을 따라가서, 템포가 다른 커스텀 곡에서는 노트와 어긋납니다.
        /// 원본 이벤트의 페이로드가 마디선/박자선 구분에 쓰일 수 있으므로, 원본에서 가장 드문 페이로드를 마디 시작선에,
        /// 가장 흔한 페이로드를 박자선에 그대로 재사용합니다 (원본 분포는 로그로 남김).
        /// </summary>
        private static Il2CppSystem.Collections.Generic.List<KoreographyEvent> BuildBmsLineBarEvents(RhythmGameController instance, LineBarController lane, string trackID, string source)
        {
            try
            {
                if (lane == null) return null;

                var controller = instance ?? lane.gameController;
                EnsureActiveTrackFromGameData(controller);
                if (!HwaAssetManager.IsTargetTrackActive) return null;

                var bmsChart = GetActiveChartForGame(controller);
                if (bmsChart == null || bmsChart.Notes == null || bmsChart.Notes.Count == 0 || bmsChart.BarLines == null || bmsChart.BarLines.Count == 0) return null;

                // 1. 원본 라인바 이벤트 관찰: 페이로드 종류별 개수 / 대표 페이로드 / 이벤트 길이 / 평균 간격
                ObserveOriginalLineBars(
                    lane.laneEvents,
                    out int originalCount,
                    out Dictionary<string, int> payloadCounts,
                    out string measureKey,
                    out string beatKey,
                    out IPayload measurePayload,
                    out IPayload beatPayload,
                    out int span,
                    out int firstStart,
                    out int lastStart);

                // 2. BMS 마디선/박자선 ➔ KoreographyEvent
                var events = new Il2CppSystem.Collections.Generic.List<KoreographyEvent>(bmsChart.BarLines.Count);
                int measureLines = 0;
                int targetSampleRate = TimelineSampleRate(controller != null ? controller.playingKoreo : (lane.gameController != null ? lane.gameController.playingKoreo : null), bmsChart);
                foreach (var bar in bmsChart.BarLines)
                {
                    int samplePos = ResolveSamplePosition(bar.TimeSeconds, bar.SamplePosition, bmsChart.SampleRate, targetSampleRate);
                    if (samplePos <= 0) continue; // 곡 시작 순간의 선은 이미 판정선 위라 보이지 않는다

                    var evt = new KoreographyEvent();
                    evt.StartSample = samplePos;
                    evt.EndSample = samplePos + span;
                    var payload = bar.IsMeasureStart ? measurePayload : beatPayload;
                    if (payload != null) evt.Payload = payload;
                    events.Add(evt);
                    if (bar.IsMeasureStart) measureLines++;
                }

                _summaryBarLines = events.Count;
                if (ModLog.IsVerbose)
                {
                    var dist = new List<string>(payloadCounts != null ? payloadCounts.Count : 0);
                    if (payloadCounts != null)
                    {
                        foreach (var kv in payloadCounts) dist.Add($"{kv.Key}={kv.Value}");
                    }
                    int avgInterval = originalCount > 1 ? (lastStart - firstStart) / (originalCount - 1) : 0;

                    ModLog.Verbose($"[★ HWA BMS 라인바 주입 ★] ({source}) trackID='{trackID}' | 원본 {originalCount}개 ➔ BMS {events.Count}개 (마디선 {measureLines} / 박자선 {events.Count - measureLines})");
                    ModLog.Verbose($"  - 원본 페이로드 분포: [{string.Join(", ", dist)}] | 마디선←'{measureKey}' 박자선←'{beatKey}' | 이벤트 길이 {span}샘플 | 원본 평균 간격 {avgInterval}샘플");
                }
                return events;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[BuildBmsLineBarEvents] 라인바 주입 중 예외 ({source}, trackID='{trackID}'): {ex.Message}");
                return null;
            }
        }

        private static void ObserveOriginalLineBars(
            Il2CppSystem.Collections.Generic.List<KoreographyEvent> original,
            out int originalCount,
            out Dictionary<string, int> payloadCounts,
            out string measureKey,
            out string beatKey,
            out IPayload measurePayload,
            out IPayload beatPayload,
            out int span,
            out int firstStart,
            out int lastStart)
        {
            originalCount = original != null ? original.Count : 0;
            payloadCounts = null;
            Dictionary<string, IPayload> payloadSamples = null;
            Dictionary<IntPtr, string> payloadKeyByPtr = null;
            span = 0;
            firstStart = -1;
            lastStart = -1;

            if (originalCount > 0)
            {
                payloadCounts = new Dictionary<string, int>();
                payloadSamples = new Dictionary<string, IPayload>();
                payloadKeyByPtr = new Dictionary<IntPtr, string>();
            }

            for (int i = 0; i < originalCount; i++)
            {
                var ev = original[i];
                if (ev == null) continue;

                if (firstStart < 0)
                {
                    firstStart = ev.StartSample;
                    span = Math.Max(0, ev.EndSample - ev.StartSample);
                }
                lastStart = ev.StartSample;

                var payload = ev.Payload;
                string key;
                if (payload == null)
                {
                    key = "없음";
                }
                else
                {
                    IntPtr ptr = payload.Pointer;
                    if (!payloadKeyByPtr.TryGetValue(ptr, out key))
                    {
                        key = DescribePayload(payload);
                        payloadKeyByPtr[ptr] = key;
                    }
                }
                payloadCounts[key] = payloadCounts.TryGetValue(key, out int c) ? c + 1 : 1;
                if (!payloadSamples.ContainsKey(key)) payloadSamples[key] = payload;
            }

            measureKey = null;
            beatKey = null;
            if (payloadCounts != null)
            {
                foreach (var kv in payloadCounts)
                {
                    if (measureKey == null || kv.Value < payloadCounts[measureKey]) measureKey = kv.Key;
                    if (beatKey == null || kv.Value > payloadCounts[beatKey]) beatKey = kv.Key;
                }
            }
            measurePayload = measureKey != null ? payloadSamples[measureKey] : null;
            beatPayload = beatKey != null ? payloadSamples[beatKey] : null;
        }

        private static string DescribePayload(IPayload payload)
        {
            if (payload == null) return "없음";
            var text = payload.TryCast<TextPayload>();
            if (text != null) return $"Text:{text.TextVal}";
            var num = payload.TryCast<IntPayload>();
            if (num != null) return "Int:" + num.mIntVal.ToString(CultureInfo.InvariantCulture);
            var real = payload.TryCast<FloatPayload>();
            if (real != null) return "Float:" + real.mFloatVal.ToString(CultureInfo.InvariantCulture);
            return "기타";
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.LoadLineBarEvents))]
        public static class RhythmGameController_LoadLineBarEvents_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.LoadLineBarEvents));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LineBarController>(__args);
                try
                {
                    if (lane == null) return;
                    var events = BuildBmsLineBarEvents(__instance, lane, trackID, "LoadLineBarEvents");
                    if (events == null) return;

                    // 로드 직후라 아직 스폰된 라인바가 없으므로 리스트를 통째로 바꾸고 처음부터 소비하게 한다.
                    // (기존 리스트를 Clear()하지 않는 건 그 리스트가 원본 Koreography 트랙과 공유될 가능성을 피하기 위함)
                    lane.laneEvents = events;
                    lane.pendingEventIdx = 0;
                    SmokeTest.RecordLineBarInjection(events.Count);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[LoadLineBarEvents] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}");
                }
            }
        }

        // 재시작/재로드 경로에서 원본 beat 트랙으로 라인바가 되돌아가는 것을 막는다.
        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLineBarEventsFromTrack))]
        public static class RhythmGameController_ReplaceLineBarEventsFromTrack_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLineBarEventsFromTrack));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LineBarController>(__args);
                try
                {
                    if (lane == null) return;
                    var events = BuildBmsLineBarEvents(__instance, lane, trackID, "ReplaceLineBarEventsFromTrack");
                    if (events == null) return;

                    lane.ReplaceEvents(events, ResolveCurrentSample(__instance, null));
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[ReplaceLineBarEventsFromTrack] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLineBarEventsFromTrackAtSample))]
        public static class RhythmGameController_ReplaceLineBarEventsFromTrackAtSample_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ReplaceLineBarEventsFromTrackAtSample));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                string trackID = HookArgs.First<string>(__args);
                var lane = HookArgs.First<LineBarController>(__args);
                try
                {
                    if (lane == null) return;
                    var events = BuildBmsLineBarEvents(__instance, lane, trackID, "ReplaceLineBarEventsFromTrackAtSample");
                    if (events == null) return;

                    lane.ReplaceEvents(events, ResolveCurrentSample(__instance, __args));
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[ReplaceLineBarEventsFromTrackAtSample] Postfix 처리 중 예외 (trackID='{trackID}'): {ex.Message}");
                }
            }
        }
    }
}
