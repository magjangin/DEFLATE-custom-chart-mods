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

    /// <summary>기존 테스트가 다루지 않던 BMS 파서 경로.</summary>
    public class BmsParserEdgeCaseTests
    {
        private static BmsChart Parse(params string[] lines) => new BmsParser().Parse(string.Join("\n", lines));

        [Fact]
        public void 비활성_분기_안의_중첩_IF는_켜지지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 a.wav",
                "#RANDOM 2",
                "#IF 2",          // 무작위 값은 1로 고정 → 비활성
                "#IF 1",          // 부모가 비활성이라 값이 맞아도 비활성
                "#00116:01",
                "#ENDIF",
                "#ELSE",
                "#00111:01",      // 1이 아니므로 ELSE 분기 활성
                "#ENDIF",
                "#ENDRANDOM");

            var note = Assert.Single(chart.Notes);
            Assert.Equal("11", note.Channel);
        }

        [Fact]
        public void BGM_BGA_채널은_노트로_만들지_않는다()
        {
            // 투명 노트(3x/4x)·지뢰(Dx)도 치는 노트가 아니라 조용히 무시한다.
            var chart = Parse("#BPM 120", "#WAV01 a.wav", "#00101:01010101", "#00104:01", "#00131:01", "#001D1:01");
            Assert.Empty(chart.Notes);
            Assert.Empty(chart.Warnings);
        }

        [Fact]
        public void 게임에_레인이_없는_채널의_노트는_버리고_채널별_개수를_알린다()
        {
            var chart = Parse("#BPM 120", "#WAV01 a.wav", "#00118:01000101", "#00218:01", "#00115:0001", "#00119:0000", "#00116:01");
            Assert.Single(chart.Notes);
            string warning = Assert.Single(chart.Warnings);
            Assert.Contains("노트 5개", warning);
            Assert.Contains("15: 1개, 18: 4개", warning);
            Assert.DoesNotContain("19", warning); // 빈 줄은 세지 않는다

            // 3자리 확장 차트에서도 오브젝트 폭대로 센다.
            chart = Parse("#BPM 120", "#WAV001 a.wav", "#00118:001000001", "#00116:001");
            Assert.Contains("18: 2개", Assert.Single(chart.Warnings));
        }

        [Fact]
        public void 정의가_없는_변속과_정지_번호를_알린다()
        {
            var chart = Parse("#BPM 120", "#BPM01 240", "#00108:01020002", "#00209:ZZ", "#00316:01");
            Assert.Equal(2, chart.Warnings.Count);
            Assert.Contains(chart.Warnings, w => w.Contains("#BPM 정의가 없는 변속 2개") && w.Contains("02: 2개"));
            Assert.Contains(chart.Warnings, w => w.Contains("#STOP 정의가 없는 정지 1개") && w.Contains("ZZ"));
        }

        [Fact]
        public void BPM_헤더가_없거나_읽을_수_없으면_기본값으로_계산했다고_알린다()
        {
            Assert.Contains("#BPM이 없어 130", Assert.Single(Parse("#00116:01").Warnings));
            Assert.Contains("'빠르게'", Assert.Single(Parse("#BPM 빠르게", "#00116:01").Warnings));
            // 0틱에서 03/08 채널이 BPM을 정하면 헤더가 없어도 계산은 맞으므로 알리지 않는다.
            Assert.Empty(Parse("#00003:78", "#00116:01").Warnings);
            Assert.NotEmpty(Parse("#00103:78", "#00116:01").Warnings);
        }

        [Fact]
        public void 읽을_수_없는_마디_배율과_지원하지_않는_LNTYPE을_알린다()
        {
            var chart = Parse("#BPM 120", "#LNTYPE 2", "#00102:반", "#00202:-1", "#00302:0.5", "#00416:01");
            Assert.Contains(chart.Warnings, w => w.Contains("마디 배율 2개") && w.Contains("#00102:반") && w.Contains("#00202:-1"));
            Assert.Contains(chart.Warnings, w => w.Contains("#LNTYPE 2"));
            Assert.Equal(2, chart.Warnings.Count);
        }

        [Theory]
        [InlineData("#00101:0002", "3.000")]  // 01 채널, 1마디 중간 = 3초
        [InlineData("#00221:02", "4.000")]    // 2P 채널에 둔 BGM도 같은 기준
        [InlineData("#00001:02", null)]       // 0초면 알리지 않는다
        [InlineData("#00101:01", null)]       // BGM이 아닌 배경 키음
        public void BGM이_0초가_아닌_곳에_놓였으면_늦어지는_만큼을_알린다(string bgmLine, string seconds)
        {
            var parser = new BmsParser { BgmFileName = @"C:\hwa\곡\music.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 music.wav", bgmLine, "#00316:01"));
            Assert.Single(chart.Notes);
            if (seconds == null) Assert.Empty(chart.Warnings);
            else Assert.Contains($"BGM(music.ogg)이 {seconds}초", Assert.Single(chart.Warnings));
        }

        [Fact]
        public void 길이_0_마디는_라인바를_겹쳐_만들지_않는다()
        {
            var chart = Parse("#BPM 120", "#00102:0", "#00216:01");
            var ticks = chart.BarLines.Select(b => b.Tick).ToList();
            Assert.Equal(ticks.Distinct().Count(), ticks.Count);
            Assert.True(ticks.SequenceEqual(ticks.OrderBy(t => t)));
        }

        [Fact]
        public void 짝_없는_홀드_시작은_단타로_남는다()
        {
            var chart = Parse("#BPM 120", "#WAV01 홀드 시작.wav", "#00116:01");
            var note = Assert.Single(chart.Notes);
            Assert.False(note.IsLongNote);
            Assert.Equal(1, chart.HoldOrphanHeadCount);
        }

        [Fact]
        public void 동일_틱에_여러_BPM_변경이_있어도_순서가_결정적으로_유지된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#BPM01 140",
                "#BPM02 160",
                "#00008:01",
                "#00008:02",
                "#00116:01");
            Assert.NotEmpty(chart.BpmEvents);
            var evtsAtZero = chart.BpmEvents.Where(e => e.Tick == 0).ToList();
            Assert.True(evtsAtZero.Count >= 2);
            for (int i = 1; i < evtsAtZero.Count; i++)
            {
                Assert.True(evtsAtZero[i].OrderIndex > evtsAtZero[i - 1].OrderIndex);
            }
        }

        [Fact]
        public void 음수_틱이나_빈_BPM에서도_시간은_음수가_되지_않는다()
        {
            var chart = Parse("#BPM 120", "#00016:01");
            var parser = new BmsParser();
            var calcMethod = typeof(BmsParser).GetMethod("CalculateTimeAtTick", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(calcMethod);

            double negTickTime = (double)calcMethod.Invoke(parser, new object[] { -960.0, chart.BpmEvents });
            double emptyBpmTime = (double)calcMethod.Invoke(parser, new object[] { 1920.0, new List<BmsBpmEvent>() });
            double nullBpmTime = (double)calcMethod.Invoke(parser, new object[] { 1920.0, null });

            Assert.Equal(0.0, negTickTime);
            Assert.Equal(0.0, emptyBpmTime);
            Assert.Equal(0.0, nullBpmTime);
            Assert.True(chart.Notes.All(n => n.TimeSeconds >= 0.0));
        }

        [Theory]
        [InlineData("Unmei_Hard.bms", 2)]
        [InlineData("Freeze_Hard.bms", 2)]
        [InlineData("Track_EZ.bms", 0)]
        [InlineData("Track[NM].bms", 1)]
        [InlineData("Track (hd).bms", 2)]
        [InlineData("ez2dj_chart.bms", -1)]
        [InlineData("Freeze_ez.bms", 0)]
        public void 파일명_짧은_난이도_토큰은_단어_경계를_검사해_오분류를_막는다(string fileName, int expectedDifficulty)
        {
            Assert.Equal(expectedDifficulty, SongInfoParser.DetectChartDifficultyFromFileName(fileName));
        }

        [Fact]
        public void WAVCMD와_WAVVOL_지시어는_3자리_노트폭으로_오인하지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAVCMD 00 01 100",
                "#WAVVOL 01 80",
                "#WAV01 hihat.wav",
                "#00016:01");

            Assert.Equal(2, chart.Header.NoteValueWidth);
            Assert.False(chart.Header.WavTable.ContainsKey("CMD"));
            Assert.False(chart.Header.WavTable.ContainsKey("CM"));
            Assert.False(chart.Header.WavTable.ContainsKey("VOL"));
            var note = Assert.Single(chart.Notes);
            Assert.Equal(BmsLaneMapper.HiHat1, note.ResolvedLane);
        }

        [Fact]
        public void 동일_틱의_BPM_변경은_STOP보다_먼저_적용되어_새_BPM으로_정지시간을_계산한다()
        {
            // 120 BPM 시작. 0마디 끝(1마디 시작 3840틱 = 2.0초)에 STOP01(192 = 1마디 정지)과 BPM01(240)이 동시에 발생.
            // #00109(STOP)를 #00108(BPM)보다 먼저 적더라도 240 BPM이 먼저 적용되어 정지 시간은 240/240 = 1.0초여야 함.
            // 따라서 2마디 시작(7680틱) 노트는 2.0 + 1.0(정지) + 1.0(1마디 @ 240 BPM) = 4.0초에 발생.
            var chart = Parse(
                "#BPM 120",
                "#BPM01 240",
                "#STOP01 192",
                "#00109:01",
                "#00108:01",
                "#00116:01",
                "#00216:01");

            Assert.Single(chart.StopEvents);
            Assert.Equal(1.0, chart.StopEvents[0].DurationSeconds, 6);
            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(2.0, chart.Notes[0].TimeSeconds, 6);
            Assert.Equal(4.0, chart.Notes[1].TimeSeconds, 6);
        }

        [Fact]
        public void 동일_틱에_여러_STOP이_겹치면_노트는_가장_이른_정지직전_시간을_사용한다()
        {
            // 120 BPM (1마디 = 2.0초). 1마디 시작(2.0초)에 STOP01(96 = 1.0초)과 STOP02(48 = 0.5초)가 동시 발생.
            // 같은 틱의 노트는 첫 STOP 직전(2.0초)에 발생해야 하고, 2마디 시작 노트는 2.0 + 1.0 + 0.5 + 2.0 = 5.5초.
            var chart = Parse(
                "#BPM 120",
                "#STOP01 96",
                "#STOP02 48",
                "#00109:01",
                "#00109:02",
                "#00116:01",
                "#00216:01");

            Assert.Equal(2, chart.StopEvents.Count);
            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(2.0, chart.Notes[0].TimeSeconds, 6);
            Assert.Equal(5.5, chart.Notes[1].TimeSeconds, 6);
        }

        [Fact]
        public void 비정상적으로_큰_마디배율_XXX02는_상한으로_제한되어_행이나_OOM을_방지한다()
        {
            var chart = Parse(
                "#BPM 120",
                "#00002:1000000",
                "#00116:01");

            Assert.Contains(chart.Warnings, w => w.Contains("#00002"));
            Assert.True(chart.BarLines.Count < 1000);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(128.0, note.TimeSeconds, 6); // 64마디 × 2초(120 BPM) = 128초
        }

        [Fact]
        public void 확장_3자리_ID_차트에서_2자리_BPM_STOP_WAV_키와_기본_STOP이_패딩되어_동작한다()
        {
            // #WAV001로 noteWidth=3 감지.
            // 2자리 #WAV01, #BPM01, #STOP01 및 기본 #STOP이 공백 오염 없이 "001" 등으로 매핑되어야 함.
            var chart = Parse(
                "#BPM 60",
                "#WAV01 kick.wav",
                "#WAV001 hihat.wav",
                "#BPM01 120",
                "#STOP 96",
                "#STOP02 96",
                "#00008:001", // 0틱에서 120 BPM (1마디=2초)
                "#00009:001", // 0틱에서 기본 #STOP 96 (1.0초 정지)
                "#00109:002", // 1마디 시작(2.0+1.0=3.0초)에서 #STOP02 96 (1.0초 정지)
                "#00116:001", // 3.0초에 hihat_1 (WAV001)
                "#00211:001"); // 2마디 시작: 3.0 + 1.0 + 2.0 = 6.0초에 hihat_2

            Assert.Equal(3, chart.Header.NoteValueWidth);
            Assert.True(chart.Header.WavTable.ContainsKey("001"));
            Assert.Equal(120f, chart.Header.BpmTable["001"]);
            Assert.Equal(96.0, chart.Header.StopTable["001"]);
            Assert.Equal(96.0, chart.Header.StopTable["002"]);
            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(3.0, chart.Notes[0].TimeSeconds, 6);
            Assert.Equal(6.0, chart.Notes[1].TimeSeconds, 6);
        }

        [Fact]
        public void 키음_홀드는_같은_BMS_채널이라도_게임_레인이_다르면_페어링되지_않는다()
        {
            // 16채널(1열)에 hihat 홀드 시작(hihat_1)과 snare 홀드 끝(snare_left)이 섞여 있어도 서로 짝지어지면 안 된다.
            // 반면 26채널(2P 1열)의 hihat 홀드 끝(hihat_1)과는 같은 ResolvedLane(hihat_1)이므로 정상 페어링된다.
            var chart = Parse(
                "#BPM 120",
                "#WAV01 hihat 홀드 시작.wav",
                "#WAV02 snare 홀드 끝.wav",
                "#WAV03 hihat 홀드 끝.wav",
                "#00016:0102", // 0초 hihat_1 시작, 1초 snare_left 끝(고아 Tail → 제거)
                "#00126:03");  // 2초 hihat_1 끝 → 0초 시작과 페어링

            var note = Assert.Single(chart.Notes);
            Assert.True(note.IsLongNote);
            Assert.Equal(BmsLaneMapper.HiHat1, note.ResolvedLane);
            Assert.Equal(0.0, note.TimeSeconds, 6);
            Assert.Equal(2.0, note.LongNoteEndTimeSeconds, 6);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanTailCount);
        }

        [Fact]
        public void Tail이_Head보다_앞서는_역순_노트는_홀드로_페어링되지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 홀드 시작.wav",
                "#WAV02 홀드 끝.wav",
                "#00016:02", // 0마디에 끝
                "#00116:01"  // 1마디에 시작
            );
            // 끝은 고아로 제거, 시작은 짝을 못 찾아 단타로 강등
            var note = Assert.Single(chart.Notes);
            Assert.False(note.IsLongNote);
            Assert.Equal(1, chart.HoldOrphanHeadCount);
            Assert.Equal(1, chart.HoldOrphanTailCount);
        }

        [Fact]
        public void MemberFallbacks_목록이_비어있지_않고_확장된_키를_포함한다()
        {
            Assert.Contains("NowTrackTitle", MemberFallbacks.LoadingUi.Title);
            Assert.Contains("NowTrackAuthor", MemberFallbacks.LoadingUi.Author);
            Assert.Contains("NowTrackLabel", MemberFallbacks.LoadingUi.Label);
            Assert.Contains("NowTrackPVAuthor", MemberFallbacks.LoadingUi.PvAuthor);
            Assert.Contains("NowTrackScore", MemberFallbacks.LoadingUi.Score);
            Assert.Contains("NowTrackDifficulty", MemberFallbacks.LoadingUi.Difficulty);
            Assert.Contains("NowTrackCover", MemberFallbacks.LoadingUi.Cover);
            Assert.Contains("NowTrackCover_bg", MemberFallbacks.LoadingUi.CoverBg);

            Assert.Contains("m_trackID", MemberFallbacks.TrackBlock.UniqueId);
            Assert.Contains("m_nowTrackTitle", MemberFallbacks.GameData.Title);
            Assert.Contains("nowDifficulty", MemberFallbacks.GameData.Difficulty);
            Assert.Contains("targetKorePath", MemberFallbacks.GameData.TargetKorePath);
            Assert.Contains("myDifficulty", MemberFallbacks.DiffCtrl.MyDifficulty);
            Assert.Contains("starsCtrl", MemberFallbacks.DiffCtrl.StarsCtrl);
        }

        [Fact]
        public void MemberFallbacks_전체_후보_배열에_빈배열_공백_완전중복이_없다()
        {
            var nestedTypes = typeof(MemberFallbacks).GetNestedTypes(BindingFlags.Public);
            Assert.NotEmpty(nestedTypes);

            foreach (var nested in nestedTypes)
            {
                var fields = nested.GetFields(BindingFlags.Public | BindingFlags.Static);
                Assert.NotEmpty(fields);

                foreach (var field in fields)
                {
                    if (field.FieldType != typeof(string[])) continue;
                    var candidates = (string[])field.GetValue(null);
                    Assert.NotNull(candidates);
                    Assert.NotEmpty(candidates);

                    var seen = new HashSet<string>(System.StringComparer.Ordinal);
                    foreach (var item in candidates)
                    {
                        Assert.False(string.IsNullOrWhiteSpace(item), $"{nested.Name}.{field.Name} contains null/whitespace");
                        Assert.True(seen.Add(item), $"{nested.Name}.{field.Name} contains duplicate '{item}'");
                    }
                }
            }
        }

        [Fact]
        public void 마지막_줄에_줄바꿈이_없어도_읽는다()
        {
            var chart = new BmsParser().Parse("#BPM 120\r\n#WAV01 a.wav\r\n#00016:01");
            Assert.Single(chart.Notes);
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
                File.Delete(path);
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
                File.Delete(path);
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
                File.Delete(path);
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
    }
}
