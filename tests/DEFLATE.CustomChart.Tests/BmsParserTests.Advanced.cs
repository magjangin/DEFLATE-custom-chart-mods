using System.Linq;
using System.Reflection;
using DEFLATE_custom_chart.Core.Bms;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public partial class BmsParserTests
    {
        [Fact]
        public void 동일_틱_5x_LN_노트는_잘못_페어링되지_않고_단타로_정리된다()
        {
            // 같은 마디 같은 틱에 51 채널이 두 번 겹쳐 나와도 길이 0 롱노트로 HoldPairedCount가 오르지 않아야 함
            var chart = Parse(
                "#BPM 120",
                "#00051:01",
                "#00051:01");

            var note = Assert.Single(chart.Notes);
            Assert.False(note.IsLongNote);
            Assert.Equal(0, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanHeadCount);
        }

        [Fact]
        public void LNOBJ는_이미_롱노트인_선행_노트를_덮어쓰지_않고_고아_Tail로_제거된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#LNOBJ ZZ",
                "#00016:01ZZZZ"); // 01~첫 ZZ가 롱노트가 된 뒤 두 번째 ZZ는 고아 Tail이어야 함

            var note = Assert.Single(chart.Notes);
            Assert.True(note.IsLongNote);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanTailCount);
        }

        [Fact]
        public void 무키음_차트에서도_3자리_BPM_STOP_정의가_있으면_3자리_노트폭으로_감지한다()
        {
            var chart = Parse(
                "#BPM 60",
                "#BPM001 120",
                "#STOP002 96",
                "#00008:001",
                "#00009:002",
                "#00116:001");

            Assert.Equal(3, chart.Header.NoteValueWidth);
            Assert.Equal(120f, chart.Header.BpmTable["001"]);
            Assert.Equal(96.0, chart.Header.StopTable["002"]);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(3.0, note.TimeSeconds, 6);
        }

        [Fact]
        public void 닫히지_않은_IF_분기는_경고를_기록한다()
        {
            var chart = Parse(
                "#BPM 120",
                "#RANDOM 2",
                "#IF 1",
                "#00016:01");

            Assert.Single(chart.Notes);
            Assert.Contains(chart.Warnings, w => w.Contains("닫히지 않은 #IF 분기"));
        }

        [Fact]
        public void PLAYLEVEL_PLAYER_LNTYPE_헤더는_공백과_무관하게_정수로_파싱된다()
        {
            var chart = Parse(
                "#PLAYER   1",
                "#PLAYLEVEL  12 ",
                "#LNTYPE\t1",
                "#BPM 120",
                "#00016:01");

            Assert.Equal(1, chart.Header.Player);
            Assert.Equal(12, chart.Header.PlayLevel);
            Assert.Equal(1, chart.Header.LnType);
        }

        [Fact]
        public void DescribeLaneDistribution은_하이햇_킥스네어_드롭_집계를_정확히_형식화한다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 hihat.wav",
                "#WAV02 kick.wav",
                "#WAV03 snare.wav",
                "#00016:0103", // hihat_1(1), snare_left(1)
                "#00011:0102", // hihat_2(1), kick_left(1)
                "#00012:0202", // kick_right(2)
                "#00013:0103", // hihat_4(1), snare_right(1)
                "#00014:01");  // drop(1)

            Assert.Equal(
                "하이햇 1/1/0/1 · 킥·스네어 1/1/2/1(1~4열) · 드롭 1",
                chart.DescribeLaneDistribution());
        }

        [Fact]
        public void GetNotesForLane은_null_빈문자열_대소문자무시와_지연_인덱싱을_안전하게_처리한다()
        {
            var chart = new BmsChart();
            chart.Notes.Add(new BmsNote
            {
                Channel = "16",
                ResolvedLane = BmsLaneMapper.HiHat1,
                SamplePosition = 1000
            });

            Assert.Empty(chart.GetNotesForLane(null));
            Assert.Empty(chart.GetNotesForLane(string.Empty));
            Assert.Empty(chart.GetNotesForLane("unknown_lane"));

            var upper = chart.GetNotesForLane("HIHAT_1");
            var lower = chart.GetNotesForLane(BmsLaneMapper.HiHat1);
            var single = Assert.Single(upper);
            Assert.Equal(1000, single.SamplePosition);
            Assert.Equal(upper.Count, lower.Count);
        }

        [Fact]
        public void 동일_틱_BPM과_STOP_공존_시_부동소수점_오차가_있어도_PreStopTimeSeconds를_반환한다()
        {
            var chart = Parse(
                "#BPM 120",
                "#BPM01 240",
                "#STOP01 192",
                "#00108:01",
                "#00109:01",
                "#00116:01");

            var calcMethod = typeof(BmsParser).GetMethod("CalculateTimeAtTick", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(calcMethod);
            var parser = new BmsParser();

            // 1마디 시작(3840틱 = 2.0초) 직전 미세 오차(-1e-9)로 조회해도 BPM 이벤트만 보고 멈추지 않고 STOP 직전 시간(2.0초)을 반환해야 함
            double tMinus = (double)calcMethod.Invoke(parser, new object[] { 3840.0 - 1e-9, chart.BpmEvents });
            double tExact = (double)calcMethod.Invoke(parser, new object[] { 3840.0, chart.BpmEvents });
            Assert.Equal(2.0, tMinus, 6);
            Assert.Equal(2.0, tExact, 6);
        }

        [Fact]
        public void 비유한_및_음수_TOTAL_헤더는_무시된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#TOTAL 250",
                "#TOTAL Infinity",
                "#TOTAL NaN",
                "#TOTAL -10",
                "#00016:01");

            Assert.Equal(250f, chart.Header.Total);
        }

        [Fact]
        public void 키음_홀드_사전_분류_시_일반_노트의_KeysoundFile도_유지되고_홀드가_정상_매칭된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 hihat_tap.wav",
                "#WAV02 홀드 시작.wav",
                "#WAV03 홀드 끝.wav",
                "#00016:010203");

            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal("hihat_tap.wav", chart.Notes[0].KeysoundFile);
            Assert.False(chart.Notes[0].IsLongNote);
            Assert.Equal("홀드 시작.wav", chart.Notes[1].KeysoundFile);
            Assert.True(chart.Notes[1].IsLongNote);
            Assert.Equal(1, chart.HoldPairedCount);
        }

        [Fact]
        public void 소수점_콤마_BPM은_천단위_구분자로_오해석하지_않는다()
        {
            // 예전 NumberStyles.Any는 "145,5"를 1455로 읽어 차트가 10배 빨라졌다(v1.1.29 수정).
            var chart = Parse(
                "#BPM 145,5",
                "#BPM01 150,25",
                "#STOP01 96,5",
                "#TOTAL 300,5");

            Assert.Equal(145.5f, chart.Header.InitialBpm);
            Assert.Equal(150.25f, chart.Header.BpmTable["01"]);
            Assert.Equal(96.5, chart.Header.StopTable["01"]);
            Assert.Equal(300.5f, chart.Header.Total);
        }

        [Fact]
        public void 소수점_콤마_마디배율을_반영한다()
        {
            // 0마디 길이 0.75 → 120 BPM에서 3박 = 1.5초 뒤에 1마디 첫 노트
            var chart = Parse("#BPM 120", "#00002:0,75", "#00116:01");
            var note = Assert.Single(chart.Notes);
            Assert.Equal(1.5, note.TimeSeconds, 6);
        }

        [Theory]
        [InlineData("150", 150.0)]
        [InlineData("  +150.5  ", 150.5)]
        [InlineData("\"180\"", 180.0)]
        [InlineData("1.2e2", 120.0)]
        [InlineData("145,5", 145.5)]
        public void TryParseBmsDouble은_부동소수점과_소수점_콤마만_받는다(string text, double expected)
        {
            Assert.True(BmsParser.TryParseBmsDouble(text, out double value));
            Assert.Equal(expected, value, 6);
        }

        [Theory]
        [InlineData("1,000,000")]
        [InlineData("1,234.5")]
        [InlineData("$150")]
        [InlineData("(150)")]
        [InlineData("150 BPM")]
        [InlineData("Infinity")]
        [InlineData("NaN")]
        [InlineData("")]
        [InlineData(null)]
        public void TryParseBmsDouble은_구분자_통화_괄호_비유한값을_거부한다(string text)
        {
            Assert.False(BmsParser.TryParseBmsDouble(text, out double value));
            Assert.Equal(0.0, value);
        }

        [Fact]
        public void TryParseBmsFloat은_float_범위를_넘으면_실패한다()
        {
            Assert.False(BmsParser.TryParseBmsFloat("1e300", out float overflow));
            Assert.Equal(0f, overflow);
            Assert.True(BmsParser.TryParseBmsFloat("0,5", out float half));
            Assert.Equal(0.5f, half);
        }

        [Fact]
        public void 같은_자리에서_03과_08이_다른_BPM을_정하면_줄_순서와_상관없이_08을_쓴다()
        {
            // 1마디 시작(2초)에 03=60 BPM, 08=240 BPM → 2마디 시작은 2 + 1 = 3초.
            var a = Parse("#BPM 120", "#BPM01 240", "#00103:3C", "#00108:01", "#00216:01");
            var b = Parse("#BPM 120", "#BPM01 240", "#00108:01", "#00103:3C", "#00216:01");
            Assert.Equal(3.0, Assert.Single(a.Notes).TimeSeconds, 6);
            Assert.Equal(3.0, Assert.Single(b.Notes).TimeSeconds, 6);
        }

        [Fact]
        public void 똑같은_롱노트_줄이_두_번_있어도_롱노트_하나로_읽는다()
        {
            var chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#00151:01000100", "#00151:01000100");
            var note = Assert.Single(chart.Notes);
            Assert.True(note.IsLongNote);
            Assert.Equal(2.0, note.TimeSeconds, 6);
            Assert.Equal(3.0, note.LongNoteEndTimeSeconds, 6);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(0, chart.HoldOrphanHeadCount);
            Assert.Equal(2, chart.OverlappingNoteCount);
            Assert.Contains("겹친 노트 2개", Assert.Single(chart.Warnings));
        }

        [Fact]
        public void 같은_레인_같은_자리의_단타는_분해능이_달라도_하나만_남는다()
        {
            // 1P/2P가 같은 레인에 겹치고(16+26), 같은 자리를 1/2와 2/4로 나눠 적었다(11).
            var chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#00216:01", "#00226:01", "#00311:0001", "#00311:00000100");
            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(2, chart.OverlappingNoteCount);

            // 같은 시각이라도 레인이 다르면 정상적인 동시치기다.
            chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#WAV02 kick.wav", "#00116:01", "#00111:01", "#00126:02");
            Assert.Equal(3, chart.Notes.Count);
            Assert.Equal(0, chart.OverlappingNoteCount);
            Assert.Empty(chart.Warnings);
        }

        [Fact]
        public void 단타와_롱노트가_겹치면_롱노트를_둘_다_롱노트면_긴_쪽을_남긴다()
        {
            var chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#00111:01", "#00151:01000100");
            Assert.True(Assert.Single(chart.Notes).IsLongNote);

            chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#00151:01010000", "#00161:01000001");
            Assert.Equal(3.5, Assert.Single(chart.Notes).LongNoteEndTimeSeconds, 6);
        }

        [Fact]
        public void 앞_홀드의_끝과_다음_홀드의_시작이_같은_자리여도_두_홀드가_이어진다()
        {
            var chart = Parse("#BPM 120", "#WAV01 홀드 시작.wav", "#WAV02 홀드 끝.wav", "#00111:01020000", "#00111:00010200");
            Assert.Equal(2, chart.Notes.Count);
            Assert.All(chart.Notes, n => Assert.True(n.IsLongNote));
            Assert.Equal(0, chart.OverlappingNoteCount);
        }

        private static BmsChart ParseWithBgm(string bgmFile, params string[] lines) =>
            new BmsParser { BgmFileName = bgmFile }.Parse(string.Join("\n", lines));

        [Theory]
        [InlineData(@"C:\hwa\MySong\music.ogg")]
        [InlineData("/hwa/MySong/MUSIC.ogg")]
        [InlineData("music.wav")] // BMS와 폴더의 확장자가 달라도 같은 BGM
        public void 노트_채널에_놓인_BGM은_노트로_만들지_않는다(string bgmFile)
        {
            // 실제 배포 곡(どりーむもーど)의 배치: 2P 채널(21) 0마디에 BGM, 1P 채널에 노트.
            var chart = ParseWithBgm(bgmFile, "#BPM 134", "#WAV001 hihat_1.wav", "#WAV016 music.ogg", "#00021:016", "#00216:001000001001");
            Assert.Equal(1, chart.BgmObjectCount);
            Assert.Equal(3, chart.Notes.Count);
            Assert.All(chart.Notes, n => Assert.Equal("001", n.NoteValue));
        }

        [Fact]
        public void BGM을_모르거나_노트_채널에_BGM이_없으면_노트를_건드리지_않는다()
        {
            string[] lines = { "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 music.ogg", "#00021:02", "#00116:01" };
            Assert.Equal(2, ParseWithBgm(null, lines).Notes.Count);
            Assert.Equal(2, ParseWithBgm("", lines).Notes.Count);
            Assert.Equal(2, ParseWithBgm("other.ogg", lines).Notes.Count);
            Assert.Equal(0, ParseWithBgm("other.ogg", lines).BgmObjectCount);
        }

        [Fact]
        public void 키음뿐인_폴더에서_BGM으로_뽑힌_키음은_여러_번_쓰였으면_노트로_남긴다()
        {
            // 오디오가 키음뿐이면 가장 큰 키음이 BGM으로 선별된다 — 그 키음의 노트가 통째로 사라지면 안 된다.
            var chart = ParseWithBgm("hihat_1.wav", "#BPM 120", "#WAV01 hihat_1.wav", "#00116:01010101");
            Assert.Equal(4, chart.Notes.Count);
            Assert.Equal(0, chart.BgmObjectCount);

            // 이름으로도 BGM임이 분명하면(music/bgm…) 구간마다 다시 놓았어도 전부 뺀다.
            chart = ParseWithBgm("bgm.ogg", "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 bgm.wav", "#00021:02", "#00421:02", "#00116:01");
            Assert.Equal(2, chart.BgmObjectCount);
            Assert.Single(chart.Notes);
        }

        [Fact]
        public void 음수_또는_0_샘플레이트와_빈_파일경로를_방어한다()
        {
            var chart = new BmsParser().Parse("#BPM 120\n#00116:01", targetSampleRate: 0);
            Assert.Equal(44100, chart.SampleRate);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(88200, note.SamplePosition);

            Assert.Throws<System.IO.FileNotFoundException>(() => new BmsParser().ParseFile("   "));
        }
    }
}
