using System;
using System.IO;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 커스텀 곡 폴더 내 BGM/BGA/커버/경로 URI 선별 규칙 (순수 .NET — 게임/Unity/MelonLoader 타입 미참조, 단위 테스트 대상).
    /// </summary>
    public static class SongAssetRules
    {
        private static readonly string[] BgmKeywords = { "music", "bgm", "song", "track", "audio" };
        private static readonly string[] CoverKeywords = { "cover", "jacket", "thumbnail", "thumb", "커버", "자켓" };
        private static readonly string[] BgaKeywords = { "pv", "bga", "video", "movie", "영상" };

        private static readonly char[] AnyDirectorySeparator = { '\\', '/' };
        private const string ExtendedPathPrefix = "//?/";
        private const string DevicePathPrefix = "//./";
        private const string ExtendedUncPrefix = "//?/UNC/";

        /// <summary>
        /// 디렉터리 경로에서 DirectoryInfo 할당 없이 마지막 폴더 이름만 추출합니다.
        /// <c>\</c>와 <c>/</c>를 플랫폼과 무관하게 모두 구분자로 봅니다: 예전에는 <see cref="Path.GetFileName(string)"/>에 맡겨
        /// Linux(CI)에서 <c>C:\hwa\Album\MySong</c>이 통째로 반환됐습니다(v1.1.27에서 CI를 복구하자마자 드러남, v1.1.28 수정).
        /// </summary>
        public static string GetDirectoryName(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string trimmed = path.TrimEnd(AnyDirectorySeparator);
            int lastSeparator = trimmed.LastIndexOfAny(AnyDirectorySeparator);
            string name = lastSeparator >= 0 ? trimmed.Substring(lastSeparator + 1) : trimmed;
            return string.IsNullOrEmpty(name) ? trimmed : name;
        }

        /// <summary>
        /// 곡 에셋 후보에서 빼야 할 OS 부산물 파일인지 판정합니다(경로 또는 파일 이름 모두 받음).
        /// macOS가 FAT/exFAT 드라이브·zip에 남기는 AppleDouble 파일(<c>._cover.png</c>, <c>._song.bms</c>)은 확장자는 진짜와 같지만
        /// 내용은 수 KB짜리 리소스 포크 메타데이터입니다. 정렬상 진짜 파일보다 앞서(<c>'.'</c>가 영문자·숫자보다 작음) 같은 순위면
        /// 먼저 잡힌 쪽이 이기는 커버·BGA·BMS 선별에서 진짜를 밀어내, 커버가 깨지거나 차트가 비어 보였습니다(v1.1.72 제외).
        /// </summary>
        public static bool IsIgnoredFileName(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            ReadOnlySpan<char> name = LastPathSegment(path.AsSpan());
            if (name.IsEmpty) return true;
            return name.StartsWith("._".AsSpan(), StringComparison.Ordinal) ||
                   name.Equals(".DS_Store".AsSpan(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 곡·앨범으로 훑지 않을 시스템/도구 폴더인지 판정합니다. Windows에서 macOS zip을 풀면 생기는 <c>__MACOSX/</c>는
        /// 곡 폴더 구조를 AppleDouble 파일로 그대로 흉내 내 "곡 없는 앨범" 경고를 쏟아냈고, <c>.git</c>·<c>.Trashes</c> 같은
        /// '.'로 시작하는 숨김 폴더와 휴지통·시스템 폴더도 곡일 리 없습니다(v1.1.72 제외).
        /// </summary>
        public static bool IsIgnoredDirectoryName(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            ReadOnlySpan<char> name = LastPathSegment(path.AsSpan().TrimEnd(AnyDirectorySeparator.AsSpan()));
            if (name.IsEmpty) return true;
            return name[0] == '.' ||
                   name.Equals("__MACOSX".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("$RECYCLE.BIN".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("System Volume Information".AsSpan(), StringComparison.OrdinalIgnoreCase);
        }

        private static ReadOnlySpan<char> LastPathSegment(ReadOnlySpan<char> path)
        {
            int lastSeparator = path.LastIndexOfAny(AnyDirectorySeparator.AsSpan());
            return lastSeparator >= 0 ? path.Slice(lastSeparator + 1) : path;
        }

        private static bool IsWindowsDrivePath(string normalized)
        {
            if (normalized.Length < 2 || normalized[1] != ':') return false;
            char drive = normalized[0];
            bool isAsciiLetter = (drive >= 'A' && drive <= 'Z') || (drive >= 'a' && drive <= 'z');
            return isAsciiLetter && (normalized.Length == 2 || normalized[2] == '/');
        }

        private static bool IsUncPath(string normalized) =>
            normalized.Length > 2 && normalized[0] == '/' && normalized[1] == '/' && normalized[2] != '/';

        /// <summary>로컬 파일 경로를 특수문자(#, % 등)가 안전하게 인코딩된 file:// URI로 변환합니다.</summary>
        /// <remarks>
        /// <c>new Uri(path).AbsoluteUri</c>는 쓰지 않습니다. 경로 안의 <c>%41</c> 같은 조각을 이스케이프로 보고 풀어 버려
        /// 없는 파일을 요청합니다(.NET 6 실측: <c>a%41b</c> → <c>aAb</c>). 구간마다 인코딩하고 드라이브와 UNC 호스트는 그대로 둡니다.
        /// </remarks>
        public static string BuildFileUri(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return string.Empty;
            if (string.IsNullOrWhiteSpace(filePath.Trim('\\', '/'))) return string.Empty;
            string rawNormalized = filePath.Replace('\\', '/');
            bool isExtendedOrUnc = rawNormalized.StartsWith(ExtendedPathPrefix, StringComparison.Ordinal) ||
                                   rawNormalized.StartsWith(DevicePathPrefix, StringComparison.Ordinal);
            bool skipGetFullPath = isExtendedOrUnc ||
                                   (!OperatingSystem.IsWindows() && (IsUncPath(rawNormalized) || IsWindowsDrivePath(rawNormalized)));
            string normalized;
            if (skipGetFullPath)
            {
                normalized = rawNormalized;
            }
            else
            {
                try { normalized = Path.GetFullPath(filePath).Replace('\\', '/'); }
                catch { normalized = rawNormalized; }
            }

            if (normalized.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalized = "//" + normalized.Substring(ExtendedUncPrefix.Length);
            }
            else if (normalized.StartsWith(ExtendedPathPrefix, StringComparison.Ordinal) || normalized.StartsWith(DevicePathPrefix, StringComparison.Ordinal))
            {
                normalized = normalized.Substring(ExtendedPathPrefix.Length);
            }
            bool isUnc = IsUncPath(normalized);
            string[] segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return string.Empty;
            var builder = new System.Text.StringBuilder(isUnc ? "file:/" : "file://", normalized.Length + 16);
            for (int i = 0; i < segments.Length; i++)
            {
                bool keepRaw = i == 0 && (isUnc || (segments[0].Length == 2 && segments[0][1] == ':'));
                builder.Append('/').Append(keepRaw ? segments[i] : Uri.EscapeDataString(segments[i]));
            }
            return builder.ToString();
        }

        /// <summary>
        /// 후보 파일들 중 이름이 같은 파일을 찾습니다(대소문자와 자모 분리 여부 무시). 디스크의 이름은 NFD인데 <c>info.txt</c>에는 NFC로 적혀
        /// <c>File.Exists</c>가 실패하는 곡(맥에서 압축)용 — 돌려주는 경로는 디스크의 실제 이름입니다. 없으면 null.
        /// </summary>
        public static string FindByComposedName(System.Collections.Generic.IEnumerable<string> files, string fileName)
        {
            if (files == null || string.IsNullOrEmpty(fileName)) return null;
            string wanted = TextNormalizer.Compose(fileName);
            foreach (string file in files)
            {
                if (string.IsNullOrEmpty(file)) continue;
                string name = TextNormalizer.Compose(LastPathSegment(file.AsSpan()).ToString());
                if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase)) return file;
            }
            return null;
        }

        private static void SplitFileNameAndExtension(ReadOnlySpan<char> path, out ReadOnlySpan<char> nameWithoutExt, out ReadOnlySpan<char> ext)
        {
            ReadOnlySpan<char> fileName = LastPathSegment(path);
            int dot = fileName.LastIndexOf('.');
            if (dot >= 0)
            {
                nameWithoutExt = fileName.Slice(0, dot);
                ext = fileName.Slice(dot);
            }
            else
            {
                nameWithoutExt = fileName;
                ext = ReadOnlySpan<char>.Empty;
            }
        }

        /// <summary>커버 후보 순위: 이름에 커버 키워드가 있는 PNG/JPG = 2, 그 외 PNG = 1, 그 외(JPG) = 0(후보 아님).</summary>
        public static int CoverRank(string path)
        {
            if (string.IsNullOrEmpty(path)) return 0;
            SplitFileNameAndExtension(TextNormalizer.Compose(path).AsSpan(), out ReadOnlySpan<char> name, out ReadOnlySpan<char> ext);
            if (!IsSupportedImageExtensionSpan(ext)) return 0;

            foreach (var kw in CoverKeywords)
            {
                if (name.IndexOf(kw.AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            }
            return ext.Equals(".png".AsSpan(), StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        }

        /// <summary>BGA 비디오 후보 순위: .mp4/.webm/.mov/.m4v 지원. 이름에 키워드가 있으면 2, 없으면 1, 비디오가 아니면 0.</summary>
        public static int BgaRank(string path)
        {
            if (string.IsNullOrEmpty(path)) return 0;
            SplitFileNameAndExtension(TextNormalizer.Compose(path).AsSpan(), out ReadOnlySpan<char> name, out ReadOnlySpan<char> ext);
            if (ext.IsEmpty) return 0;

            bool isSupported = ext.Equals(".mp4".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
                               ext.Equals(".webm".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
                               ext.Equals(".mov".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
                               ext.Equals(".m4v".AsSpan(), StringComparison.OrdinalIgnoreCase);
            if (!isSupported) return 0;

            foreach (var kw in BgaKeywords)
            {
                if (name.IndexOf(kw.AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            }
            return 1;
        }

        public static bool HasBgmKeyword(string fileNameWithoutExt)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt)) return false;
            foreach (var kw in BgmKeywords)
            {
                if (fileNameWithoutExt.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>BGM으로 읽을 수 있는 음원 형식. Unity <c>AudioType</c>으로의 변환은 <c>CustomSongEntry</c>가 한다(이 파일은 Unity 미참조).</summary>
        public enum AudioFormat
        {
            Unsupported = 0,
            OggVorbis,
            Wav,
            Mpeg,
        }

        /// <summary>
        /// 확장자 → 음원 형식의 단일 출처. BGM 후보 선별(<see cref="IsSupportedAudioExtension"/>)과 로드 시 <c>AudioType</c> 결정이 모두 이 표를 본다.
        /// 예전에는 로더 쪽 <c>GetAudioType</c>에 <c>.oga</c>/<c>.aif</c>/<c>.aiff</c>가 따로 있었지만 선별 규칙이 받지 않아 도달할 수 없는 분기였다(v1.1.35 통일).
        /// <c>.flac</c>은 <c>UnityWebRequestMultimedia</c>가 읽지 못하고, <c>.oga</c>는 Vorbis가 아닌 코덱(Opus/FLAC)일 수 있어 넣지 않는다.
        /// </summary>
        public static AudioFormat GetAudioFormat(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return AudioFormat.Unsupported;
            if (string.Equals(ext, ".ogg", StringComparison.OrdinalIgnoreCase)) return AudioFormat.OggVorbis;
            if (string.Equals(ext, ".wav", StringComparison.OrdinalIgnoreCase)) return AudioFormat.Wav;
            if (string.Equals(ext, ".mp3", StringComparison.OrdinalIgnoreCase)) return AudioFormat.Mpeg;
            return AudioFormat.Unsupported;
        }

        public static bool IsOggExtension(string ext) => GetAudioFormat(ext) == AudioFormat.OggVorbis;

        public static bool IsSupportedAudioExtension(string ext) => GetAudioFormat(ext) != AudioFormat.Unsupported;

        public static bool IsSupportedImageExtension(string ext) =>
            !string.IsNullOrEmpty(ext) && IsSupportedImageExtensionSpan(ext.AsSpan());

        private static bool IsSupportedImageExtensionSpan(ReadOnlySpan<char> ext) =>
            ext.Equals(".png".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".jpg".AsSpan(), StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".jpeg".AsSpan(), StringComparison.OrdinalIgnoreCase);

        /// <summary>BGM 선별 우선순위: .ogg 최우선 → music/bgm 키워드 포함 → 파일 크기 큰 순.</summary>
        public static bool IsBetterBgmCandidate(
            bool hasBest,
            bool bestIsOgg,
            bool bestHasKeyword,
            long bestSize,
            bool candIsOgg,
            bool candHasKeyword,
            long candSize)
        {
            if (!hasBest) return true;
            if (candIsOgg != bestIsOgg) return candIsOgg;
            if (candHasKeyword != bestHasKeyword) return candHasKeyword;
            return candSize > bestSize;
        }
    }
}
