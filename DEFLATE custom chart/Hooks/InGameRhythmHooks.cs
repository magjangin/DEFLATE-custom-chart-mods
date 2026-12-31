using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using Il2CppSonicBloom.Koreo;
using UnityEngine;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static partial class InGameRhythmHooks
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
            return chart != null && chart.SampleRate > 0 ? chart.SampleRate : BmsParser.DefaultSampleRate;
        }

        private static bool _rateMismatchWarned;
        private static bool _clipMissingWarned;
        private static int _inGamePlayGeneration;

        // 곡당 한 줄 요약(LogLevel 0에서도 기록)용 집계. 하이햇/킥·스네어 레인이 같은 슬롯을 공유하므로 슬롯 단위로 덮어쓴다.
        private static readonly Dictionary<string, int> _summaryLaneCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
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
            _inGamePlayGeneration++;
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
            string Lane(string id) => _summaryLaneCounts.TryGetValue(id, out int c) ? c.ToString(CultureInfo.InvariantCulture) : "-";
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

        private static bool HasSameUnityPointer(UnityEngine.Object a, UnityEngine.Object b)
        {
            if (a == null || b == null) return false;
            try { return a.Pointer == b.Pointer; }
            catch { return false; }
        }

        private static bool IsHostTrackAlreadySaved(KoreographyTrackBase track)
        {
            foreach (var saved in _clearedHostTracks)
            {
                if (HasSameUnityPointer(saved.Track, track)) return true;
            }
            return false;
        }

        private static void ClearHostTrack(KoreographyTrackBase track)
        {
            if (track == null) return;
            var events = track.mEventList;
            if (events == null || events.Count == 0) return; // 재시작: 이미 비웠고 원래 내용은 보관돼 있다

            if (!IsHostTrackAlreadySaved(track))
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
                if (track == null || backup == null) continue;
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

            if (!HasSameUnityPointer(_patchedKoreo, koreo))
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

        private static bool LogAndActivateTrackFromGameData(GameData gd)
        {
            if (gd == null) return false;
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
            bool isTargetTrack = HwaAssetManager.SetActiveTrack(nowTrackId, nowTrackTitle);
            ModLog.Verbose($"  - 커스텀 에셋 사본 여부: {isTargetTrack}");
            return isTargetTrack;
        }

        private static void ApplyCustomAssetsOnStart(RhythmGameController instance)
        {
            // hwa/ Custom BGM (.ogg/.wav/.mp3) 사전 로드된 클립 0ms 즉시 할당 (원곡 소리 튐 차단)
            EnsureInGameCustomBgm(instance, "Start");

            // hwa/ Custom BGA (.mp4) 사전 주입 (사본 전용, 인게임에서는 audioCom과 겹치지 않도록 음소거)
            if (instance.videoPlayer != null)
            {
                HwaAssetManager.ApplyCustomBga(instance.videoPlayer, false, muteAudio: true);
            }
            if (instance.videoPlayer_playdata != null)
            {
                HwaAssetManager.MuteVideoPlayer(instance.videoPlayer_playdata);
            }

            // hwa/ Custom PNG 커버 자켓 사전 주입 (사본 전용)
            if (instance.coverArtController != null)
            {
                var img = instance.coverArtController.GetComponentInChildren<UnityEngine.UI.Image>(true);
                if (img != null)
                {
                    HwaAssetManager.ApplyCustomCover(img);
                }
            }
        }

        [HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.Start))]
        public static class RhythmGameController_Start_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), nameof(RhythmGameController.Start));

            // 최후 안전망: 어떤 경로로 인게임에 들어오든 곡 선택 전용 훅이 인게임 요청에 끼어들지 않게 한다.
            public static void Prefix()
            {
                try
                {
                    HwaAssetManager.EnterGameplay("RhythmGameController.Start");
                    SmokeTest.OnGameplayStarting();
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[RhythmGameController.Start] Prefix 예외: {ex.Message}");
                }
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
                    bool isTargetTrack = LogAndActivateTrackFromGameData(__instance.gameData);
                    if (ModConfig.Instance.AutoMode || SmokeTest.IsRunning)
                    {
                        __instance.autoMode = true;
                        ModLog.Verbose("  [ModConfig] 오토 모드(AutoMode) 강제 활성화!");
                    }

                    ModLog.Verbose($"  - 오토 모드:     {__instance.autoMode}");
                    ModLog.Verbose($"  - 노트 배속:     {__instance.noteSpeed}");

                    if (isTargetTrack)
                    {
                        ApplyCustomAssetsOnStart(__instance);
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
            if (bmsChart != null && bmsChart.Notes != null && bmsChart.Notes.Count > 0 && instance.dropEventSamples != null)
            {
                var dropNotes = bmsChart.GetNotesForLane(BmsLaneMapper.Drop);
                int targetSampleRate = TimelineSampleRate(koreo ?? instance.playingKoreo, bmsChart);
                for (int i = 0; i < dropNotes.Count; i++)
                {
                    var n = dropNotes[i];
                    int sample = ResolveSamplePosition(n.TimeSeconds, n.SamplePosition, bmsChart.SampleRate, targetSampleRate);
                    instance.dropEventSamples.Add(sample < 0 ? 0 : sample);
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
    }
}
