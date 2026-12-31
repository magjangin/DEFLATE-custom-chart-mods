using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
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

        [Fact]
        public void 읽을_수_없는_마디_배율이_5개를_넘으면_나머지_개수를_개로_센다()
        {
            // 마디 줄마다 한 항목이므로 '외 N종'(종류)이 아니라 '외 N개'다(풀코스 5회차).
            var lines = new List<string> { "#BPM 120" };
            for (int measure = 1; measure <= 7; measure++) lines.Add($"#{measure:D3}02:x");
            lines.Add("#00816:01");
            string warning = Assert.Single(Parse(lines.ToArray()).Warnings);
            Assert.Contains("마디 배율 7개", warning);
            Assert.Contains("#00502:x", warning);
            Assert.DoesNotContain("#00602:x", warning);
            Assert.EndsWith("외 2개)", warning);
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

        [Fact]
        public void 비유한_틱이나_BPM에서도_시간은_유한한_0이상_값을_반환한다()
        {
            var parser = new BmsParser();
            var calcMethod = typeof(BmsParser).GetMethod("CalculateTimeAtTick", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(calcMethod);

            var nanEvents = new List<BmsBpmEvent> { new BmsBpmEvent { Tick = 0.0, Bpm = float.NaN, TimeSeconds = 0.0 } };
            var infEvents = new List<BmsBpmEvent> { new BmsBpmEvent { Tick = 0.0, Bpm = float.PositiveInfinity, TimeSeconds = 0.0 } };

            double nanTick = (double)calcMethod.Invoke(parser, new object[] { double.NaN, nanEvents });
            double infTick = (double)calcMethod.Invoke(parser, new object[] { double.PositiveInfinity, nanEvents });
            double nanBpm = (double)calcMethod.Invoke(parser, new object[] { 3840.0, nanEvents });
            double infBpm = (double)calcMethod.Invoke(parser, new object[] { 3840.0, infEvents });

            Assert.Equal(0.0, nanTick);
            Assert.Equal(0.0, infTick);
            Assert.True(double.IsFinite(nanBpm) && nanBpm > 0.0);
            Assert.True(double.IsFinite(infBpm) && infBpm > 0.0);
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
        public void 삼자리_WAV_차트의_2자리_변속과_정지_줄은_길이가_6의_배수여도_두_글자씩_읽는다()
        {
            // iBMSC 계열 편집기는 #WAV001 차트에서도 08/09를 늘 2자리로 저장한다. "000001"을 3자리로 읽으면 2/3 지점의 변속이 1/2로 옮겨졌다.
            var chart = Parse(
                "#BPM 120", "#WAV001 hihat_1.wav", "#BPM01 240", "#STOP01 96",
                "#00008:000001", // 0~2/3마디 120 BPM(4/3초) + 나머지 240 BPM(1/3초) = 1마디 시작 5/3초
                "#00109:000100", // 1/3마디에서 240 BPM으로 반 마디(0.5초) 정지 → 2마디 시작 5/3 + 1 + 0.5초
                "#00216:001");
            Assert.Equal(3, chart.Header.NoteValueWidth);
            Assert.Equal(5.0 / 3.0 + 1.5, Assert.Single(chart.Notes).TimeSeconds, 4);
            Assert.Empty(chart.Warnings);

            // 이름을 3자리로 적은 차트는 그대로 3자리로 읽는다: 변속이 1/2마디 → 1마디 시작 1.5초
            var wide = Parse("#BPM 120", "#WAV001 hihat_1.wav", "#BPM001 240", "#00008:000001", "#00116:001");
            Assert.Equal(1.5, Assert.Single(wide.Notes).TimeSeconds, 4);
        }

        [Theory]
        [InlineData("#WAVPAN 01 20")]
        [InlineData("#BPMMAX 240")]
        [InlineData("#bpmmin 60")]
        public void 표시용_지시어는_3자리_노트폭으로_오인하지_않는다(string directive)
        {
            var chart = Parse("#BPM 120", directive, "#WAV01 hihat_1.wav", "#00016:0100");
            Assert.Equal(2, chart.Header.NoteValueWidth);
            Assert.Single(chart.Notes);
            Assert.Empty(chart.Header.BpmTable);
            Assert.Single(chart.Header.WavTable);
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

        /// <summary>#STOPxx 줄은 있는데 값이 0이거나 못 읽으면, 번호를 16진 정지값으로 읽어 뒤 노트를 밀지 않는다.</summary>
        [Theory]
        [InlineData("#STOPFF 0", "FF")]
        [InlineData("#STOPff 0.0", "ff")]
        [InlineData("#STOP01 0", "01")]
        [InlineData("#STOP30 -96", "30")]
        [InlineData("#STOP30 abc", "30")]
        [InlineData("#STOP 0", "01")]
        public void 값이_0이거나_잘못된_STOP은_번호를_정지값으로_읽지_않는다(string header, string key)
        {
            var chart = Parse("#BPM 120", header, "#WAV01 a.wav", "#00209:" + key, "#00516:01");

            Assert.Empty(chart.StopEvents);
            Assert.Equal(10.0, Assert.Single(chart.Notes).TimeSeconds, 6);
        }

        [Fact]
        public void 정의가_없는_STOP_번호는_그대로_16진_정지값으로_읽는다()
        {
            var chart = Parse("#BPM 120", "#WAV01 a.wav", "#00209:30", "#00516:01");

            Assert.Equal(10.5, Assert.Single(chart.Notes).TimeSeconds, 6);
        }

        [Fact]
        public void 비정상_확장_BPM과_STOP_헤더는_경고를_남기고_무시된다()
        {
            var chart = Parse(
                "#BPM 120",
                "#BPM01 0",
                "#BPM02 abc",
                "#STOP01 -10",
                "#STOP bad",
                "#WAV01 a.wav",
                "#00016:01");

            Assert.Empty(chart.Header.BpmTable);
            Assert.Empty(chart.Header.StopTable);
            Assert.Contains(chart.Warnings, w => w.Contains("#BPM01"));
            Assert.Contains(chart.Warnings, w => w.Contains("#BPM02"));
            Assert.Contains(chart.Warnings, w => w.Contains("#STOP01"));
            Assert.Contains(chart.Warnings, w => w.Contains("#STOP:"));
        }
        [Fact]
        public void 삼자리_WAV_차트에서_두자리_08_09_채널_참조도_패딩으로_정상_매칭된다()
        {
            var chart = Parse(
                "#BPM 60",
                "#WAV001 hihat.wav",
                "#BPM01 120",
                "#STOP01 96",
                "#00008:01",   // 길이 2 → width=2 → key "001"로 패딩 조회 → 120 BPM
                "#00009:01",   // 길이 2 → width=2 → key "001"로 패딩 조회 → 1.0초 정지
                "#00116:001"); // 1마디 시작 = 2.0 + 1.0 = 3.0초

            Assert.Equal(3, chart.Header.NoteValueWidth);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(3.0, note.TimeSeconds, 6);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("정의가 없는"));
        }

        [Theory]
        [InlineData("#WAVXYZ")]
        [InlineData("#BPMFOO")]
        [InlineData("#STOPPER")]
        [InlineData("#BPM001   ")]
        [InlineData("#WAV001\t")]
        public void 값_없는_3자리_헤더는_확장_노트폭으로_오인하지_않는다(string line)
        {
            var chart = Parse("#BPM 120", line, "#WAV01 hihat.wav", "#00016:01");
            Assert.Equal(2, chart.Header.NoteValueWidth);
            Assert.Single(chart.Notes);
        }

        [Fact]
        public void 극단적인_STOP_정지_시간은_상한으로_제한되고_경고를_남긴다()
        {
            var chart = Parse(
                "#BPM 120",
                "#STOP01 1e300",
                "#WAV01 hihat.wav",
                "#00009:01",
                "#00116:01");

            var stop = Assert.Single(chart.StopEvents);
            Assert.Equal(3600.0, stop.DurationSeconds, 6);
            var note = Assert.Single(chart.Notes);
            Assert.True(double.IsFinite(note.TimeSeconds));
            Assert.Equal(3602.0, note.TimeSeconds, 4);
            Assert.Contains(chart.Warnings, w => w.Contains("#00009") && w.Contains("상한"));
        }

        [Fact]
        public void 잘못된_3자리_BPM_STOP_정의는_유효한_2자리_채널폭_해석을_오염시키지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV001 hihat_1.wav",
                "#BPM01 240",
                "#BPM001 NaN",
                "#STOP01 96",
                "#STOP001 0",
                "#00008:000001", // 2/3마디에서 240 BPM → 1마디 시작 5/3초
                "#00109:000100", // 1/3마디에서 240 BPM으로 반 마디(0.5초) 정지
                "#00216:001");

            Assert.Equal(3, chart.Header.NoteValueWidth);
            Assert.Equal(5.0 / 3.0 + 1.5, Assert.Single(chart.Notes).TimeSeconds, 4);
            Assert.Contains(chart.Warnings, w => w.Contains("#BPM001"));
            Assert.Contains(chart.Warnings, w => w.Contains("#STOP001"));
        }

        [Fact]
        public void 무한대로_넘치는_STOP_정지_시간은_0초가_아니라_상한으로_제한된다()
        {
            var chart = Parse(
                "#BPM 0.1",
                "#STOP01 1e308",
                "#WAV01 hihat.wav",
                "#00009:01",
                "#00116:01");

            var stop = Assert.Single(chart.StopEvents);
            Assert.Equal(3600.0, stop.DurationSeconds, 6);
            var note = Assert.Single(chart.Notes);
            Assert.Equal(6000.0, note.TimeSeconds, 4);
            Assert.Contains(chart.Warnings, w => w.Contains("#00009") && w.Contains("Infinity") && w.Contains("상한"));
        }

        [Theory]
        [InlineData("#BPM001 NaN")]
        [InlineData("#BPMTAG foo")]
        [InlineData("#STOP001 0")]
        [InlineData("#STOP001 -5")]
        public void 잘못된_값의_3자리_BPM_STOP_헤더는_노트폭을_3으로_바꾸지_않는다(string line)
        {
            var chart = Parse("#BPM 120", line, "#WAV01 hihat.wav", "#00016:01");
            Assert.Equal(2, chart.Header.NoteValueWidth);
            Assert.Single(chart.Notes);
        }

        [Fact]
        public void 비유한_PreStopTimeSeconds에서도_시간은_유한한_0을_반환한다()
        {
            var parser = new BmsParser();
            var calcMethod = typeof(BmsParser).GetMethod("CalculateTimeAtTick", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(calcMethod);

            var nanPreStop = new List<BmsBpmEvent>
            {
                new BmsBpmEvent { Tick = 0.0, Bpm = 120f, TimeSeconds = 0.0 },
                new BmsBpmEvent { Tick = 3840.0, Bpm = 120f, TimeSeconds = 2.0, PreStopTimeSeconds = double.NaN }
            };
            var infPreStop = new List<BmsBpmEvent>
            {
                new BmsBpmEvent { Tick = 0.0, Bpm = 120f, TimeSeconds = 0.0 },
                new BmsBpmEvent { Tick = 3840.0, Bpm = 120f, TimeSeconds = 2.0, PreStopTimeSeconds = double.PositiveInfinity }
            };

            Assert.Equal(0.0, (double)calcMethod.Invoke(parser, new object[] { 3840.0, nanPreStop }));
            Assert.Equal(0.0, (double)calcMethod.Invoke(parser, new object[] { 3840.0, infPreStop }));
        }

        [Fact]
        public void 직접_Parse_호출에서도_NFD_WAV_파일명의_BGM_오브젝트를_인식해_제외한다()
        {
            // "음악"의 NFD(조합용 자모) 표기 — TextDecoder를 거치지 않고 Parse()를 직접 부를 때도 NFC BgmFileName과 매칭되어야 함
            string nfdMusic = "\u110B\u1173\u11B7\u110B\u1161\u11A8.wav";
            var parser = new BmsParser { BgmFileName = @"C:\hwa\곡\음악.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV01 hihat_1.wav", $"#WAV02 {nfdMusic}", "#00021:02", "#00116:01"));
            var note = Assert.Single(chart.Notes);
            Assert.Equal("16", note.Channel);
            Assert.Equal(1, chart.BgmObjectCount);
        }

        [Fact]
        public void BGM_오브젝트가_0초_뒤에_놓이면_제외하고_지연_경고를_남긴다()
        {
            var parser = new BmsParser { BgmFileName = "music.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 music.wav", "#00121:02", "#00216:01"));
            var note = Assert.Single(chart.Notes);
            Assert.Equal("16", note.Channel);
            Assert.Equal(1, chart.BgmObjectCount);
            Assert.Contains(chart.Warnings, w => w.Contains("2.000초") && w.Contains("music.ogg"));
        }

        [Fact]
        public void BGM_키워드가_있는_복수_오브젝트는_모두_제외하고_가장_이른_시각으로_판정한다()
        {
            var parser = new BmsParser { BgmFileName = "bgm.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 bgm.wav", "#00021:0202", "#00121:02", "#00216:01"));
            var note = Assert.Single(chart.Notes);
            Assert.Equal("16", note.Channel);
            Assert.Equal(3, chart.BgmObjectCount);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("BGM("));
        }

        [Theory]
        [InlineData("#WAV001 kick.wav", 3)]
        [InlineData("#WAV01 kick.wav", 2)]
        [InlineData("#BPM001 150.5", 3)]
        [InlineData("#STOP001 96", 3)]
        [InlineData("#WAVXYZ", 2)]
        [InlineData("#BPMMAX 200", 2)]
        public void DetectNoteValueWidth는_리팩토링_후에도_확장_지시어를_정확히_구분한다(string line, int expectedWidth)
        {
            Assert.Equal(expectedWidth, new BmsParser().DetectNoteValueWidth(line));
        }

        [Fact]
        public void DefaultSampleRate_상수는_44100을_유지한다()
        {
            Assert.Equal(44100, BmsParser.DefaultSampleRate);
        }

        [Fact]
        public void BGM_01채널_3자리_소문자_오브젝트도_지연경고를_정확히_감지한다()
        {
            var parser = new BmsParser { BgmFileName = "music.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV001 hihat_1.wav", "#WAV0A1 music.wav", "#00101:0000a1", "#00216:001"));
            Assert.Single(chart.Notes);
            Assert.Contains(chart.Warnings, w => w.Contains("3.000초") && w.Contains("music.ogg"));
        }

        [Fact]
        public void BGM_01채널_마디_앞부분_배치는_지연경고를_발생시키지_않는다()
        {
            var parser = new BmsParser { BgmFileName = "music.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV001 hihat_1.wav", "#WAV0A1 music.wav", "#00001:0a1000", "#00116:001"));
            Assert.Single(chart.Notes);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("BGM("));
        }
    }
}
