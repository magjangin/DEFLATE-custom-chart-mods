using System.Linq;
using System.Reflection;
using DEFLATE_custom_chart.Core.Bms;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    /// <summary>
    /// BMS 파서 회귀 테스트. 시간 계산은 docs/handover/rationale-and-design.md §3-④ 공식(time = prevTime + Δtick × 240 / (bpm × 3840))을 따른다.
    /// 120 BPM이면 한 마디(3840틱) = 2초, 60 BPM이면 4초.
    /// </summary>
    public partial class BmsParserTests
    {
        // 채널 줄은 #MMMCC:데이터 — 앞 3자리가 마디, 뒤 2자리가 채널 (#00116 = 1마디 16채널).
        private static BmsChart Parse(params string[] lines) => new BmsParser().Parse(string.Join("\n", lines));

        [Fact]
        public void 채널은_열_키음은_하이햇_킥스네어를_정하고_노트는_한_레인에만_들어간다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 hihat.wav",
                "#WAV02 kick.wav",
                "#00016:01000000",
                "#00011:0002",
                "#00014:01");

            Assert.Equal(3, chart.Notes.Count);

            var hihat = chart.Notes.Single(n => n.Channel == "16");
            Assert.Equal(BmsLaneMapper.HiHat1, hihat.ResolvedLane);
            Assert.Equal(0.0, hihat.TimeSeconds, 6);

            var kick = chart.Notes.Single(n => n.Channel == "11");
            Assert.Equal(BmsLaneMapper.KickLeft, kick.ResolvedLane); // 2열 킥·스네어 = kick_left (실측 배치)
            Assert.Equal(1.0, kick.TimeSeconds, 6);                    // 0마디 중간 = 1초

            var drop = chart.Notes.Single(n => n.Channel == "14");
            Assert.Equal(BmsLaneMapper.Drop, drop.ResolvedLane);

            Assert.Single(chart.GetNotesForLane(BmsLaneMapper.HiHat1));
            Assert.Single(chart.GetNotesForLane(BmsLaneMapper.KickLeft));
            Assert.Empty(chart.GetNotesForLane(BmsLaneMapper.HiHat2));
        }

        [Fact]
        public void 샘플_위치는_대상_샘플레이트로_계산된다()
        {
            var chart = new BmsParser().Parse("#BPM 120\n#00016:00000001", 48000);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(1.5, note.TimeSeconds, 6);
            Assert.Equal(72000, note.SamplePosition);
            Assert.Equal(72000, BmsParser.SecondsToSample(note.TimeSeconds, 48000));
            Assert.Equal(66150, BmsParser.SecondsToSample(note.TimeSeconds, 44100));
        }

        [Fact]
        public void 채널03_16진_BPM_변경을_반영한다()
        {
            // 60 BPM으로 반 마디(2초) 뒤 0x78 = 120 BPM → 다음 반 마디는 1초
            var chart = Parse("#BPM 60", "#00003:0078", "#00116:01");
            Assert.Equal(3.0, chart.Notes.Single(n => n.Measure == 1).TimeSeconds, 6);
        }

        [Fact]
        public void 채널08_확장_BPM_테이블을_반영한다()
        {
            var chart = Parse("#BPM 60", "#BPM01 120", "#00008:0001", "#00116:01");
            Assert.Equal(3.0, chart.Notes.Single().TimeSeconds, 6);
        }

        [Fact]
        public void 확장_3자리_ID_파일에서도_채널03은_2자리_16진수로_읽는다()
        {
            var chart = Parse(
                "#BPM 60",
                "#WAV001 a.wav",
                "#00003:0078",
                "#00116:001");

            Assert.Equal(3, chart.Header.NoteValueWidth);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("03"));
            Assert.Equal(3.0, chart.Notes.Single().TimeSeconds, 6);
        }

        [Fact]
        public void 마디_길이_배율을_반영한다()
        {
            var chart = Parse("#BPM 120", "#00002:0.5", "#00116:01");
            Assert.Equal(1.0, chart.Notes.Single().TimeSeconds, 6); // 0마디가 반 마디(1초)
        }

        [Fact]
        public void RANDOM은_1번_분기만_읽는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#RANDOM 2",
                "#IF 1",
                "#00116:01",
                "#ENDIF",
                "#IF 2",
                "#00111:01",
                "#ENDIF",
                "#ENDRANDOM");

            Assert.Equal("16", chart.Notes.Single().Channel);
            Assert.Contains(chart.Warnings, w => w.Contains("#RANDOM"));
        }

        [Fact]
        public void SWITCH는_맞는_CASE만_읽는다()
        {
            // 예전에는 #SWITCH를 몰라 모든 CASE의 노트가 겹쳐 들어갔다(v1.4.7).
            var chart = Parse(
                "#BPM 120",
                "#RANDOM 2",
                "#IF 1",
                "#00116:01",
                "#ENDIF",
                "#IF 2",
                "#00111:01",
                "#ENDIF",
                "#ENDRANDOM",
                "#SWITCH 2",
                "#CASE 2",
                "#00111:01",
                "#SKIP",
                "#CASE 1",
                "#00112:01",
                "#SKIP",
                "#DEF",
                "#00111:01",
                "#ENDSW");

            Assert.Equal(new[] { "12", "16" }, chart.Notes.Select(n => n.Channel).OrderBy(c => c).ToArray());
            Assert.Contains(chart.Warnings, w => w.Contains("#SWITCH"));
        }

        [Fact]
        public void SETRANDOM은_지정한_분기를_읽고_경고하지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#SETRANDOM 2",
                "#IF 1",
                "#00116:01",
                "#ELSE",
                "#00111:01",
                "#ENDIF");

            Assert.Equal("11", chart.Notes.Single().Channel);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("#RANDOM"));
        }

        [Fact]
        public void ELSEIF는_앞_분기가_안_맞을_때_맞는_첫_분기만_읽는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#SETRANDOM 3",
                "#IF 1",
                "#00116:01",
                "#ELSEIF 3",
                "#00111:01",
                "#ELSEIF 3", // 이미 한 분기를 골랐으므로 같은 값이어도 읽지 않는다
                "#00112:01",
                "#ELSE",
                "#00113:01",
                "#ENDIF");

            Assert.Equal("11", chart.Notes.Single().Channel);
        }

        [Fact]
        public void 비활성_분기_안의_중첩_분기는_ELSE까지_모두_읽지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#RANDOM 2",
                "#IF 2", // 무작위 값은 1로 고정 → 이 분기 전체가 비활성
                "#IF 1",
                "#00116:01",
                "#ELSE",
                "#00111:01",
                "#ENDIF",
                "#ENDIF",
                "#00112:01",
                "#ENDRANDOM");

            Assert.Equal("12", chart.Notes.Single().Channel);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("닫히지 않은"));
        }

        [Fact]
        public void 키음_이름_홀드_시작_끝으로_홀드를_만든다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 홀드 시작.wav",
                "#WAV02 홀드 끝.wav",
                "#00016:0102",
                "#00011:02"); // 짝 없는 끝(고아) → 제거

            var head = Assert.Single(chart.Notes);
            Assert.True(head.IsLongNote);
            Assert.Equal(1.0, head.LongNoteEndTimeSeconds, 6);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanTailCount);
        }

        [Theory]
        [InlineData("hold 시작.wav", "hold 끝.wav")] // STARGAZER 차트의 표기
        [InlineData("Hold시작.wav", "HOLD_끝.wav")]
        public void 영문과_한글을_섞은_홀드_이름도_읽는다(string start, string end)
        {
            var chart = Parse("#BPM 120", "#WAV01 " + start, "#WAV02 " + end, "#00016:0102");

            var head = Assert.Single(chart.Notes);
            Assert.True(head.IsLongNote);
            Assert.Equal(1.0, head.LongNoteEndTimeSeconds, 6);
        }

        [Fact]
        public void LNOBJ로_홀드를_만든다()
        {
            var chart = Parse("#BPM 120", "#LNOBJ ZZ", "#00016:01ZZ");
            var head = Assert.Single(chart.Notes);
            Assert.True(head.IsLongNote);
            Assert.Equal(1.0, head.LongNoteEndTimeSeconds, 6);
        }

        [Fact]
        public void 데이터_길이가_ID_폭의_배수가_아니면_그_줄을_건너뛰고_경고한다()
        {
            var chart = Parse("#BPM 120", "#00016:010");
            Assert.Empty(chart.Notes);
            Assert.Contains(chart.Warnings, w => w.Contains("#00016"));
        }

        [Fact]
        public void 표준_5x_채널_롱노트_페어링을_수행한다()
        {
            // 120 BPM: 한 마디 = 2초
            // 51 채널(2열 롱노트, kick_left): 0마디 시작(0초)에 Head, 0마디 중간(1초)에 Tail
            var chart = Parse(
                "#BPM 120",
                "#WAV01 kick.wav",
                "#00051:01000100");

            // Tail은 제거되고 Head 하나만 남아야 함
            var note = Assert.Single(chart.Notes);
            Assert.True(note.IsLongNote);
            Assert.Equal("51", note.Channel);
            Assert.Equal(BmsLaneMapper.KickLeft, note.ResolvedLane);
            Assert.Equal(0.0, note.TimeSeconds, 6);
            Assert.Equal(1.0, note.LongNoteEndTimeSeconds, 6);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(0, chart.HoldOrphanHeadCount);
        }

        [Fact]
        public void 홀수_개_5x_채널_롱노트의_고아_Head는_단타로_강등된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#00056:01"); // 56 채널(1열)에 1개만 있음

            var note = Assert.Single(chart.Notes);
            Assert.False(note.IsLongNote);
            Assert.Equal(BmsLaneMapper.HiHat1, note.ResolvedLane);
            Assert.Equal(0, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanHeadCount);
        }

        [Fact]
        public void STOP_명령은_이후_노트들의_시간을_정확히_지연시킨다()
        {
            // 120 BPM (1마디 = 2초 = 192단위). STOP01 96 = 96/192 * 2초 = 1.0초 정지.
            // 0마디 중간(1.0초 시점)에 STOP01 실행 -> 이후의 1마디 시작 노트는 2.0 + 1.0 = 3.0초에 나와야 함.
            var chart = Parse(
                "#BPM 120",
                "#STOP01 96",
                "#00009:0001",
                "#00116:01");

            Assert.Single(chart.StopEvents);
            Assert.Equal(1.0, chart.StopEvents[0].DurationSeconds, 6);

            var note = Assert.Single(chart.Notes);
            Assert.Equal(3.0, note.TimeSeconds, 6);
        }

        [Fact]
        public void 채널09_16진수_직접_지정_STOP을_반영한다()
        {
            // 120 BPM. 0x60 = 96단위 = 1.0초 정지
            var chart = Parse(
                "#BPM 120",
                "#00009:0060",
                "#00116:01");

            Assert.Single(chart.StopEvents);
            Assert.Equal(1.0, chart.StopEvents[0].DurationSeconds, 6);

            var note = Assert.Single(chart.Notes);
            Assert.Equal(3.0, note.TimeSeconds, 6);
        }

        [Fact]
        public void 라인바는_마디선과_4분음표_박자선이고_마지막에_닫는_마디선이_붙는다()
        {
            var chart = Parse("#BPM 120", "#00116:01");
            // 마디 0·1 각각 마디선 1 + 박자선 3, 닫는 마디선 1 = 9
            Assert.Equal(9, chart.BarLines.Count);
            Assert.Equal(3, chart.BarLines.Count(b => b.IsMeasureStart));
            Assert.Equal(4.0, chart.BarLines.Last().TimeSeconds, 6);
            Assert.True(chart.BarLines.Zip(chart.BarLines.Skip(1)).All(p => p.First.Tick < p.Second.Tick));
        }

        [Fact]
        public void 헤더의_따옴표_및_작은따옴표가_자동으로_정제된다()
        {
            var chart = Parse(
                "#TITLE \"My Super Track\"",
                "#ARTIST 'Composer Name'",
                "#SUBTITLE \"[Custom Cut]\"",
                "#GENRE \"Pop / Rock\"",
                "#LNOBJ \"ZZ\"",
                "#WAV01 \"custom_kick.wav\"",
                "#BPM01 \"155.5\"",
                "#STOP01 \"192\"",
                "#00016:01");

            Assert.Equal("My Super Track", chart.Header.Title);
            Assert.Equal("Composer Name", chart.Header.Artist);
            Assert.Equal("[Custom Cut]", chart.Header.SubTitle);
            Assert.Equal("Pop / Rock", chart.Header.Genre);
            Assert.Equal("ZZ", chart.Header.LnObj);
            Assert.Equal("custom_kick.wav", chart.Header.WavTable["01"]);
            Assert.Equal(155.5f, chart.Header.BpmTable["01"]);
            Assert.Equal(192.0, chart.Header.StopTable["01"]);
        }

        [Theory]
        [InlineData("#PLAYER 1", 1)]
        [InlineData("#PLAYER 2", 2)]
        [InlineData("#PLAYER 3", 3)]
        public void PLAYER_명령이_올바르게_파싱된다(string line, int expected)
        {
            var chart = Parse("#BPM 120", line, "#00016:01");
            Assert.Equal(expected, chart.Header.Player);
        }

        [Fact]
        public void STOP과_동일_틱에_위치한_노트는_정지_직전_시간에_발생하고_이후_노트는_지연된다()
        {
            // 120 BPM (1마디 = 2초 = 3840틱). 0마디 중간(1920틱, 1.0초)에 STOP01 96 (1.0초 정지)과 16채널 노트 01이 함께 위치.
            // 0마디 중간 노트는 1.0초에 발생해야 하고, 1마디 시작(3840틱) 노트는 2.0초 + 1.0초 정지 = 3.0초에 발생해야 함.
            var chart = Parse(
                "#BPM 120",
                "#STOP01 96",
                "#00009:0001",
                "#00016:0001",
                "#00116:01");

            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(1.0, chart.Notes[0].TimeSeconds, 6);
            Assert.Equal(3.0, chart.Notes[1].TimeSeconds, 6);
        }

        [Fact]
        public void LN_채널과_키음_홀드가_혼재된_차트에서_홀드_집계가_누적된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 kick.wav",
                "#WAV02 홀드 시작.wav",
                "#WAV03 홀드 끝.wav",
                "#00051:01000100", // 5x LN 1쌍
                "#00056:01",       // 5x LN 고아 Head 1개
                "#00116:0203",     // 키음 홀드 1쌍
                "#00111:03");      // 키음 고아 Tail 1개

            Assert.Equal(2, chart.HoldPairedCount);
            Assert.Equal(1, chart.HoldOrphanHeadCount);
            Assert.Equal(1, chart.HoldOrphanTailCount);
        }

        [Fact]
        public void LNOBJ_고아_꼬리는_유령_단타로_남지_않고_제거된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#LNOBJ ZZ",
                "#00016:ZZ01ZZ", // 첫 ZZ는 고아 Tail(제거), 뒤 01~ZZ는 1쌍
                "#00011:ZZZZ");  // 둘 다 고아 Tail(제거)

            var note = Assert.Single(chart.Notes);
            Assert.True(note.IsLongNote);
            Assert.Equal(1, chart.HoldPairedCount);
            Assert.Equal(3, chart.HoldOrphanTailCount);
        }

        [Fact]
        public void 비유한_BPM_STOP_마디배율은_무시되고_타임라인이_오염되지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#BPM Infinity",
                "#BPM01 Infinity",
                "#STOPZZ Infinity",
                "#00002:Infinity",
                "#00008:01",
                "#00009:ZZ",
                "#00116:01");

            Assert.Equal(120f, chart.Header.InitialBpm);
            Assert.Empty(chart.Header.BpmTable);
            Assert.Empty(chart.Header.StopTable);
            var note = Assert.Single(chart.Notes);
            Assert.True(double.IsFinite(note.TimeSeconds));
            Assert.Equal(2.0, note.TimeSeconds, 6);
        }

        [Fact]
        public void Null_또는_빈_BMS_입력은_예외_없이_빈_차트를_반환한다()
        {
            var parser = new BmsParser();
            Assert.Equal(2, BmsParser.DetectIdWidths(null).Note);
            Assert.Equal(2, BmsParser.DetectIdWidths(string.Empty).Note);
            Assert.Empty(parser.Parse(null).Notes);
            Assert.Empty(parser.Parse(string.Empty).Notes);
        }

        [Fact]
        public void 확장_지시어_접두사는_기존_헤더를_덮어쓰지_않는다()
        {
            var chart = Parse(
                "#TITLE Real Title",
                "#TITLEFONT Arial",
                "#ARTIST Real Artist",
                "#ARTISTURL https://example.com",
                "#TOTAL 200",
                "#TOTALNOTES 999",
                "#BPM 120",
                "#00016:01");

            Assert.Equal("Real Title", chart.Header.Title);
            Assert.Equal("Real Artist", chart.Header.Artist);
            Assert.Equal(200f, chart.Header.Total);
        }

        [Fact]
        public void 확장_3자리_ID_차트에서_2자리_LNOBJ가_패딩되고_5x_LN_채널과_충돌하지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV001 hihat.wav",
                "#LNOBJ ZZ",
                "#00016:0010ZZ", // 16채널: 001 ~ 0ZZ 롱노트
                "#00151:0ZZ0ZZ"); // 51채널: LNOBJ와 같은 ID여도 5x LN 채널이므로 짝지어져야 함

            Assert.Equal("0ZZ", chart.Header.LnObj);
            Assert.Equal(2, chart.Notes.Count);
            Assert.All(chart.Notes, n => Assert.True(n.IsLongNote));
            Assert.Equal(2, chart.HoldPairedCount);
        }

        [Fact]
        public void SecondsToSample은_경계값과_반올림_및_오버플로우를_안전하게_처리한다()
        {
            Assert.Equal(0, BmsParser.SecondsToSample(-1.0, 44100));
            Assert.Equal(0, BmsParser.SecondsToSample(double.NaN, 44100));
            Assert.Equal(0, BmsParser.SecondsToSample(double.PositiveInfinity, 44100));
            Assert.Equal(0, BmsParser.SecondsToSample(1.0, 0));
            Assert.Equal(0, BmsParser.SecondsToSample(1.0, -44100));
            Assert.Equal(int.MaxValue, BmsParser.SecondsToSample(1e10, 44100));
            Assert.Equal(44100, BmsParser.SecondsToSample(1.0, 44100));
            Assert.Equal(48000, BmsParser.SecondsToSample(1.0, 48000));
        }
    }
}
