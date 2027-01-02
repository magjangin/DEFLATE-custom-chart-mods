using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using MelonLoader.Utils;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// hwa/ 폴더 전체를 훑어 커스텀 곡 카탈로그를 구성하고, 현재 선택된 곡(Active)을 관리합니다.
    ///
    /// 지원하는 폴더 배치 (깊이는 자동 판별):
    ///   hwa/bgm.ogg, info.txt ...        ➔ 기존 단일 곡 방식 (루트 직접 배치)
    ///   hwa/(곡 폴더)/...                 ➔ 앨범 없는 단독 곡
    ///   hwa/(앨범 폴더)/(곡 폴더)/...      ➔ 앨범별 폴더 (앨범명 = 폴더 이름, info.txt의 album이 있으면 그쪽 우선)
    /// </summary>
    public static class CustomSongLibrary
    {
        public static string HwaDirectoryPath => Path.Combine(MelonEnvironment.GameRootDirectory, "hwa");

        /// <summary>스캔된 전체 커스텀 곡 (앨범 ➔ 곡 순으로 정렬된 주입 순서).</summary>
        public static List<CustomSongEntry> Entries { get; } = new List<CustomSongEntry>();

        // O(1) 조회용 인덱스. 두 인덱스가 유일한 출처다: 주입 ID는 RegisterInjectedTrack에서만 바뀌고, 제목은 Scan에서만 채운다.
        // 예전에는 인덱스에 없으면 Entries 전체를 선형 탐색했는데, 순정 곡 ID(항상 미스)로 불리는 훅
        // (IsTrackUnlockedOrFree — 곡 목록 블록마다 / 세이브 차단 판정)에서 매번 O(곡 수) 순회가 됐다(v1.1.32 제거).
        private static readonly Dictionary<string, CustomSongEntry> _byTrackId = new Dictionary<string, CustomSongEntry>(StringComparer.OrdinalIgnoreCase);
        // 제목 → 같은 제목의 곡들(스캔 순서). 앨범이 다른 동명 곡이 있을 수 있어 목록으로 둔다(MatchExistingClone O(동명 곡 수)).
        private static readonly Dictionary<string, List<CustomSongEntry>> _byTitle = new Dictionary<string, List<CustomSongEntry>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 원곡과 제목이 같은 커스텀 곡 제목. 이 제목으로는 <see cref="FindByTitle"/> 폴백을 하지 않는다.
        /// 공식 곡을 커스텀 채보로 만들면 제목이 같아지는데, 원곡을 골랐을 때(ID 불일치) 제목 폴백이 커스텀 곡을 잡아
        /// 원곡에 커스텀 BGM·차트·커버가 붙는 문제가 있었다(docs/handover/audit-history.md §10, v1.1.3에서 해결).
        /// 곡 목록이 만들어질 때마다 <see cref="SetOriginalTitleCollisions"/>로 갱신한다.
        /// </summary>
        private static readonly HashSet<string> _originalTitleCollisions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>커스텀 곡 제목 집합(원곡 제목과의 충돌 검사용).</summary>
        public static bool HasCustomTitle(string title) => !string.IsNullOrEmpty(title) && _byTitle.ContainsKey(title);

        public static void SetOriginalTitleCollisions(IEnumerable<string> titles)
        {
            _originalTitleCollisions.Clear();
            if (titles == null) return;
            foreach (var t in titles)
            {
                if (!string.IsNullOrEmpty(t)) _originalTitleCollisions.Add(t);
            }
        }

        /// <summary>현재 선택/재생 중인 커스텀 곡. 커스텀 곡이 아닌 원본 곡을 고르면 null.</summary>
        public static CustomSongEntry Active { get; private set; }

        public static bool HasSongs => Entries.Count > 0;

        public static void Initialize()
        {
            if (string.IsNullOrEmpty(MelonEnvironment.GameRootDirectory)) return;
            if (!Directory.Exists(HwaDirectoryPath))
            {
                try
                {
                    Directory.CreateDirectory(HwaDirectoryPath);
                    MelonLogger.Msg($"[커스텀 곡 라이브러리] hwa/ 폴더 생성: '{HwaDirectoryPath}'");
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[커스텀 곡 라이브러리] hwa/ 폴더 생성 실패: {ex.Message}");
                    return;
                }
            }

            Scan();
        }

        public static void Scan()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // 재스캔(Rescan) 시 기존 로드된 Texture2D / Sprite / AudioClip 네이티브 리소스 누수 방지 (엔트리별 격리)
            foreach (var oldEntry in Entries)
            {
                if (oldEntry == null) continue;
                try
                {
                    oldEntry.ResetLoadedAssets();
                }
                catch (Exception ex)
                {
                    ModLog.Debug($"[커스텀 곡 라이브러리] 기존 리소스 해제 생략 ('{oldEntry.FolderName}'): {ex.Message}");
                }
            }

            Entries.Clear();
            _byTrackId.Clear();
            _byTitle.Clear();
            _originalTitleCollisions.Clear();
            Active = null;

            if (string.IsNullOrEmpty(MelonEnvironment.GameRootDirectory) || !Directory.Exists(HwaDirectoryPath)) return;

            int failedFolders = 0;

            // 1) hwa/ 루트에 직접 놓인 에셋 = 기존 방식의 단일 곡
            var rootEntry = TryCreateIsolated(HwaDirectoryPath, null, "hwa/", ref failedFolders, isRootLegacy: true);
            if (rootEntry != null) AddScannedEntry(rootEntry);

            // 2) hwa/ 하위 폴더 순회 (앨범 폴더 / 단독 곡 폴더 자동 판별)
            string[] subDirs;
            try
            {
                subDirs = Directory.GetDirectories(HwaDirectoryPath);
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[커스텀 곡 라이브러리] hwa/ 하위 폴더 조회 실패: {ex.Message}");
                // 루트 곡은 이미 잡았을 수 있으므로 카탈로그 요약은 남긴다(예전에는 여기서 요약 없이 끝나 0곡처럼 보였다).
                sw.Stop();
                LogCatalog(sw.ElapsedMilliseconds, failedFolders);
                return;
            }

            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);

            foreach (var dir in subDirs)
            {
                ScanSubDirectory(dir, ref failedFolders);
            }

            sw.Stop();
            LogCatalog(sw.ElapsedMilliseconds, failedFolders);
        }

        private static void ScanSubDirectory(string dir, ref int failedFolders)
        {
            // __MACOSX/·.git 등 시스템/도구 폴더는 곡·앨범으로 훑지 않는다 (SongAssetRules.IsIgnoredDirectoryName).
            if (SongAssetRules.IsIgnoredDirectoryName(dir))
            {
                ModLog.Verbose($"[커스텀 곡 라이브러리] 시스템/숨김 폴더라 건너뜀: '{CustomSongEntry.GetDirectoryName(dir)}/'");
                return;
            }

            // 폴더 안에 에셋이 직접 있으면 곡 폴더로 본다 (앨범 없음).
            string dirName = CustomSongEntry.GetDirectoryName(dir);
            int failedBefore = failedFolders;
            var direct = TryCreateIsolated(dir, null, dirName + "/", ref failedFolders);
            if (direct != null)
            {
                AddScannedEntry(direct);
                return;
            }
            // 이 폴더 자체를 읽지 못했으면(권한·경로 길이 등) 하위 폴더도 읽을 수 없을 가능성이 높다 — 앨범으로 다시 훑지 않는다.
            if (failedFolders != failedBefore) return;

            ScanAlbumDirectory(dir, dirName, ref failedFolders);
        }

        private static void ScanAlbumDirectory(string dir, string albumName, ref int failedFolders)
        {
            string[] songDirs;
            try
            {
                songDirs = Directory.GetDirectories(dir);
            }
            catch (Exception ex)
            {
                failedFolders++;
                MelonLogger.Warning($"[커스텀 곡 라이브러리] 앨범 폴더 '{albumName}' 조회 실패: {ex.Message}");
                return;
            }

            if (songDirs.Length == 0)
            {
                // info.txt/차트/커버/BGA가 없는 폴더 (예: 키음 .wav 보관함) — 곡도 앨범도 아니므로 무시한다.
                ModLog.Verbose($"[커스텀 곡 라이브러리] 곡 폴더가 아니라 건너뜀: '{albumName}/'");
                return;
            }

            Array.Sort(songDirs, StringComparer.OrdinalIgnoreCase);

            int addedInAlbum = 0;
            foreach (var songDir in songDirs)
            {
                if (SongAssetRules.IsIgnoredDirectoryName(songDir)) continue;
                string songLabel = $"{albumName}/{CustomSongEntry.GetDirectoryName(songDir)}";
                int failedBeforeSong = failedFolders;
                var song = TryCreateIsolated(songDir, albumName, songLabel, ref failedFolders);
                if (song != null) { AddScannedEntry(song); addedInAlbum++; }
                else if (failedFolders == failedBeforeSong) ModLog.Verbose($"[커스텀 곡 라이브러리] 곡 에셋(info.txt/BMS/PNG/MP4)이 없어 건너뜀: '{songLabel}'");
            }

            if (addedInAlbum == 0)
            {
                MelonLogger.Warning($"[커스텀 곡 라이브러리] 앨범 폴더 '{albumName}'에서 곡을 하나도 찾지 못했습니다.");
            }
        }

        /// <summary>
        /// 곡 폴더 하나를 예외 격리해 읽습니다. 예전에는 폴더 하나에서 <c>Directory.GetFiles</c>가
        /// <see cref="UnauthorizedAccessException"/>·<see cref="PathTooLongException"/>·<see cref="IOException"/>을 던지면(권한 없는 폴더,
        /// 260자를 넘는 경로, 동기화 중인 클라우드 폴더 등) <see cref="Scan"/> 전체가 중단돼 <b>모든 커스텀 곡이 사라졌습니다</b>
        /// (예외는 <c>DeflateMod.OnInitializeMelon</c>까지 올라가 "에셋 초기화 중 치명적 예외" 한 줄만 남음). 이제 그 폴더만 건너뜁니다.
        /// </summary>
        private static CustomSongEntry TryCreateIsolated(string folderPath, string albumFolderName, string label, ref int failedFolders, bool isRootLegacy = false)
        {
            try
            {
                return CustomSongEntry.TryCreate(folderPath, albumFolderName, isRootLegacy);
            }
            catch (Exception ex)
            {
                failedFolders++;
                MelonLogger.Warning($"[커스텀 곡 라이브러리] '{label}' 폴더를 읽지 못해 건너뜁니다 ({ex.GetType().Name}: {ex.Message}). 나머지 곡은 계속 스캔합니다.");
                return null;
            }
        }

        private static void AddScannedEntry(CustomSongEntry entry)
        {
            if (entry == null) return;
            Entries.Add(entry);
            string title = entry.Meta?.Title;
            if (string.IsNullOrEmpty(title)) return;
            if (!_byTitle.TryGetValue(title, out var sameTitle))
            {
                sameTitle = new List<CustomSongEntry>(1);
                _byTitle[title] = sameTitle;
            }
            sameTitle.Add(entry);
        }

        /// <summary>주입된 사본 트랙의 ID와 키를 등록하고 O(1) 조회 인덱스를 갱신합니다.</summary>
        public static void RegisterInjectedTrack(CustomSongEntry entry, string trackId, string audioKey, string videoKey)
        {
            if (entry == null) return;

            if (!string.IsNullOrEmpty(entry.InjectedTrackID) &&
                _byTrackId.TryGetValue(entry.InjectedTrackID, out var prev) && ReferenceEquals(prev, entry))
            {
                _byTrackId.Remove(entry.InjectedTrackID);
            }

            entry.InjectedTrackID = trackId;
            entry.AudioKey = audioKey;
            entry.VideoKey = videoKey;

            if (!string.IsNullOrEmpty(trackId))
            {
                _byTrackId[trackId] = entry;
            }
        }

        private static void LogCatalog(long elapsedMs, int failedFolders)
        {
            ModLog.Verbose("==================================================");
            // 스캔(폴더 분류 + info.txt + BMS 파싱)은 게임 시작 중 메인 스레드에서 돈다. 곡이 많아 느려지면 이 시간으로 판단한다.
            MelonLogger.Msg($"[커스텀 곡 라이브러리] hwa/ 스캔 완료 — 총 {Entries.Count}곡 ({elapsedMs}ms)"
                + (failedFolders > 0 ? $" | 읽지 못해 건너뛴 폴더 {failedFolders}개(위 경고 참고)" : string.Empty));

            var albumOrder = new List<string>();
            var groups = new Dictionary<string, List<CustomSongEntry>>(StringComparer.Ordinal);
            foreach (var e in Entries)
            {
                if (e == null) continue;
                string albumKey = string.IsNullOrEmpty(e.Meta?.Album) ? "(앨범 없음)" : e.Meta.Album;
                if (!groups.TryGetValue(albumKey, out var list))
                {
                    list = new List<CustomSongEntry>();
                    groups[albumKey] = list;
                    albumOrder.Add(albumKey);
                }
                list.Add(e);
            }

            foreach (string albumKey in albumOrder)
            {
                var list = groups[albumKey];
                ModLog.Verbose($"  ▣ 앨범 '{albumKey}' ({list.Count}곡)");
                foreach (var e in list)
                {
                    var meta = e.Meta;
                    MelonLogger.Msg($"    - '{meta?.Title ?? string.Empty}' / {meta?.Artist ?? string.Empty} | 매퍼: {meta?.ChartAuthor ?? string.Empty} | ★{meta?.EasyLevel ?? 0}/{meta?.NormalLevel ?? 0}/{meta?.HardLevel ?? 0}");
                    ModLog.Verbose($"      BGM: {NameOr(e.BgmFilePath)} | BGA: {NameOr(e.BgaFilePath)} | 커버: {NameOr(e.CoverFilePath)} | BMS: {NameOr(e.BmsFilePath)}");
                }
            }
            ModLog.Verbose("==================================================");
        }

        private static string NameOr(string path) => string.IsNullOrEmpty(path) ? "없음" : Path.GetFileName(path);

        // =========================================================================
        // 활성 곡 판정
        // =========================================================================

        /// <summary>
        /// 곡 ID / 제목으로 커스텀 곡을 찾아 Active로 지정합니다. 커스텀 곡이 아니면 Active를 비웁니다.
        /// ID가 일치하는 곡을 전체에서 먼저 찾고, 없을 때만 제목으로 찾습니다
        /// (제목이 같은 커스텀 곡이 여럿일 때 앞쪽 곡이 제목만으로 먼저 잡히는 것을 막기 위함).
        /// </summary>
        public static CustomSongEntry SetActive(string trackID, string title)
        {
            Active = FindByTrackID(trackID) ?? FindByTitle(title);
            return Active;
        }

        private static CustomSongEntry FindByTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return null;
            // 원곡과 같은 제목이면 제목만으로는 원곡/커스텀을 가를 수 없으므로 ID 판정에만 맡긴다.
            if (_originalTitleCollisions.Contains(title)) return null;
            return _byTitle.TryGetValue(title, out var sameTitle) && sameTitle.Count > 0 ? sameTitle[0] : null;
        }

        public static CustomSongEntry FindByTrackID(string trackID)
        {
            if (string.IsNullOrEmpty(trackID)) return null;
            return _byTrackId.TryGetValue(trackID, out var indexed) &&
                string.Equals(indexed.InjectedTrackID, trackID, StringComparison.OrdinalIgnoreCase)
                ? indexed
                : null;
        }

        /// <summary>
        /// 곡 목록에 이미 있는 사본이 어느 곡의 것인지 찾습니다(중복 주입 방지용). 주입 때 등록한 ID가 가장 확실하고,
        /// 없으면 제목·앨범·폴더 이름으로 고릅니다(<see cref="InjectedCloneMatcher"/>). 이미 짝지은 곡은 다시 고르지 않습니다.
        /// </summary>
        public static CustomSongEntry MatchExistingClone(string trackId, string cloneName, string title, string album, ISet<CustomSongEntry> alreadyMatched)
        {
            var byId = FindByTrackID(trackId);
            if (byId != null && (alreadyMatched == null || !alreadyMatched.Contains(byId))) return byId;

            if (string.IsNullOrEmpty(title) || !_byTitle.TryGetValue(title, out var sameTitle)) return null;
            return InjectedCloneMatcher.Pick(sameTitle, album, InjectedCloneMatcher.FolderNameFromClone(cloneName),
                e => e.Meta?.Album, e => e.FolderName, alreadyMatched);
        }
    }
}
