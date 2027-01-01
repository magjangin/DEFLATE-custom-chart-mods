using System;
using System.Collections.Generic;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>info.txt 한 파일에서 읽은 값. 파일에 없던 항목은 null(난이도는 null 가능 int).</summary>
    public sealed class SongInfo
    {
        public string Title;
        public string SubTitle;
        public string Artist;
        public string Album;
        public string BgaAuthor;
        public string ChartAuthor;
        public int? EasyLevel;
        public int? NormalLevel;
        public int? HardLevel;
        public string EasyChart;
        public string NormalChart;
        public string HardChart;

        /// <summary>난이도 키인데 값에서 0~<see cref="SongInfoParser.MaxLevel"/> 숫자를 읽지 못한 줄 (<c>hard = 없음</c>, <c>hard = 2026ver</c>).</summary>
        public readonly List<string> UnreadableLevels = new List<string>();
    }

    /// <summary>
    /// info.txt 파서 (<c>키 : 값</c> 또는 <c>키 = 값</c>, 한 줄에 하나). 게임 타입을 참조하지 않아 단위 테스트에 링크됩니다.
    ///
    /// 키는 대소문자 무시·부분 일치로 판정하되, <b>더 구체적인 키를 먼저</b> 봅니다:
    /// <list type="number">
    /// <item><c>subtitle</c>/<c>부제</c> — 예전에는 "title"을 포함해 <b>제목을 부제로 덮어썼음</b>(v1.1.6 수정).</item>
    /// <item>원곡·자켓·일러스트 크레딧 — 곡의 제목·아티스트가 아니므로 무시. <c>album title</c>/<c>앨범 제목</c>은 앨범.</item>
    /// <item><c>album artist</c>/<c>앨범 아티스트</c> — 예전에는 "artist"를 포함해 <b>곡 아티스트를 덮어썼음</b>(무시).</item>
    /// <item>BGA·PV·영상 제작자 — "BGA 아티스트"가 아티스트로, "영상 제작자"가 매퍼로 들어가지 않게 아티스트·매퍼보다 먼저.</item>
    /// <item>제목 / 아티스트·작곡 / 앨범 / 매퍼·채보·제작자 / 난이도(easy·ez·이지, normal·nm·노멀·노말, hard·hd·하드).</item>
    /// </list>
    /// 같은 항목이 여러 번 나오면 마지막 값을 씁니다. 값이 빈 줄과 알 수 없는 키(예: <c>난이도 : easy, normal, hard</c>)는 무시합니다.
    /// 문자열 값(제목·부제·아티스트·앨범·BGA 제작자·매퍼·차트 경로)은 양끝을 감싼 따옴표 한 쌍을 벗깁니다(v1.1.34부터 차트 경로 외 항목도).
    /// 벗긴 뒤 비면(<c>제목 : ""</c>) 그 줄은 무시해 앞의 값을 지우지 않습니다.
    /// </summary>
    public static class SongInfoParser
    {
        private static readonly char[] Separators = { ':', '=', '：', '＝' };

        private static readonly HashSet<string> EasyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "easy", "ez", "이지" };
        private static readonly HashSet<string> NormalKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "normal", "nm", "노멀", "노말" };
        private static readonly HashSet<string> HardKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "hard", "hd", "하드" };

        public static SongInfo Parse(IEnumerable<string> lines)
        {
            var info = new SongInfo();
            if (lines == null) return info;

            foreach (var raw in lines)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;

                string trimmedLine = raw.TrimStart('\uFEFF').TrimStart();
                if (trimmedLine.Length == 0 || trimmedLine[0] == '#' || trimmedLine.StartsWith("//", StringComparison.Ordinal)) continue;

                int sepIdx = trimmedLine.IndexOfAny(Separators);
                if (sepIdx < 0) continue;

                string key = TextNormalizer.ToHalfWidth(trimmedLine.Substring(0, sepIdx)).Trim().ToLowerInvariant();
                string val = trimmedLine.Substring(sepIdx + 1).Trim();
                if (key.Length == 0 || val.Length == 0) continue;

                Apply(info, key, val);
            }
            return info;
        }

        private static string TrimQuotes(string val)
        {
            if (string.IsNullOrEmpty(val) || val.Length < 2) return val;
            if ((val[0] == '"' && val[val.Length - 1] == '"') ||
                (val[0] == '\'' && val[val.Length - 1] == '\''))
            {
                return val.Substring(1, val.Length - 2).Trim();
            }
            return val;
        }

        /// <summary>따옴표를 벗긴 값이 비어 있지 않을 때만 대상에 넣는다(빈 따옴표가 앞의 유효 값을 지우지 않게).</summary>
        private static void SetText(ref string target, string val)
        {
            string cleaned = TrimQuotes(val);
            if (!string.IsNullOrEmpty(cleaned)) target = cleaned;
        }

        private static bool Has(string key, string word) => key.IndexOf(word, StringComparison.Ordinal) >= 0;

        private static bool HasAny(string key, string word1, string word2) => Has(key, word1) || Has(key, word2);

        private static bool HasAny(string key, params string[] words)
        {
            foreach (string word in words)
            {
                if (Has(key, word)) return true;
            }
            return false;
        }

        // 원곡·자켓 크레딧은 곡의 제목·아티스트가 아니다. 같은 항목은 마지막 값을 쓰므로 뒤에 적으면 덮어썼다.
        private static readonly string[] IgnoredCreditWords = { "원곡", "original", "原曲", "자켓", "재킷", "jacket", "일러스트", "illust", "イラスト" };
        private static readonly string[] SubtitleWords = { "subtitle", "sub title", "sub_title", "부제", "副标题", "副標題", "サブタイトル" };
        // 같은 곡 폴더를 다른 커스텀 모드와 함께 쓰므로 중국어·일본어 이름표도 같은 목록으로 받는다.
        private static readonly string[] TitleWords = { "title", "제목", "曲名", "歌名", "曲目", "标题", "標題", "タイトル" };
        private static readonly string[] ArtistWords = { "아티스트", "artist", "작곡", "composer", "作曲", "曲师", "曲師", "艺术家", "藝術家", "アーティスト" };
        private static readonly string[] ChartWords = { "chart", "bms", "차트", "채보" };
        private static readonly string[] ChartAuthorWords = { "매퍼", "mapper", "채보", "charter", "제작자", "maker" };
        private static readonly string[] VideoWords = { "영상", "video", "movie" };
        private static readonly string[] VideoAuthorWords = { "제작", "author", "maker", "artist", "아티스트" };

        private static void Apply(SongInfo info, string key, string val)
        {
            if (HasAny(key, SubtitleWords))
            {
                SetText(ref info.SubTitle, val);
                return;
            }

            bool isAlbum = HasAny(key, "album", "앨범");
            if (isAlbum && HasAny(key, "artist", "아티스트"))
            {
                return; // 앨범 아티스트(Various Artists 등)는 곡 아티스트가 아니다.
            }

            if (HasAny(key, IgnoredCreditWords))
            {
                return;
            }

            bool isTitle = HasAny(key, TitleWords);
            if (isAlbum && isTitle)
            {
                SetText(ref info.Album, val); // "앨범 제목"·"album title"은 곡 제목이 아니라 앨범이다.
                return;
            }

            if (HasAny(key, ChartWords) && TrySetChartFile(info, key, val))
            {
                return;
            }

            // 예전에는 차트 경로만 따옴표를 벗겨 `제목 : "My Song"`이 따옴표째 곡 목록에 표시됐다(v1.1.34 통일).
            if (isTitle) SetText(ref info.Title, val);
            else if (IsVideoAuthorKey(key)) SetText(ref info.BgaAuthor, val);
            else if (HasAny(key, ArtistWords)) SetText(ref info.Artist, val);
            else if (isAlbum) SetText(ref info.Album, val);
            else if (HasAny(key, ChartAuthorWords)) SetText(ref info.ChartAuthor, val);
            else if (EasyKeys.Contains(key)) SetLevel(info, ref info.EasyLevel, key, val);
            else if (NormalKeys.Contains(key)) SetLevel(info, ref info.NormalLevel, key, val);
            else if (HardKeys.Contains(key)) SetLevel(info, ref info.HardLevel, key, val);
        }

        private static bool IsVideoAuthorKey(string key) =>
            HasAny(key, "bga", "pv") || (HasAny(key, VideoWords) && HasAny(key, VideoAuthorWords));

        /// <summary>차트 낱말과 난이도 낱말이 함께 있으면 그 난이도의 차트 파일 이름으로 받는다.</summary>
        private static bool TrySetChartFile(SongInfo info, string key, string val)
        {
            if (HasDifficultyKeyword(key, EasyDifficultyKeywords)) SetText(ref info.EasyChart, val);
            else if (HasDifficultyKeyword(key, NormalDifficultyKeywords)) SetText(ref info.NormalChart, val);
            else if (HasDifficultyKeyword(key, HardDifficultyKeywords)) SetText(ref info.HardChart, val);
            else return false;
            return true;
        }

        private static void SetLevel(SongInfo info, ref int? target, string key, string val)
        {
            if (TryParseLevel(val, out int level) && level <= MaxLevel) target = level;
            else info.UnreadableLevels.Add($"{key} = {val}");
        }

        /// <summary>난이도로 받아들이는 최댓값. 이보다 크면 날짜·버전 같은 다른 숫자를 잘못 읽은 것으로 본다.</summary>
        public const int MaxLevel = 99;

        /// <summary>
        /// 화면에 만들 별 이미지 수. 게임의 <c>DiffStarsCtrl.GenerateStarImages</c>는 별 하나마다 <c>Image</c> 오브젝트를 새로 만들고
        /// 곡·난이도를 바꿀 때마다 다시 부르므로 상한을 둔다(옆의 숫자는 실제 난이도 그대로 나온다).
        /// </summary>
        public static int StarImageCount(int level) => level < 0 ? 0 : level > MaxStarImages ? MaxStarImages : level;

        private const int MaxStarImages = 30;

        /// <summary>
        /// 난이도 값의 출처 순서: <c>info.txt</c> → 차트의 <c>#PLAYLEVEL</c> → 기본값(v1.1.84~).
        /// <c>#PLAYLEVEL 1</c>은 편집기들이 값을 정하지 않은 차트에 써 넣는 기본값이라 "적혀 있지 않음"으로 본다.
        /// </summary>
        public static int ResolveLevel(int? fromInfo, int? chartPlayLevel, int fallback)
        {
            if (fromInfo.HasValue) return fromInfo.Value;
            return chartPlayLevel > 1 && chartPlayLevel <= MaxLevel ? chartPlayLevel.Value : fallback;
        }

        private static readonly string[] EasyDifficultyKeywords = { "easy", "ez", "이지", "쉬움" };
        private static readonly string[] NormalDifficultyKeywords = { "normal", "nm", "노멀", "노말", "보통" };
        private static readonly string[] HardDifficultyKeywords = { "hard", "hd", "하드", "어려움" };

        /// <summary>
        /// 파일명에서 난이도 키워드 포함 여부를 판정합니다.
        /// 2글자 영문 약어(<c>ez</c>/<c>nm</c>/<c>hd</c>)는 앞뒤가 영숫자가 아닌 경우(단어/구분자 경계)만 인정하여
        /// <c>Unmei_Hard.bms</c>(nm 포함)나 <c>Freeze_Hard.bms</c>(ez 포함)의 오분류를 방지합니다.
        /// </summary>
        internal static bool HasDifficultyKeyword(string text, params string[] keywords)
        {
            if (string.IsNullOrEmpty(text) || keywords == null) return false;
            foreach (var kw in keywords)
            {
                if (string.IsNullOrEmpty(kw)) continue;
                bool requireBoundary = IsShortAsciiDifficultyToken(kw);
                int searchFrom = 0;
                while (searchFrom <= text.Length - kw.Length)
                {
                    int idx = text.IndexOf(kw, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) break;

                    if (!requireBoundary || IsWordBoundaryMatch(text, idx, kw.Length))
                    {
                        return true;
                    }
                    searchFrom = idx + 1;
                }
            }
            return false;
        }

        /// <summary>BMS 파일명(또는 스템)에서 난이도 인덱스(0=Easy, 1=Normal, 2=Hard, -1=미지정)를 판별합니다.</summary>
        internal static int DetectChartDifficultyFromFileName(string fileNameOrStem)
        {
            if (string.IsNullOrWhiteSpace(fileNameOrStem)) return -1;
            ReadOnlySpan<char> span = fileNameOrStem.AsSpan();
            int sep = span.LastIndexOfAny('\\', '/');
            ReadOnlySpan<char> fileName = sep >= 0 ? span.Slice(sep + 1) : span;
            int dot = fileName.LastIndexOf('.');
            ReadOnlySpan<char> rawStem = dot >= 0 ? fileName.Slice(0, dot) : fileName;
            string stem = TextNormalizer.Compose(rawStem.ToString());
            if (HasDifficultyKeyword(stem, EasyDifficultyKeywords)) return 0;
            if (HasDifficultyKeyword(stem, NormalDifficultyKeywords)) return 1;
            if (HasDifficultyKeyword(stem, HardDifficultyKeywords)) return 2;
            return -1;
        }

        private static bool IsShortAsciiDifficultyToken(string kw)
        {
            return string.Equals(kw, "ez", StringComparison.OrdinalIgnoreCase)
                || string.Equals(kw, "nm", StringComparison.OrdinalIgnoreCase)
                || string.Equals(kw, "hd", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsWordBoundaryMatch(string text, int startIndex, int length)
        {
            bool leftOk = startIndex == 0 || !char.IsLetterOrDigit(text[startIndex - 1]);
            int afterIndex = startIndex + length;
            bool rightOk = afterIndex >= text.Length || !char.IsLetterOrDigit(text[afterIndex]);
            return leftOk && rightOk;
        }

        /// <summary>"8", "★8", "8 (★)" 처럼 숫자 앞뒤에 기호가 붙어도 첫 정수를 읽습니다.</summary>
        internal static bool TryParseLevel(string val, out int level)
        {
            level = 0;
            if (string.IsNullOrEmpty(val)) return false;
            val = TextNormalizer.ToHalfWidth(val);
            int i = 0;
            while (i < val.Length && !char.IsDigit(val[i])) i++;
            int start = i;
            if (start > 0 && val[start - 1] == '-' && (start == 1 || char.IsWhiteSpace(val[start - 2]) || val[start - 2] == '★'))
            {
                return false;
            }
            while (i < val.Length && char.IsDigit(val[i])) i++;
            return i > start && int.TryParse(val.AsSpan(start, i - start), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out level);
        }
    }
}
