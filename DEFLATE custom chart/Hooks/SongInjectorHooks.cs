using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2Cppdizzylab.castor;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Wrapper;

namespace DEFLATE_custom_chart.Hooks
{
    /// <summary>
    /// 곡 목록에서 원본 트랙(WindShifter)을 찾아 CustomTrackWrapper로 캐스트/복사한 뒤,
    /// hwa/ 라이브러리에 스캔된 커스텀 곡(앨범/곡 폴더) 수만큼 새 MainTrackListBlock 사본을 만들어 곡 리스트에 주입합니다.
    /// 패치/업데이트 시 프로퍼티/메서드 변형에 대비하여 래퍼와 내성 리플렉션을 통해 주입을 수행합니다.
    /// </summary>
    public static class SongInjectorHooks
    {
        private const string TargetKeyword = "WindShifter";

        /// <summary>이 모드가 복제해 주입한 커스텀 곡 블록인지 (GameObject 이름 표식 기준, <see cref="InjectedCloneMatcher"/>).</summary>
        internal static bool IsCustomBlock(MainTrackListBlock block)
        {
            if (block == null) return false;
            try
            {
                var go = block.gameObject;
                return go != null && InjectedCloneMatcher.IsCloneName(go.name);
            }
            catch
            {
                return false;
            }
        }

        private static void DestroySafely(GameObject go)
        {
            if (go == null) return;
            try { UnityEngine.Object.Destroy(go); }
            catch (Exception destroyEx) { ModLog.Debug($"[곡 목록 주입] 실패 사본 정리 생략: {destroyEx.Message}"); }
        }

        [HarmonyPatch(typeof(MainTrackList), nameof(MainTrackList.Start))]
        public static class MainTrackList_Start_InjectCopy_Patch
        {
            public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(MainTrackList), nameof(MainTrackList.Start));

            [HarmonyPriority(Priority.High)]
            public static void Postfix(MainTrackList __instance)
            {
                try
                {
                    HwaAssetManager.EnterSongSelect();
                    InGameRhythmHooks.RestoreHostKoreography();

                    if (__instance == null || __instance.tracks == null || __instance.tracks.Length == 0) return;

                    if (!CustomSongLibrary.HasSongs)
                    {
                        MelonLogger.Warning("[곡 목록 주입] hwa/ 폴더에서 스캔된 커스텀 곡이 없어 주입을 건너뜁니다.");
                        return;
                    }

                    // 0) 기존 사본 재사용(5개 멤버만 읽기)
                    var reused = ReuseExistingClones(__instance.tracks);

                    // 1) 원곡 전체를 1회만 순회하여 ① 원곡 제목 충돌 목록 갱신과 ② 복제 템플릿 탐색을 동시에 수행한다.
                    ScanOriginalTracks(__instance.tracks, out var sourceBlock, out var firstValidBlock, out var anyOriginalBlock);

                    var pending = CollectPendingEntries(reused);
                    if (pending.Count == 0)
                    {
                        ModLog.Verbose($"[곡 목록 주입] 커스텀 곡 {CustomSongLibrary.Entries.Count}곡이 모두 이미 주입되어 있습니다.");
                        return;
                    }

                    // 2) 복제 원본 결정 (1순위: WindShifter, 2순위: NM_TrackKore_Key가 있는 원곡 블록, 3순위: 첫 번째 유효 원곡 블록 폴백)
                    sourceBlock = ResolveCloneTemplate(sourceBlock, firstValidBlock, anyOriginalBlock, out var sourceWrapper);
                    if (sourceBlock == null || sourceWrapper == null)
                    {
                        MelonLogger.Warning("[곡 목록 주입] 복제 템플릿으로 사용할 수 있는 원본 트랙을 찾지 못했습니다.");
                        return;
                    }

                    // 3) 남은 커스텀 곡마다 사본 생성 (커버 PNG 디코딩 포함 — 곡이 많을 때 지연의 대부분)
                    var createdBlocks = new List<MainTrackListBlock>(pending.Count);
                    var injectWatch = System.Diagnostics.Stopwatch.StartNew();

                    foreach (var entry in pending)
                    {
                        var cloneBlock = CreateTrackBlock(sourceBlock, sourceWrapper, entry);
                        if (cloneBlock != null) createdBlocks.Add(cloneBlock);
                    }
                    injectWatch.Stop();

                    if (createdBlocks.Count == 0)
                    {
                        MelonLogger.Error("[곡 목록 주입] 사본을 하나도 만들지 못했습니다.");
                        return;
                    }

                    // 4) tracks 배열 확장 주입 (한 번에)
                    AppendTracks(__instance, createdBlocks);

                    // 5) 곡 목록 진입 시점에는 아직 아무 커스텀 곡도 선택되지 않은 상태로 둔다.
                    HwaAssetManager.IsTargetTrackActive = false;

                    MelonLogger.Msg($"[곡 목록 주입 완료] 원본 '{sourceWrapper.Title}' (ID: {sourceWrapper.UniqueID}) 기반으로 커스텀 곡 {createdBlocks.Count}곡 주입 | 총 {__instance.tracks.Length}곡 ({injectWatch.ElapsedMilliseconds}ms)");
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[곡 목록 주입] MainTrackList.Start 주입 처리 중 예외: {ex.Message}\n{ex.StackTrace}");
                }
            }
        }

