using System;
using System.Globalization;
using MelonLoader;
using HarmonyLib;
using Il2Cppdizzylab.castor;
using UnityEngine.UI;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    public static class LoadingSceneHooks
    {
        private static GameData ApplyLoadingUiMetadata(LoadingGamePlay instance)
        {
            try
            {
                // 로딩 씬마다 3번(Start / InitializeAndPlayAnimations / HandleEmptyFields) 불리므로, 순정 곡이면
                // gameData IL2CPP 읽기(실패 시 폴백 후보 순회)까지 가지 않고 바로 끝낸다(v1.1.32 순서 조정).
                if (instance == null || !HwaAssetManager.IsTargetTrackActive) return null;
                var gd = Il2CppReflectionHelper.GetValueResilient<GameData>(
                    instance,
                    () => instance.gameData,
                    "gameData",
                    MemberFallbacks.LoadingUi.GameData,
                    null);
                if (gd == null) return null;

                var meta = HwaAssetManager.CurrentMeta;

                var customCover = HwaAssetManager.LoadCoverSprite();
                int diffIdx = HwaAssetManager.ReadGameDataDifficulty(gd);
                int targetStar = meta.GetLevelForDifficulty(diffIdx);

                HwaAssetManager.ApplyMetaToGameData(gd, customCover, targetStar);

                var titleText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTrackTitle,
                    "NowTrackTitle",
                    MemberFallbacks.LoadingUi.Title,
                    null);
                if (titleText != null) titleText.text = meta.Title ?? string.Empty;

                var authorText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTrackAurthor,
                    "NowTrackAurthor",
                    MemberFallbacks.LoadingUi.Author,
                    null);
                if (authorText != null) authorText.text = meta.Artist ?? string.Empty;

                var pvAuthorText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTrackPVAuthor,
                    "NowTrackPVAuthor",
                    MemberFallbacks.LoadingUi.PvAuthor,
                    null);
                if (pvAuthorText != null) pvAuthorText.text = meta.BgaAuthor ?? string.Empty;

                var labelText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTracLabel,
                    "NowTracLabel",
                    MemberFallbacks.LoadingUi.Label,
                    null);
                if (labelText != null) labelText.text = meta.Album ?? string.Empty;

                var scoreText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTrackScore,
                    "NowTrackScore",
                    MemberFallbacks.LoadingUi.Score,
                    null);
                if (scoreText != null) scoreText.text = meta.ChartAuthor ?? string.Empty;

                var diffText = Il2CppReflectionHelper.GetValueResilient<Text>(
                    instance,
                    () => instance.NowTrackDifficulty,
                    "NowTrackDifficulty",
                    MemberFallbacks.LoadingUi.Difficulty,
                    null);
                if (diffText != null) diffText.text = targetStar.ToString(CultureInfo.InvariantCulture);

                var diffStarsCtrl = Il2CppReflectionHelper.GetValueResilient<DiffStarsCtrl>(
                    instance,
                    () => instance.diffStarsCtrl,
                    "diffStarsCtrl",
                    MemberFallbacks.LoadingUi.DiffStarsCtrl,
                    null);
                if (diffStarsCtrl != null) HwaAssetManager.SafeGenerateStarImages(diffStarsCtrl, targetStar);

                if (customCover != null && customCover.texture != null)
                {
                    var coverImg = Il2CppReflectionHelper.GetValueResilient<Image>(
                        instance,
                        () => instance.NowTrackCover,
                        "NowTrackCover",
                        MemberFallbacks.LoadingUi.Cover,
                        null);
                    if (coverImg != null && coverImg.sprite != customCover) coverImg.sprite = customCover;

                    var coverBgImg = Il2CppReflectionHelper.GetValueResilient<Image>(
                        instance,
                        () => instance.NowTrackCover_bg,
                        "NowTrackCover_bg",
                        MemberFallbacks.LoadingUi.CoverBg,
                        null);
                    if (coverBgImg != null && coverBgImg.sprite != customCover) coverBgImg.sprite = customCover;
                }

                ModLog.Verbose($"[로딩 씬 커스텀 UI 주입] 제목: '{meta.Title}' | 아티스트: '{meta.Artist}' | 매퍼: '{meta.ChartAuthor}' | BGA: '{meta.BgaAuthor}' | 난이도: {diffIdx}(★{targetStar}) | 앨범: '{meta.Album}'");
                return gd;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[로딩 씬 UI 주입] ApplyLoadingUiMetadata 처리 중 예외: {ex.Message}");
                return null;
            }
        }

        [HarmonyPatch(typeof(LoadingGamePlay), nameof(LoadingGamePlay.Start))]
        public static class LoadingGamePlay_Start_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(LoadingGamePlay), nameof(LoadingGamePlay.Start));

            public static void Postfix(LoadingGamePlay __instance)
            {
                try
                {
                    // 곡 목록 프리뷰 전용 BGM 오버라이드 훅(TrackAssetManager.LoadAudioClip)이
                    // 로딩 씬의 실제 게임플레이 오디오 로드 요청까지 잘못 가로채 원본 로직을 스킵시키던
                    // 크래시를 막기 위해, 로딩 씬 진입 시점에 프리뷰 컨텍스트를 명시적으로 종료한다.
                    HwaAssetManager.EnterGameplay("LoadingGamePlay.Start");

                    var gd = ApplyLoadingUiMetadata(__instance);

                    var active = HwaAssetManager.Active;
                    if (active != null && active.BgmClip == null && !active.IsBgmLoading && !string.IsNullOrEmpty(active.BgmFilePath))
                    {
                        ModLog.Verbose("[로딩 씬] 커스텀 BGM 사전 로딩(Preload) 시작!");
                        MelonCoroutines.Start(HwaAssetManager.LoadCustomBgmCoroutine(null, false));
                    }

                    if (!ModLog.IsVerbose || __instance == null) return;
                    if (gd == null)
                    {
                        gd = Il2CppReflectionHelper.GetValueResilient<GameData>(
                            __instance,
                            () => __instance.gameData,
                            "gameData",
                            MemberFallbacks.LoadingUi.GameData,
                            null);
                    }
                    if (gd == null) return;

                    var meta = HwaAssetManager.CurrentMeta;
                    string trackTitle = Il2CppReflectionHelper.GetValueResilient(
                        gd,
                        () => gd.NowTrackTitle,
                        "NowTrackTitle",
                        MemberFallbacks.GameData.Title,
                        string.Empty);
                    string trackAuthor = Il2CppReflectionHelper.GetValueResilient(
                        gd,
                        () => gd.NowTrackAurthor,
                        "NowTrackAurthor",
                        MemberFallbacks.GameData.Author,
                        string.Empty);
                    string trackId = Il2CppReflectionHelper.GetValueResilient(
                        gd,
                        () => gd.NowTrackID,
                        "NowTrackID",
                        MemberFallbacks.GameData.TrackId,
                        string.Empty);

                    ModLog.Verbose("==================================================");
                    ModLog.Verbose($"[로딩 씬 진입 감지] TargetActive: {HwaAssetManager.IsTargetTrackActive}");
                    ModLog.Verbose($"  - 곡 제목:      '{trackTitle}'");
                    ModLog.Verbose($"  - 곡 아티스트:   '{trackAuthor}'");
                    ModLog.Verbose($"  - 채보 매퍼:    '{meta.ChartAuthor}'");
                    ModLog.Verbose($"  - PV/BGA 제작자: '{meta.BgaAuthor}'");
                    ModLog.Verbose($"  - 곡 ID:        '{trackId}'");
                    ModLog.Verbose("==================================================");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[LoadingGamePlay.Start] Postfix 처리 중 예외: {ex.Message}");
                }
            }
        }

        [HarmonyPatch(typeof(LoadingGamePlay), nameof(LoadingGamePlay.InitializeAndPlayAnimations))]
        public static class LoadingGamePlay_InitializeAndPlayAnimations_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(LoadingGamePlay), nameof(LoadingGamePlay.InitializeAndPlayAnimations));

            public static void Postfix(LoadingGamePlay __instance)
            {
                ApplyLoadingUiMetadata(__instance);
            }
        }

        [HarmonyPatch(typeof(LoadingGamePlay), nameof(LoadingGamePlay.HandleEmptyFields))]
        public static class LoadingGamePlay_HandleEmptyFields_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(LoadingGamePlay), nameof(LoadingGamePlay.HandleEmptyFields));

            public static void Postfix(LoadingGamePlay __instance)
            {
                ApplyLoadingUiMetadata(__instance);
            }
        }

        [HarmonyPatch(typeof(LoadingManager), nameof(LoadingManager.LoadScene))]
        public static class LoadingManager_LoadScene_Patch
        {
            // 로그 전용 훅: 로그 레벨이 모자라면 패치하지 않는다.
            public static bool Prepare() => ModLog.Prepare(ModLog.DebugLevel) && Il2CppReflectionHelper.HasPatchTarget(typeof(LoadingManager), nameof(LoadingManager.LoadScene));

            public static void Prefix(object[] __args)
            {
                try
                {
                    ModLog.Debug($"[씬 전환 탐지] target scene -> '{HookArgs.First<string>(__args)}'");
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[LoadingManager.LoadScene] Prefix 처리 중 예외: {ex.Message}");
                }
            }
        }
    }
}
