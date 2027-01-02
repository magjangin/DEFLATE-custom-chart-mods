using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using DEFLATE_custom_chart.Core.Wrapper;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public partial class BmsParserEdgeCaseTests
    {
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
        public void DetectIdWidths는_리팩토링_후에도_확장_지시어를_정확히_구분한다(string line, int expectedWidth)
        {
            Assert.Equal(expectedWidth, BmsParser.DetectIdWidths(line).Note);
        }

        [Theory]
        [InlineData("#00008:001")] // 이름대로 3자리
        [InlineData("#00008:01")]  // 편집기가 늘 2자리로 저장
        public void 두자리_WAV_차트에_3자리_BPM_정의가_섞여도_노트가_사라지지_않는다(string change)
        {
            var chart = Parse("#BPM 120", "#WAV01 hihat.wav", "#BPM001 240", "#STOP001 96", change, "#00116:01", "#00209:001", "#00216:0001");

            Assert.Equal(2, chart.Header.NoteValueWidth);
            Assert.Equal(3, chart.Header.TableKeyWidth);
            Assert.Equal(new[] { 1.0, 3.0 }, chart.Notes.ConvertAll(n => Math.Round(n.TimeSeconds, 6))); // 240 BPM 1초 마디, 2마디 앞 0.5초 정지 + 반 마디
        }

        [Theory]
        [InlineData('\u3000')]
        [InlineData('\u00A0')]
        public void 전각_공백으로_띄운_헤더도_읽는다(char blank)
        {
            var chart = Parse($"#BPM{blank}160", $"#WAV01{blank}hihat.wav", $"#BPM01{blank}240", "#00108:01", "#00216:01");
            Assert.Equal(160f, chart.Header.InitialBpm);
            Assert.Equal(2.5, Assert.Single(chart.Notes).TimeSeconds, 6);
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

        [Fact]
        public void BGM_01채널_전부_00인_줄과_백슬래시_경로는_오탐없이_처리된다()
        {
            var parser = new BmsParser { BgmFileName = @"C:\hwa\song\music.ogg" };
            var chart = parser.Parse(string.Join("\n", "#BPM 120", "#WAV01 hihat_1.wav", "#WAV02 music.wav", "#00101:000000", "#00216:01"));
            Assert.Single(chart.Notes);
            Assert.DoesNotContain(chart.Warnings, w => w.Contains("BGM("));
        }

        [Fact]
        public void LN채널과_일반단타_혼재차트에서_GroupNotes_필터_적용후에도_페어링이_정확하다()
        {
            var chart = Parse(
                "#BPM 120",
                "#WAV01 hihat.wav",
                "#00011:01010101",
                "#00012:01010101",
                "#00056:0100",
                "#00156:0100",
                "#00113:0101");

            Assert.Equal(11, chart.Notes.Count);
            Assert.Equal(1, chart.HoldPairedCount);
            var ln = Assert.Single(chart.Notes, n => n.IsLongNote);
            Assert.Equal("56", ln.Channel);
            Assert.Equal(0.0, ln.TimeSeconds, 6);
            Assert.Equal(2.0, ln.LongNoteEndTimeSeconds, 6);
        }

        [Fact]
        public void LNOBJ와_LN채널_혼재차트에서_5x_헤드가_고아테일로_삭제되지_않는다()
        {
            var chart = Parse(
                "#BPM 120",
                "#LNOBJ 02",
                "#WAV01 hihat.wav",
                "#WAV02 ln_end.wav",
                "#00056:0200",
                "#00156:0100",
                "#00216:0102");

            Assert.Equal(2, chart.Notes.Count);
            Assert.Equal(2, chart.HoldPairedCount);
            Assert.Equal(0, chart.HoldOrphanTailCount);
            Assert.All(chart.Notes, n => Assert.True(n.IsLongNote));
        }
    }
}
