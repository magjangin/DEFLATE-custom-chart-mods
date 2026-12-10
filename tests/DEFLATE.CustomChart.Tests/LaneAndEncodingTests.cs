using System.Text;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Bms;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public class BmsLaneMapperTests
    {
        [Theory]
        [InlineData("16", "hihat.wav", BmsLaneMapper.HiHat1)]
        [InlineData("13", "hihat_4.wav", BmsLaneMapper.HiHat4)]
        [InlineData("16", "snare.wav", BmsLaneMapper.SnareLeft)]
        [InlineData("11", "Kick.ogg", BmsLaneMapper.KickLeft)]
        [InlineData("12", "kick_right.wav", BmsLaneMapper.KickRight)]
        [InlineData("13", "snare_right.wav", BmsLaneMapper.SnareRight)]
        [InlineData("12", "킥 03.wav", BmsLaneMapper.KickRight)]
        [InlineData("16", "스네어.ogg", BmsLaneMapper.SnareLeft)]
        [InlineData("11", "하이햇 홀드 시작.wav", BmsLaneMapper.HiHat2)]
        [InlineData("14", "anything.wav", BmsLaneMapper.Drop)]
        [InlineData("15", "hihat.wav", null)]
        [InlineData("01", "bgm.wav", null)]
        public void 채널과_키음으로_게임_레인을_정한다(string channel, string keysound, string expected)
        {
            Assert.Equal(expected, BmsLaneMapper.ResolveGameLane(channel, keysound));
        }

        [Fact]
        public void 키음_이름이_가리키는_레인과_열이_다르면_진단값을_돌려준다()
        {
            // kick_left.wav를 1열(16)에 찍으면 1열 킥·스네어 레인(snare_left)에 배치된다.
            Assert.Equal(BmsLaneMapper.SnareLeft, BmsLaneMapper.ResolveGameLane("16", "kick_left.wav"));
            Assert.Equal("kick_left", BmsLaneMapper.KeysoundLaneHintMismatch("kick_left.wav", BmsLaneMapper.SnareLeft));
            Assert.Null(BmsLaneMapper.KeysoundLaneHintMismatch("kick_left.wav", BmsLaneMapper.KickLeft));
            Assert.Equal(BmsLaneMapper.KickLeft, BmsLaneMapper.ResolveGameLane("11", true));
            Assert.Equal(BmsLaneMapper.HiHat2, BmsLaneMapper.ResolveGameLane("11", false));
            Assert.Equal("kick_left", BmsLaneMapper.FindKickSnareLaneHint("samples/kick_left_01.wav"));
            Assert.Null(BmsLaneMapper.FindKickSnareLaneHint("samples/hihat_1.wav"));
        }

        [Theory]
        [InlineData("hihat_2", null, BmsLaneMapper.HiHat2)]
        [InlineData("", "Kick_Right", BmsLaneMapper.KickRight)]
        [InlineData("", "Snare_Left", BmsLaneMapper.SnareLeft)]
        [InlineData("drop", "HiHat_1", BmsLaneMapper.Drop)] // trackID가 열거형 이름보다 우선
        [InlineData("kick_left", "HiHat_1", BmsLaneMapper.KickLeft)] // string 오버로드 직접 호출 시에도 trackID 우선
        [InlineData("beat", "Shake", null)]
        public void trackID나_열거형_이름으로_레인을_판정한다(string trackId, string laneTypeName, string expected)
        {
            // 게임 열거형 타입에 의존하지 않고 이름만 본다(docs/handover/rationale-and-design.md §3-⑤ ⑥). object 오버로드는 ToString()을 쓴다.
            Assert.Equal(expected, BmsLaneMapper.ResolveLaneId(trackId, (object)laneTypeName));
            Assert.Equal(expected, BmsLaneMapper.ResolveLaneId(trackId, laneTypeName));
        }

        [Fact]
        public void BmsChart_GetNotesForLane은_노트_변경시_자동_재인덱싱하고_유효레인_0개여도_안전하다()
        {
            var chart = new BmsChart();
            chart.Notes.Add(new BmsNote { Channel = "99" }); // 유효 레인 없음
            Assert.Empty(chart.GetNotesForLane(BmsLaneMapper.HiHat1));

            chart.Notes.Add(new BmsNote { Channel = "16", ResolvedLane = BmsLaneMapper.HiHat1 });
            Assert.Single(chart.GetNotesForLane(BmsLaneMapper.HiHat1));

            chart.Notes = new System.Collections.Generic.List<BmsNote>
            {
                new BmsNote { Channel = "14", ResolvedLane = BmsLaneMapper.Drop }
            };
            Assert.Empty(chart.GetNotesForLane(BmsLaneMapper.HiHat1));
            Assert.Single(chart.GetNotesForLane(BmsLaneMapper.Drop));
        }
    }

    [Collection("TextDecoder")]
    public class TextDecoderTests
    {
        static TextDecoderTests()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        [Fact]
        public void UTF8과_BOM을_읽는다()
        {
            byte[] utf8 = Encoding.UTF8.GetBytes("#TITLE 홀드 테스트");
            Assert.Equal("#TITLE 홀드 테스트", TextDecoder.Decode(utf8, TextDecoder.Preference.Chart));

            byte[] bom = Encoding.UTF8.GetPreamble().Concat(utf8).ToArray();
            Assert.Equal("#TITLE 홀드 테스트", TextDecoder.Decode(bom, TextDecoder.Preference.Korean));
        }

        [Fact]
        public void ShiftJIS_BMS를_읽는다()
        {
            const string text = "#TITLE 曲名テスト\n#WAV01 ハイハット.wav";
            byte[] sjis = Encoding.GetEncoding(932).GetBytes(text);
            Assert.Equal(text, TextDecoder.Decode(sjis, TextDecoder.Preference.Chart));
            Assert.Equal("shift_jis", TextDecoder.LastEncodingName);
        }

        [Fact]
        public void CP949_info_txt를_읽는다()
        {
            const string text = "title=드림 모드\nartist=화영왕";
            byte[] cp949 = Encoding.GetEncoding(949).GetBytes(text);
            Assert.Equal(text, TextDecoder.Decode(cp949, TextDecoder.Preference.Korean));
        }

        [Fact]
        public void CP949_BMS를_반각_가타카나로_잘못_읽지_않는다()
        {
            // 한글 완성형 바이트(0xB0~0xC8 / 0xA1~0xFE)는 Shift-JIS에서 반각 가타카나로 '오류 없이' 해석된다.
            // 그대로 두면 "홀드 시작.wav" 같은 키음 이름이 깨져 홀드 판정이 조용히 빠진다.
            // 아래 문자열은 모든 바이트가 Shift-JIS로도 유효해(화영왕 → ﾈｭｿｵｿﾕ) 예외 없이 잘못 읽힌다(2026-11-24 확인).
            const string text = "#TITLE 화영왕\n#ARTIST 화영왕\n#WAV01 하이햇.wav\n#WAV02 시작.wav";
            byte[] cp949 = Encoding.GetEncoding(949).GetBytes(text);
            Assert.Equal(text, TextDecoder.Decode(cp949, TextDecoder.Preference.Chart));
        }

        [Fact]
        public void CP949로_저장된_BMS의_키음_홀드가_끝까지_동작한다()
        {
            const string bms = "#BPM 120\n#TITLE 화영왕\n#WAV01 홀드 시작.wav\n#WAV02 홀드 끝.wav\n#00016:0102";
            byte[] cp949 = Encoding.GetEncoding(949).GetBytes(bms);
            var chart = new BmsParser().Parse(TextDecoder.Decode(cp949, TextDecoder.Preference.Chart));
            Assert.True(Assert.Single(chart.Notes).IsLongNote);
        }

        [Fact]
        public void 반각_가타카나가_조금_섞인_일본어_BMS는_ShiftJIS로_유지한다()
        {
            const string text = "#TITLE ﾃｽﾄ 曲名テストです\n#ARTIST 作曲者さん\n#GENRE ジャンル";
            byte[] sjis = Encoding.GetEncoding(932).GetBytes(text);
            Assert.Equal(text, TextDecoder.Decode(sjis, TextDecoder.Preference.Chart));
        }

        [Fact]
        public void 엄격_UTF8_판정은_예외_없이_유효성을_가린다()
        {
            Assert.True(TextDecoder.TryDecodeStrictUtf8(Encoding.UTF8.GetBytes("홀드 ♪ 曲"), out string ok));
            Assert.Equal("홀드 ♪ 曲", ok);

            Assert.True(TextDecoder.TryDecodeStrictUtf8(new byte[0], out string empty));
            Assert.Equal(string.Empty, empty);

            // CP949 한글·잘린 멀티바이트·서로게이트 인코딩(CESU)·과잉 길이 인코딩은 모두 거부
            Assert.False(TextDecoder.TryDecodeStrictUtf8(Encoding.GetEncoding(949).GetBytes("화영왕"), out _));
            Assert.False(TextDecoder.TryDecodeStrictUtf8(new byte[] { 0x41, 0xED, 0x95 }, out _));
            Assert.False(TextDecoder.TryDecodeStrictUtf8(new byte[] { 0xED, 0xA0, 0x80 }, out _));
            Assert.False(TextDecoder.TryDecodeStrictUtf8(new byte[] { 0xC0, 0xAF }, out _));
            Assert.False(TextDecoder.TryDecodeStrictUtf8(null, out _));
        }

        [Fact]
        public void LooksLikeMisdecodedKorean_경계와_ReadAllText_빈경로를_검증한다()
        {
            Assert.False(TextDecoder.LooksLikeMisdecodedKorean(null));
            Assert.False(TextDecoder.LooksLikeMisdecodedKorean("ｱｲｳ")); // 비ASCII 3자 < 4
            Assert.False(TextDecoder.LooksLikeMisdecodedKorean("ｱｲ曲名")); // 4자 중 2자 (절반 이하)
            Assert.True(TextDecoder.LooksLikeMisdecodedKorean("ｱｲｳ曲")); // 4자 중 3자 (절반 초과)
            Assert.Throws<System.ArgumentException>(() => TextDecoder.ReadAllText(string.Empty, TextDecoder.Preference.Chart));
        }

        [Fact]
        public void ReadAllLines_out_오버로드는_공유_LastEncodingName을_바꾸지_않는다()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "deflate_textdecoder_" + System.Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                System.IO.File.WriteAllBytes(path, Encoding.GetEncoding(949).GetBytes("제목=테스트\r\n아티스트=화영왕\r\n"));
                TextDecoder.Decode(Encoding.GetEncoding(932).GetBytes("#TITLE 曲名"), TextDecoder.Preference.Chart);
                Assert.Equal("shift_jis", TextDecoder.LastEncodingName);

                string[] lines = TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean, out string enc);
                Assert.Equal(new[] { "제목=테스트", "아티스트=화영왕" }, lines);
                Assert.Equal("ks_c_5601-1987", enc);
                Assert.Equal("shift_jis", TextDecoder.LastEncodingName);

                Assert.Equal(lines, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
                Assert.Equal("shift_jis", TextDecoder.LastEncodingName);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void 스레드_안전_Decode_오버로드가_인코딩_이름을_정확히_반환한다()
        {
            byte[] utf8 = Encoding.UTF8.GetBytes("#TITLE 테스트");
            Assert.Equal("#TITLE 테스트", TextDecoder.Decode(utf8, TextDecoder.Preference.Chart, out string encUtf8));
            Assert.Equal("utf-8", encUtf8);

            byte[] sjis = Encoding.GetEncoding(932).GetBytes("#TITLE 曲名");
            Assert.Equal("#TITLE 曲名", TextDecoder.Decode(sjis, TextDecoder.Preference.Chart, out string encSjis));
            Assert.Equal("shift_jis", encSjis);

            byte[] cp949 = Encoding.GetEncoding(949).GetBytes("제목=테스트");
            Assert.Equal("제목=테스트", TextDecoder.Decode(cp949, TextDecoder.Preference.Korean, out string encCp949));
            Assert.Equal("ks_c_5601-1987", encCp949);

            string prevLast = TextDecoder.LastEncodingName;
            byte[] invalidBytes = new byte[] { 0x81 };
            TextDecoder.Decode(invalidBytes, TextDecoder.Preference.Chart, out string encFallback);
            Assert.Equal("iso-8859-1 (fallback)", encFallback);
            Assert.Equal(prevLast, TextDecoder.LastEncodingName);
        }

        [Fact]
        public void Decode_NullOrEmptyAndMisdecodedGuard_Safe()
        {
            Assert.Equal(string.Empty, TextDecoder.Decode(null, TextDecoder.Preference.Chart, out string nullEnc));
            Assert.Equal("utf-8", nullEnc);
            Assert.Equal(string.Empty, TextDecoder.Decode(Array.Empty<byte>(), TextDecoder.Preference.Korean, out string emptyEnc));
            Assert.Equal("utf-8", emptyEnc);
            Assert.False(TextDecoder.LooksLikeMisdecodedKorean(null));
            Assert.False(TextDecoder.LooksLikeMisdecodedKorean(string.Empty));
        }
    }
}
