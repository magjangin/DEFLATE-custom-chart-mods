using System;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using UnityEngine;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static class NoteHooks
    {
        [HarmonyPatch(typeof(RhythmGameController), "RecalculateAllNoteCount")]
        public static class RhythmGameController_RecalculateAllNoteCount_Patch
        {
            public static bool Prepare() => ModLog.Prepare(ModLog.Detail) && Il2CppReflectionHelper.HasPatchTarget(typeof(RhythmGameController), "RecalculateAllNoteCount");

            public static void Postfix(RhythmGameController __instance)
            {
                try
                {
                    if (__instance == null) return;
                    ModLog.Verbose($"[노트 수 재계산 완료] 전체 노트 수(AllNoteCount): {__instance.AllNoteCount}");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[RecalculateAllNoteCount] Postfix 예외: {ex.Message}");
                }
            }
        }

        // =========================================================================
        // [랭킹/스코어 저장 차단] BlockSave & 커스텀 곡 세이브 격리 훅
        // =========================================================================
        private static bool ShouldBlockSave(string trackId = null)
        {
            return ModConfig.Instance.BlockSave
                || HwaAssetManager.IsTargetTrackActive
                || (!string.IsNullOrEmpty(trackId) && CustomSongLibrary.FindByTrackID(trackId) != null);
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.SaveGameData))]
        public static class GameData_SaveGameData_Patch
        {
            private static bool _loggedOnce;

            // BlockSave=1 설정뿐만 아니라 커스텀 곡 플레이 시에도 세이브를 원천 차단해야 하므로 항시 활성화
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.SaveGameData));

            public static bool Prefix()
            {
                try
                {
                    if (ShouldBlockSave())
                    {
                        if (!_loggedOnce)
                        {
                            _loggedOnce = true;
                            MelonLogger.Msg("[ModConfig] BlockSave: 게임 스코어 및 랭킹 데이터 저장을 차단합니다 (이후 동일 로그 생략).");
                        }
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[GameData.SaveGameData] Prefix 예외: {ex.Message}");
                }
                return true;
            }
        }

        private static bool BlockSavePrefix(string fullMethodName, string shortName)
        {
            try
            {
                if (ShouldBlockSave())
                {
                    ModLog.Verbose($"[BlockSave] {shortName} 차단 (커스텀/블록세이브)");
                    return false;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{fullMethodName}] Prefix 예외: {ex.Message}");
            }
            return true;
        }

        private static bool BlockCloudCallbackPrefix(string fullMethodName, string shortName, object[] args)
        {
            try
            {
                if (ShouldBlockSave())
                {
                    ModLog.Verbose($"[BlockSave] {shortName} 차단 (커스텀/블록세이브)");
                    try
                    {
                        HookArgs.First<Il2CppSystem.Action<bool, string>>(args)?.Invoke(false, "Blocked by BlockSave");
                    }
                    catch (Exception cbEx)
                    {
                        ModLog.Debug($"[{fullMethodName}] 차단 콜백 예외 생략: {cbEx.Message}");
                    }
                    return false;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[{fullMethodName}] Prefix 예외: {ex.Message}");
            }
            return true;
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.SaveGamePlayDataToFile))]
        public static class GameData_SaveGamePlayDataToFile_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.SaveGamePlayDataToFile));

            public static bool Prefix() => BlockSavePrefix("GameData.SaveGamePlayDataToFile", "SaveGamePlayDataToFile");
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.UpdateGamePlayData))]
        public static class GameData_UpdateGamePlayData_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.UpdateGamePlayData));

            public static bool Prefix(object[] __args)
            {
                try
                {
                    string trackId = HookArgs.First<string>(__args);
                    if (ShouldBlockSave(trackId))
                    {
                        ModLog.Verbose("[BlockSave] UpdateGamePlayData 차단 (커스텀/블록세이브)");
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[GameData.UpdateGamePlayData] Prefix 예외: {ex.Message}");
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.SaveLocalOnlyData))]
        public static class GameData_SaveLocalOnlyData_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.SaveLocalOnlyData));

            public static bool Prefix(ref bool __result)
            {
                try
                {
                    if (ShouldBlockSave())
                    {
                        ModLog.Verbose("[BlockSave] SaveLocalOnlyData 차단 (커스텀/블록세이브)");
                        __result = false;
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[GameData.SaveLocalOnlyData] Prefix 예외: {ex.Message}");
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.SaveCharBlockStates))]
        public static class GameData_SaveCharBlockStates_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.SaveCharBlockStates));

            public static bool Prefix() => BlockSavePrefix("GameData.SaveCharBlockStates", "SaveCharBlockStates");
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.QueueDeferredSave))]
        public static class GameData_QueueDeferredSave_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.QueueDeferredSave));

            public static bool Prefix() => BlockSavePrefix("GameData.QueueDeferredSave", "QueueDeferredSave");
        }

        [HarmonyPatch(typeof(GameDataCloudSync), nameof(GameDataCloudSync.ScheduleAutoUpload))]
        public static class GameDataCloudSync_ScheduleAutoUpload_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameDataCloudSync), nameof(GameDataCloudSync.ScheduleAutoUpload));

            public static bool Prefix() => BlockSavePrefix("GameDataCloudSync.ScheduleAutoUpload", "ScheduleAutoUpload");
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.FlushDeferredSaveIfNeeded))]
        public static class GameData_FlushDeferredSaveIfNeeded_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.FlushDeferredSaveIfNeeded));

            public static bool Prefix() => BlockSavePrefix("GameData.FlushDeferredSaveIfNeeded", "FlushDeferredSaveIfNeeded");
        }

        [HarmonyPatch(typeof(GameDataCloudSync), nameof(GameDataCloudSync.HandleGameDataSaved))]
        public static class GameDataCloudSync_HandleGameDataSaved_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameDataCloudSync), nameof(GameDataCloudSync.HandleGameDataSaved));

            public static bool Prefix() => BlockSavePrefix("GameDataCloudSync.HandleGameDataSaved", "HandleGameDataSaved");
        }

        [HarmonyPatch(typeof(GameDataCloudSync), nameof(GameDataCloudSync.UploadLatestSave))]
        public static class GameDataCloudSync_UploadLatestSave_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameDataCloudSync), nameof(GameDataCloudSync.UploadLatestSave));

            public static bool Prefix(object[] __args) => BlockCloudCallbackPrefix("GameDataCloudSync.UploadLatestSave", "UploadLatestSave", __args);
        }

        [HarmonyPatch(typeof(GameDataCloudSync), nameof(GameDataCloudSync.KeepLocalSave))]
        public static class GameDataCloudSync_KeepLocalSave_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameDataCloudSync), nameof(GameDataCloudSync.KeepLocalSave));

            public static bool Prefix(object[] __args) => BlockCloudCallbackPrefix("GameDataCloudSync.KeepLocalSave", "KeepLocalSave", __args);
        }

        // Build 27472588+에서 추가된 중앙 업로드 진입점(<ShowConflictDialog>/<AutoUploadDelayedCoroutine>/<CheckRoutine>가 직접 호출).
        // 구 빌드(26402105) Interop 호환을 위해 문자열 대상으로 지정하고 Prepare()로 존재 여부를 확인한다.
        [HarmonyPatch(typeof(GameDataCloudSync), "StartUpload")]
        public static class GameDataCloudSync_StartUpload_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameDataCloudSync), "StartUpload");

            public static bool Prefix(object[] __args) => BlockCloudCallbackPrefix("GameDataCloudSync.StartUpload", "StartUpload", __args);
        }

        // 커스텀 곡 사본이 DLC/잠금 체크에 걸려 잠기지 않도록 ID 일치 시 잠금 해제를 보장한다.
        [HarmonyPatch(typeof(GameData), nameof(GameData.IsTrackUnlockedOrFree))]
        public static class GameData_IsTrackUnlockedOrFree_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(GameData), nameof(GameData.IsTrackUnlockedOrFree));

            public static bool Prefix(object[] __args, ref bool __result)
            {
                try
                {
                    string trackId = HookArgs.First<string>(__args);
                    if (!string.IsNullOrEmpty(trackId) && CustomSongLibrary.FindByTrackID(trackId) != null)
                    {
                        __result = true;
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[GameData.IsTrackUnlockedOrFree] Prefix 예외: {ex.Message}");
                }
                return true;
            }
        }

        // =========================================================================
        // [챌린지] 노트 카오스 배속 (NoteSpeedChaos) 훅
        // =========================================================================
        [HarmonyPatch(typeof(NoteObject), nameof(NoteObject.Initialize))]
        public static class NoteObject_Initialize_Patch
        {
            public static bool Prepare() => ModConfig.Instance.NoteSpeedChaos && Il2CppReflectionHelper.HasPatchTarget(typeof(NoteObject), nameof(NoteObject.Initialize));
            private static float DeterministicFloat01(int seed)
            {
                unchecked
                {
                    uint z = (uint)seed + 0x9E3779B9u;
                    z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
                    z = (z ^ (z >> 13)) * 0xC2B2AE35u;
                    z ^= z >> 16;
                    return (z & 0x00FFFFFFu) / 16777216.0f;
                }
            }

            private static float ComputeSpeedMultiplier(ModConfig cfg, NoteObject note)
            {
                // Unity Mathf는 Il2CppInterop에서 IL2CPP 호출이므로 관리 코드 Math를 쓴다(노트마다 불리는 경로).
                float minSpeed = Math.Max(0.1f, cfg.NoteSpeedChaosMin);
                float maxSpeed = Math.Max(minSpeed, cfg.NoteSpeedChaosMax);

                object rawNoteType = Il2CppReflectionHelper.GetValueResilient<object>(note, () => note.noteType, "noteType", MemberFallbacks.NoteObject.NoteType, null);
                int noteTypeId = ValueConversionHelper.TryConvertValue(rawNoteType, out int parsedType) ? parsedType : 0;

                int seed = cfg.NoteSpeedChaosPerLane
                    ? unchecked(noteTypeId + 100)
                    : unchecked(note.Note_Index + noteTypeId * 1000);

                float speedMultiplier = DeterministicFloat01(seed) * (maxSpeed - minSpeed) + minSpeed;
                return speedMultiplier <= 0f ? 1.0f : speedMultiplier;
            }

            public static void Postfix(NoteObject __instance)
            {
                try
                {
                    var cfg = ModConfig.Instance;
                    if (!cfg.NoteSpeedChaos || __instance == null) return;

                    float speedMultiplier = ComputeSpeedMultiplier(cfg, __instance);
                    float hitSample = __instance.moveEndSample;
                    float originalDuration = hitSample - __instance.moveStartSample;
                    if (originalDuration > 0f)
                    {
                        float newDuration = originalDuration / speedMultiplier;
                        __instance.moveStartSample = hitSample - newDuration;
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[NoteObject.Initialize] Postfix 예외: {ex.Message}");
                }
            }
        }

        // =========================================================================
        // 노트 눈송이 좌우 흔들림 (NoteSway) 훅
        // =========================================================================
        [HarmonyPatch(typeof(NoteObject), "UpdateNotePosition")]
        public static class NoteObject_UpdateNotePosition_Patch
        {
            public static bool Prepare() => ModConfig.Instance.NoteSway && Il2CppReflectionHelper.HasPatchTarget(typeof(NoteObject), "UpdateNotePosition");

            private static int _cachedFrame = -1;
            private static bool _cachedPaused;
            private static float _cachedSample;
            private static int _cachedSampleRate = 44100;

            // 서킷 브레이커: 매 프레임·노트마다 호출되는 핫패스라 게임 업데이트로 필드가 깨지면
            // 예외 비용이 프레임 드랍으로 직결된다. 연속 실패가 임계치를 넘으면 이번 곡 동안 흔들림을 끈다.
            private const int MaxConsecutiveFailures = 32;
            private static int _consecutiveFailures;
            private static bool _tripped;

            // 매 프레임 × 노트마다 불리는 핫패스: Unity Mathf(IL2CPP 호출) 대신 관리 코드로 계산한다.
            private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

            public static void ResetFrameCache()
            {
                _cachedFrame = -1;
                _cachedPaused = false;
                _cachedSample = 0f;
                _cachedSampleRate = 44100;
                _consecutiveFailures = 0;
                _tripped = false;
            }

            public static void Postfix(NoteObject __instance)
            {
                try
                {
                    var cfg = ModConfig.Instance;
                    if (_tripped || !cfg.NoteSway || __instance == null || __instance.isProcessed) return;

                    if (!RefreshFrameCache(__instance)) return;

                    float startSample = __instance.moveStartSample;
                    float endSample = __instance.moveEndSample;
                    float totalSample = endSample - startSample;

                    if (totalSample <= 0f) return;

                    float currentSample = _cachedSample;
                    float progress = Clamp01((currentSample - startSample) / totalSample);

                    float dampingFactor = DampingFactor(cfg, endSample - currentSample);
                    float swayOffset = MathF.Sin(progress * cfg.NoteSwayAngularFreq)
                        * cfg.NoteSwayAmplitude
                        * dampingFactor;
                    if (swayOffset == 0f || !float.IsFinite(swayOffset)) return;

                    var tr = __instance.transform;
                    if (tr == null) return;
                    Vector3 pos = tr.localPosition;
                    pos.x += swayOffset;
                    tr.localPosition = pos;
                    _consecutiveFailures = 0;
                }
                catch (Exception ex)
                {
                    // 매 프레임 다량 호출되므로 첫 실패만 기록하고, 연속 실패가 누적되면 이번 곡 동안 차단한다.
                    if (_consecutiveFailures++ == 0)
                    {
                        MelonLogger.Warning($"[NoteSway] UpdateNotePosition Postfix 예외 (이후 동일 예외는 생략): {ex.GetType().Name}: {ex.Message}");
                    }
                    if (_consecutiveFailures >= MaxConsecutiveFailures && !_tripped)
                    {
                        _tripped = true;
                        MelonLogger.Warning($"[NoteSway] 연속 {MaxConsecutiveFailures}회 실패로 이번 곡 동안 노트 흔들림을 비활성화합니다 (다음 곡 시작 시 재시도).");
                    }
                }
            }

            /// <summary>프레임마다 한 번만 재생 위치를 읽는다. 일시정지 중이거나 음원을 못 찾으면 false.</summary>
            private static bool RefreshFrameCache(NoteObject note)
            {
                int frame = Time.frameCount;
                if (_cachedFrame == frame) return !_cachedPaused;

                if (Time.timeScale <= 0f)
                {
                    _cachedFrame = frame;
                    _cachedPaused = true;
                    return false; // 일시정지 중 불필요한 연산 및 떨림 방지
                }

                var gc = note.gameController;
                var audioCom = gc != null ? gc.audioCom : null;
                if (audioCom == null) return false;

                _cachedFrame = frame;
                _cachedPaused = false;
                _cachedSample = (float)audioCom.timeSamples;
                // 게임 시계(timeSamples)는 재생 중인 클립 단위이므로 클립 주파수를 우선한다(48kHz 커스텀 음악에서 감쇠 시간 오차 방지).
                var playingClip = audioCom.clip;
                _cachedSampleRate = playingClip != null && playingClip.frequency > 0
                    ? playingClip.frequency
                    : (gc.playingKoreo != null && gc.playingKoreo.SampleRate > 0 ? gc.playingKoreo.SampleRate : 44100);
                return true;
            }

            /// <summary>판정선에 가까워질수록 흔들림을 줄이는 배율(0~1).</summary>
            private static float DampingFactor(ModConfig cfg, float remainingSamples)
            {
                if (!cfg.NoteSwayDamping) return 1.0f;

                float dampingTime = cfg.NoteSwayDampingTime;
                if (dampingTime <= 0f || _cachedSampleRate <= 0) return 1.0f;

                float timeRemaining = remainingSamples / (float)_cachedSampleRate;
                return timeRemaining >= 0f && timeRemaining <= dampingTime ? Clamp01(timeRemaining / dampingTime) : 1.0f;
            }
        }
    }
}
