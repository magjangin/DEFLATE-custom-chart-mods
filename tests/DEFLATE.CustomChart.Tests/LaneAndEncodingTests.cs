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
        public static TheoryData<string> AppendEncodings => new TheoryData<string> { "utf-8", "utf-8-bom", "utf-16le", "utf-16be", "utf-32le", "utf-32be", "cp949" };

        private static byte[] EncodeWithBom(string kind, string text)
        {
            Encoding enc = kind switch
            {
                "utf-8" => new UTF8Encoding(false),
                "utf-8-bom" => new UTF8Encoding(true),
                "utf-16le" => new UnicodeEncoding(false, true),
                "utf-16be" => new UnicodeEncoding(true, true),
                "utf-32le" => new UTF32Encoding(false, true),
                "utf-32be" => new UTF32Encoding(true, true),
                _ => Cp949(),
            };
            var bytes = new List<byte>(enc.GetPreamble());
            bytes.AddRange(enc.GetBytes(text));
            return bytes.ToArray();
        }

        private static Encoding Cp949()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(949);
        }

        [Theory]
        [MemberData(nameof(AppendEncodings))]
        public void 덧붙인_줄은_원래_파일의_인코딩으로_이어져_다시_읽힌다(string kind)
        {
            string path = Path.Combine(Path.GetTempPath(), "deflate-append-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                // 파일 끝에 줄바꿈이 없어도 앞줄에 붙지 않게 호출하는 쪽이 빈 줄을 먼저 넣는다(ModConfig.AppendMissingKeys와 같은 모양).
                File.WriteAllBytes(path, EncodeWithBom(kind, "# 오토 플레이\r\nAutoPlay=1"));
                TextDecoder.AppendLines(path, new[] { "", "# Added", "LogLevel=2" });
                TextDecoder.AppendLines(path, new[] { "", "BlockSave=0" });

                var lines = TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean);
                Assert.Equal(new[] { "# 오토 플레이", "AutoPlay=1", "# Added", "LogLevel=2", "", "BlockSave=0" }, lines);
                var parsed = ModConfigParser.ParseLines(lines);
                Assert.Equal(2, parsed.Values.LogLevel);
                Assert.Empty(parsed.UnreadableLines);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void 옛_버전이_UTF8을_섞어_길이가_홀수인_UTF16_파일에도_이어_쓸_수_있다()
        {
            string path = Path.Combine(Path.GetTempPath(), "deflate-append-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var bytes = new List<byte>(EncodeWithBom("utf-16le", "AutoPlay=1\r\n"));
                bytes.AddRange(Encoding.ASCII.GetBytes("LogLevel=0\r\n\n")); // 13바이트: 글자 경계가 어긋난 상태
                File.WriteAllBytes(path, bytes.ToArray());

                TextDecoder.AppendLines(path, new[] { "", "LogLevel=2" });
                var parsed = ModConfigParser.ParseLines(TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
                Assert.True(parsed.Values.AutoPlay);
                Assert.Equal(2, parsed.Values.LogLevel);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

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

        [Theory]
        [InlineData(932, "title: さくら", false)]
        [InlineData(932, "title: 夜に駆ける\nartist: YOASOBI", false)]
        [InlineData(932, "title: メルト", false)]
        [InlineData(932, "title: どりーむもーど", false)]
        [InlineData(949, "제목: 봄", false)]
        [InlineData(949, "제목: 겨울밤\n아티스트: 별", false)]
        [InlineData(932, "#TITLE 夜\n#WAV01 kick.wav", true)]
        [InlineData(949, "#WAV01 킥.wav\n#WAV02 hihat.wav", true)] // '킥'(C5 B1)은 올바른 UTF-8 'ű'이기도 하다
        [InlineData(949, "#TITLE 봄\n#WAV01 킥.wav", true)]
        [InlineData(949, "#WAV01 홀드 시작.wav\n#WAV02 홀드 끝.wav", true)]
        [InlineData(65001, "#TITLE Yūki\n#WAV01 kick.wav", true)] // 진짜 UTF-8 라틴 확장은 그대로 둔다
        [InlineData(65001, "title: Café ű", false)]
        public void BOM_없는_짧은_파일도_저장한_글자_그대로_읽는다(int codePage, string text, bool chart)
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            var preference = chart ? TextDecoder.Preference.Chart : TextDecoder.Preference.Korean;
            byte[] bytes = System.Text.Encoding.GetEncoding(codePage).GetBytes(text);
            Assert.Equal(text, TextDecoder.Decode(bytes, preference, out _));
        }

        [Theory]
        [InlineData(932, "title: ", false, 100)]
        [InlineData(949, "title: ", false, 99)]
        [InlineData(932, "#TITLE ", true, 100)]
        [InlineData(949, "#TITLE ", true, 99)]
        public void 무작위_제목의_인코딩을_거의_항상_맞힌다(int codePage, string prefix, bool chart, int minimumPercent)
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            var encoding = System.Text.Encoding.GetEncoding(codePage);
            var preference = chart ? TextDecoder.Preference.Chart : TextDecoder.Preference.Korean;
            string letters = codePage == 932
                ? "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをんアイウエオカキクケコ夜空星月花風雪海心愛夢光影音楽舞桜千本恋"
                : "가나다라마바사아자차카타파하봄여름을겨울밤별달꽃바람눈바다마음사랑꿈빛그림자음악춤노래소년녀";
            var random = new Random(81);
            int ok = 0;
            const int count = 2000;
            for (int i = 0; i < count; i++)
            {
                // 한 글자짜리는 바이트만으로 UTF-8과 가를 수 없는 것이 있어(‘카’ = ‘ī’) 두 글자부터 본다.
                var title = new char[random.Next(2, 9)];
                for (int c = 0; c < title.Length; c++) title[c] = letters[random.Next(letters.Length)];
                string text = prefix + new string(title);
                if (TextDecoder.Decode(encoding.GetBytes(text), preference, out _) == text) ok++;
            }
            Assert.True(ok * 100 >= count * minimumPercent, $"{count}개 중 {ok}개만 맞음");
        }

        [Fact]
        public void ReadAllText는_빈_경로를_거부한다()
        {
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
        }

        [Fact]
        public void 키음_경로의_백슬래시_디렉터리명은_플랫폼과_무관하게_파일명에서_제외된다()
        {
            Assert.False(BmsLaneMapper.IsKickSnareKeysound(@"kick_pack\hihat.wav"));
            Assert.False(BmsLaneMapper.IsKickSnareKeysound("snare_dir/hihat.wav"));
            Assert.True(BmsLaneMapper.IsKickSnareKeysound(@"hihat_dir\kick_left.wav"));
            Assert.Equal(BmsLaneMapper.KickLeft, BmsLaneMapper.FindKickSnareLaneHint(@"snare_left\kick_left.wav"));
        }

        [Fact]
        public void BmsDiagnostics_CountObjects는_0이하_폭이나_null에서_무한루프_없이_0을_반환한다()
        {
            Assert.Equal(0, BmsDiagnostics.CountObjects("0102", 0, 0));
            Assert.Equal(0, BmsDiagnostics.CountObjects("0102", 0, -2));
            Assert.Equal(0, BmsDiagnostics.CountObjects(null, 0, 2));
            Assert.Equal(2, BmsDiagnostics.CountObjects("010002", 0, 2));
        }

        [Fact]
        public void TextDecoder_비율_헬퍼는_null과_빈_배열에서_0을_반환한다()
        {
            Assert.Equal(0.0, TextDecoder.OddRatioAsShiftJis(null));
            Assert.Equal(0.0, TextDecoder.OddRatioAsShiftJis(Array.Empty<byte>()));
            Assert.Equal(0.0, TextDecoder.OddRatioAsCp949(null));
            Assert.Equal(0.0, TextDecoder.OddRatioAsCp949(Array.Empty<byte>()));
        }

        [Fact]
        public void ResolveLaneId는_trackID를_우선하고_알_수_없는_입력은_null을_반환한다()
        {
            Assert.Equal(BmsLaneMapper.HiHat2, BmsLaneMapper.ResolveLaneId("track_hihat_2", "Kick_Right"));
            Assert.Equal(BmsLaneMapper.KickRight, BmsLaneMapper.ResolveLaneId("unknown", "Kick_Right"));
            Assert.Equal(BmsLaneMapper.Drop, BmsLaneMapper.ResolveLaneId("", "Lane_Drop"));
            Assert.Null(BmsLaneMapper.ResolveLaneId(null, (string)null));
            Assert.Null(BmsLaneMapper.ResolveLaneId("beat", "UnknownLane"));
        }

        [Fact]
        public void ReadAllBytesShared는_빈_파일과_일반_파일을_플랫폼과_무관하게_읽는다()
        {
            string emptyPath = System.IO.Path.GetTempFileName();
            string textPath = System.IO.Path.GetTempFileName();
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes("hello-deflate");
                System.IO.File.WriteAllBytes(textPath, payload);

                Assert.Empty(TextDecoder.ReadAllBytesShared(emptyPath));
                Assert.Equal(payload, TextDecoder.ReadAllBytesShared(textPath));
            }
            finally
            {
                System.IO.File.Delete(emptyPath);
                System.IO.File.Delete(textPath);
            }
        }

        [Fact]
        public void ReadAllBytesShared는_다른_프로세스가_쓰기로_열어둔_파일도_읽는다()
        {
            string path = System.IO.Path.GetTempFileName();
            try
            {
                byte[] payload = Encoding.UTF8.GetBytes("shared-write-payload");
                using (var writer = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                {
                    writer.Write(payload, 0, payload.Length);
                    writer.Flush();

                    byte[] read = TextDecoder.ReadAllBytesShared(path);
                    Assert.Equal(payload, read);
                }
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void Decode_오버로드는_병렬_호출에서도_인코딩과_결과가_안정적이다()
        {
            byte[] utf8 = Encoding.UTF8.GetBytes("#TITLE 병렬테스트");
            byte[] sjis = Encoding.GetEncoding(932).GetBytes("#TITLE 並列曲名");
            byte[] cp949 = Encoding.GetEncoding(949).GetBytes("제목=병렬");

            System.Threading.Tasks.Parallel.For(0, 24, i =>
            {
                int mode = i % 3;
                if (mode == 0)
                {
                    Assert.Equal("#TITLE 병렬테스트", TextDecoder.Decode(utf8, TextDecoder.Preference.Chart, out string enc));
                    Assert.Equal("utf-8", enc);
                }
                else if (mode == 1)
                {
                    Assert.Equal("#TITLE 並列曲名", TextDecoder.Decode(sjis, TextDecoder.Preference.Chart, out string enc));
                    Assert.Equal("shift_jis", enc);
                }
                else
                {
                    Assert.Equal("제목=병렬", TextDecoder.Decode(cp949, TextDecoder.Preference.Korean, out string enc));
                    Assert.Equal("ks_c_5601-1987", enc);
                }
            });
        }

        [Fact]
        public void SongAssetRules_AppleDouble_및_시스템_폴더를_대소문자와_경로구분자_무관하게_제외한다()
        {
            Assert.True(SongAssetRules.IsIgnoredFileName("._cover.png"));
            Assert.True(SongAssetRules.IsIgnoredFileName(@"hwa\album\._song.bms"));
            Assert.True(SongAssetRules.IsIgnoredFileName("hwa/album/.ds_store"));
            Assert.False(SongAssetRules.IsIgnoredFileName("hwa/album/cover.png"));

            Assert.True(SongAssetRules.IsIgnoredDirectoryName(@"hwa\__macosx\"));
            Assert.True(SongAssetRules.IsIgnoredDirectoryName("hwa/.git"));
            Assert.True(SongAssetRules.IsIgnoredDirectoryName(@"hwa\$recycle.bin"));
            Assert.True(SongAssetRules.IsIgnoredDirectoryName("hwa/System Volume Information/"));
            Assert.False(SongAssetRules.IsIgnoredDirectoryName("hwa/MyAlbum"));
        }

        [Fact]
        public void BuildFileUri는_확장경로_UNC_퍼센트리터럴_구분자전용_경계를_안전하게_처리한다()
        {
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri(""));
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri("   "));
            Assert.Equal(string.Empty, SongAssetRules.BuildFileUri(@"\\\///"));

            string extUri = SongAssetRules.BuildFileUri(@"\\?\C:\a%41b\song.mp4");
            Assert.Contains("a%2541b", extUri);
            Assert.DoesNotContain("//?/", extUri);

            string uncUri = SongAssetRules.BuildFileUri(@"\\?\UNC\server\share\dir\a b.mp4");
            Assert.StartsWith("file://server/share/", uncUri);
            Assert.Contains("a%20b.mp4", uncUri);
        }

        [Theory]
        [InlineData(@"\\.\C:\hwa\song.ogg", "file:///C:/hwa/song.ogg")]
        [InlineData("//?/unc/server/share/a%41b.mp4", "file://server/share/a%2541b.mp4")]
        [InlineData(@"c:\hwa\song.mp4", "file:///c:/hwa/song.mp4")]
        [InlineData("//?/H:/hwa/a%20b.mp4", "file:///H:/hwa/a%2520b.mp4")]
        public void BuildFileUri는_장치접두사_소문자드라이브_포워드슬래시_확장경로를_OS무관하게_처리한다(string input, string expected)
        {
            Assert.Equal(expected, SongAssetRules.BuildFileUri(input));
        }

        [Fact]
        public void BuildFileUri는_삼중슬래시_루트경로를_UNC호스트로_오판하지_않는다()
        {
            string uri = SongAssetRules.BuildFileUri("///hwa/song.ogg");
            Assert.DoesNotContain("file://hwa/", uri);
            Assert.StartsWith("file:///", uri);
            Assert.EndsWith("/hwa/song.ogg", uri);
        }

        [Fact]
        public void TextDecoder_AppendLines는_4바이트_미만_및_빈_파일에도_안전하게_추가한다()
        {
            string path = Path.Combine(Path.GetTempPath(), "deflate-short-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllBytes(path, Array.Empty<byte>());
                TextDecoder.AppendLines(path, new[] { "a=1" });
                Assert.Equal(new[] { "a=1" }, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));

                File.WriteAllBytes(path, Encoding.UTF8.GetBytes("x"));
                TextDecoder.AppendLines(path, new[] { "", "b=2" });
                Assert.Equal(new[] { "x", "b=2" }, TextDecoder.ReadAllLines(path, TextDecoder.Preference.Korean));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void TextDecoder_Decode는_5종_BOM과_짧은_바이트_경계를_정확히_구분한다()
        {
            Assert.Equal("A", TextDecoder.Decode(new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x41, 0x00, 0x00, 0x00 }, TextDecoder.Preference.Chart, out string enc32Le));
            Assert.Equal("utf-32le (BOM)", enc32Le);

            Assert.Equal("A", TextDecoder.Decode(new byte[] { 0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x41 }, TextDecoder.Preference.Chart, out string enc32Be));
            Assert.Equal("utf-32be (BOM)", enc32Be);

            Assert.Equal("A", TextDecoder.Decode(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, TextDecoder.Preference.Chart, out string enc8));
            Assert.Equal("utf-8 (BOM)", enc8);

            Assert.Equal("A", TextDecoder.Decode(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, TextDecoder.Preference.Chart, out string enc16Le));
            Assert.Equal("utf-16le (BOM)", enc16Le);

            Assert.Equal("A", TextDecoder.Decode(new byte[] { 0xFE, 0xFF, 0x00, 0x41 }, TextDecoder.Preference.Chart, out string enc16Be));
            Assert.Equal("utf-16be (BOM)", enc16Be);

            Assert.Equal("x", TextDecoder.Decode(new byte[] { 0x78 }, TextDecoder.Preference.Chart, out string enc1));
            Assert.Equal("utf-8", enc1);
            Assert.Equal("xy", TextDecoder.Decode(new byte[] { 0x78, 0x79 }, TextDecoder.Preference.Chart, out string enc2));
            Assert.Equal("utf-8", enc2);
            Assert.Equal("xyz", TextDecoder.Decode(new byte[] { 0x78, 0x79, 0x7A }, TextDecoder.Preference.Chart, out string enc3));
            Assert.Equal("utf-8", enc3);
        }
    }
}
