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

        // O(1) 조회용 인덱스 (주입 ID 및 제목)
        private static readonly Dictionary<string, CustomSongEntry> _byTrackId = new Dictionary<string, CustomSongEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, CustomSongEntry> _byTitle = new Dictionary<string, CustomSongEntry>(StringComparer.OrdinalIgnoreCase);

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
            // 재스캔(Rescan) 시 기존 로드된 Texture2D / Sprite / AudioClip 네이티브 리소스 누수 방지
            foreach (var oldEntry in Entries)
            {
                oldEntry.ResetLoadedAssets();
            }

            Entries.Clear();
            _byTrackId.Clear();
            _byTitle.Clear();
            _originalTitleCollisions.Clear();
            Active = null;

            if (!Directory.Exists(HwaDirectoryPath)) return;

            // 1) hwa/ 루트에 직접 놓인 에셋 = 기존 방식의 단일 곡
            var rootEntry = CustomSongEntry.TryCreate(HwaDirectoryPath, null, isRootLegacy: true);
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
                return;
            }

            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);

            foreach (var dir in subDirs)
            {
                // 폴더 안에 에셋이 직접 있으면 곡 폴더로 본다 (앨범 없음).
                var direct = CustomSongEntry.TryCreate(dir, null);
                if (direct != null)
                {
                    AddScannedEntry(direct);
                    continue;
                }

                // 에셋이 없고 하위 폴더만 있으면 앨범 폴더로 본다.
                string albumName = CustomSongEntry.GetDirectoryName(dir);
                string[] songDirs;
                try
                {
                    songDirs = Directory.GetDirectories(dir);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[커스텀 곡 라이브러리] 앨범 폴더 '{albumName}' 조회 실패: {ex.Message}");
                    continue;
                }

                if (songDirs.Length == 0)
                {
                    // info.txt/차트/커버/BGA가 없는 폴더 (예: 키음 .wav 보관함) — 곡도 앨범도 아니므로 무시한다.
                    ModLog.Verbose($"[커스텀 곡 라이브러리] 곡 폴더가 아니라 건너뜀: '{albumName}/'");
                    continue;
                }

                Array.Sort(songDirs, StringComparer.OrdinalIgnoreCase);

                int addedInAlbum = 0;
                foreach (var songDir in songDirs)
                {
                    var song = CustomSongEntry.TryCreate(songDir, albumName);
                    if (song != null) { AddScannedEntry(song); addedInAlbum++; }
                    else ModLog.Verbose($"[커스텀 곡 라이브러리] 곡 에셋(info.txt/BMS/PNG/MP4)이 없어 건너뜀: '{albumName}/{CustomSongEntry.GetDirectoryName(songDir)}'");
                }

                if (addedInAlbum == 0)
                {
                    MelonLogger.Warning($"[커스텀 곡 라이브러리] 앨범 폴더 '{albumName}'에서 곡을 하나도 찾지 못했습니다.");
                }
            }

            LogCatalog(sw.ElapsedMilliseconds);
        }

        private static void AddScannedEntry(CustomSongEntry entry)
        {
            Entries.Add(entry);
            string title = entry.Meta?.Title;
            if (!string.IsNullOrEmpty(title) && !_byTitle.ContainsKey(title))
            {
                _byTitle[title] = entry;
            }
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

        private static void LogCatalog(long elapsedMs)
        {
            ModLog.Verbose("==================================================");
            // 스캔(폴더 분류 + info.txt + BMS 파싱)은 게임 시작 중 메인 스레드에서 돈다. 곡이 많아 느려지면 이 시간으로 판단한다.
            MelonLogger.Msg($"[커스텀 곡 라이브러리] hwa/ 스캔 완료 — 총 {Entries.Count}곡 ({elapsedMs}ms)");

            var albumOrder = new List<string>();
            var groups = new Dictionary<string, List<CustomSongEntry>>(StringComparer.Ordinal);
            foreach (var e in Entries)
            {
                string albumKey = string.IsNullOrEmpty(e.Meta.Album) ? "(앨범 없음)" : e.Meta.Album;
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
                    MelonLogger.Msg($"    - '{e.Meta.Title}' / {e.Meta.Artist} | 매퍼: {e.Meta.ChartAuthor} | ★{e.Meta.EasyLevel}/{e.Meta.NormalLevel}/{e.Meta.HardLevel}");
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
            if (_byTitle.TryGetValue(title, out var indexed) &&
                string.Equals(indexed.Meta?.Title, title, StringComparison.OrdinalIgnoreCase))
            {
                return indexed;
            }

            foreach (var entry in Entries)
            {
                if (string.Equals(entry.Meta?.Title, title, StringComparison.OrdinalIgnoreCase))
                {
                    _byTitle[title] = entry;
                    return entry;
                }
            }
            return null;
        }

        public static CustomSongEntry FindByTrackID(string trackID)
        {
            if (string.IsNullOrEmpty(trackID)) return null;
            if (_byTrackId.TryGetValue(trackID, out var indexed) &&
                string.Equals(indexed.InjectedTrackID, trackID, StringComparison.OrdinalIgnoreCase))
            {
                return indexed;
            }

            foreach (var entry in Entries)
            {
                if (!string.IsNullOrEmpty(entry.InjectedTrackID) &&
                    string.Equals(entry.InjectedTrackID, trackID, StringComparison.OrdinalIgnoreCase))
                {
                    _byTrackId[trackID] = entry;
                    return entry;
                }
            }
            return null;
        }

        /// <summary>제목 + 앨범 조합으로 엔트리를 찾습니다 (곡 목록 사본 중복 주입 방지용).</summary>
        public static CustomSongEntry FindByTitleAndAlbum(string title, string album)
        {
            if (string.IsNullOrEmpty(title)) return null;
            foreach (var entry in Entries)
            {
                if (!string.Equals(entry.Meta?.Title, title, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.IsNullOrEmpty(album) || string.Equals(entry.Meta?.Album, album, StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }
            }
            return null;
        }
    }
}
