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
        /// <summary>완성형 한글을 자모로 푼다. 테스트도 게임처럼 Invariant 모드라 <c>string.Normalize</c>는 아무 일도 하지 않는다.</summary>
        private static string Nfd(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in text)
            {
                int s = c - 0xAC00;
                if (s < 0 || s >= 11172) { sb.Append(c); continue; }
                sb.Append((char)(0x1100 + s / 588)).Append((char)(0x1161 + s % 588 / 28));
                if (s % 28 != 0) sb.Append((char)(0x11A7 + s % 28));
            }
            return sb.ToString();
        }

        [Fact]
        public void 테스트는_게임_안의_NET과_같은_Invariant_모드로_돈다()
        {
            // MelonLoader.runtimeconfig.json: System.Globalization.Invariant = true. 이 모드에서는 Normalize가 원문을 그대로 돌려준다.
            // 이 테스트가 실패하면 나머지 테스트가 통과해도 게임에서 동작한다는 근거가 되지 않는다.
            Assert.Equal("\u1100\u1161", "\u1100\u1161".Normalize(NormalizationForm.FormC));
        }

        [Fact]
        public void 모든_완성형_한글과_가나_탁점_악센트를_합친다()
        {
            for (int c = 0xAC00; c < 0xAC00 + 11172; c++)
            {
                string syllable = ((char)c).ToString();
                Assert.Equal(syllable, TextNormalizer.Compose(Nfd(syllable)));
            }
            Assert.Equal("ガールズ パプ ヴ がぎ ゞヾ", TextNormalizer.Compose("カ\u3099ールス\u3099 ハ\u309Aフ\u309A ウ\u3099 か\u3099き\u3099 ゝ\u3099ヽ\u3099"));
            Assert.Equal("Café Yūki ñ Ёй", TextNormalizer.Compose("Cafe\u0301 Yu\u0304ki n\u0303 Е\u0308и\u0306"));
            // 합칠 짝이 없는 결합 부호·홀로 있는 자모는 그대로 둔다.
            Assert.Equal("x\u0301 \u1161가\u11A7 각\u11A8 あ\u3099", TextNormalizer.Compose("x\u0301 \u1161가\u11A7 각\u11A8 あ\u3099"));
        }

        [Fact]
        public void 전각_영문_숫자_기호를_보통_글자로_바꾼다()
        {
            Assert.Equal("AutoPlay=1 # 주석~", TextNormalizer.ToHalfWidth("ＡｕｔｏＰｌａｙ＝１　＃ " + Nfd("주석") + "～"));
            Assert.Equal("ｷｯｸ、。", TextNormalizer.ToHalfWidth("ｷｯｸ、。")); // 반각 가나와 일본어 문장 부호는 대상이 아니다
            Assert.Null(TextNormalizer.ToHalfWidth(null));
        }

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
            Assert.Same(compatibility, TextNormalizer.Compose(compatibility));
            Assert.Null(TextNormalizer.Compose(null));
            Assert.Equal("\u1112\uD800", TextNormalizer.Compose("\u1112\uD800")); // 깨진 서로게이트는 예외 없이 그대로
        }
    }
}
