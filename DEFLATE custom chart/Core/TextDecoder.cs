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
    /// 순서: BOM(UTF-32/UTF-8/UTF-16) → 엄격 UTF-8 → Shift-JIS/CP949 중 더 자연스럽게 읽히는 쪽 → GB18030 → Latin-1.
    /// 둘의 자연스러움이 같으면 BMS는 Shift-JIS(932, 일본어권 배포가 많음), info.txt/config.txt는 CP949(메모장 ANSI 저장이 많음)를 고릅니다.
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
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly ConcurrentDictionary<int, Encoding> StrictEncodingCache = new ConcurrentDictionary<int, Encoding>();
        private static readonly object CodePagesLock = new object();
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
            byte[] bytes = ReadAllBytesShared(path);
            return Decode(bytes, preference);
        }

        /// <summary>공유 정적 상태를 변경하지 않고 파일을 읽어 텍스트와 인코딩 이름을 반환하는 스레드 안전 오버로드.</summary>
        public static string ReadAllText(string path, Preference preference, out string encodingName)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
            byte[] bytes = ReadAllBytesShared(path);
            return Decode(bytes, preference, out encodingName);
        }

        /// <summary>
        /// 곡 파일(채보·이미지·info.txt)을 읽습니다. File.ReadAllBytes는 쓰기 공유를 허용하지 않아, 편집기나 변환기가 파일을 열어 둔 동안
        /// 곡을 고르면 "다른 프로세스에서 사용 중"으로 실패했습니다. 설정 파일에는 쓰지 마세요: 저장하는 중에 반쯤 읽으면 값이 기본값으로 돌아갑니다.
        /// </summary>
        public static byte[] ReadAllBytesShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int initialCapacity = 0;
                if (stream.CanSeek)
                {
                    long len = stream.Length;
                    if (len > 0) initialCapacity = (int)Math.Min(len, int.MaxValue);
                }
                using (var buffer = new MemoryStream(initialCapacity))
                {
                    stream.CopyTo(buffer);
                    return buffer.Length == buffer.Capacity ? buffer.GetBuffer() : buffer.ToArray();
                }
            }
        }

        public static string[] ReadAllLines(string path, Preference preference)
        {
            return ReadAllLines(path, preference, out _);
        }

        /// <summary>공유 정적 상태를 바꾸지 않고 줄 단위로 읽는 오버로드 (config.txt·info.txt 로더용).</summary>
        public static string[] ReadAllLines(string path, Preference preference, out string encodingName)
        {
            return SplitLines(ReadAllText(path, preference, out encodingName));
        }

        /// <summary>
        /// config.txt용. 편집기가 저장하는 중이면 일부러 <see cref="IOException"/>을 냅니다 — 반쯤 저장된 파일을 읽으면 아직 안 쓰인 설정이 기본값으로 바뀝니다.
        /// </summary>
        public static string[] ReadSettingsLines(string path)
        {
            return SplitLines(Decode(File.ReadAllBytes(path), Preference.Korean, out _));
        }

        private static string[] SplitLines(string text)
        {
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
            if (lines == null) return;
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
            return Utf8NoBom;
        }

        public static string Decode(byte[] bytes, Preference preference)
        {
            string text = Decode(bytes, preference, out string encodingName);
            LastEncodingName = encodingName;
            return text;
        }

        /// <summary>공유 정적 상태를 변경하지 않고 디코딩 결과와 선택된 인코딩 이름을 함께 반환하는 스레드 안전 오버로드.</summary>
        public static string Decode(byte[] bytes, Preference preference, out string encodingName) =>
            TextNormalizer.Compose(DecodeRaw(bytes, preference, out encodingName)); // 맥에서 만든 파일의 자모 분리(NFD)를 합친다

        private static string DecodeRaw(byte[] bytes, Preference preference, out string encodingName)
        {
            if (bytes == null || bytes.Length == 0)
            {
                encodingName = "utf-8";
                return string.Empty;
            }

            if (TryDecodeBom(bytes, out string bomText, out encodingName)) return bomText;

            // 엄격 UTF-8 (ASCII 전용 파일도 여기서 끝난다)
            if (TryDecodeStrictUtf8(bytes, out string utf8))
            {
                // CP949 '킥'(C5 B1)은 올바른 UTF-8 'ű'이기도 하다. 비ASCII가 '킥.wav' 하나뿐인 차트는 UTF-8로 읽혀 킥 레인 판정이 빠졌다.
                // 바이트만으로는 "Yūki" 같은 진짜 UTF-8과 가를 수 없으므로, CP949로 읽었을 때 판정에 쓰는 키음 이름이 나올 때만 그쪽을 고른다.
                if (preference == Preference.Chart && HasOnlyLatinExtendedNonAscii(utf8) &&
                    TryDecode(949, bytes, out string koreanChart, out string koreanChartName) && HasKoreanKeysoundName(koreanChart))
                {
                    encodingName = koreanChartName;
                    return koreanChart;
                }
                encodingName = "utf-8";
                return utf8;
            }

            int[] candidates = preference == Preference.Chart ? ChartCodePages : KoreanCodePages;
            if (TryDecodeJapaneseOrKorean(bytes, preferJapanese: candidates[0] == 932, out string legacy, out encodingName)) return legacy;

            if (TryDecode(candidates[candidates.Length - 1], bytes, out string chinese, out string chineseName))
            {
                encodingName = chineseName;
                return chinese;
            }

            // 최후: Latin-1은 모든 바이트를 문자로 대응시키므로 실패하지 않는다(ASCII 부분은 그대로 보존).
            encodingName = "iso-8859-1 (fallback)";
            return Encoding.Latin1.GetString(bytes);
        }

        /// <summary>BOM이 있으면 그대로 따른다. UTF-32 LE는 FF FE 00 00으로 시작하므로 UTF-16 LE(FF FE)보다 먼저 확인해야 한다.</summary>
        private static bool TryDecodeBom(byte[] bytes, out string text, out string encodingName)
        {
            (Encoding encoding, int length, string name) =
                StartsWith(bytes, 0xFF, 0xFE, 0x00, 0x00) ? (Encoding.UTF32, 4, "utf-32le (BOM)")
                : StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF) ? (Utf32Be, 4, "utf-32be (BOM)")
                : StartsWith(bytes, 0xEF, 0xBB, 0xBF) ? (Encoding.UTF8, 3, "utf-8 (BOM)")
                : StartsWith(bytes, 0xFF, 0xFE) ? (Encoding.Unicode, 2, "utf-16le (BOM)")
                : StartsWith(bytes, 0xFE, 0xFF) ? (Encoding.BigEndianUnicode, 2, "utf-16be (BOM)")
                : ((Encoding)null, 0, null);

            encodingName = name;
            text = encoding?.GetString(bytes, length, bytes.Length - length);
            return encoding != null;
        }

        private static bool StartsWith(byte[] bytes, byte b0, byte b1) =>
            bytes.Length >= 2 && bytes[0] == b0 && bytes[1] == b1;

        private static bool StartsWith(byte[] bytes, byte b0, byte b1, byte b2) =>
            bytes.Length >= 3 && bytes[0] == b0 && bytes[1] == b1 && bytes[2] == b2;

        private static bool StartsWith(byte[] bytes, byte b0, byte b1, byte b2, byte b3) =>
            bytes.Length >= 4 && bytes[0] == b0 && bytes[1] == b1 && bytes[2] == b2 && bytes[3] == b3;

        /// <summary>
        /// Shift-JIS와 CP949는 서로의 바이트를 '오류 없이' 엉뚱한 글자로 읽는 일이 흔하다. 예전에는 파일 종류별 우선순위로 먼저 되는 쪽을
        /// 골라, Shift-JIS로 저장한 일본어 info.txt가 거의 항상 '궠궘귞'처럼 깨졌다. 둘 다 읽히면 더 자연스러운 쪽을 고른다(v1.1.81).
        /// </summary>
        private static bool TryDecodeJapaneseOrKorean(byte[] bytes, bool preferJapanese, out string text, out string encodingName)
        {
            bool japaneseOk = TryDecode(932, bytes, out string japanese, out string japaneseName);
            bool koreanOk = TryDecode(949, bytes, out string korean, out string koreanName);
            bool pickJapanese = japaneseOk;
            if (japaneseOk && koreanOk)
            {
                double oddJapanese = OddRatioAsShiftJis(bytes), oddKorean = OddRatioAsCp949(bytes);
                pickJapanese = oddJapanese == oddKorean ? preferJapanese : oddJapanese < oddKorean;
            }

            text = pickJapanese ? japanese : korean;
            encodingName = pickJapanese ? japaneseName : koreanName;
            return japaneseOk || koreanOk;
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
        /// Shift-JIS로 읽을 때 반각 가타카나가 되는 글자의 비율. 실제 일본어는 전각 가나·한자가 대부분이고, 한국어 완성형(B0~C8 / A1~FE)을
        /// Shift-JIS로 읽으면 한 음절이 반각 가타카나 두 글자로 바뀌므로 이 비율이 높을수록 한국어를 잘못 읽은 것이다.
        /// </summary>
        internal static double OddRatioAsShiftJis(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return 0.0;
            int total = 0, odd = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                if (b < 0x80) continue;
                total++;
                if (b >= 0xA1 && b <= 0xDF) odd++;
                else i++; // 2바이트 글자
            }
            return total == 0 ? 0.0 : (double)odd / total;
        }

        /// <summary>
        /// CP949로 읽을 때 확장 완성형(KS X 1001에 없는 음절: 똠·뷁·궠…)이 되는 글자의 비율. 실제 한국어에는 거의 나오지 않지만,
        /// Shift-JIS 가나(82·83 줄)와 한자(88~9F 줄)를 CP949로 읽으면 대부분 이 영역에 떨어진다.
        /// </summary>
        internal static double OddRatioAsCp949(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return 0.0;
            int total = 0, odd = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] < 0x80) continue;
                total++;
                if (bytes[i] < 0xA1 || (i + 1 < bytes.Length && bytes[i + 1] < 0xA1)) odd++;
                i++; // CP949의 비ASCII는 모두 2바이트
            }
            return total == 0 ? 0.0 : (double)odd / total;
        }

        /// <summary>비ASCII 글자가 있고, 그것이 모두 라틴 확장(U+0080~U+024F)인지 — CP949 완성형이 우연히 UTF-8로 읽힌 모양.</summary>
        private static bool HasOnlyLatinExtendedNonAscii(string text)
        {
            bool found = false;
            foreach (char c in text)
            {
                if (c < 0x80) continue;
                if (c > 0x024F) return false;
                found = true;
            }
            return found;
        }

        private static readonly string[] KoreanKeysoundWords = { "킥", "스네어", "홀드" };

        /// <summary><c>#WAVxx</c> 줄에 레인·홀드 판정에 쓰는 한국어 키음 이름이 있는지.</summary>
        private static bool HasKoreanKeysoundName(string text)
        {
            int at = 0;
            while ((at = text.IndexOf("#WAV", at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = text.IndexOfAny(LineBreaks, at);
                if (end < 0) end = text.Length;
                foreach (string word in KoreanKeysoundWords)
                {
                    if (text.IndexOf(word, at, end - at, StringComparison.Ordinal) >= 0) return true;
                }
                at = end;
            }
            return false;
        }

        private static readonly char[] LineBreaks = { '\r', '\n' };

        private static bool TryDecode(int codePage, byte[] bytes, out string text, out string webName)
        {
            EnsureCodePagesProvider();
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
            lock (CodePagesLock)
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
}
