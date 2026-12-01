using System;
using System.Collections.Generic;
using System.Globalization;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// savecustomkey/config.txt 파싱 및 유효성 검사 (순수 .NET — 게임/MelonLoader 타입 미참조, 단위 테스트 대상).
    /// </summary>
    public static class ModConfigParser
    {
        public sealed class ConfigValues
        {
            public bool AutoPlay { get; set; } = false;
            public bool BlockSave { get; set; } = true;

            public bool NoteSway { get; set; } = false;
            public float NoteSwayAmplitude { get; set; } = 20.0f;
            public float NoteSwaySpeed { get; set; } = 0.8f;
            public bool NoteSwayDamping { get; set; } = true;
            public float NoteSwayDampingTime { get; set; } = 0.4f;
            public float NoteSwayAngularFreq { get; set; }

            public bool NoteSpeedChaos { get; set; } = false;
            public float NoteSpeedChaosMin { get; set; } = 0.6f;
            public float NoteSpeedChaosMax { get; set; } = 1.8f;
            public bool NoteSpeedChaosPerLane { get; set; } = true;

            public bool SmokeTest { get; set; } = false;
            public int LogLevel { get; set; } = 0;

            public ConfigValues()
            {
                Sanitize();
            }

            public void Sanitize()
            {
                NoteSwayAmplitude = SanitizeFloat(NoteSwayAmplitude, 0f, 10000f, 20.0f);
                NoteSwaySpeed = SanitizeFloat(NoteSwaySpeed, 0f, 1000f, 0.8f);
                NoteSwayDampingTime = SanitizeFloat(NoteSwayDampingTime, 0f, 60f, 0.4f);
                NoteSpeedChaosMin = SanitizeFloat(NoteSpeedChaosMin, 0.1f, 20f, 0.6f);
                NoteSpeedChaosMax = SanitizeFloat(NoteSpeedChaosMax, NoteSpeedChaosMin, 20f, 1.8f);
                if (NoteSpeedChaosMax < NoteSpeedChaosMin) NoteSpeedChaosMax = NoteSpeedChaosMin;

                NoteSwayAngularFreq = NoteSwaySpeed * 10.0f * (float)Math.PI;
                LogLevel = Math.Clamp(LogLevel, 0, 2);
            }
        }

        public sealed class ParseResult
        {
            public ConfigValues Values { get; } = new ConfigValues();
            public HashSet<string> SeenKeys { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<string> UnknownKeys { get; } = new List<string>();
            public List<(string Key, string RawValue)> InvalidValues { get; } = new List<(string Key, string RawValue)>();
        }

        private static readonly char[] KeyValueSeparators = { '=' };

        private static readonly HashSet<string> TrueWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "true", "트루", "참", "켜기", "켜짐", "활성화", "on", "1", "enable", "enabled", "y", "yes"
        };

        private static readonly HashSet<string> FalseWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "false", "폴스", "거짓", "끄기", "꺼짐", "비활성화", "off", "0", "disable", "disabled", "n", "no"
        };

        /// <summary>config.txt에 쓰는 키 전체(새 버전에서 키가 늘면 여기에도 추가). AutoMode는 AutoPlay의 옛 이름이다.</summary>
        internal static readonly string[] KnownKeys =
        {
            "AutoPlay", "BlockSave", "NoteSway", "NoteSwayAmplitude", "NoteSwaySpeed", "NoteSwayDamping", "NoteSwayDampingTime",
            "NoteSpeedChaos", "NoteSpeedChaosMin", "NoteSpeedChaosMax", "NoteSpeedChaosPerLane", "SmokeTest", "LogLevel",
        };

        public static ParseResult ParseLines(IEnumerable<string> lines)
        {
            var result = new ParseResult();
            if (lines == null) return result;

            var values = result.Values;
            foreach (var line in lines)
            {
                if (line == null) continue;
                string trimmed = line.Trim().TrimStart('\uFEFF');
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#") || !trimmed.Contains('=')) continue;

                string[] parts = trimmed.Split(KeyValueSeparators, 2);
                string key = parts[0].Trim();
                string val = parts[1].Trim();
                if (key.Length == 0) continue;

                result.SeenKeys.Add(key);

                if (key.Equals("AutoPlay", StringComparison.OrdinalIgnoreCase) || key.Equals("AutoMode", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.AutoPlay = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("BlockSave", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.BlockSave = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSway", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.NoteSway = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSwayAmplitude", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(val, out float f)) values.NoteSwayAmplitude = f;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSwaySpeed", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(val, out float f)) values.NoteSwaySpeed = f;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSwayDamping", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.NoteSwayDamping = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSwayDampingTime", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(val, out float f)) values.NoteSwayDampingTime = f;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSpeedChaos", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.NoteSpeedChaos = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSpeedChaosMin", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(val, out float f)) values.NoteSpeedChaosMin = f;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSpeedChaosMax", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFloat(val, out float f)) values.NoteSpeedChaosMax = f;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("NoteSpeedChaosPerLane", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.NoteSpeedChaosPerLane = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("SmokeTest", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFlexibleBool(val, out bool b)) values.SmokeTest = b;
                    else result.InvalidValues.Add((key, val));
                }
                else if (key.Equals("LogLevel", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lv)) values.LogLevel = Math.Clamp(lv, 0, 2);
                    else result.InvalidValues.Add((key, val));
                }
                else
                {
                    result.UnknownKeys.Add(key);
                }
            }

            values.Sanitize();
            return result;
        }

        internal static float SanitizeFloat(float value, float min, float max, float fallback)
        {
            if (!float.IsFinite(value)) return fallback;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        internal static bool TryParseFloat(string val, out float result)
        {
            return float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && float.IsFinite(result);
        }

        internal static bool TryParseFlexibleBool(string input, out bool result)
        {
            result = false;
            if (string.IsNullOrWhiteSpace(input)) return false;

            string trimmed = input.Trim();
            if (TrueWords.Contains(trimmed))
            {
                result = true;
                return true;
            }
            if (FalseWords.Contains(trimmed))
            {
                result = false;
                return true;
            }

            return bool.TryParse(trimmed, out result);
        }

        internal static string SuggestKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            string best = null;
            int bestDistance = 3;
            string lower = key.ToLowerInvariant();
            foreach (var known in KnownKeys)
            {
                int d = EditDistance(lower, known.ToLowerInvariant());
                if (d < bestDistance) { bestDistance = d; best = known; }
            }
            return best;
        }

        private static int EditDistance(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }
    }
}
