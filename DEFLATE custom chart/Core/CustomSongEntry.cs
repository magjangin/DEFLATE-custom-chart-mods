using System;
using System.Collections;
using System.IO;
using MelonLoader;
using UnityEngine;
using UnityEngine.Networking;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// hwa/ 아래 폴더 하나 = 커스텀 곡 하나. 해당 폴더의 에셋 경로/메타데이터/로드된 리소스를 전부 들고 있습니다.
    /// (기존 HwaAssetManager의 단일 곡 static 상태를 곡 단위로 쪼갠 것)
    /// </summary>
    public partial class CustomSongEntry
    {
        /// <summary>이 곡의 에셋이 들어있는 폴더 경로.</summary>
        public string FolderPath { get; private set; }

        /// <summary>곡 폴더의 상위 앨범 폴더 이름. 앨범 폴더 없이 배치된 곡이면 null.</summary>
        public string AlbumFolderName { get; private set; }

        /// <summary>폴더 이름 (앨범 폴더 판별 및 기본 제목/로그용).</summary>
        public string FolderName { get; private set; }

        /// <summary>디렉터리 경로에서 DirectoryInfo 할당 없이 마지막 폴더 이름만 추출합니다.</summary>
        public static string GetDirectoryName(string path) => SongAssetRules.GetDirectoryName(path);

        /// <summary>로컬 파일 경로를 특수문자(#, % 등)가 안전하게 인코딩된 file:// URI로 변환합니다.</summary>
        public static string BuildFileUri(string filePath) => SongAssetRules.BuildFileUri(filePath);

        // 에셋 파일 경로
        public string BgmFilePath { get; private set; }
        public string BgaFilePath { get; private set; }
        public string BgaFileUrl { get; private set; }
        public string CoverFilePath { get; private set; }
        public string InfoFilePath { get; private set; }
        public string BmsFilePath { get; private set; }
        public string EasyBmsFilePath { get; private set; }
        public string NormalBmsFilePath { get; private set; }
        public string HardBmsFilePath { get; private set; }

        // 파싱/로드된 리소스
        public HwaAssetManager.HwaMetaInfo Meta { get; private set; } = new HwaAssetManager.HwaMetaInfo();
        public Bms.BmsChart Chart { get; private set; }
        public Bms.BmsChart EasyChart { get; private set; }
        public Bms.BmsChart NormalChart { get; private set; }
        public Bms.BmsChart HardChart { get; private set; }

        /// <summary>0=Easy, 1=Normal, 2=Hard 에 해당하는 차트를 반환하며, 미지정 시 기본 Chart로 폴백합니다.</summary>
        public Bms.BmsChart GetChartForDifficulty(int difficulty)
        {
            switch (difficulty)
            {
                case 0: return EasyChart ?? Chart;
                case 1: return NormalChart ?? Chart;
                case 2: return HardChart ?? Chart;
                default: return Chart;
            }
        }

        public Sprite CoverSprite { get; private set; }
        public AudioClip BgmClip { get; private set; }

        /// <summary>이 곡이 주입된 곡 목록 사본(MainTrackListBlock)의 uniqueID.</summary>
        public string InjectedTrackID { get; set; }

        /// <summary>사본이 원본에서 복사해온 오디오/비디오 Addressables Key (프리뷰 오버라이드 이중 확인용).</summary>
        public string AudioKey { get; set; }
        public string VideoKey { get; set; }

        private bool _isBgmLoading;
        private int _loadGeneration;

        /// <summary>
        /// 스트리밍(<c>streamAudio=true</c>) 클립의 데이터를 들고 있는 요청. 클립이 살아 있는 동안 Dispose하지 않습니다.
        /// 예전에는 클립을 받자마자 요청을 Dispose해, 스트리밍 클립이 참조하는 다운로드 버퍼가 곡 도중 해제될 위험이 있었습니다
        /// (docs/handover/audit-history.md §9). 해제는 <see cref="ResetLoadedAssets"/>에서 클립과 함께 합니다.
        /// </summary>
        private UnityWebRequest _bgmRequest;
        public bool IsBgmLoading => _isBgmLoading;

        private CustomSongEntry(string folderPath, string albumFolderName)
        {
            FolderPath = folderPath;
            // 화면에 나오고 이름 비교에도 쓰므로 자모 분리(NFD) 폴더 이름을 합친다. 실제 경로는 FolderPath를 그대로 쓴다.
            AlbumFolderName = TextNormalizer.Compose(albumFolderName);
            FolderName = TextNormalizer.Compose(GetDirectoryName(folderPath));
        }

        private static long SafeFileLength(string path)
        {
            try
            {
                return !string.IsNullOrEmpty(path) && File.Exists(path) ? new FileInfo(path).Length : 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 폴더를 스캔해 커스텀 곡 엔트리를 만듭니다. 곡 폴더로 볼 근거가 없으면 null을 돌려줍니다.
        ///
        /// 곡 폴더 판정 기준: info.txt / BMS 차트 / 커버 이미지(.png·키워드 포함 .jpg) / BGA 영상(.mp4/.webm/.mov/.m4v) 중 하나라도 직접 들어있을 것.
        /// 오디오 파일만 잔뜩 있는 폴더는 곡이 아니라 키음(keysound) 보관함으로 보고 제외합니다
        /// (예: hwa/홀드 모음/ 처럼 .wav만 모아둔 폴더).
        /// </summary>
        public static CustomSongEntry TryCreate(string folderPath, string albumFolderName, bool isRootLegacy = false)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return null;

            var entry = new CustomSongEntry(folderPath, albumFolderName) { IsRootLegacyEntry = isRootLegacy };
            entry.ScanFiles();

            bool isSongFolder = entry.InfoFilePath != null || entry.BmsFilePath != null ||
                entry.CoverFilePath != null || entry.BgaFilePath != null;
            if (!isSongFolder) return null;

            entry.ParseInfoTxt();
            entry.ParseBmsChart();
            return entry;
        }

        /// <summary>폴더 안의 파일들을 단일 패스로 BGM/BGA/커버/info/BMS로 분류합니다 (하위 폴더는 보지 않습니다).</summary>
        public void ScanFiles()
        {
            BgmFilePath = null;
            BgaFilePath = null;
            BgaFileUrl = null;
            CoverFilePath = null;
            InfoFilePath = null;
            BmsFilePath = null;
            EasyBmsFilePath = null;
            NormalBmsFilePath = null;
            HardBmsFilePath = null;

            if (!Directory.Exists(FolderPath)) return;

            string[] files = Directory.GetFiles(FolderPath, "*.*", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            // BGM 음원 파일 선별 (.ogg 최우선 채택 ➔ music/bgm 키워드 ➔ 최대 용량 오디오 순)
            // (.flac은 UnityWebRequestMultimedia가 읽지 못하므로 후보에서 제외)
            int coverRank = 0;
            int bgaRank = 0;
            string bestBgm = null;
            string genericBms = null;
            bool bestIsOgg = false, bestHasKeyword = false;
            long bestSize = -1;

            foreach (var f in files)
            {
                string ext = Path.GetExtension(f);
                if (string.IsNullOrEmpty(ext)) continue;
                // macOS AppleDouble(._cover.png 등)·.DS_Store는 확장자만 같은 메타데이터 — 정렬상 진짜보다 먼저 잡히므로 후보에서 뺀다.
                if (SongAssetRules.IsIgnoredFileName(f)) continue;

                if (SongAssetRules.IsSupportedAudioExtension(ext))
                {
                    ConsiderBgmCandidate(f, ext, ref bestBgm, ref bestIsOgg, ref bestHasKeyword, ref bestSize);
                    continue;
                }

                ClassifyNonAudioFile(f, ext, ref bgaRank, ref coverRank, ref genericBms);
            }
            BmsFilePath = genericBms ?? NormalBmsFilePath ?? HardBmsFilePath ?? EasyBmsFilePath;
            BgmFilePath = bestBgm;
        }

        private void ClassifyNonAudioFile(string f, string ext, ref int bgaRank, ref int coverRank, ref string genericBms)
        {
            int currentBgaRank = SongAssetRules.BgaRank(f);
            if (currentBgaRank > 0 && (BgaFilePath == null || currentBgaRank > bgaRank))
            {
                BgaFilePath = f;
                BgaFileUrl = BuildFileUri(f);
                bgaRank = currentBgaRank;
                return;
            }
            if (SongAssetRules.IsSupportedImageExtension(ext))
            {
                // 커버 이름(cover/jacket/thumbnail/thumb)이 붙은 이미지를 먼저 쓰고, 없으면 처음 나온 PNG를 쓴다.
                // (예전에는 정렬상 첫 PNG만 잡아, BMS 배경 이미지 등이 커버로 뽑힐 수 있었음)
                int rank = SongAssetRules.CoverRank(f);
                if (rank > 0 && (CoverFilePath == null || rank > coverRank))
                {
                    CoverFilePath = f;
                    coverRank = rank;
                }
                return;
            }
            if (string.Equals(ext, ".txt", StringComparison.OrdinalIgnoreCase) &&
                (InfoFilePath == null || string.Equals(Path.GetFileName(f), "info.txt", StringComparison.OrdinalIgnoreCase)))
            {
                // info.txt가 있으면 그것을, 없으면 처음 나온 .txt를 메타데이터 파일로 쓴다
                // (정렬상 info.txt보다 앞서는 readme.txt 등이 먼저 잡히는 것 방지).
                InfoFilePath = f;
                return;
            }
            if (IsBmsExtension(ext))
            {
                ClassifyChartFile(f, ref genericBms);
            }
        }

        private static bool IsBmsExtension(string ext) =>
            string.Equals(ext, ".bms", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ext, ".bme", StringComparison.OrdinalIgnoreCase)
            || string.Equals(ext, ".bml", StringComparison.OrdinalIgnoreCase);

        private void ClassifyChartFile(string filePath, ref string genericBms)
        {
            int detectedDiff = SongInfoParser.DetectChartDifficultyFromFileName(filePath);
            if (detectedDiff == 0 && EasyBmsFilePath == null) EasyBmsFilePath = filePath;
            else if (detectedDiff == 1 && NormalBmsFilePath == null) NormalBmsFilePath = filePath;
            else if (detectedDiff == 2 && HardBmsFilePath == null) HardBmsFilePath = filePath;
            else if (detectedDiff < 0 && genericBms == null) genericBms = filePath;
        }

        private static void ConsiderBgmCandidate(
            string filePath,
            string ext,
            ref string bestBgm,
            ref bool bestIsOgg,
            ref bool bestHasKeyword,
            ref long bestSize)
        {
            bool isOgg = SongAssetRules.IsOggExtension(ext);
            // 이미 .ogg가 확정되었으면 비-.ogg 키음 파일(.wav 등)은 즉시 건너뛰어 FileInfo/문자열 할당을 피한다.
            if (bestBgm != null && bestIsOgg && !isOgg) return;

            bool hasKeyword = SongAssetRules.HasBgmKeyword(Path.GetFileNameWithoutExtension(filePath));
            if (bestBgm != null && isOgg == bestIsOgg && bestHasKeyword && !hasKeyword) return;

            long size = -1;
            if (bestBgm != null && isOgg == bestIsOgg && hasKeyword == bestHasKeyword)
            {
                if (bestSize < 0) bestSize = SafeFileLength(bestBgm);
                size = SafeFileLength(filePath);
            }

            if (SongAssetRules.IsBetterBgmCandidate(bestBgm != null, bestIsOgg, bestHasKeyword, bestSize, isOgg, hasKeyword, size))
            {
                bestBgm = filePath;
                bestIsOgg = isOgg;
                bestHasKeyword = hasKeyword;
                bestSize = size;
            }
        }

        private void ApplyInfoChartOverride(string chartPath, string label, Action<string> assign)
        {
            if (string.IsNullOrEmpty(chartPath)) return;
            string resolved = ResolveSongFilePath(chartPath);
            if (resolved != null) assign(resolved);
            else MelonLogger.Warning($"[커스텀 곡] '{FolderName}' info.txt에 지정된 {label} 차트 파일을 찾지 못했습니다: '{chartPath}'");
        }

        private string ResolveSongFilePath(string relativeOrFileName)
        {
            if (string.IsNullOrWhiteSpace(relativeOrFileName)) return null;
            try
            {
                string full = Path.IsPathRooted(relativeOrFileName)
                    ? relativeOrFileName
                    : Path.Combine(FolderPath, relativeOrFileName);
                if (File.Exists(full)) return full;

                // 디스크의 파일 이름이 자모 분리(NFD) 상태면 글자가 같아 보여도 찾지 못한다.
                string directory = Path.GetDirectoryName(full);
                return !string.IsNullOrEmpty(directory) && Directory.Exists(directory)
                    ? SongAssetRules.FindByComposedName(Directory.EnumerateFiles(directory), Path.GetFileName(full))
                    : null;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[커스텀 곡] '{FolderName}' 차트 경로 '{relativeOrFileName}' 확인 중 예외: {ex.Message}");
                return null;
            }
        }

        /// <summary>info.txt에 아티스트가 있었는지. 없으면 BMS #ARTIST로 채운다(<see cref="ParseBmsChart"/>).</summary>
        private bool _artistFromInfo;

        /// <summary>info.txt에 적힌 난이도. 없으면 차트의 #PLAYLEVEL → 기본값 순으로 채운다(<see cref="ApplyLevels"/>).</summary>
        private int? _easyLevelFromInfo, _normalLevelFromInfo, _hardLevelFromInfo;

        private void ApplyLevels()
        {
            Meta.EasyLevel = SongInfoParser.ResolveLevel(_easyLevelFromInfo, GetChartForDifficulty(0)?.Header?.PlayLevel, Meta.EasyLevel);
            Meta.NormalLevel = SongInfoParser.ResolveLevel(_normalLevelFromInfo, GetChartForDifficulty(1)?.Header?.PlayLevel, Meta.NormalLevel);
            Meta.HardLevel = SongInfoParser.ResolveLevel(_hardLevelFromInfo, GetChartForDifficulty(2)?.Header?.PlayLevel, Meta.HardLevel);
        }

        /// <summary>
        /// info.txt를 파싱합니다. 제목/앨범이 비어 있으면 폴더 이름 규칙으로 채웁니다.
        /// (제목 = 곡 폴더 이름, 앨범 = 상위 앨범 폴더 이름)
        /// </summary>
        public void ParseInfoTxt()
        {
            Meta = new HwaAssetManager.HwaMetaInfo();
            _artistFromInfo = false;
            _easyLevelFromInfo = _normalLevelFromInfo = _hardLevelFromInfo = null;

            bool titleFromFile = false;
            bool albumFromFile = false;

            if (!string.IsNullOrEmpty(InfoFilePath) && File.Exists(InfoFilePath))
            {
                try
                {
                    // 키 판정 규칙은 SongInfoParser(단위 테스트 대상)에 있다.
                    var info = SongInfoParser.Parse(TextDecoder.ReadAllLines(InfoFilePath, TextDecoder.Preference.Korean));
                    if (info.Title != null) { Meta.Title = info.Title; titleFromFile = true; }
                    if (info.Artist != null) { Meta.Artist = info.Artist; _artistFromInfo = true; }
                    if (info.Album != null) { Meta.Album = info.Album; albumFromFile = true; }
                    if (info.BgaAuthor != null) Meta.BgaAuthor = info.BgaAuthor;
                    if (info.ChartAuthor != null) Meta.ChartAuthor = info.ChartAuthor;
                    _easyLevelFromInfo = info.EasyLevel;
                    _normalLevelFromInfo = info.NormalLevel;
                    _hardLevelFromInfo = info.HardLevel;
                    foreach (var line in info.UnreadableLevels)
                    {
                        MelonLogger.Warning($"[커스텀 곡] '{FolderName}' info.txt의 난이도를 읽지 못했습니다: '{line}' — 0~{SongInfoParser.MaxLevel} 사이 숫자로 적어 주세요.");
                    }

                    ApplyInfoChartOverride(info.EasyChart, "Easy", p => EasyBmsFilePath = p);
                    ApplyInfoChartOverride(info.NormalChart, "Normal", p => NormalBmsFilePath = p);
                    ApplyInfoChartOverride(info.HardChart, "Hard", p => HardBmsFilePath = p);
                }
                catch (Exception ex)
                {
                    MelonLogger.Error($"[커스텀 곡] info.txt 파싱 예외 ('{FolderName}'): {ex.Message}");
                }
            }

            // info.txt에 값이 없으면 폴더 구조에서 유추한다.
            if (!titleFromFile && !IsRootLegacyEntry) Meta.Title = FolderName;
            if (!albumFromFile && !string.IsNullOrEmpty(AlbumFolderName)) Meta.Album = AlbumFolderName;
        }

        /// <summary>hwa/ 루트에 파일을 직접 둔 기존(단일 곡) 방식 엔트리인지 여부.</summary>
        public bool IsRootLegacyEntry { get; set; }

        private Bms.BmsChart ParseSingleBmsChart(string filePath, string diffLabel, int targetSampleRate, bool isPrimary = false)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            try
            {
                var parser = new Bms.BmsParser { BgmFileName = BgmFilePath };
                var chart = parser.ParseFile(filePath, targetSampleRate);
                string labelTag = string.IsNullOrEmpty(diffLabel) ? "" : $" [{diffLabel}]";
                MelonLogger.Msg($"  - [BMS 파싱{labelTag}] '{Meta.Title}' ➔ '{chart.Header.Title}' | BPM {chart.Header.InitialBpm} | 노트 {chart.Notes.Count}개 ({chart.DescribeLaneDistribution()})"
                    + (chart.KeysoundLaneMismatchCount > 0 ? $" | 킥·스네어 키음 이름과 열이 다른 노트 {chart.KeysoundLaneMismatchCount}개(열 기준 배치)" : "")
                    + (chart.BgmObjectCount > 0 ? $" | 노트 채널에 놓인 BGM {chart.BgmObjectCount}개는 노트에서 제외" : ""));
                ModLog.Verbose($"    홀드 매칭{labelTag}: {chart.HoldPairedCount}개 성사 | 짝 없는 시작 {chart.HoldOrphanHeadCount}개(단타 강등) | 짝 없는 끝 {chart.HoldOrphanTailCount}개(제거)");
                if (isPrimary && !_artistFromInfo && !string.IsNullOrWhiteSpace(chart.Header.Artist))
                {
                    Meta.Artist = chart.Header.Artist.Trim();
                }
                foreach (var warning in chart.Warnings)
                {
                    MelonLogger.Warning($"    [BMS 경고{labelTag}] '{FolderName}' {warning}");
                }
                return chart;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[커스텀 곡] BMS 파싱 예외 ({diffLabel}) ('{FolderName}'): {ex.Message}");
                return null;
            }
        }

        public void ParseBmsChart(int targetSampleRate = 44100)
        {
            Chart = null;
            EasyChart = null;
            NormalChart = null;
            HardChart = null;

            var parsedByPath = new System.Collections.Generic.Dictionary<string, Bms.BmsChart>(StringComparer.OrdinalIgnoreCase);

            Bms.BmsChart GetOrParse(string path, string label, bool isPrimary)
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (parsedByPath.TryGetValue(path, out var existing))
                {
                    if (isPrimary && !_artistFromInfo && !string.IsNullOrWhiteSpace(existing.Header?.Artist))
                    {
                        Meta.Artist = existing.Header.Artist.Trim();
                    }
                    return existing;
                }

                var parsed = ParseSingleBmsChart(path, label, targetSampleRate, isPrimary);
                if (parsed != null) parsedByPath[path] = parsed;
                return parsed;
            }

            Chart = GetOrParse(BmsFilePath, "기본", isPrimary: true);
            EasyChart = GetOrParse(EasyBmsFilePath, "Easy", isPrimary: false);
            NormalChart = GetOrParse(NormalBmsFilePath, "Normal", isPrimary: false);
            HardChart = GetOrParse(HardBmsFilePath, "Hard", isPrimary: false);

            // info.txt에 하위 폴더 차트만 지정된 경우(폴더 루트에 BMS 없음)에도 기본 Chart 폴백과 아티스트를 보완한다.
            if (Chart == null)
            {
                Chart = NormalChart ?? HardChart ?? EasyChart;
                if (Chart != null && !_artistFromInfo && !string.IsNullOrWhiteSpace(Chart.Header?.Artist))
                {
                    Meta.Artist = Chart.Header.Artist.Trim();
                }
            }

            ApplyLevels();
        }
    }
}
