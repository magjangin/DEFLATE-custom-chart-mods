using System.IO;
using System.Linq;
using System.Text;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    /// <summary>맥에서 만든 곡(자모가 분리된 NFD 한글)과 전각 문자가 섞인 info.txt (v1.1.82).</summary>
    public class ComposedTextTests
    {
        private static string Nfd(string text) => text.Normalize(NormalizationForm.FormD);

        [Fact]
        public void 자모가_분리된_차트도_킥_레인과_홀드를_읽는다()
        {
            const string text = "#BPM 120\n#WAV01 킥.wav\n#WAV02 홀드 시작.wav\n#WAV03 홀드 끝.wav\n#00011:01\n#00012:0203";
            Assert.NotEqual(text, Nfd(text));
            string decoded = TextDecoder.Decode(Encoding.UTF8.GetBytes(Nfd(text)), TextDecoder.Preference.Chart, out _);
            Assert.Equal(text, decoded);

            var notes = new BmsParser().Parse(decoded).Notes;
            Assert.Equal(new[] { "kick_left", "hihat_3" }, notes.Select(n => n.ResolvedLane));
            Assert.Equal(new[] { false, true }, notes.Select(n => n.IsLongNote));
        }

        [Fact]
        public void 자모가_분리된_파일_이름도_같은_이름으로_본다()
        {
            Assert.Equal(2, SongAssetRules.CoverRank(Nfd("C:/hwa/노래/커버.jpg")));
            Assert.Equal(2, SongAssetRules.BgaRank(Nfd("영상.mp4")));
            Assert.Equal(0, SongInfoParser.DetectChartDifficultyFromFileName(Nfd("노래_쉬움.bms")));
            Assert.Equal(2, SongInfoParser.DetectChartDifficultyFromFileName(Nfd("노래_하드.bms")));

            var chart = new BmsParser { BgmFileName = Nfd("H:/hwa/노래.ogg") }.Parse("#BPM 120\n#WAV01 노래.wav\n#WAV02 hihat.wav\n#00016:01\n#00111:02");
            Assert.Equal(1, chart.BgmObjectCount);
            Assert.Single(chart.Notes);
        }

        [Fact]
        public void 지정한_차트_파일을_자모_분리와_대소문자에_상관없이_찾아_실제_이름을_돌려준다()
        {
            string onDisk = "C:/hwa/곡/" + Nfd("어려움.BMS");
            var files = new[] { "C:/hwa/곡/info.txt", onDisk };
            Assert.Equal(onDisk, SongAssetRules.FindByComposedName(files, "어려움.bms"));
            Assert.Null(SongAssetRules.FindByComposedName(files, "쉬움.bms"));
            Assert.Null(SongAssetRules.FindByComposedName(null, "a.bms"));
            Assert.Null(SongAssetRules.FindByComposedName(files, ""));
        }

        [Theory]
        [InlineData("제목：봄 노래", "easy＝３", "아티스트 ： 별")]
        [InlineData("제목: 봄 노래", "ｅａｓｙ: ★３", "아티스트: 별")]
        [InlineData("제목 = 봄 노래", "EASY = 3", "아티스트 = 별")]
        public void info_txt의_전각_구분자와_전각_글자를_읽는다(params string[] lines)
        {
            foreach (var source in new[] { lines, lines.Select(Nfd).ToArray() })
            {
                string text = TextDecoder.Decode(Encoding.UTF8.GetBytes(string.Join("\r\n", source)), TextDecoder.Preference.Korean, out _);
                var info = SongInfoParser.Parse(text.Split('\n').Select(l => l.TrimEnd('\r')));
                Assert.Equal("봄 노래", info.Title);
                Assert.Equal("별", info.Artist);
                Assert.Equal(3, info.EasyLevel);
            }
        }

        [Fact]
        public void 값에_든_전각_글자와_합칠_것이_없는_글은_그대로_둔다()
        {
            // 제목의 전각 글자는 만든 사람이 고른 모양이므로 바꾸지 않는다. 호환 한자(U+F900 구역)도 NFC로 바뀌지 않아야 한다.
            Assert.Equal("ＡＢＣ：夜", SongInfoParser.Parse(new[] { "title：ＡＢＣ：夜" }).Title);
            const string compatibility = "\uF9D1 曲名 ｷｯｸ";
            Assert.Same(compatibility, TextDecoder.ComposeHangul(compatibility));
            Assert.Null(TextDecoder.ComposeHangul(null));
            Assert.Equal("\u1112\uD800", TextDecoder.ComposeHangul("\u1112\uD800")); // 깨진 서로게이트는 예외 없이 그대로
        }
    }
}
