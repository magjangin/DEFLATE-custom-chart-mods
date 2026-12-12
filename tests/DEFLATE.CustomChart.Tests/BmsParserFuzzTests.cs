using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    /// <summary>
    /// 씨앗을 고정한 무작위 차트 시험 (v1.1.80). 사람이 떠올린 사례만으로는 놓치는 조합(변박+변속+정지+롱노트+겹침)을 훑습니다.
    /// 기본은 수 초 안에 끝나는 양이고, 환경 변수 <c>DEFLATE_FUZZ_ROUNDS</c>로 늘립니다. 실패 메시지에 씨앗과 차트 원문이 나옵니다.
    /// </summary>
    public class BmsParserFuzzTests
    {
        private static readonly string[] TapChannels = { "16", "11", "12", "13", "14", "26", "21", "22", "23", "24" };
        private static readonly string[] LnChannels = { "56", "51", "52", "53", "54", "66", "61" };

        private static int Rounds(int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable("DEFLATE_FUZZ_ROUNDS"), out int rounds) && rounds > 0 ? rounds : fallback;

        private static string Id(int value, int width)
        {
            const string digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            return new string('0', width - 2) + digits[value / 36] + digits[value % 36];
        }

        private static string RandomData(Random random, int width, int ids, int emptyPercent)
        {
            int[] divisions = { 1, 2, 3, 4, 6, 8, 12, 16 };
            int count = divisions[random.Next(divisions.Length)];
            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                sb.Append(random.Next(100) < emptyPercent ? new string('0', width) : Id(random.Next(1, ids + 1), width));
            }
            return sb.ToString();
        }

        private static List<string> RandomChart(Random random)
        {
            int width = random.Next(2) == 0 ? 2 : 3;
            var lines = new List<string> { $"#BPM {random.Next(40, 400)}" };
            string[] sounds = { "hihat_1.wav", "kick_left.wav", "스네어.wav", "홀드 시작.wav", "홀드 끝.wav", "music.ogg" };
            for (int i = 0; i < sounds.Length; i++) lines.Add($"#WAV{Id(i + 1, width)} {sounds[i]}");
            for (int i = 1; i <= 3; i++) lines.Add($"#BPM{Id(i, width)} {(random.Next(300, 4000) / 10.0).ToString(CultureInfo.InvariantCulture)}");
            for (int i = 1; i <= 3; i++) lines.Add($"#STOP{Id(i, width)} {random.Next(1, 400)}");
            if (random.Next(3) == 0) lines.Add($"#LNOBJ {Id(2, width)}");

            int measures = random.Next(1, 12);
            for (int m = 0; m < measures; m++)
            {
                string prefix = "#" + m.ToString("D3", CultureInfo.InvariantCulture);
                if (random.Next(4) == 0) lines.Add($"{prefix}02:{new[] { "0.5", "0.75", "1.25", "2", "0", "0.3333" }[random.Next(6)]}");
                if (random.Next(5) == 0) lines.Add($"{prefix}03:{random.Next(1, 256):X2}00{random.Next(0, 256):X2}00");
                if (random.Next(4) == 0) lines.Add($"{prefix}08:{RandomData(random, width, 3, 60)}");
                if (random.Next(5) == 0) lines.Add($"{prefix}09:{RandomData(random, width, 3, 70)}");
                for (int n = random.Next(0, 6); n > 0; n--)
                {
                    string channel = random.Next(4) == 0 ? LnChannels[random.Next(LnChannels.Length)] : TapChannels[random.Next(TapChannels.Length)];
                    lines.Add($"{prefix}{channel}:{RandomData(random, width, sounds.Length, 50)}");
                }
            }
            return lines;
        }

        private static void AssertInvariants(BmsChart chart)
        {
            for (int i = 0; i < chart.Notes.Count; i++)
            {
                var note = chart.Notes[i];
                Assert.True(double.IsFinite(note.TimeSeconds) && note.TimeSeconds >= 0.0, $"노트 {i} 시간 {note.TimeSeconds}");
                Assert.True(note.SamplePosition >= 0);
                Assert.Contains(note.ResolvedLane, BmsLaneMapper.AllGameLanes);
                if (i > 0)
                {
                    Assert.True(note.Tick >= chart.Notes[i - 1].Tick, $"노트 {i} 틱 역전");
                    Assert.True(note.TimeSeconds >= chart.Notes[i - 1].TimeSeconds - 1e-9, $"노트 {i} 시간 역전");
                }
                if (note.IsLongNote)
                {
                    Assert.True(note.LongNoteEndTick > note.Tick, $"노트 {i} 롱노트 끝 틱");
                    Assert.True(note.LongNoteEndSamplePosition > note.SamplePosition, $"노트 {i} 롱노트 끝 샘플");
                }
                else
                {
                    Assert.Equal(0, note.LongNoteEndSamplePosition);
                }
            }

            Assert.Equal(chart.Notes.Count, BmsLaneMapper.AllGameLanes.Sum(lane => chart.GetNotesForLane(lane).Count));
            foreach (string lane in BmsLaneMapper.AllGameLanes)
            {
                var laneNotes = chart.GetNotesForLane(lane);
                for (int i = 1; i < laneNotes.Count; i++)
                {
                    Assert.True(laneNotes[i].Tick - laneNotes[i - 1].Tick >= 1e-6, $"{lane} 레인 {i}번째 노트가 겹침");
                }
            }
            for (int i = 1; i < chart.BarLines.Count; i++)
            {
                Assert.True(chart.BarLines[i].Tick > chart.BarLines[i - 1].Tick, $"라인바 {i} 틱 역전");
                Assert.True(chart.BarLines[i].TimeSeconds >= chart.BarLines[i - 1].TimeSeconds - 1e-9, $"라인바 {i} 시간 역전");
            }
        }

        /// <summary>파서의 이진 탐색 타임라인과 별개로, 변속·정지를 처음부터 하나씩 밟아 시간을 구하는 단순 계산.</summary>
        private static double NaiveTime(BmsChart chart, double tick)
        {
            var events = chart.BpmEvents.Where(e => e.PreStopTimeSeconds == null).Select(e => (e.Tick, Stop: false, e.OrderIndex, Value: (double)e.Bpm))
                .Concat(chart.StopEvents.Select(e => (e.Tick, Stop: true, e.OrderIndex, Value: e.StopValue)))
                .OrderBy(e => e.Tick).ThenBy(e => e.OrderIndex);
            double time = 0.0, at = 0.0, bpm = chart.Header.InitialBpm;
            foreach (var e in events)
            {
                // 같은 자리의 정지는 그 자리에 놓인 노트보다 뒤에 걸린다(노트는 멈추기 직전에 친다).
                if (e.Tick > tick + 1e-6 || (e.Stop && e.Tick >= tick - 1e-6)) continue;
                time += (e.Tick - at) / BmsParser.TicksPerMeasure * 240.0 / bpm;
                at = e.Tick;
                if (e.Stop) time += e.Value / 192.0 * 240.0 / bpm;
                else bpm = e.Value;
            }
            return time + (tick - at) / BmsParser.TicksPerMeasure * 240.0 / bpm;
        }

        private static void AssertTime(BmsChart chart, double tick, double actual)
        {
            double expected = NaiveTime(chart, tick);
            Assert.True(Math.Abs(expected - actual) < 1e-6, $"틱 {tick}: 단순 계산 {expected:R}초, 파서 {actual:R}초");
        }

        private static void RunSeeds(int rounds, int firstSeed, Func<Random, string> build, Action<BmsChart> verify)
        {
            for (int seed = firstSeed; seed < firstSeed + rounds; seed++)
            {
                string text = build(new Random(seed));
                try
                {
                    verify(new BmsParser { BgmFileName = "music.ogg" }.Parse(text));
                }
                catch (Exception ex)
                {
                    Assert.Fail($"씨앗 {seed}: {ex.GetType().Name} {ex.Message}\n{text}");
                }
            }
        }

        [Fact]
        public void 무작위_차트에서도_노트와_라인바의_성질이_지켜지고_시간이_단순_계산과_같다()
        {
            RunSeeds(Rounds(400), 1, random => string.Join("\n", RandomChart(random)), chart =>
            {
                AssertInvariants(chart);
                foreach (var note in chart.Notes) AssertTime(chart, note.Tick, note.TimeSeconds);
                foreach (var bar in chart.BarLines) AssertTime(chart, bar.Tick, bar.TimeSeconds);
            });
        }

        [Fact]
        public void 줄_순서를_섞어도_결과가_같다()
        {
            // BMS는 줄 순서에 의미가 없다(같은 마디·채널의 중복 줄과 조건 블록은 예외라 만들지 않음).
            for (int seed = 5000; seed < 5000 + Rounds(200); seed++)
            {
                var random = new Random(seed);
                var lines = RandomChart(random).DistinctBy(l => l.Length > 6 && l[6] == ':' ? l.Substring(0, 6) : l.Split(' ')[0]).ToList();
                string Dump(IEnumerable<string> source) => string.Join("|", new BmsParser().Parse(string.Join("\n", source)).Notes
                    .Select(n => $"{n.SamplePosition},{n.ResolvedLane},{n.IsLongNote},{n.LongNoteEndSamplePosition}").OrderBy(s => s, StringComparer.Ordinal));
                string expected = Dump(lines);
                string actual = Dump(lines.OrderBy(_ => random.Next()).ToList());
                Assert.True(expected == actual, $"씨앗 {seed}: 줄 순서에 따라 결과가 달라짐\n{string.Join("\n", lines)}\n기대 {expected}\n실제 {actual}");
            }
        }

        [Fact]
        public void 글자가_깨진_차트를_읽어도_예외_없이_성질이_지켜진다()
        {
            const string noise = "#:0123456789ABCZz .,-+eE\t\"'*/\uFEFF\u3042\uAC00";
            RunSeeds(Rounds(400), 10000, random =>
            {
                var text = new StringBuilder(string.Join("\n", RandomChart(random)));
                for (int i = random.Next(1, 30); i > 0; i--)
                {
                    int at = random.Next(text.Length);
                    switch (random.Next(4))
                    {
                        case 0: text.Remove(at, Math.Min(random.Next(1, 8), text.Length - at)); break;
                        case 1: text.Insert(at, noise[random.Next(noise.Length)]); break;
                        case 2: text[at] = noise[random.Next(noise.Length)]; break;
                        default: text.Insert(at, new[] { "\n#IF 1\n", "\n#RANDOM 2\n", "\n#ENDIF\n", "\n#ELSE\n", "\n" }[random.Next(5)]); break;
                    }
                }
                return text.ToString();
            }, AssertInvariants);
        }

        [Fact]
        public void 임의의_바이트를_텍스트로_읽어도_예외가_나지_않는다()
        {
            for (int seed = 0; seed < Rounds(400); seed++)
            {
                var random = new Random(seed);
                var bytes = new byte[random.Next(0, 200)];
                random.NextBytes(bytes);
                if (random.Next(3) == 0 && bytes.Length >= 2) { bytes[0] = 0xFF; bytes[1] = 0xFE; } // UTF-16 BOM 뒤 홀수 길이 등
                foreach (var preference in new[] { TextDecoder.Preference.Chart, TextDecoder.Preference.Korean })
                {
                    string text = TextDecoder.Decode(bytes, preference, out string name);
                    Assert.NotNull(text);
                    Assert.False(string.IsNullOrEmpty(name));
                    AssertInvariants(new BmsParser().Parse(text));
                    var lines = text.Split('\n');
                    Assert.NotNull(SongInfoParser.Parse(lines));
                    Assert.NotNull(ModConfigParser.ParseLines(lines));
                }
            }
        }
    }
}
