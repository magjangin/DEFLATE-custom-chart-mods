using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Unicode;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 텍스트 파일(BMS 차트, info.txt, config.txt)을 인코딩 자동 판별로 읽습니다.
    /// <para>
    /// 순서: BOM(UTF-32/UTF-8/UTF-16) → 엄격 UTF-8 → 우선 코드페이지 → 나머지 코드페이지 → Latin-1.
    /// BMS는 일본어권 배포가 많아 Shift-JIS(932)를, info.txt/config.txt는 메모장 ANSI 저장이 많아 CP949를 먼저 봅니다.
    /// 예전에는 <see cref="File.ReadAllText(string)"/>(UTF-8 고정)만 써서 Shift-JIS BMS의 제목·<c>#WAV</c> 키음 파일명이 깨졌고,
    /// 키음 이름으로 정하는 홀드/킥·스네어 판정까지 틀어질 수 있었습니다(docs/handover/audit-history.md §9).
    /// </para>
    /// 순수 .NET 코드라 게임 타입을 참조하지 않습니다(업데이트 영향 없음).
    /// </summary>
    public static class TextDecoder
    {
        public enum Preference
        {
            /// <summary>BMS 차트: Shift-JIS → CP949 → GB18030.</summary>
            Chart,
            /// <summary>info.txt / config.txt: CP949 → Shift-JIS → GB18030.</summary>
            Korean,
        }

        private static readonly int[] ChartCodePages = { 932, 949, 54936 };
        private static readonly int[] KoreanCodePages = { 949, 932, 54936 };

        private static readonly UTF32Encoding Utf32Be = new UTF32Encoding(true, false);
        private static readonly ConcurrentDictionary<int, Encoding> StrictEncodingCache = new ConcurrentDictionary<int, Encoding>();
        private static volatile bool _providerRegistered;

        /// <summary>
        /// 마지막 <see cref="Decode(byte[], Preference)"/>/<see cref="ReadAllText(string, Preference)"/> 호출에서 고른 인코딩 이름 (로그용, 하위 호환).
        /// 공유 정적 상태라 여러 곳에서 읽으면 섞인다 — 새 코드는 <c>out string encodingName</c> 오버로드를 쓴다.
        /// <see cref="ReadAllLines(string, Preference)"/>는 v1.1.34부터 이 값을 바꾸지 않는다.
        /// </summary>
        public static string LastEncodingName { get; private set; } = "utf-8";

        public static string ReadAllText(string path, Preference preference)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            byte[] bytes = File.ReadAllBytes(path);
            return Decode(bytes, preference);
        }

        /// <summary>공유 정적 상태를 변경하지 않고 파일을 읽어 텍스트와 인코딩 이름을 반환하는 스레드 안전 오버로드.</summary>
        public static string ReadAllText(string path, Preference preference, out string encodingName)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            byte[] bytes = File.ReadAllBytes(path);
            return Decode(bytes, preference, out encodingName);
        }

        public static string[] ReadAllLines(string path, Preference preference)
        {
            return ReadAllLines(path, preference, out _);
        }

        /// <summary>공유 정적 상태를 바꾸지 않고 줄 단위로 읽는 오버로드 (config.txt·info.txt 로더용).</summary>
        public static string[] ReadAllLines(string path, Preference preference, out string encodingName)
        {
            string text = ReadAllText(path, preference, out encodingName);
            var lines = new System.Collections.Generic.List<string>();
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lines.Add(line);
                }
            }
            return lines.ToArray();
        }

        /// <summary>
        /// 기존 텍스트 파일 끝에 줄을 덧붙입니다. 파일에 UTF-16/UTF-32 BOM이 있으면 그 인코딩으로, 아니면 UTF-8(BOM 없음)로 씁니다.
        /// <para>
        /// <see cref="File.AppendAllLines(string, System.Collections.Generic.IEnumerable{string})"/>는 늘 UTF-8로 써서, 메모장 '유니코드'(UTF-16)로
        /// 저장한 config.txt 뒤에 붙이면 그 부분이 깨진 글자로 읽혔다. 덧붙인 키가 계속 "없는 키"로 보여 실행할 때마다 파일이 늘어났다(v1.1.76 수정).
        /// CP949/Shift-JIS 파일에는 ASCII만 덧붙여야 안전하다(호출하는 쪽 책임).
        /// </para>
        /// </summary>
        public static void AppendLines(string path, System.Collections.Generic.IEnumerable<string> lines)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            using (var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                Encoding encoding = DetectBomEncoding(stream);
                stream.Seek(0, SeekOrigin.End);
                // 옛 버전이 UTF-8 바이트를 섞어 놓은 UTF-16 파일은 길이가 홀수일 수 있다 — 글자 경계를 맞춰야 이어 쓴 줄이 읽힌다.
                int unit = encoding is UTF32Encoding ? 4 : encoding is UnicodeEncoding ? 2 : 1;
                while (stream.Position % unit != 0) stream.WriteByte(0);
                var text = new StringBuilder();
                foreach (string line in lines) text.Append(line).Append(Environment.NewLine);
                byte[] bytes = encoding.GetBytes(text.ToString());
                stream.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>파일 앞 4바이트의 BOM으로 덧붙일 때 쓸 인코딩을 고릅니다(GetBytes는 BOM을 쓰지 않음).</summary>
        private static Encoding DetectBomEncoding(Stream stream)
        {
            stream.Seek(0, SeekOrigin.Begin);
            int b0 = stream.ReadByte(), b1 = stream.ReadByte(), b2 = stream.ReadByte(), b3 = stream.ReadByte();
            if (b0 == 0xFF && b1 == 0xFE) return b2 == 0x00 && b3 == 0x00 ? Encoding.UTF32 : Encoding.Unicode;
            if (b0 == 0x00 && b1 == 0x00 && b2 == 0xFE && b3 == 0xFF) return Utf32Be;
            if (b0 == 0xFE && b1 == 0xFF) return Encoding.BigEndianUnicode;
            return new UTF8Encoding(false);
        }

        public static string Decode(byte[] bytes, Preference preference)
        {
            string text = Decode(bytes, preference, out string encodingName);
            LastEncodingName = encodingName;
            return text;
        }

        /// <summary>공유 정적 상태를 변경하지 않고 디코딩 결과와 선택된 인코딩 이름을 함께 반환하는 스레드 안전 오버로드.</summary>
        public static string Decode(byte[] bytes, Preference preference, out string encodingName)
        {
            if (bytes == null || bytes.Length == 0)
            {
                encodingName = "utf-8";
                return string.Empty;
            }

            // BOM (UTF-32 LE는 FF FE 00 00으로 시작하므로 UTF-16 LE(FF FE)보다 먼저 확인해야 한다)
            if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
            {
                encodingName = "utf-32le (BOM)";
                return Encoding.UTF32.GetString(bytes, 4, bytes.Length - 4);
            }
            if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
            {
                encodingName = "utf-32be (BOM)";
                return Utf32Be.GetString(bytes, 4, bytes.Length - 4);
            }
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encodingName = "utf-8 (BOM)";
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                encodingName = "utf-16le (BOM)";
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                encodingName = "utf-16be (BOM)";
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            // 엄격 UTF-8 (ASCII 전용 파일도 여기서 끝난다)
            if (TryDecodeStrictUtf8(bytes, out string utf8))
            {
                encodingName = "utf-8";
                return utf8;
            }

            EnsureCodePagesProvider();
            int[] candidates = preference == Preference.Chart ? ChartCodePages : KoreanCodePages;
            foreach (int codePage in candidates)
            {
                try
                {
                    var enc = GetStrictEncoding(codePage);
                    string text = enc.GetString(bytes);

                    // CP949 한글 완성형(0xB0~0xC8 / 0xA1~0xDF)은 Shift-JIS에서 반각 가타카나 두 글자로 '오류 없이' 읽힌다
                    // (완성형 2350자 중 약 2/3). 그대로 받으면 한국어 BMS의 제목·키음 이름("홀드 시작.wav" 등)이 깨져
                    // 홀드·킥/스네어 판정이 조용히 빠진다. 비ASCII 글자 대부분이 반각 가타카나면 CP949로 다시 읽어 본다.
                    if (codePage == 932 && LooksLikeMisdecodedKorean(text) && TryDecode(949, bytes, out string korean, out string koreanWebName))
                    {
                        encodingName = koreanWebName;
                        return korean;
                    }

                    encodingName = enc.WebName;
                    return text;
                }
                catch (DecoderFallbackException)
                {
                    // 이 코드페이지로 해석할 수 없는 바이트 → 다음 후보
                }
                catch (Exception)
                {
                    // 코드페이지 미지원(플랫폼) → 다음 후보
                }
            }

            // 최후: Latin-1은 모든 바이트를 문자로 대응시키므로 실패하지 않는다(ASCII 부분은 그대로 보존).
            encodingName = "iso-8859-1 (fallback)";
            return Encoding.Latin1.GetString(bytes);
        }

        /// <summary>
        /// 예외 없이 엄격 UTF-8 판정·디코딩. 예전에는 <c>UTF8Encoding(throwOnInvalid)</c>의 <see cref="DecoderFallbackException"/>으로
        /// 판정해, UTF-8이 아닌 파일(Shift-JIS/CP949 BMS·메모장 ANSI info.txt)마다 예외가 한 번씩 던져졌다(게임 시작 시 hwa/ 스캔에서 곡 수만큼).
        /// <see cref="Utf8.ToUtf16(ReadOnlySpan{byte}, Span{char}, out int, out int, bool, bool)"/>로 상태 코드만 본다(v1.1.34).
        /// </summary>
        internal static bool TryDecodeStrictUtf8(byte[] bytes, out string text)
        {
            text = null;
            if (bytes == null) return false;
            if (bytes.Length == 0)
            {
                text = string.Empty;
                return true;
            }
            // UTF-16 코드 단위 수는 UTF-8 바이트 수를 넘지 않는다. ArrayPool로 대용량 차트 스캔 시 힙 할당을 줄인다.
            char[] buffer = ArrayPool<char>.Shared.Rent(bytes.Length);
            try
            {
                var status = Utf8.ToUtf16(bytes, buffer.AsSpan(0, bytes.Length), out int read, out int written, replaceInvalidSequences: false, isFinalBlock: true);
                if (status != OperationStatus.Done || read != bytes.Length) return false;
                text = new string(buffer, 0, written);
                return true;
            }
            finally
            {
                ArrayPool<char>.Shared.Return(buffer);
            }
        }

        private static Encoding GetStrictEncoding(int codePage)
        {
            return StrictEncodingCache.GetOrAdd(codePage,
                cp => Encoding.GetEncoding(cp, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback));
        }

        /// <summary>
        /// Shift-JIS로 읽은 결과가 '한국어를 잘못 읽은 것'처럼 보이는지. 실제 일본어 BMS는 비ASCII의 대부분이
        /// 히라가나·가타카나(전각)·한자이고 반각 가타카나는 드물다. 비ASCII가 4글자 이상이고 그 절반 넘게 반각 가타카나면 의심한다.
        /// </summary>
        private const char HalfWidthKanaFirst = (char)0xFF61; // ｡
        private const char HalfWidthKanaLast = (char)0xFF9F;  // ﾟ

        internal static bool LooksLikeMisdecodedKorean(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            int nonAscii = 0, halfWidthKana = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < 0x80) continue;
                nonAscii++;
                if (c >= HalfWidthKanaFirst && c <= HalfWidthKanaLast) halfWidthKana++;
            }
            return nonAscii >= 4 && halfWidthKana * 2 > nonAscii;
        }

        private static bool TryDecode(int codePage, byte[] bytes, out string text, out string webName)
        {
            try
            {
                var enc = GetStrictEncoding(codePage);
                text = enc.GetString(bytes);
                webName = enc.WebName;
                return true;
            }
            catch (Exception)
            {
                text = null;
                webName = null;
                return false;
            }
        }

        private static void EnsureCodePagesProvider()
        {
            if (_providerRegistered) return;
            try
            {
                // .NET 6 공유 프레임워크에 포함된 System.Text.Encoding.CodePages 제공자 (932/949/54936 사용에 필요)
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            }
            catch (Exception)
            {
                // 등록 실패 시 GetEncoding이 예외를 내고 Latin-1 폴백으로 내려간다.
            }
            _providerRegistered = true;
        }
    }
}
