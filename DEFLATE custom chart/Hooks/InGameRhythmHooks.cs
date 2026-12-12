using System;
using System.Collections.Generic;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using Il2CppSonicBloom.Koreo;
using UnityEngine;
using UnityEngine.Video;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static class InGameRhythmHooks
    {
        private static int ResolveSamplePosition(double timeSeconds, int precomputedSample, int chartSampleRate, int targetSampleRate)
        {
            if (targetSampleRate > 0 && chartSampleRate > 0 && targetSampleRate != chartSampleRate)
            {
                return BmsParser.SecondsToSample(timeSeconds, targetSampleRate);
            }
            return precomputedSample;
        }

        /// <summary>
        /// 인게임 노트/라인바/드롭 샘플 위치를 계산할 기준 샘플레이트.
        ///
        /// 게임 시계는 <c>audioCom.timeSamples</c>(= 실제 재생 중인 클립의 샘플)이고, 이벤트의 StartSample도 같은 단위로 비교됩니다.
        /// 커스텀 곡은 숙주 Koreography(대개 44100Hz) 대신 커스텀 음악 클립을 재생하므로, 그 클립의 주파수로 계산해야 합니다.
        /// 예전처럼 Koreography의 SampleRate를 쓰면 48000Hz 음악에서 노트가 곡 진행에 비례해 8.8%씩 일찍 나옵니다
        /// (2026-11-20 실기: 게임 시간 10초가 실제 9.2초에 경과 = 48000/44100).
        /// </summary>
        private static int TimelineSampleRate(Koreography koreo, BmsChart chart)
        {
            var clip = HwaAssetManager.IsTargetTrackActive ? HwaAssetManager.CustomBgmClip : null;
            if (clip != null && clip.frequency > 0)
            {
                int koreoRate = koreo != null ? koreo.SampleRate : 0;
                if (koreoRate > 0 && koreoRate != clip.frequency && !_rateMismatchWarned)
                {
                    _rateMismatchWarned = true;
                    MelonLogger.Warning($"[BMS 타이밍] 커스텀 음악 '{clip.name}'은 {clip.frequency}Hz, 숙주 차트는 {koreoRate}Hz입니다. "
                        + $"노트 위치는 {clip.frequency}Hz 기준으로 보정했지만, 게임의 판정 범위·진행률 표시는 {koreoRate}Hz로 계산되어 약 {Math.Abs(clip.frequency - koreoRate) * 100.0 / koreoRate:F1}% 어긋납니다. "
                        + $"음악을 {koreoRate}Hz로 변환하면 완전히 일치합니다.");
                }
                return clip.frequency;
            }

            if (HwaAssetManager.IsTargetTrackActive && !_clipMissingWarned)
            {
                _clipMissingWarned = true;
                MelonLogger.Warning("[BMS 타이밍] 레인 로드 시점에 커스텀 음악이 아직 로드되지 않아 숙주 차트 샘플레이트로 노트를 배치합니다. 음악 샘플레이트가 다르면 노트가 어긋날 수 있습니다.");
            }
            if (koreo != null && koreo.SampleRate > 0) return koreo.SampleRate;
            return chart != null && chart.SampleRate > 0 ? chart.SampleRate : 44100;
        }

        private static bool _rateMismatchWarned;
        private static bool _clipMissingWarned;

        // 곡당 한 줄 요약(LogLevel 0에서도 기록)용 집계. 하이햇/킥·스네어 레인이 같은 슬롯을 공유하므로 슬롯 단위로 덮어쓴다.
        private static readonly Dictionary<string, int> _summaryLaneCounts = new Dictionary<string, int>();
        private static int _summaryBarLines;
        private static int _summaryTimelineRate;
        private static bool _summaryLogged;

        private static void ResetPlaySummary()
        {
            _summaryLaneCounts.Clear();
            _summaryBarLines = 0;
            _summaryTimelineRate = 0;
            _summaryLogged = false;
            _clipMissingWarned = false;
            _inGameBgmLoadPending = false;
            _rateMismatchWarned = false; // 곡마다 다시 알린다(예전에는 실행당 1회라 두 번째 곡부터 안내가 빠졌음)
        }

        private static int GetCurrentDifficulty(RhythmGameController instance)
        {
            return instance != null ? HwaAssetManager.ReadGameDataDifficulty(instance.gameData, 1) : 1;
        }

        private static BmsChart GetActiveChartForGame(RhythmGameController instance)
        {
            int diff = GetCurrentDifficulty(instance);
            return HwaAssetManager.GetLoadedBmsChart(diff);
        }

        private static void LogPlaySummaryOnce(RhythmGameController instance)
        {
            if (_summaryLogged || !HwaAssetManager.IsTargetTrackActive) return;
            _summaryLogged = true;

            var meta = HwaAssetManager.CurrentMeta;
            int diff = GetCurrentDifficulty(instance);
            var chart = HwaAssetManager.GetLoadedBmsChart(diff);
            string diffName = diff == 0 ? "Easy" : (diff == 2 ? "Hard" : "Normal");
            var clip = instance != null && instance.audioCom != null ? instance.audioCom.clip : null;
            string Lane(string id) => _summaryLaneCounts.TryGetValue(id, out int c) ? c.ToString() : "-";
            int chartNotes = chart?.Notes != null ? chart.Notes.Count : 0;
            string chartPart = chart == null
                ? "BMS 없음(테스트 노트)"
                : $"BMS [{diffName}] 노트 {chartNotes}개 → 주입 하이햇 {Lane(BmsLaneMapper.HiHat1)}/{Lane(BmsLaneMapper.HiHat2)}/{Lane(BmsLaneMapper.HiHat3)}/{Lane(BmsLaneMapper.HiHat4)}"
                    + $" · 킥·스네어 {Lane(BmsLaneMapper.SnareLeft)}/{Lane(BmsLaneMapper.KickLeft)}/{Lane(BmsLaneMapper.KickRight)}/{Lane(BmsLaneMapper.SnareRight)}(1~4열)"
                    + $" · 드롭 {Lane(BmsLaneMapper.Drop)} · 라인바 {_summaryBarLines}";
            ModLog.Info($"[커스텀 차트] '{meta.Title}' ({diffName}) — {chartPart} | 음악 '{(clip != null ? clip.name : "없음")}' {(clip != null ? clip.frequency : 0)}Hz (노트 기준 {_summaryTimelineRate}Hz) | BGA {(string.IsNullOrEmpty(HwaAssetManager.BgaFileUrl) ? "없음" : "있음")}");
            WarnIfInjectionIncomplete(chart);
        }

        /// <summary>
        /// 일반 플레이(스모크 테스트가 아닐 때)에서도 BMS 주입이 조용히 빠진 것을 알린다.
        /// 게임 업데이트로 레인 로드 경로가 바뀌면 훅은 정상 적용(SafePatcher 실패 0)인데 호출되지 않아 원곡 차트로 플레이되는데,
        /// 예전에는 스모크 테스트를 돌리기 전까지 알 수 없었다. 오디오 시작 시점에는 레인 로드가 끝나 있다(2026-11-24 실기 로그 순서).
        /// </summary>
        private static void WarnIfInjectionIncomplete(BmsChart chart)
        {
            if (chart == null || chart.Notes == null || chart.Notes.Count == 0) return;

            int injected = 0;
            foreach (var kv in _summaryLaneCounts) injected += kv.Value;

            if (_summaryLaneCounts.Count == 0)
            {
                MelonLogger.Warning("[커스텀 차트] BMS 노트 주입 훅(LoadKoreographyEvents)이 한 번도 호출되지 않았습니다 → 원곡 차트로 플레이 중일 수 있습니다. "
                    + "게임 업데이트로 레인 로드 경로가 바뀌었는지 확인하세요(docs/handover/update-playbook.md, LogLevel=1 또는 SmokeTest=1).");
            }
            else if (injected != chart.Notes.Count)
            {
                MelonLogger.Warning($"[커스텀 차트] 주입된 노트 {injected}개 ≠ BMS 노트 {chart.Notes.Count}개 (레인 {_summaryLaneCounts.Count}개에 주입). "
                    + "게임 레인 구성이 바뀌어 일부 레인이 로드되지 않았을 수 있습니다(LogLevel=2의 [진단] 레인 배치 참고).");
            }

            if (_summaryBarLines == 0 && chart.BarLines != null && chart.BarLines.Count > 0)
            {
                ModLog.Verbose("[커스텀 차트] 라인바 주입 훅이 호출되지 않아 원곡 박자선이 표시됩니다.");
            }
        }

        // 숙주 Koreography는 Addressables로 캐시되는 공유 에셋이라, SourceClip을 바꾼 채 두면
        // 같은 세션에서 숙주 원곡(WindShifter)을 플레이할 때 커스텀 음악이 묶여 나올 수 있다. 곡 목록 복귀 시 원복한다.
        private static Koreography _patchedKoreo;
        private static AudioClip _originalSourceClip;

        // BMS가 없는 커스텀 곡에서는 숙주 차트의 노트를 비우고 테스트 노트를 넣는다. 이 트랙도 같은 공유 에셋이라 비운 채 두면
        // 같은 세션에서 숙주 원곡을 골랐을 때 노트가 빠진다. 비우기 전 내용을 여기에 두었다가 곡 목록 복귀 시 되돌린다(v1.1.85).
        private static readonly List<(KoreographyTrackBase Track, Il2CppSystem.Collections.Generic.List<KoreographyEvent> Events)> _clearedHostTracks =
            new List<(KoreographyTrackBase, Il2CppSystem.Collections.Generic.List<KoreographyEvent>)>();

        private static void ClearHostTrack(KoreographyTrackBase track)
        {
            var events = track.mEventList;
            if (events.Count == 0) return; // 재시작: 이미 비웠고 원래 내용은 보관돼 있다

            bool alreadySaved = false;
            foreach (var saved in _clearedHostTracks)
            {
                if (saved.Track.Pointer == track.Pointer) { alreadySaved = true; break; }
            }
            if (!alreadySaved)
            {
                var backup = new Il2CppSystem.Collections.Generic.List<KoreographyEvent>(events.Count);
                for (int i = 0; i < events.Count; i++) backup.Add(events[i]);
                _clearedHostTracks.Add((track, backup));
            }
            events.Clear();
        }

        private static void RestoreHostTracks()
        {
            if (_clearedHostTracks.Count == 0) return;
            int restored = 0;
            foreach (var (track, backup) in _clearedHostTracks)
            {
                try
                {
                    var events = track.mEventList;
                    if (events == null || events.Count > 0) continue; // 게임이 에셋을 다시 읽어 채웠으면 건드리지 않는다
                    for (int i = 0; i < backup.Count; i++) events.Add(backup[i]);
                    restored++;
                }
                catch (Exception ex)
                {
                    ModLog.Verbose($"[HwaAssetManager] 숙주 차트 트랙 원복 생략 ({ex.GetType().Name})");
                }
            }
            ModLog.Verbose($"[HwaAssetManager] 비워 둔 숙주 차트 트랙 {restored}/{_clearedHostTracks.Count}개 원복");
            _clearedHostTracks.Clear();
        }

        /// <summary>
        /// 곡 목록 진입 시 호출: 커스텀 곡 플레이 중 바꿔 둔 숙주 Koreography.SourceClip과 비워 둔 차트 트랙을 원래대로 되돌립니다.
        /// </summary>
        public static void RestoreHostKoreography()
        {
            RestoreHostTracks();

            var koreo = _patchedKoreo;
            var original = _originalSourceClip;
            _patchedKoreo = null;
            _originalSourceClip = null;
            if (koreo == null) return;

            try
            {
                Il2CppReflectionHelper.SetValueResilient(koreo, () => koreo.SourceClip = original, "SourceClip", MemberFallbacks.Koreography.SourceClip, original);
                ModLog.Verbose($"[HwaAssetManager] 숙주 Koreography SourceClip 원복: '{(original != null ? original.name : "null")}'");
            }
            catch (Exception ex)
            {
                // 씬 전환으로 에셋이 이미 해제됐으면 원복할 대상도 없다.
                ModLog.Verbose($"[HwaAssetManager] 숙주 Koreography 원복 생략 ({ex.GetType().Name})");
            }
        }

        private static void ApplyCustomClipToKoreography(Koreography koreo)
        {
            if (koreo == null || !HwaAssetManager.IsTargetTrackActive) return;
            var customClip = HwaAssetManager.CustomBgmClip;
            if (customClip == null) return;

            if (_patchedKoreo == null || _patchedKoreo.Pointer != koreo.Pointer)
            {
                RestoreHostKoreography();
                _patchedKoreo = koreo;
                _originalSourceClip = Il2CppReflectionHelper.GetValueResilient<AudioClip>(koreo, () => koreo.SourceClip, "SourceClip", MemberFallbacks.Koreography.SourceClip, null);
            }

            Il2CppReflectionHelper.SetValueResilient(
                koreo,
                () => koreo.SourceClip = customClip,
                "SourceClip",
                MemberFallbacks.Koreography.SourceClip,
                customClip);
        }

        // 커스텀 BGM이 아직 로딩 중일 때 여러 훅(Start/InitializeKoreographyTracks/EnsureAudioSourceBound/StartAudioWhenReady…)이
        // 각자 대기 코루틴을 하나씩 더 띄우지 않도록, 인게임 대기 코루틴은 곡당 하나만 둔다.
        private static bool _inGameBgmLoadPending;

        private static void EnsureInGameCustomBgm(RhythmGameController instance, string contextTag)
        {
            if (instance == null) return;
            var audioCom = instance.audioCom;
            if (audioCom == null) return;
            if (!HwaAssetManager.IsTargetTrackActive || string.IsNullOrEmpty(HwaAssetManager.BgmFilePath)) return;

            var customClip = HwaAssetManager.CustomBgmClip;
            var currentClip = audioCom.clip;
            if (customClip != null)
            {
                if (currentClip == customClip && !audioCom.mute)
                {
                    return;
                }

                // 숙주 곡 오디오가 재생 중이면 즉시 정지시킨 뒤 커스텀 클립으로 교체한다.
                if (audioCom.isPlaying && currentClip != customClip)
                {
                    audioCom.Stop();
                }

                audioCom.clip = customClip;
                audioCom.mute = false;
                ModLog.Verbose($"  - [{contextTag}] Custom BGM 사전 클립 0ms 즉시 할당 완료: '{customClip.name}'");
                return;
            }

            // 커스텀 BGM이 아직 로딩 중이면 숙주 곡 클립이 재생되지 않도록 정지·비움·음소거한다.
            if (audioCom.isPlaying)
            {
                audioCom.Stop();
            }
            audioCom.clip = null;
            audioCom.mute = true;
            if (_inGameBgmLoadPending) return;
            _inGameBgmLoadPending = true;

            var requestedEntry = HwaAssetManager.Active;
            MelonCoroutines.Start(HwaAssetManager.LoadCustomBgmForEntryCoroutine(
                requestedEntry,
                audioCom,
                forcePlay: true,
                requireStillActive: false,
                _ =>
                {
                    _inGameBgmLoadPending = false;
                    try
                    {
                        var targetAudio = instance != null ? instance.audioCom : null;
                        if (targetAudio != null)
                        {
                            targetAudio.mute = false;
                            if (HwaAssetManager.IsInGameplayContext && ReferenceEquals(HwaAssetManager.Active, requestedEntry))
                            {
                                ApplyCustomClipToKoreography(instance.playingKoreo);
                            }
                        }
                    }
                    catch (Exception cbEx)
                    {
                        ModLog.Debug($"[{contextTag}] BGM 로드 완료 후 콜백 생략: {cbEx.Message}");
                    }
                },
                () =>
                {
                    _inGameBgmLoadPending = false;
                    try
                    {
                        var targetAudio = instance != null ? instance.audioCom : null;
                        if (targetAudio != null)
                        {
                            targetAudio.mute = false;
                        }
                    }
                    catch { }
                    MelonLogger.Warning($"  - [{contextTag}] Custom BGM 비동기 로드 실패로 audioCom 음소거를 해제합니다.");
                }));
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.Start))]
        public static class RhythmGameController_Start_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.Start));

            // 최후 안전망: 어떤 경로로 인게임에 들어오든 곡 선택 전용 훅이 인게임 요청에 끼어들지 않게 한다.
            public static void Prefix()
            {
                HwaAssetManager.EnterGameplay("RhythmGameController.Start");
                SmokeTest.OnGameplayStarting();
            }

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null) return;
                    RhythmGameController_UpdateSongDurationScrollbar_Patch.ResetTimer();
                    ResetPlaySummary();
                    ChartDiagnostics.Reset();
                    NoteHooks.NoteObject_UpdateNotePosition_Patch.ResetFrameCache();

                    ModLog.Verbose("==================================================");
                    ModLog.Verbose("[★ 핵심 훅: RhythmGameController.Start ★] 인게임 리듬게임 씬 진입!");
                    bool isTargetTrack = false;
                    if (__instance.gameData != null)
                    {
                        var gd = __instance.gameData;
                        string nowTrackId = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.NowTrackID, "NowTrackID", MemberFallbacks.GameData.TrackId, string.Empty);
                        string nowTrackTitle = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.NowTrackTitle, "NowTrackTitle", MemberFallbacks.GameData.Title, string.Empty);
                        if (ModLog.IsVerbose)
                        {
                            string nowTrackAuthor = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.NowTrackAurthor, "NowTrackAurthor", MemberFallbacks.GameData.Author, string.Empty);
                            string targetKorePath = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.targetKorePath, "targetKorePath", MemberFallbacks.GameData.TargetKorePath, string.Empty);
                            ModLog.Verbose($"  - 곡 ID:        {nowTrackId}");
                            ModLog.Verbose($"  - 곡 제목:      {nowTrackTitle}");
                            ModLog.Verbose($"  - 곡 아티스트:   {nowTrackAuthor}");
                            ModLog.Verbose($"  - 타겟 차트 Key: {targetKorePath}");
                        }

                        // hwa/ 커스텀 png·bga·bgm 에셋을 사본(테스트 곡)에만 적용하기 위한 활성 트랙 갱신
                        isTargetTrack = HwaAssetManager.SetActiveTrack(nowTrackId, nowTrackTitle);
                        ModLog.Verbose($"  - 커스텀 에셋 사본 여부: {isTargetTrack}");
                    }
                    if (ModConfig.Instance.AutoMode || SmokeTest.IsRunning)
                    {
                        __instance.autoMode = true;
                        ModLog.Verbose("  [ModConfig] 오토 모드(AutoMode) 강제 활성화!");
                    }

                    ModLog.Verbose($"  - 오토 모드:     {__instance.autoMode}");
                    ModLog.Verbose($"  - 노트 배속:     {__instance.noteSpeed}");

                    if (isTargetTrack)
                    {
                        // hwa/ Custom BGM (.ogg/.wav/.mp3) 사전 로드된 클립 0ms 즉시 할당 (원곡 소리 튐 차단)
                        EnsureInGameCustomBgm(__instance, "Start");

                        // hwa/ Custom BGA (.mp4) 사전 주입 (사본 전용, 인게임에서는 audioCom과 겹치지 않도록 음소거)
                        if (__instance.videoPlayer != null)
                        {
                            HwaAssetManager.ApplyCustomBga(__instance.videoPlayer, false, muteAudio: true);
                        }
                        if (__instance.videoPlayer_playdata != null)
                        {
                            HwaAssetManager.MuteVideoPlayer(__instance.videoPlayer_playdata);
                        }

                        // hwa/ Custom PNG 커버 자켓 사전 주입 (사본 전용)
                        if (__instance.coverArtController != null)
                        {
                            var img = __instance.coverArtController.GetComponentInChildren<UnityEngine.UI.Image>(true);
                            if (img != null)
                            {
                                HwaAssetManager.ApplyCustomCover(img);
                            }
                        }
                    }

                    ModLog.Verbose("--------------------------------------------------");
                    ModLog.Verbose($"  - 판정 윈도우(ms):     {__instance.hitWindowRangeInMS}");
                    ModLog.Verbose($"  - 판정 윈도우 Hi(ms):  {__instance.hitWindowsRangeInMS_Hi}");
                    ModLog.Verbose($"  - 판정 윈도우(샘플):    {__instance.hitWindowRangeInSamples}");
                    ModLog.Verbose($"  - 판정 윈도우 Hi(샘플): {__instance.hitWindowRangeInSamples_Hi}");
                    ModLog.Verbose($"  - HitWindowSampleWidth:    {__instance.HitWindowSampleWidth}");
                    ModLog.Verbose($"  - HitWindowSampleWidth_hi: {__instance.HitWindowSampleWidth_hi}");
                    ModLog.Verbose($"  - WindowSizeInUnits:       {__instance.WindowSizeInUnits}");
                    ModLog.Verbose("==================================================");

                    SmokeTest.OnInGameStart(__instance);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[RhythmGameController.Start] Postfix 처리 중 예외: {ex.Message}\n{ex.StackTrace}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ChangeDrumMode))]
        public static class RhythmGameController_ChangeDrumMode_Patch
        {
            // 로그 전용 훅: 로그 레벨이 모자라면 패치하지 않는다.
            public static bool Prepare() => ModLog.Prepare(ModLog.DebugLevel) && Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ChangeDrumMode));

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null) return;
                    ModLog.Debug($"[드럼 모드 전환] drumMode -> {ReadDrumModeValue(__instance) ?? "null"} | lastDrumModeChangeSample={__instance.lastDrumModeChangeSample}");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[ChangeDrumMode] Postfix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.ChangeDrumModeScore))]
        public static class RhythmGameController_ChangeDrumModeScore_Patch
        {
            // 로그 전용 훅: 로그 레벨이 모자라면 패치하지 않는다.
            public static bool Prepare() => ModLog.Prepare(ModLog.DebugLevel) && Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.ChangeDrumModeScore));

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null) return;
                    ModLog.Debug($"[드럼 모드(점수) 전환] drumMode_Score -> {ReadDrumModeScoreValue(__instance) ?? "null"}");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[ChangeDrumModeScore] Postfix 예외: {ex.Message}");
                }
            }
        }

        private static BmsChart PopulateCustomDropEvents(RhythmGameController instance, Koreography koreo, string source)
        {
            if (instance == null) return null;
            EnsureActiveTrackFromGameData(instance);
            if (!HwaAssetManager.IsTargetTrackActive) return null;

            if (instance.dropEventSamples != null) instance.dropEventSamples.Clear();
            if (instance.processedDropSamples != null) instance.processedDropSamples.Clear();
            instance.nextDropEventIdx = 0;

            var bmsChart = GetActiveChartForGame(instance);
            if (bmsChart != null && bmsChart.Notes.Count > 0 && instance.dropEventSamples != null)
            {
                var dropNotes = bmsChart.GetNotesForLane(BmsLaneMapper.Drop);
                int targetSampleRate = TimelineSampleRate(koreo ?? instance.playingKoreo, bmsChart);
                for (int i = 0; i < dropNotes.Count; i++)
                {
                    var n = dropNotes[i];
                    instance.dropEventSamples.Add(ResolveSamplePosition(n.TimeSeconds, n.SamplePosition, bmsChart.SampleRate, targetSampleRate));
                }
                _summaryLaneCounts[BmsLaneMapper.Drop] = instance.dropEventSamples.Count;
                SmokeTest.RecordDropInjection(instance.dropEventSamples.Count);
                ModLog.Verbose($"  - [BMS 14번 채널] ({source}) 커스텀 드롭(Drop) 노트 샘플 {instance.dropEventSamples.Count}개 dropEventSamples 주입 완료!");
            }
            return bmsChart;
        }

        [HarmonyPatch(typeof(RhythmGameController), "InitializeKoreographyTracks")]
        public static class RhythmGameController_InitializeKoreographyTracks_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "InitializeKoreographyTracks");

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null || __instance.playingKoreo == null) return;

                    var koreo = __instance.playingKoreo;
                    int totalEvents = 0;
                    if (ModLog.IsVerbose && koreo.Tracks != null)
                    {
                        for (int i = 0; i < koreo.Tracks.Count; i++)
                        {
                            var trk = koreo.Tracks[i];
                            if (trk != null && trk.mEventList != null)
                            {
                                totalEvents += trk.mEventList.Count;
                            }
                        }
                    }

                    if (HwaAssetManager.IsTargetTrackActive)
                    {
                        // 0. 숙주 Koreography의 SourceClip 및 audioCom을 커스텀 BGM으로 고정 (숙주 BGM 재바인딩 차단)
                        ApplyCustomClipToKoreography(koreo);
                        EnsureInGameCustomBgm(__instance, "InitializeKoreographyTracks");

                        // 1~2. 드롭 심벌 전용 독립 배열 초기화 및 BMS 14번 채널 주입 (반환 차트 재사용)
                        var bmsChart = PopulateCustomDropEvents(__instance, koreo, "InitializeKoreographyTracks");

                        // 3. Koreography 원본 차트 트랙 중 hihat_3 이외 트랙의 mEventList 클리어
                        if (koreo.Tracks != null && bmsChart == null)
                        {
                            for (int i = 0; i < koreo.Tracks.Count; i++)
                            {
                                var trk = koreo.Tracks[i];
                                if (trk == null || trk.mEventList == null) continue;
                                bool isHiHat3 = string.Equals(trk.EventID, "hihat_3", StringComparison.OrdinalIgnoreCase);
                                if (!isHiHat3)
                                {
                                    ClearHostTrack(trk);
                                }
                            }
                        }

                        ModLog.Verbose("[★ 잔여 dropEventSamples 및 원본 차트 에셋 잔여 노트 완전 정리 완료 ★]");
                    }

                    ModLog.Verbose("----------------------------------------------------------------------------------------------------");
                    ModLog.Verbose($"[★ 핵심 훅: RhythmGameController.InitializeKoreographyTracks ★] 차트(Koreography) 로드 완료!");
                    ModLog.Verbose($"  - 차트 이름: '{koreo.name}' | 오디오 샘플레이트: {koreo.SampleRate}Hz | 트랙 수: {koreo.Tracks?.Count ?? 0} | 총 노트 이벤트 수: {totalEvents}개");
                    ModLog.Verbose("----------------------------------------------------------------------------------------------------");
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[InitializeKoreographyTracks] Postfix 예외: {ex.Message}");
                }
            }
        }

        // 루프 리셋/재로드 경로에서 LoadDropEventTimesFromKore가 숙주 드롭 노트를 되살리지 못하도록 차단·재주입한다.
        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.LoadDropEventTimesFromKore))]
        public static class RhythmGameController_LoadDropEventTimesFromKore_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.LoadDropEventTimesFromKore));

            public static void Postfix(RhythmGameController __instance, object[] __args)
            {
                try
                {
                    if (__instance == null) return;
                    var src = HookArgs.First<Koreography>(__args);
                    PopulateCustomDropEvents(__instance, src, "LoadDropEventTimesFromKore");
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[LoadDropEventTimesFromKore] Postfix 처리 중 예외: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// <c>LaneController.laneType</c>를 열거형 <b>타입</b>에 컴파일 타임 의존 없이 박싱된 값으로 읽습니다.
        /// 게임 1.2에서 <c>LaneType</c>이 최상위 → <c>LaneController.LaneType</c> 중첩으로 옮겨져, 타입을 직접 참조하면
        /// 이 메서드를 호출하는 훅 전체가 JIT 단계에서 TypeLoadException으로 무력화되기 때문입니다.
        /// 값의 ToString()(예: "HiHat_3")으로 <see cref="BmsLaneMapper"/>가 레인을 판정합니다.
        /// </summary>
        private static object ReadLaneTypeValue(LaneController lane)
        {
            return Il2CppReflectionHelper.GetValueResilient<object>(lane, null, "laneType", MemberFallbacks.Lane.LaneType, null);
        }

        private static object ReadDrumModeValue(RhythmGameController instance) =>
            Il2CppReflectionHelper.GetValueResilient<object>(instance, null, "drumMode", MemberFallbacks.RhythmController.DrumMode, null);

        private static object ReadDrumModeScoreValue(RhythmGameController instance) =>
            Il2CppReflectionHelper.GetValueResilient<object>(instance, null, "drumMode_Score", MemberFallbacks.RhythmController.DrumModeScore, null);

        /// <summary>활성 곡이 아직 정해지지 않았다면 GameData의 현재 곡 ID/제목으로 판정합니다(레인 로드가 곡 시작 훅보다 먼저 올 때 대비).</summary>
        private static void EnsureActiveTrackFromGameData(RhythmGameController instance)
        {
            if (HwaAssetManager.Active != null || instance == null || instance.gameData == null) return;

            var gd = instance.gameData;
            string nowTrackId = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.NowTrackID, "NowTrackID", MemberFallbacks.GameData.TrackId, string.Empty);
            string nowTrackTitle = Il2CppReflectionHelper.GetValueResilient(gd, () => gd.NowTrackTitle, "NowTrackTitle", MemberFallbacks.GameData.Title, string.Empty);
            HwaAssetManager.SetActiveTrack(nowTrackId, nowTrackTitle);
        }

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

            if (bmsChart != null && bmsChart.Notes.Count > 0)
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
            if (koreo == null || koreo.Tracks == null)
            {
                return events;
            }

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

            return events;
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

        /// <summary>
        /// <c>…AtSample(string, Lane, Koreography, int currentSample)</c>의 int 인자를, 없으면 <c>audioCom.timeSamples</c>를 돌려줍니다.
        /// 예전에는 이 값을 Postfix의 try 바깥에서 <b>항상</b> 미리 읽어(인자가 있어도 IL2CPP 호출 1회),
        /// 씬 전환으로 audioCom이 이미 파괴된 순간에는 예외가 훅 밖으로 새 원본 게임 코드까지 중단될 수 있었습니다(v1.1.27 수정).
        /// </summary>
        private static int ResolveCurrentSample(RhythmGameController instance, object[] args)
        {
            int fromArgs = HookArgs.FirstInt(args, int.MinValue);
            if (fromArgs != int.MinValue) return fromArgs;
            return instance != null && instance.audioCom != null ? instance.audioCom.timeSamples : 0;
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
                if (bmsChart == null || bmsChart.Notes.Count == 0 || bmsChart.BarLines.Count == 0) return null;

                // 1. 원본 라인바 이벤트 관찰: 페이로드 종류별 개수 / 대표 페이로드 / 이벤트 길이 / 평균 간격
                var original = lane.laneEvents;
                int originalCount = original != null ? original.Count : 0;
                var payloadCounts = new Dictionary<string, int>();
                var payloadSamples = new Dictionary<string, IPayload>();
                var payloadKeyByPtr = new Dictionary<IntPtr, string>();
                int span = 0;
                int firstStart = -1, lastStart = -1;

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

                string measureKey = null, beatKey = null;
                foreach (var kv in payloadCounts)
                {
                    if (measureKey == null || kv.Value < payloadCounts[measureKey]) measureKey = kv.Key;
                    if (beatKey == null || kv.Value > payloadCounts[beatKey]) beatKey = kv.Key;
                }
                IPayload measurePayload = measureKey != null ? payloadSamples[measureKey] : null;
                IPayload beatPayload = beatKey != null ? payloadSamples[beatKey] : null;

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
                    var dist = new List<string>(payloadCounts.Count);
                    foreach (var kv in payloadCounts) dist.Add($"{kv.Key}={kv.Value}");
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

        private static string DescribePayload(IPayload payload)
        {
            if (payload == null) return "없음";
            var text = payload.TryCast<TextPayload>();
            if (text != null) return $"Text:{text.TextVal}";
            var num = payload.TryCast<IntPayload>();
            if (num != null) return $"Int:{num.mIntVal}";
            var real = payload.TryCast<FloatPayload>();
            if (real != null) return $"Float:{real.mFloatVal}";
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

        [HarmonyPatch(typeof(RhythmGameController), "UpdateSongDurationScrollbar")]
        public static class RhythmGameController_UpdateSongDurationScrollbar_Patch
        {
            public static bool Prepare() => ModLog.Prepare(ModLog.DebugLevel) && Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "UpdateSongDurationScrollbar");

            private static float lastLoggedTime = -10f;

            public static void ResetTimer() => lastLoggedTime = -10f;

            public static bool Prefix(RhythmGameController __instance, ref float currentTimeSeconds)
            {
                try
                {
                    if (__instance == null) return true;

                    if (currentTimeSeconds < lastLoggedTime)
                    {
                        lastLoggedTime = -10f;
                    }

                    if (currentTimeSeconds - lastLoggedTime >= 10f)
                    {
                        lastLoggedTime = currentTimeSeconds;
                        float totalLength = __instance.audioCom != null && __instance.audioCom.clip != null ? __instance.audioCom.clip.length : 0f;
                        float progressPercent = totalLength > 0f ? (currentTimeSeconds / totalLength) * 100f : 0f;

                        ModLog.Debug($"[재생 진행률 업데이트] 현재 시간: {currentTimeSeconds:F2}초 / 전체: {totalLength:F2}초 ({progressPercent:F1}%)");

                        int activeNotesCount = __instance.activeNotes != null ? __instance.activeNotes.Count : -1;
                        int activeLineBarsCount = __instance.activeLineBars != null ? __instance.activeLineBars.Count : -1;
                        ModLog.Debug($"  - 활성 노트(activeNotes): {activeNotesCount}개 | 활성 라인바(activeLineBars): {activeLineBarsCount}개");
                        ModLog.Debug($"  - 드럼 모드: {ReadDrumModeValue(__instance) ?? "null"} | 점수용 드럼 모드: {ReadDrumModeScoreValue(__instance) ?? "null"}");

                        int kickL = __instance.kickNoteObjectPool_left != null ? __instance.kickNoteObjectPool_left.Count : -1;
                        int kickR = __instance.kickNoteObjectPool_right != null ? __instance.kickNoteObjectPool_right.Count : -1;
                        int snareL = __instance.snareNoteObjectPool_left != null ? __instance.snareNoteObjectPool_left.Count : -1;
                        int snareR = __instance.snareNoteObjectPool_right != null ? __instance.snareNoteObjectPool_right.Count : -1;
                        int hh1 = __instance.hihatNoteObjectPool_1 != null ? __instance.hihatNoteObjectPool_1.Count : -1;
                        int hh2 = __instance.hihatNoteObjectPool_2 != null ? __instance.hihatNoteObjectPool_2.Count : -1;
                        int hh3 = __instance.hihatNoteObjectPool_3 != null ? __instance.hihatNoteObjectPool_3.Count : -1;
                        int hh4 = __instance.hihatNoteObjectPool_4 != null ? __instance.hihatNoteObjectPool_4.Count : -1;
                        int drop = __instance.dropNoteObjectPool != null ? __instance.dropNoteObjectPool.Count : -1;
                        int shake = __instance.shakeNoteObjectPool != null ? __instance.shakeNoteObjectPool.Count : -1;
                        int lineBarPool = __instance.lineBarObjectPool != null ? __instance.lineBarObjectPool.Count : -1;
                        ModLog.Debug($"  - 풀 여유분(대기 중): kickL={kickL} kickR={kickR} snareL={snareL} snareR={snareR} hh1={hh1} hh2={hh2} hh3={hh3} hh4={hh4} drop={drop} shake={shake} lineBar={lineBarPool}");
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[UpdateSongDurationScrollbar] Prefix 예외: {ex.Message}");
                }

                return true;
            }
        }

        // =========================================================================
        // 인게임 BGM 바인딩 가드: 게임 1.2의 비동기 Koreography 바인딩 경로가
        // audioCom.clip을 숙주 곡(WindShifter)의 SourceClip으로 덮어쓰는 것을 원천 차단한다.
        // =========================================================================

        [HarmonyPatch(typeof(RhythmGameController), "EnsureAudioSourceBound")]
        public static class RhythmGameController_EnsureAudioSourceBound_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "EnsureAudioSourceBound");

            // 의도적 이름 바인딩(rationale-and-design.md ⑧): 호출 빈도가 확인되지 않았고 매 프레임일 수 있어 __args(호출마다 배열 할당)를 쓰지 않는다.
            // v1.1.27에서 __args로 바꿨다가 설계 의도와 어긋나 v1.1.33에서 되돌림. 이름(kore)이 바뀌면 check_hook_targets.py가 PARAM으로 알린다.
            public static void Prefix(RhythmGameController __instance, Koreography kore)
            {
                try
                {
                    if (!HwaAssetManager.IsTargetTrackActive) return;
                    ApplyCustomClipToKoreography(kore);
                    EnsureInGameCustomBgm(__instance, "EnsureAudioSourceBound.Pre");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[EnsureAudioSourceBound] Prefix 예외: {ex.Message}");
                }
            }

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (!HwaAssetManager.IsTargetTrackActive) return;
                    EnsureInGameCustomBgm(__instance, "EnsureAudioSourceBound.Post");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[EnsureAudioSourceBound] Postfix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "BindAudioClipWhenReady")]
        public static class RhythmGameController_BindAudioClipWhenReady_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "BindAudioClipWhenReady");

            public static void Prefix(RhythmGameController __instance, ref AudioClip clip)
            {
                try
                {
                    if (!HwaAssetManager.IsTargetTrackActive) return;
                    if (HwaAssetManager.CustomBgmClip != null)
                    {
                        clip = HwaAssetManager.CustomBgmClip;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[BindAudioClipWhenReady] Prefix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "StartAudioWhenReady")]
        public static class RhythmGameController_StartAudioWhenReady_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "StartAudioWhenReady");

            public static void Prefix(RhythmGameController __instance)
            {
                try
                {
                    if (!HwaAssetManager.IsTargetTrackActive) return;
                    EnsureInGameCustomBgm(__instance, "StartAudioWhenReady");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[StartAudioWhenReady] Prefix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "TriggerAudioStartIfReady")]
        public static class RhythmGameController_TriggerAudioStartIfReady_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "TriggerAudioStartIfReady");

            public static void Prefix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null) return;
                    LogPlaySummaryOnce(__instance);
                    ChartDiagnostics.DumpOnce(__instance);
                    ModLog.Verbose($"[★ 핵심 훅: RhythmGameController.TriggerAudioStartIfReady ★] BGM 오디오 재생 트리거!");

                    EnsureInGameCustomBgm(__instance, "TriggerAudioStartIfReady");

                    if (ModLog.IsVerbose && __instance.audioCom != null && __instance.audioCom.clip != null)
                    {
                        var clip = __instance.audioCom.clip;
                        ModLog.Verbose($"  - 현재 오디오 클립명: '{clip.name}' | 주파수: {clip.frequency}Hz | 길이: {clip.length:F2}초");
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[TriggerAudioStartIfReady] Prefix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "LoadVideo")]
        public static class RhythmGameController_LoadVideo_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "LoadVideo");

            public static bool Prefix(object[] __args)
            {
                try
                {
                    var thisplayer = HookArgs.First<VideoPlayer>(__args);
                    ModLog.Verbose($"[인게임 BGA 로드] BGA AddressKey: '{HookArgs.First<string>(__args)}'");

                    // 인게임 BGA VideoPlayer는 audioCom과 이중 재생되지 않도록 반드시 음소거한다.
                    if (HwaAssetManager.IsTargetTrackActive && thisplayer != null && HwaAssetManager.ApplyCustomBga(thisplayer, true, muteAudio: true))
                    {
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[LoadVideo] Prefix 예외: {ex.Message}");
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "PlayVideoWithOffset")]
        public static class RhythmGameController_PlayVideoWithOffset_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "PlayVideoWithOffset");

            // (VideoPlayer player, float offsetSeconds) — 읽기만 하므로 이름 대신 타입으로 받는다.
            public static bool Prefix(object[] __args)
            {
                try
                {
                    var player = HookArgs.First<VideoPlayer>(__args);
                    if (HwaAssetManager.IsTargetTrackActive && player != null)
                    {
                        HwaAssetManager.ApplyCustomBga(player, false, muteAudio: true);
                    }

                    string playerUrl = player != null ? player.url : "null";
                    ModLog.Verbose($"[인게임 BGA 동기화 재생] Offset: {HookArgs.FirstValue(__args, 0f)}초 | URL: '{playerUrl}'");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[PlayVideoWithOffset] Prefix 예외: {ex.Message}");
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), "OnVideoStarted")]
        public static class RhythmGameController_OnVideoStarted_Patch
        {
            public static bool Prepare() => ModLog.Prepare(ModLog.Detail) && Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "OnVideoStarted");

            public static void Postfix(object[] __args)
            {
                try
                {
                    var source = HookArgs.First<VideoPlayer>(__args);
                    if (source != null)
                    {
                        ModLog.Verbose($"[인게임 BGA 재생 시작] URL: '{source.url}'");
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[OnVideoStarted] Postfix 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(CoverArtController), nameof(CoverArtController.Initialize))]
        public static class CoverArtController_Initialize_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(CoverArtController), nameof(CoverArtController.Initialize));

            public static void Postfix(CoverArtController __instance)
            {
                try
                {
                    if (__instance == null || !HwaAssetManager.IsTargetTrackActive) return;
                    HwaAssetManager.ApplyCustomCoverToHierarchy(__instance.gameObject);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[CoverArtController.Initialize] Postfix 예외: {ex.Message}");
                }
            }
        }
    }
}
