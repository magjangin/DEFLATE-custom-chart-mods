using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    /// <summary>info.txt 키 판정 (SongInfoParser, v1.1.6에서 CustomSongEntry에서 분리).</summary>
    public class SongInfoParserTests
    {
        private static SongInfo Parse(params string[] lines) => SongInfoParser.Parse(lines);

        [Fact]
        public void 읽지_못한_난이도는_값을_바꾸지_않고_줄을_알려_준다()
        {
            var info = Parse("easy = 3", "easy = 없음", "normal = 2026ver", "hard = ★99", "nm = 99999999999");
            Assert.Equal(3, info.EasyLevel);
            Assert.Null(info.NormalLevel);
            Assert.Equal(99, info.HardLevel);
            Assert.Equal(new[] { "easy = 없음", "normal = 2026ver", "nm = 99999999999" }, info.UnreadableLevels);
        }

        [Theory]
        [InlineData(5, 12, 5)]     // info.txt가 우선
        [InlineData(0, 12, 0)]
        [InlineData(null, 12, 12)] // 없으면 차트의 #PLAYLEVEL
        [InlineData(null, 1, 8)]   // 1은 편집기 기본값이라 "안 적음"으로 본다
        [InlineData(null, 0, 8)]
        [InlineData(null, 2026, 8)]
        [InlineData(null, null, 8)]
        public void 난이도는_info_txt_차트_기본값_순으로_정한다(int? fromInfo, int? playLevel, int expected)
        {
            Assert.Equal(expected, SongInfoParser.ResolveLevel(fromInfo, playLevel, 8));
        }

        [Fact]
        public void 별_이미지_수에는_상한이_있다()
        {
            Assert.Equal(new[] { 0, 0, 12, 30, 30 }, new[] { -1, 0, 12, 30, 99 }.Select(SongInfoParser.StarImageCount));
        }

        [Fact]
        public void 실제_배포_곡의_info_txt를_읽는다()
        {
            // hwa/どりーむもーど/info.txt 그대로 ("난이도 : easy, normal, hard"는 알 수 없는 키라 무시)
            var info = Parse("곡 제목 : どりーむもーど", "아티스트 : 화영왕", "난이도 : easy, normal, hard", "easy = 8", "normal = 8", "hard = 8");
            Assert.Equal("どりーむもーど", info.Title);
            Assert.Equal("화영왕", info.Artist);
            Assert.Equal(8, info.EasyLevel);
            Assert.Equal(8, info.NormalLevel);
            Assert.Equal(8, info.HardLevel);
            Assert.Null(info.Album);
        }

        [Fact]
        public void subtitle은_제목을_덮어쓰지_않는다()
        {
            var info = Parse("title: Main", "subtitle: [Another]");
            Assert.Equal("Main", info.Title);
            Assert.Equal("[Another]", info.SubTitle);

            info = Parse("제목: 본제", "부제: 부제목");
            Assert.Equal("본제", info.Title);
        }

        [Theory]
        [InlineData("원곡 아티스트")]
        [InlineData("Original Artist")]
        [InlineData("자켓 아티스트")]
        [InlineData("Jacket Artist")]
        [InlineData("원곡 제목")]
        [InlineData("Original Title")]
        [InlineData("Album Title")]
        [InlineData("앨범 제목")]
        public void 다른_작품의_크레딧은_곡_제목과_아티스트를_덮어쓰지_않는다(string otherKey)
        {
            var info = Parse("title : A", "artist : B", otherKey + " : C");
            Assert.Equal("A", info.Title);
            Assert.Equal("B", info.Artist);
        }

        [Fact]
        public void 앨범_아티스트는_곡_아티스트와_앨범을_덮어쓰지_않는다()
        {
            var info = Parse("artist: Composer", "album: Vol.1", "album artist: Various Artists", "앨범 아티스트: 여러 아티스트");
            Assert.Equal("Composer", info.Artist);
            Assert.Equal("Vol.1", info.Album);
        }

        [Fact]
        public void BGA_제작자와_채보_제작자를_구분한다()
        {
            Assert.Equal("영상팀", Parse("BGA 아티스트 : 영상팀").BgaAuthor);
            Assert.Null(Parse("BGA 아티스트 : 영상팀").Artist);
            Assert.Equal("영상팀", Parse("영상 제작자 = 영상팀").BgaAuthor);
            Assert.Equal("PV팀", Parse("PV: PV팀").BgaAuthor);

            var info = Parse("채보 제작자: 매퍼", "mapper: m2");
            Assert.Equal("m2", info.ChartAuthor); // 같은 항목은 마지막 값
            Assert.Null(info.BgaAuthor);
            Assert.Equal("작곡가", Parse("작곡: 작곡가").Artist);
        }

        [Fact]
        public void BOM_등호_빈값_값_안의_콜론을_처리한다()
        {
            var info = Parse("\uFEFFtitle = A: B", "artist :", "album = ", "no separator line");
            Assert.Equal("A: B", info.Title);
            Assert.Null(info.Artist);
            Assert.Null(info.Album);
        }

        [Theory]
        [InlineData("9", 9)]
        [InlineData("★12", 12)]
        [InlineData(" 7 (hard)", 7)]
        public void 난이도_숫자는_기호가_붙어도_읽는다(string value, int expected)
        {
            Assert.True(SongInfoParser.TryParseLevel(value, out int level));
            Assert.Equal(expected, level);
            Assert.Equal(expected, Parse("hd: " + value).HardLevel);
        }

        [Fact]
        public void 난이도가_숫자가_아니면_무시한다()
        {
            Assert.False(SongInfoParser.TryParseLevel("어려움", out _));
            Assert.Null(Parse("ez: 쉬움").EasyLevel);
            Assert.Equal(3, Parse("이지: 3", "노말: 5").EasyLevel);
        }

        [Theory]
        [InlineData("-5")]
        [InlineData(" -12")]
        [InlineData("★-3")]
        public void 음수_난이도는_양수로_오인하지_않고_거부한다(string value)
        {
            Assert.False(SongInfoParser.TryParseLevel(value, out _));
            var info = Parse("hard = " + value);
            Assert.Null(info.HardLevel);
            Assert.Single(info.UnreadableLevels);
        }

        [Fact]
        public void 난이도별_차트_파일명_지정을_파싱한다()
        {
            var info = Parse(
                "chart_easy : easy.bms",
                "chart_normal = normal.bme",
                "chart_hard : hard.bml",
                "이지 차트 : ez.bms",
                "하드 채보 : hd.bms");

            Assert.Equal("ez.bms", info.EasyChart);
            Assert.Equal("normal.bme", info.NormalChart);
            Assert.Equal("hd.bms", info.HardChart);
        }

        [Fact]
        public void info_txt의_주석_줄은_메타데이터를_덮어쓰지_않는다()
        {
            var info = Parse(
                "# 제목 : 주석 제목",
                "// artist : 주석 아티스트",
                "제목 : 실제 제목",
                "artist : 실제 아티스트",
                "  # title : 뒤늦은 주석");

            Assert.Equal("실제 제목", info.Title);
            Assert.Equal("실제 아티스트", info.Artist);
        }

        [Fact]
        public void 차트_경로_키의_짧은_토큰은_단어_경계를_검사해_오분류를_막는다()
        {
            var info = Parse(
                "chart_unmei : unmei.bms",
                "chart_freeze : freeze.bms",
                "chart_ez : ok_ez.bms");

            Assert.Equal("ok_ez.bms", info.EasyChart);
            Assert.Null(info.NormalChart);
            Assert.Null(info.HardChart);
        }

        [Fact]
        public void 차트_파일명_경로의_양끝_따옴표가_자동으로_정제된다()
        {
            var info = Parse(
                "chart_easy = \"charts/ez.bms\"",
                "chart_normal : 'nm.bme'",
                "chart_hard = \"  hd.bml  \"");

            Assert.Equal("charts/ez.bms", info.EasyChart);
            Assert.Equal("nm.bme", info.NormalChart);
            Assert.Equal("hd.bml", info.HardChart);
        }

        [Fact]
        public void 빈_따옴표_차트_경로는_기존_경로를_덮어쓰지_않는다()
        {
            var info = Parse(
                "chart_easy = \"ez.bms\"",
                "chart_easy = \"\"",
                "chart_normal = '   '");

            Assert.Equal("ez.bms", info.EasyChart);
            Assert.Null(info.NormalChart);
        }

        [Fact]
        public void 제목_아티스트_등_문자열_값도_양끝_따옴표를_벗긴다()
        {
            // v1.1.33까지는 차트 경로만 벗겨 `제목 : "My Song"`이 따옴표째 곡 목록에 표시됐다.
            var info = Parse(
                "title = \"My Song\"",
                "subtitle : 'Remix'",
                "artist = \"  화영왕  \"",
                "album : 'Vol.1'",
                "BGA 아티스트 = \"영상팀\"",
                "mapper : \"m2\"");

            Assert.Equal("My Song", info.Title);
            Assert.Equal("Remix", info.SubTitle);
            Assert.Equal("화영왕", info.Artist);
            Assert.Equal("Vol.1", info.Album);
            Assert.Equal("영상팀", info.BgaAuthor);
            Assert.Equal("m2", info.ChartAuthor);
        }

        [Fact]
        public void 빈_따옴표_문자열_값은_앞의_값을_지우지_않고_짝없는_따옴표는_유지한다()
        {
            var info = Parse("title = 본제", "title = \"\"", "artist = \"A", "album = 'B\"");

            Assert.Equal("본제", info.Title);
            Assert.Equal("\"A", info.Artist);
            Assert.Equal("'B\"", info.Album);
        }
    }

    [Collection("TextDecoder")]
    public class TextDecoderFileTests
    {
        static TextDecoderFileTests()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
        [Fact]
        public void UTF16_BOM을_읽는다()
        {
            var bytes = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes("#TITLE 곡")).ToArray();
            Assert.Equal("#TITLE 곡", TextDecoder.Decode(bytes, TextDecoder.Preference.Chart));
        }

        [Fact]
        public void ReadAllLines는_CRLF를_자르고_끝_빈_줄을_버린다()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, "a=1\r\nb=2\r\n", new UTF8Encoding(false));
                Assert.Equal(new[] { "a=1", "b=2" }, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        /// <summary>편집기가 쓰기로 열어 둔 곡 파일은 읽고, 설정 파일은 일부러 실패해 이전 값을 지킨다.</summary>
        [Fact]
        public void 다른_프로그램이_열어_둔_곡_파일은_읽고_설정_파일은_미룬다()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, "a=1\nb=2\n", new UTF8Encoding(false));
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                {
                    Assert.Equal("a=1\nb=2\n", TextDecoder.ReadAllText(path, TextDecoder.Preference.Chart, out _));
                    Assert.Equal(new[] { "a=1", "b=2" }, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
                    Assert.Equal(8, TextDecoder.ReadAllBytesShared(path).Length);
                    if (OperatingSystem.IsWindows()) // 리눅스(CI)에는 여는 쪽을 막는 잠금이 없다
                        Assert.Throws<IOException>(() => TextDecoder.ReadSettingsLines(path));
                }
                Assert.Equal(new[] { "a=1", "b=2" }, TextDecoder.ReadSettingsLines(path));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void ReadAllLines는_CR_단독_줄바꿈도_분리한다()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, "a=1\rb=2\r", new UTF8Encoding(false));
                Assert.Equal(new[] { "a=1", "b=2" }, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void UTF32_LE_BOM을_UTF16으로_오판하지_않고_읽는다()
        {
            var payload = Encoding.UTF32.GetBytes("#TITLE 테스트");
            var bytes = new byte[] { 0xFF, 0xFE, 0x00, 0x00 }.Concat(payload).ToArray();
            Assert.Equal("#TITLE 테스트", TextDecoder.Decode(bytes, TextDecoder.Preference.Chart));
            Assert.Equal("utf-32le (BOM)", TextDecoder.LastEncodingName);
        }

        [Fact]
        public void UTF32_BE_BOM과_스레드_안전_ReadAllText_오버로드가_정상_동작한다()
        {
            var utf32Be = new UTF32Encoding(true, false);
            var bytes = new byte[] { 0x00, 0x00, 0xFE, 0xFF }.Concat(utf32Be.GetBytes("#TITLE 테스트")).ToArray();
            Assert.Equal("#TITLE 테스트", TextDecoder.Decode(bytes, TextDecoder.Preference.Chart, out string beEnc));
            Assert.Equal("utf-32be (BOM)", beEnc);

            string path = Path.GetTempFileName();
            try
            {
                string prevLast = TextDecoder.LastEncodingName;
                byte[] sjis = Encoding.GetEncoding(932).GetBytes("#TITLE 曲名");
                File.WriteAllBytes(path, sjis);
                string decoded = TextDecoder.ReadAllText(path, TextDecoder.Preference.Chart, out string encName);
                Assert.Equal("#TITLE 曲名", decoded);
                Assert.Equal("shift_jis", encName);
                Assert.Equal(prevLast, TextDecoder.LastEncodingName);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }

    public class SongAssetRulesTests
    {
        [Theory]
        [InlineData("cover.png", 2)]
        [InlineData("song_jacket.jpg", 2)]
        [InlineData("자켓.jpeg", 2)]
        [InlineData("bg01.png", 1)]
        [InlineData("photo.jpg", 0)]
        [InlineData(@"C:\cover_dir\photo.jpg", 0)]
        [InlineData("readme.txt", 0)]
        public void CoverRank는_키워드와_확장자_우선순위를_정확히_매긴다(string fileName, int expected)
        {
            Assert.Equal(expected, SongAssetRules.CoverRank(fileName));
        }

        [Theory]
        [InlineData("pv_main.mp4", 2)]
        [InlineData("bga.webm", 2)]
        [InlineData("영상.mov", 2)]
        [InlineData("clip.m4v", 1)]
        [InlineData(@"C:\pv_folder\clip.m4v", 1)]
        [InlineData("music.ogg", 0)]
        public void BgaRank는_지원_비디오_확장자와_키워드_가중치를_정확히_판별한다(string fileName, int expected)
        {
            Assert.Equal(expected, SongAssetRules.BgaRank(fileName));
        }

        [Theory]
        [InlineData(".ogg", SongAssetRules.AudioFormat.OggVorbis)]
        [InlineData(".OGG", SongAssetRules.AudioFormat.OggVorbis)]
        [InlineData(".wav", SongAssetRules.AudioFormat.Wav)]
        [InlineData(".Mp3", SongAssetRules.AudioFormat.Mpeg)]
        [InlineData(".flac", SongAssetRules.AudioFormat.Unsupported)]
        [InlineData(".oga", SongAssetRules.AudioFormat.Unsupported)]
        [InlineData(".aiff", SongAssetRules.AudioFormat.Unsupported)]
        [InlineData("", SongAssetRules.AudioFormat.Unsupported)]
        [InlineData(null, SongAssetRules.AudioFormat.Unsupported)]
        public void 음원_확장자_표는_선별과_로드_판정의_단일_출처다(string ext, SongAssetRules.AudioFormat expected)
        {
            Assert.Equal(expected, SongAssetRules.GetAudioFormat(ext));
            // 선별 규칙이 받는 확장자 = 로드 시 형식이 정해지는 확장자 (예전엔 로더만 .oga/.aif/.aiff를 알았다)
            Assert.Equal(expected != SongAssetRules.AudioFormat.Unsupported, SongAssetRules.IsSupportedAudioExtension(ext));
            Assert.Equal(expected == SongAssetRules.AudioFormat.OggVorbis, SongAssetRules.IsOggExtension(ext));
        }

        [Fact]
        public void HasBgmKeyword와_IsBetterBgmCandidate는_ogg_키워드_용량_우선순위를_지킨다()
        {
            Assert.True(SongAssetRules.HasBgmKeyword("main_bgm"));
            Assert.False(SongAssetRules.HasBgmKeyword("hihat_1"));

            Assert.True(SongAssetRules.IsBetterBgmCandidate(false, false, false, -1, false, false, 100));
            Assert.True(SongAssetRules.IsBetterBgmCandidate(true, false, true, 99999, true, false, 100));
            Assert.False(SongAssetRules.IsBetterBgmCandidate(true, true, false, 100, false, true, 99999));
            Assert.True(SongAssetRules.IsBetterBgmCandidate(true, true, false, 100, true, true, 100));
            Assert.True(SongAssetRules.IsBetterBgmCandidate(true, true, true, 100, true, true, 200));
        }

        [Theory]
        [InlineData(@"C:\hwa\MySong\._cover.png", true)]
        [InlineData("hwa/MySong/._song.bms", true)]
        [InlineData(".DS_Store", true)]
        [InlineData("", true)]
        [InlineData(@"C:\hwa\MySong\cover.png", false)]
        [InlineData("hwa/MySong/song_hard.bms", false)]
        [InlineData("_intro.ogg", false)]
        public void IsIgnoredFileName은_macOS_AppleDouble과_DS_Store만_제외한다(string path, bool expected)
        {
            Assert.Equal(expected, SongAssetRules.IsIgnoredFileName(path));
        }

        [Theory]
        [InlineData(@"C:\hwa\__MACOSX", true)]
        [InlineData(@"C:\hwa\__macosx\", true)]
        [InlineData("hwa/.git", true)]
        [InlineData(@"D:\$RECYCLE.BIN", true)]
        [InlineData("System Volume Information", true)]
        [InlineData(@"C:\hwa\My Album", false)]
        [InlineData("hwa/Album/__intro", false)]
        public void IsIgnoredDirectoryName은_시스템_숨김_폴더만_건너뛴다(string path, bool expected)
        {
            Assert.Equal(expected, SongAssetRules.IsIgnoredDirectoryName(path));
        }

        [Fact]
        public void GetDirectoryName은_끝_구분자와_관계없이_마지막_폴더명을_반환한다()
        {
            Assert.Equal(string.Empty, SongAssetRules.GetDirectoryName(null));
            Assert.Equal("MySong", SongAssetRules.GetDirectoryName(@"C:\hwa\Album\MySong\"));
            Assert.Equal("MySong", SongAssetRules.GetDirectoryName(@"C:\hwa\Album\MySong"));
            // 플랫폼 무관: CI(Linux)에서도 \ 와 / 를 모두 구분자로 본다
            Assert.Equal("MySong", SongAssetRules.GetDirectoryName("hwa/Album/MySong/"));
            Assert.Equal("MySong", SongAssetRules.GetDirectoryName(@"hwa/Album\MySong"));
            Assert.Equal("MySong", SongAssetRules.GetDirectoryName("MySong"));
        }

        [Fact]
        public void BuildFileUri는_특수문자를_안전하게_퍼센트_인코딩한다()
        {
            string uri = SongAssetRules.BuildFileUri(@"C:\songs\track #1% test.ogg");
            Assert.StartsWith("file:///", uri);
            Assert.Contains("%23", uri);
            Assert.Contains("%25", uri);
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri(string.Empty));
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri("   "));
        }

        [Theory]
        [InlineData(@"H:\hwa\a%41b\music.ogg", "file:///H:/hwa/a%2541b/music.ogg")]
        [InlineData(@"H:\hwa\곡 #1\100%?.ogg", "file:///H:/hwa/%EA%B3%A1%20%231/100%25%3F.ogg")]
        [InlineData(@"\\server\share\a%41b\bga.mp4", "file://server/share/a%2541b/bga.mp4")]
        [InlineData(@"\\?\H:\hwa\song\music.ogg", "file:///H:/hwa/song/music.ogg")]
        [InlineData(@"\\?\UNC\server\share\song\bga.mp4", "file://server/share/song/bga.mp4")]
        public void BuildFileUri는_경로의_퍼센트_조각을_풀지_않는다(string path, string expected)
        {
            Assert.Equal(expected, SongAssetRules.BuildFileUri(path));
        }

        [Fact]
        public void BuildFileUri는_구분자만_있는_빈_경로를_거부한다()
        {
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri("//"));
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri("///"));
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri(@"\\"));
        }

        [Fact]
        public void SongInfoParser_TryParseLevel은_null과_빈문자열을_안전하게_거부한다()
        {
            Assert.False(SongInfoParser.TryParseLevel(null, out int lv1));
            Assert.Equal(0, lv1);
            Assert.False(SongInfoParser.TryParseLevel("", out int lv2));
            Assert.True(SongInfoParser.TryParseLevel("★12 (Hard)", out int lv3));
            Assert.Equal(12, lv3);

            var info = SongInfoParser.Parse(new[] { "sub_title : [Another]" });
            Assert.Equal("[Another]", info.SubTitle);
        }

        [Theory]
        [InlineData("曲名", "作曲")]
        [InlineData("歌名", "曲师")]
        [InlineData("标题", "艺术家")]
        [InlineData("標題", "藝術家")]
        [InlineData("タイトル", "アーティスト")]
        public void 중국어와_일본어_이름표도_제목과_아티스트로_읽는다(string titleKey, string artistKey)
        {
            var info = SongInfoParser.Parse(new[] { titleKey + " : A", artistKey + "：B" });
            Assert.Equal("A", info.Title);
            Assert.Equal("B", info.Artist);
        }

        [Theory]
        [InlineData("副标题")]
        [InlineData("副標題")]
        [InlineData("サブタイトル")]
        [InlineData("原曲名")]
        public void 중국어와_일본어_부제와_원곡은_제목을_덮어쓰지_않는다(string otherKey)
        {
            Assert.Equal("A", SongInfoParser.Parse(new[] { "曲名 : A", otherKey + " : C" }).Title);
        }

        [Fact]
        public void 차트_파일명_난이도_판별은_백슬래시_디렉터리명을_무시한다()
        {
            Assert.Equal(2, SongInfoParser.DetectChartDifficultyFromFileName(@"C:\easy_pack\song_hard.bms"));
            Assert.Equal(1, SongInfoParser.DetectChartDifficultyFromFileName("hard_dir/track_nm.bme"));
            Assert.Equal(-1, SongInfoParser.DetectChartDifficultyFromFileName(@"C:\hard_dir\chart.bms"));
        }

        [Fact]
        public void SongInfoParser_영상_제작자_키는_제작_단어가_있을_때만_BgaAuthor로_인식한다()
        {
            var info = SongInfoParser.Parse(new[]
            {
                "video : bg.mp4",
                "movie : intro.mp4",
                "artist : RealArtist",
                "video_artist : VideoMaker"
            });
            Assert.Equal("RealArtist", info.Artist);
            Assert.Equal("VideoMaker", info.BgaAuthor);

            var ko = SongInfoParser.Parse(new[] { "영상 제작 : 코더" });
            Assert.Equal("코더", ko.BgaAuthor);
        }

        [Fact]
        public void SteamManifestParser_UTF8_BOM으로_시작하는_첫줄_키를_정확히_읽는다()
        {
            Assert.Equal("27472588", SteamManifestParser.ReadAcfValue("\uFEFF\"buildid\"\t\t\"27472588\"\n", "buildid"));
            Assert.Equal("4", SteamManifestParser.ReadAcfValue("\uFEFF\"StateFlags\" \"4\"\r\n\"buildid\" \"1\"", "StateFlags"));
            Assert.Null(SteamManifestParser.ReadAcfValue("\uFEFF", "buildid"));
        }

        [Fact]
        public void ModConfigParser_BuildConfigLines_왕복과_충돌_및_읽기불가_경고를_정확히_기록한다()
        {
            var values = new ModConfigParser.ConfigValues { AutoPlay = true, LogLevel = 1, NoteSwaySpeed = 1.25f };
            var built = ModConfigParser.BuildConfigLines(values);
            var roundTrip = ModConfigParser.ParseLines(built);
            Assert.Empty(roundTrip.UnknownKeys);
            Assert.Empty(roundTrip.InvalidValues);
            Assert.Empty(roundTrip.UnreadableLines);
            Assert.Empty(roundTrip.ConflictingKeys);
            Assert.True(roundTrip.Values.AutoPlay);
            Assert.Equal(1, roundTrip.Values.LogLevel);
            Assert.Equal(1.25f, roundTrip.Values.NoteSwaySpeed, 3);

            var messy = ModConfigParser.ParseLines(new[] { "AutoPlay 1", "LogLevel=0", "LogLevel=9" });
            Assert.Single(messy.UnreadableLines);
            Assert.Equal(new[] { ("LogLevel", "9") }, messy.ConflictingKeys);
            Assert.Equal(new[] { ("LogLevel", "9", "2") }, messy.AdjustedValues);
            Assert.Equal(2, messy.Values.LogLevel);
        }

        [Fact]
        public void SongInfoParser_ResolveLevel은_기본값1과_상한초과_및_음수를_올바르게_폴백한다()
        {
            Assert.Equal(12, SongInfoParser.ResolveLevel(12, 5, 8));
            Assert.Equal(10, SongInfoParser.ResolveLevel(null, 10, 8));
            Assert.Equal(8, SongInfoParser.ResolveLevel(null, 1, 8));
            Assert.Equal(8, SongInfoParser.ResolveLevel(null, SongInfoParser.MaxLevel + 1, 8));
            Assert.Equal(8, SongInfoParser.ResolveLevel(null, -3, 8));
        }
    }
}