        private static HashSet<CustomSongEntry> ReuseExistingClones(Il2CppReferenceArray<MainTrackListBlock> tracks)
        {
            var reused = new HashSet<CustomSongEntry>();
            foreach (var existing in tracks)
            {
                // 이 모드가 만든 사본만 재사용 대상이다. 원곡은 제목+앨범이 커스텀 곡과 같아도 건너뛴다.
                if (!IsCustomBlock(existing)) continue;

                string existingTitle = Il2CppReflectionHelper.GetValueResilient(existing, () => existing.TrackTitle, "TrackTitle", MemberFallbacks.TrackBlock.Title, string.Empty);
                string existingAlbum = Il2CppReflectionHelper.GetValueResilient(existing, () => existing.TrackAlbum, "TrackAlbum", MemberFallbacks.TrackBlock.Album, string.Empty);
                string existingId = Il2CppReflectionHelper.GetValueResilient(existing, () => existing.uniqueID, "uniqueID", MemberFallbacks.TrackBlock.UniqueId, string.Empty);
                var matched = CustomSongLibrary.MatchExistingClone(existingId, existing.gameObject.name, existingTitle, existingAlbum, reused);
                if (matched == null) continue;
                reused.Add(matched);

                string existingAudioKey = Il2CppReflectionHelper.GetValueResilient(existing, () => existing.audioClip_Key, "audioClip_Key", MemberFallbacks.TrackBlock.AudioKey, string.Empty);
                string existingVideoKey = Il2CppReflectionHelper.GetValueResilient(existing, () => existing.videoClip_Key, "videoClip_Key", MemberFallbacks.TrackBlock.VideoKey, string.Empty);
                CustomSongLibrary.RegisterInjectedTrack(matched, existingId, existingAudioKey, existingVideoKey);

                ModLog.Verbose($"[곡 목록 주입] 기존 사본 재사용: '{matched.Meta.Title}' (앨범: '{matched.Meta.Album}', ID: {existingId})");
            }
            return reused;
        }

        private static List<CustomSongEntry> CollectPendingEntries(HashSet<CustomSongEntry> reused)
        {
            var pending = new List<CustomSongEntry>(CustomSongLibrary.Entries.Count - reused.Count);
            foreach (var entry in CustomSongLibrary.Entries)
            {
                if (!reused.Contains(entry)) pending.Add(entry);
            }
            return pending;
        }

        private static MainTrackListBlock ResolveCloneTemplate(
            MainTrackListBlock sourceBlock,
            MainTrackListBlock firstValidBlock,
            MainTrackListBlock anyOriginalBlock,
            out CustomTrackWrapper sourceWrapper)
        {
            bool usedFallback = false;
            if (sourceBlock == null)
            {
                if (firstValidBlock != null)
                {
                    sourceBlock = firstValidBlock;
                    usedFallback = true;
                }
                else if (anyOriginalBlock != null)
                {
                    sourceBlock = anyOriginalBlock;
                    usedFallback = true;
                }
            }

            sourceWrapper = sourceBlock != null ? new CustomTrackWrapper(sourceBlock) : null;
            if (usedFallback && sourceWrapper != null)
            {
                MelonLogger.Warning($"[곡 목록 주입] '{TargetKeyword}' 트랙을 찾지 못해 첫 번째 유효 원곡 '{sourceWrapper.Title}'(ID: {sourceWrapper.UniqueID})을 복제 템플릿으로 폴백 사용합니다.");
            }
            return sourceBlock;
        }

