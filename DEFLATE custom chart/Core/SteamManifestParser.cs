using System;
using System.Globalization;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// Steam <c>appmanifest_&lt;appid&gt;.acf</c> 파싱 및 업데이트 상태 판별 (순수 .NET — 게임/Unity/MelonLoader 타입 미참조, 단위 테스트 대상).
    /// </summary>
    public static class SteamManifestParser
    {
        private static readonly char[] LineBreaks = { '\r', '\n' };

        /// <summary>ACF(KeyValues) 텍스트에서 <c>"key"  "value"</c> 한 쌍의 값을 읽습니다. 없으면 null.</summary>
        public static string ReadAcfValue(string acfText, string key)
        {
            if (string.IsNullOrEmpty(acfText) || string.IsNullOrEmpty(key)) return null;
            int pos = 0;
            int len = acfText.Length;
            while (pos < len)
            {
                int lineEnd = acfText.IndexOfAny(LineBreaks, pos);
                if (lineEnd < 0) lineEnd = len;

                int i = pos;
                if (i == 0 && i < lineEnd && acfText[i] == '\uFEFF') i++;
                if (TryReadQuoted(acfText, ref i, lineEnd, out int keyStart, out int keyLength) &&
                    keyLength == key.Length &&
                    string.Compare(acfText, keyStart, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) == 0 &&
                    i < lineEnd && IsBlank(acfText[i]) &&
                    TryReadQuoted(acfText, ref i, lineEnd, out int valueStart, out int valueLength))
                {
                    return acfText.Substring(valueStart, valueLength);
                }

                pos = lineEnd + 1;
            }
            return null;
        }

        private static bool IsBlank(char c) => c == ' ' || c == '\t';

        /// <summary>빈칸을 건너뛰고 따옴표로 묶인 글자 하나를 읽는다. 읽었으면 pos는 닫는 따옴표 다음이다.</summary>
        private static bool TryReadQuoted(string text, ref int pos, int end, out int start, out int length)
        {
            start = 0;
            length = 0;
            while (pos < end && IsBlank(text[pos])) pos++;
            if (pos >= end || text[pos] != '"') return false;
            start = pos + 1;
            int close = text.IndexOf('"', start, end - start);
            if (close < 0) return false;
            length = close - start;
            pos = close + 1;
            return true;
        }

        /// <summary>값이 알 수 없음(<c>?</c>)이거나 기준값과 대소문자 무관으로 같은지 판정합니다.</summary>
        public static bool IsUnknownOrEqual(string current, string reference)
        {
            return current == "?" || string.Equals(current, reference, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// <c>TargetBuildID</c>(0이 아니고 현재 빌드와 다름) 또는 <c>StateFlags</c>의 UpdateRequired(bit 2)로
        /// Steam 업데이트 대기 여부를 판정합니다.
        /// </summary>
        public static bool IsUpdatePending(string acfText, string currentBuildId, out string targetBuildId)
        {
            targetBuildId = null;
            if (string.IsNullOrEmpty(acfText)) return false;

            targetBuildId = ReadAcfValue(acfText, "TargetBuildID");
            bool targetPending = !string.IsNullOrEmpty(targetBuildId) &&
                targetBuildId != "0" &&
                !string.IsNullOrEmpty(currentBuildId) &&
                currentBuildId != "?" &&
                !string.Equals(targetBuildId, currentBuildId, StringComparison.OrdinalIgnoreCase);
            // StateFlags는 10진 정수. 시스템 문화권(예: 숫자 그룹 기호가 다른 로캘)과 무관하게 해석한다.
            bool flagPending = long.TryParse(ReadAcfValue(acfText, "StateFlags"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long flags) && (flags & 2) != 0;
            return targetPending || flagPending;
        }

        /// <summary><c>AutoUpdateBehavior</c>가 <c>"0"</c>(항상 최신 유지)인지 판정합니다.</summary>
        public static bool IsAutoUpdateEnabled(string acfText)
        {
            return string.Equals(ReadAcfValue(acfText, "AutoUpdateBehavior"), "0", StringComparison.Ordinal);
        }
    }
}
