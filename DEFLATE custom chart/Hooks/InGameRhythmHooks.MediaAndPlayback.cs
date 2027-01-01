using System;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using Il2CppSonicBloom.Koreo;
using UnityEngine;
using UnityEngine.Video;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static partial class InGameRhythmHooks
    {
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
            if (customClip != null)
            {
                AssignLoadedCustomBgm(audioCom, customClip, contextTag);
                return;
            }

            SilenceHostAudio(audioCom);
            if (_inGameBgmLoadPending) return;
            _inGameBgmLoadPending = true;

            int playGen = _inGamePlayGeneration;
            var requestedEntry = HwaAssetManager.Active;
            MelonCoroutines.Start(HwaAssetManager.LoadCustomBgmForEntryCoroutine(
                requestedEntry,
                audioCom,
                forcePlay: true,
                requireStillActive: false,
                _ =>
                {
                    if (playGen != _inGamePlayGeneration) return;
                    _inGameBgmLoadPending = false;
                    OnInGameBgmLoaded(instance, requestedEntry, contextTag);
                },
                () =>
                {
                    if (playGen != _inGamePlayGeneration) return;
                    _inGameBgmLoadPending = false;
                    OnInGameBgmFailed(instance, contextTag);
                }));
        }

        private static void AssignLoadedCustomBgm(AudioSource audioCom, AudioClip customClip, string contextTag)
        {
            var currentClip = audioCom.clip;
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
        }

        /// <summary>커스텀 BGM이 아직 로딩 중이면 숙주 곡 클립이 재생되지 않도록 정지·비움·음소거한다.</summary>
        private static void SilenceHostAudio(AudioSource audioCom)
        {
            if (audioCom.isPlaying)
            {
                audioCom.Stop();
            }
            audioCom.clip = null;
            audioCom.mute = true;
        }

        private static void OnInGameBgmLoaded(RhythmGameController instance, CustomSongEntry requestedEntry, string contextTag)
        {
            try
            {
                var targetAudio = instance != null ? instance.audioCom : null;
                if (targetAudio == null) return;

                targetAudio.mute = false;
                if (HwaAssetManager.IsInGameplayContext && ReferenceEquals(HwaAssetManager.Active, requestedEntry))
                {
                    ApplyCustomClipToKoreography(instance.playingKoreo);
                }
            }
            catch (Exception ex)
            {
                ModLog.Debug($"[{contextTag}] BGM 로드 완료 후 콜백 생략: {ex.Message}");
            }
        }

        private static void OnInGameBgmFailed(RhythmGameController instance, string contextTag)
        {
            try
            {
                var targetAudio = instance != null ? instance.audioCom : null;
                if (targetAudio != null)
                {
                    targetAudio.mute = false;
                }
            }
            catch (Exception ex)
            {
                ModLog.Debug($"[{contextTag}] BGM 실패 콜백 음소거 해제 생략: {ex.Message}");
            }
            MelonLogger.Warning($"  - [{contextTag}] Custom BGM 비동기 로드 실패로 audioCom 음소거를 해제합니다.");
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

                    ModLog.Verbose($"[인게임 BGA 동기화 재생] Offset: {HookArgs.FirstValue(__args, 0f)}초 | URL: '{(player != null ? player.url : "null")}'");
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