        private static void AppendTracks(MainTrackList list, List<MainTrackListBlock> createdBlocks)
        {
            var oldTracks = list.tracks;
            var newTracks = new Il2CppReferenceArray<MainTrackListBlock>(oldTracks.Length + createdBlocks.Count);
            for (int i = 0; i < oldTracks.Length; i++)
            {
                newTracks[i] = oldTracks[i];
            }
            for (int i = 0; i < createdBlocks.Count; i++)
            {
                newTracks[oldTracks.Length + i] = createdBlocks[i];
            }
            list.tracks = newTracks;
        }

        // 같은 충돌 경고를 곡 목록이 만들어질 때마다(시작 직후 2회 등) 반복하지 않는다.
        private static readonly HashSet<string> _warnedTitleCollisions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 원곡 블록을 1회만 순회하며 ① 커스텀 곡과 제목이 같은 원곡 수집(<see cref="CustomSongLibrary.SetOriginalTitleCollisions"/>)과
        /// ② 복제 템플릿(WindShifter > firstValidBlock > anyOriginalBlock) 탐색을 동시에 수행합니다.
        /// 충돌 검사를 빠뜨리지 않도록 템플릿을 찾은 뒤에도 제목 확인은 끝까지 진행합니다.
        /// </summary>
        private static void ScanOriginalTracks(
            Il2CppReferenceArray<MainTrackListBlock> tracks,
            out MainTrackListBlock sourceBlock,
            out MainTrackListBlock firstValidBlock,
            out MainTrackListBlock anyOriginalBlock)
        {
            sourceBlock = null;
            firstValidBlock = null;
            anyOriginalBlock = null;
            var collisions = new List<string>();
            try
            {
                foreach (var track in tracks)
                {
                    if (track == null || track.gameObject == null) continue;
                    if (InjectedCloneMatcher.IsCloneName(track.gameObject.name)) continue;

                    string title = Il2CppReflectionHelper.GetValueResilient(track, () => track.TrackTitle, "TrackTitle", MemberFallbacks.TrackBlock.Title, string.Empty);
                    if (CustomSongLibrary.HasCustomTitle(title))
                    {
                        collisions.Add(title);
                        if (_warnedTitleCollisions.Add(title))
                        {
                            MelonLogger.Warning($"[곡 목록 주입] 커스텀 곡 '{title}'이 원곡 제목과 같습니다. 이 곡은 제목이 아니라 ID로만 판정합니다"
                                + "(원곡을 골랐을 때 커스텀 BGM·차트가 붙지 않게). 구분하기 쉽게 info.txt의 title을 바꾸는 것을 권장합니다.");
                        }
                    }

                    if (sourceBlock != null) continue;

                    if (anyOriginalBlock == null) anyOriginalBlock = track;

                    if (firstValidBlock == null)
                    {
                        string nmKey = Il2CppReflectionHelper.GetValueResilient(track, () => track.NM_TrackKore_Key, "NM_TrackKore_Key", MemberFallbacks.TrackBlock.NmKoreKey, string.Empty);
                        if (!string.IsNullOrEmpty(nmKey)) firstValidBlock = track;
                    }

                    string uniqueId = Il2CppReflectionHelper.GetValueResilient(track, () => track.uniqueID, "uniqueID", MemberFallbacks.TrackBlock.UniqueId, string.Empty);
                    bool titleMatch = !string.IsNullOrEmpty(title) && title.IndexOf(TargetKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool idMatch = !string.IsNullOrEmpty(uniqueId) && uniqueId.IndexOf(TargetKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (titleMatch || idMatch)
                    {
                        sourceBlock = track;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[곡 목록 주입] 원곡 스캔 중 예외(무시하고 계속): {ex.Message}");
            }
            CustomSongLibrary.SetOriginalTitleCollisions(collisions);
        }

        /// <summary>원본 블록을 복제해 커스텀 곡 하나의 메타데이터/커버를 입힌 새 MainTrackListBlock을 만듭니다.</summary>
        private static MainTrackListBlock CreateTrackBlock(MainTrackListBlock sourceBlock, CustomTrackWrapper sourceWrapper, CustomSongEntry entry)
        {
            if (sourceBlock == null || sourceWrapper == null || entry == null) return null;
            var sourceGo = sourceBlock.gameObject;
            var sourceTr = sourceBlock.transform;
            if (sourceGo == null || sourceTr == null) return null;

            GameObject cloneGO = null;
            try
            {
                // 1) 원본 GameObject 복제
                cloneGO = UnityEngine.Object.Instantiate(sourceGo, sourceTr.parent);
                cloneGO.name = InjectedCloneMatcher.BuildCloneName(sourceGo.name, entry.FolderName);

                var cloneBlock = Il2CppReflectionHelper.SafeCast<MainTrackListBlock>(cloneGO.GetComponent<MainTrackListBlock>());
                if (cloneBlock == null)
                {
                    MelonLogger.Error($"[곡 목록 주입] '{entry.Meta?.Title ?? entry.FolderName}' 사본에서 MainTrackListBlock 컴포넌트를 찾거나 캐스팅할 수 없습니다.");
                    DestroySafely(cloneGO);
                    return null;
                }

                // 2) RegenerateID 호출 시도 (메서드명 변경 시 안전 가드 + 상속 체인 백업 리플렉션)
                Il2CppReflectionHelper.InvokeMethodResilient(
                    cloneBlock,
                    () => cloneBlock.RegenerateID(),
                    "RegenerateID",
                    MemberFallbacks.TrackBlock.RegenerateIdMethod);

                // 3) 새로 생성된 ID만 1회 읽기 (실패 시 CUSTOM_<Guid> 폴백 ID 할당)
                string newId = Il2CppReflectionHelper.GetValueResilient(cloneBlock, () => cloneBlock.uniqueID, "uniqueID", MemberFallbacks.TrackBlock.UniqueId, string.Empty);
                if (string.IsNullOrEmpty(newId) ||
                    string.Equals(newId, sourceWrapper.UniqueID, StringComparison.OrdinalIgnoreCase))
                {
                    string fallbackId = "CUSTOM_" + Guid.NewGuid().ToString("N");
                    MelonLogger.Warning($"[곡 목록 주입] RegenerateID 미작동 감지. 폴백 고유 ID를 직접 할당합니다: '{fallbackId}'");
                    Il2CppReflectionHelper.SetValueResilient(
                        cloneBlock,
                        () => cloneBlock.uniqueID = fallbackId,
                        "uniqueID",
                        MemberFallbacks.TrackBlock.UniqueId,
                        fallbackId);
                    newId = Il2CppReflectionHelper.GetValueResilient(
                        cloneBlock,
                        () => cloneBlock.uniqueID,
                        "uniqueID",
                        MemberFallbacks.TrackBlock.UniqueId,
                        fallbackId);
                }

                if (string.IsNullOrEmpty(newId) ||
                    string.Equals(newId, sourceWrapper.UniqueID, StringComparison.OrdinalIgnoreCase))
                {
                    MelonLogger.Error($"[곡 목록 주입] '{entry.Meta?.Title ?? entry.FolderName}' 사본의 ID 확보 실패로 주입을 취소합니다.");
                    DestroySafely(cloneGO);
                    return null;
                }

                // 4) C# 메모리에서 원본 래퍼를 복제(IL2CPP 호출 0회)한 뒤 메타데이터·커버를 채워 ApplyTo 1회만 수행한다.
                var meta = entry.Meta;
                var customCover = entry.LoadCoverSprite();

                var cloneWrapper = sourceWrapper.Clone();
                cloneWrapper.UniqueID = newId;
                cloneWrapper.ApplySongMetadata(meta, customCover);
                // 숙주 곡의 온라인 코멘트 조회(DiscID) 차단
                cloneWrapper.DiscID = string.Empty;
                // 커스텀 BGA(.mp4)가 없는 곡은 숙주 곡의 PV 비디오+오디오가 재생되지 않도록 VideoKey/PvKey를 모두 비운다.
                if (string.IsNullOrEmpty(entry.BgaFilePath))
                {
                    cloneWrapper.VideoKey = string.Empty;
                    cloneWrapper.PvKey = string.Empty;
                }
                cloneWrapper.ApplyTo(cloneBlock);

                // 5) 커스텀 에셋 타겟 정보 및 O(1) 조회 인덱스 등록
                CustomSongLibrary.RegisterInjectedTrack(entry, cloneWrapper.UniqueID, cloneWrapper.AudioKey, cloneWrapper.VideoKey);

                ModLog.Verbose($"  [사본 생성] 앨범 '{meta.Album}' / '{meta.Title}' (ID: {cloneWrapper.UniqueID}) ← 폴더 '{entry.FolderName}'");
                return cloneBlock;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[곡 목록 주입] '{entry.Meta?.Title ?? entry.FolderName}' 사본 생성 중 예외: {ex.Message}");
                // 반쯤 만들어진 사본이 곡 목록 UI에 남지 않도록 지운다. 정리 예외가 나머지 곡 주입을 막지 않게 격리한다.
                DestroySafely(cloneGO);
                return null;
            }
        }
    }
}
