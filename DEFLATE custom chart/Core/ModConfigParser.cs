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

            /// <summary>
            /// 형식은 맞지만 허용 범위를 벗어나 조정된 값 (키, 원래 값, 실제 적용 값). 예: <c>LogLevel=5</c> → <c>2</c>.
            /// 예전에는 조용히 잘라 사용자가 설정이 왜 다르게 동작하는지 알 수 없었다(v1.1.30~ 경고).
            /// </summary>
            public List<(string Key, string RawValue, string AppliedValue)> AdjustedValues { get; } = new List<(string Key, string RawValue, string AppliedValue)>();

            /// <summary>
            /// 주석도 빈 줄도 아닌데 <c>키=값</c>으로 읽히지 않은 줄(예: <c>AutoPlay 1</c>). 예전에는 조용히 건너뛰고
            /// 빠진 키로 보아 기본값을 덧붙였기 때문에, 켰다고 생각한 설정이 꺼진 채였다(v1.1.75~ 경고).
            /// </summary>
            public List<string> UnreadableLines { get; } = new List<string>();

            /// <summary>같은 설정이 서로 다른 값으로 여러 번 나온 경우 (정식 키, 실제로 쓰인 마지막 값).</summary>
            public List<(string Key, string UsedValue)> ConflictingKeys { get; } = new List<(string Key, string UsedValue)>();
        }

        /// <summary>커스텀 모드들이 같은 뜻으로 읽는 낱말. 한 모드의 config.txt에서 되던 낱말이 다른 모드에서 "알 수 없는 값"이 되지 않게 목록을 맞춘다.</summary>
        private static readonly HashSet<string> TrueWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "1", "true", "t", "on", "yes", "y", "enable", "enabled", "켜기", "켜짐", "켬", "사용", "활성", "활성화", "참", "트루", "예", "是", "开", "开启", "启用", "对", "オン", "有効"
        };

        private static readonly HashSet<string> FalseWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "0", "false", "f", "off", "no", "n", "disable", "disabled", "끄기", "꺼짐", "끔", "미사용", "사용안함", "사용 안함", "사용 안 함", "비활성", "비활성화", "거짓", "폴스", "아니오", "아니요", "否", "关", "关闭", "禁用", "错", "オフ", "無効"
        };

        /// <summary>
        /// config.txt 키 하나의 정의: 이름·옛 이름·파싱·저장 형식·저장 템플릿 주석.
        /// 예전에는 키 목록(<c>KnownKeys</c>)·파싱 분기(13개 <c>else if</c>)·저장 템플릿(<c>ModConfig.Save</c>)·
        /// 빠진 키 덧붙이기(<c>ModConfig.FormatValue</c> switch)·기본값(<c>ModConfig</c> 프로퍼티 초기화식)이 다섯 곳에 흩어져,
        /// 키를 추가할 때 하나라도 빠뜨리면 조용히 무시되거나 템플릿에서 사라졌다(v1.1.30에서 이 표 하나로 통합).
        /// 기본값은 <see cref="ConfigValues"/> 초기화식 한 곳에만 둔다.
        /// </summary>
        private sealed class Setting
        {
            public string Key;
            public string[] Aliases = Array.Empty<string>();
            public Func<ConfigValues, string, bool> TryApply;
            public Func<ConfigValues, string> Format;
            /// <summary>수치 설정의 현재 값(범위 조정 감지용). 불리언은 null.</summary>
            public Func<ConfigValues, double> Numeric;
            public string[] Comment = Array.Empty<string>();
            public bool BlankLineBefore = true;
        }

        private static Setting Bool(string key, Func<ConfigValues, bool> get, Action<ConfigValues, bool> set, params string[] comment)
        {
            return new Setting
            {
                Key = key,
                TryApply = (v, raw) =>
                {
                    if (!TryParseFlexibleBool(raw, out bool b)) return false;
                    set(v, b);
                    return true;
                },
                Format = v => get(v) ? "1" : "0",
                Comment = comment,
            };
        }

        private static Setting Float(string key, Func<ConfigValues, float> get, Action<ConfigValues, float> set, params string[] comment)
        {
            return new Setting
            {
                Key = key,
                TryApply = (v, raw) =>
                {
                    if (!TryParseFloat(raw, out float f)) return false;
                    set(v, f);
                    return true;
                },
                Format = v => get(v).ToString(CultureInfo.InvariantCulture),
                Numeric = v => get(v),
                Comment = comment,
            };
        }

        private static Setting Int(string key, Func<ConfigValues, int> get, Action<ConfigValues, int> set, params string[] comment)
        {
            return new Setting
            {
                Key = key,
                TryApply = (v, raw) =>
                {
                    if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) return false;
                    set(v, i);
                    return true;
                },
                Format = v => get(v).ToString(CultureInfo.InvariantCulture),
                Numeric = v => get(v),
                Comment = comment,
            };
        }

        /// <summary>config.txt 머리 주석 (저장 템플릿 첫 줄들).</summary>
        private static readonly string[] HeaderComment =
        {
            "# 설정 변경 후 저장하면 게임 실행 시 자동 적용됩니다.",
            "# 지원 형식: 1/0, true/false, 켜짐/꺼짐, on/off",
        };

        // 순서 = 저장 템플릿 순서. 새 키는 여기(+ ConfigValues 프로퍼티·기본값·Sanitize 범위)에만 추가하면
        // 파싱·빠진 키 덧붙이기·저장 템플릿·오타 제안·ModConfig 노출이 모두 따라온다.
        private static readonly Setting[] Settings =
        {
            WithAliases(Bool("AutoPlay", v => v.AutoPlay, (v, b) => v.AutoPlay = b,
                "# 오토 플레이 (1 = 켜짐, 0 = 꺼짐)"), "AutoMode"),
            Bool("BlockSave", v => v.BlockSave, (v, b) => v.BlockSave = b,
                "# 베스트 스코어 / 랭킹 저장 차단 (1 = 전체 차단, 0 = 순정 곡만 허용 / 커스텀 곡은 항상 자동 차단)"),
            Bool("NoteSway", v => v.NoteSway, (v, b) => v.NoteSway = b,
                "# 노트가 눈송이처럼 좌우로 흔들리며 내려오는 연출 (1 = 켜짐, 0 = 꺼짐)",
                "# 판정에는 전혀 영향이 없는 순수 시각 효과입니다."),
            Float("NoteSwayAmplitude", v => v.NoteSwayAmplitude, (v, f) => v.NoteSwayAmplitude = f,
                "# 흔들림 폭 (픽셀). 너무 크면 레인 밖으로 나가 잘릴 수 있습니다."),
            Float("NoteSwaySpeed", v => v.NoteSwaySpeed, (v, f) => v.NoteSwaySpeed = f,
                "# 흔들림 속도. 노트 하나가 판정선까지 내려오는 동안 (값 × 5)번 왕복합니다."),
            Bool("NoteSwayDamping", v => v.NoteSwayDamping, (v, b) => v.NoteSwayDamping = b,
                "# 판정선에 가까워지면 흔들림을 잦아들게 함 (1 = 켜짐, 0 = 꺼짐)",
                "# 끄면 판정선에 닿는 순간까지 계속 흔들립니다."),
            Float("NoteSwayDampingTime", v => v.NoteSwayDampingTime, (v, f) => v.NoteSwayDampingTime = f,
                "# 판정선 도달 몇 초 전부터 흔들림이 잦아들지"),
            Bool("NoteSpeedChaos", v => v.NoteSpeedChaos, (v, b) => v.NoteSpeedChaos = b,
                "# [챌린지] 노트마다 낙하 속도를 제각각으로 (1 = 켜짐, 0 = 꺼짐)",
                "# 노트끼리 서로 추월하므로 읽기가 매우 어려워집니다. 판정에는 영향이 없습니다."),
            Float("NoteSpeedChaosMin", v => v.NoteSpeedChaosMin, (v, f) => v.NoteSpeedChaosMin = f,
                "# 속도 배율 범위 (1 = 원래 속도). 예: 0.6 ~ 1.8"),
            NoBlankLine(Float("NoteSpeedChaosMax", v => v.NoteSpeedChaosMax, (v, f) => v.NoteSpeedChaosMax = f)),
            Bool("NoteSpeedChaosPerLane", v => v.NoteSpeedChaosPerLane, (v, b) => v.NoteSpeedChaosPerLane = b,
                "# 1 = 레인마다 속도가 다름(같은 레인 안에서는 순서 유지, 읽을 수는 있음)",
                "# 0 = 노트마다 속도가 다름(완전 카오스)"),
            Bool("SmokeTest", v => v.SmokeTest, (v, b) => v.SmokeTest = b,
                "# [개발용] 무인 스모크 테스트: 타이틀의 Offline mode와 첫 커스텀 곡을 자동 선택·오토플레이하고",
                "# 로그에 [SmokeTest] PASS/FAIL을 남깁니다(게임 전체 음소거). 게임 업데이트 후 점검할 때만 1로 켜세요."),
            Int("LogLevel", v => v.LogLevel, (v, i) => v.LogLevel = i,
                "# 로그 상세도: 0 = 요약(기본, 곡당 한 줄), 1 = 상세(레인별 주입·에셋 교체), 2 = 디버그(커서 이동·진행률 등 전부)"),
        };

        private static Setting WithAliases(Setting setting, params string[] aliases)
        {
            setting.Aliases = aliases;
            return setting;
        }

        private static Setting NoBlankLine(Setting setting)
        {
            setting.BlankLineBefore = false;
            return setting;
        }

        private static readonly Dictionary<string, Setting> SettingsByKey = BuildKeyIndex();

        private static Dictionary<string, Setting> BuildKeyIndex()
        {
            var index = new Dictionary<string, Setting>(StringComparer.OrdinalIgnoreCase);
            foreach (var setting in Settings)
            {
                index.Add(setting.Key, setting);
                foreach (var alias in setting.Aliases) index.Add(alias, setting);
            }
            return index;
        }

        /// <summary>config.txt에 쓰는 키 전체(<see cref="Settings"/> 순서). 옛 이름(AutoMode 등)은 포함하지 않는다.</summary>
        internal static readonly string[] KnownKeys = BuildKnownKeys();

        private static string[] BuildKnownKeys()
        {
            var keys = new string[Settings.Length];
            for (int i = 0; i < Settings.Length; i++) keys[i] = Settings[i].Key;
            return keys;
        }

        /// <summary>키(또는 옛 이름)를 정식 키 이름으로 바꿉니다. 모르는 키면 null.</summary>
        public static string CanonicalKey(string key)
        {
            return key != null && SettingsByKey.TryGetValue(key, out var setting) ? setting.Key : null;
        }

        /// <summary>값을 config.txt 저장 형식으로 씁니다(불리언 1/0, 수치는 InvariantCulture). 모르는 키면 null.</summary>
        public static string FormatValue(ConfigValues values, string key)
        {
            if (values == null || key == null || !SettingsByKey.TryGetValue(key, out var setting)) return null;
            return setting.Format(values);
        }

        /// <summary>주석이 달린 config.txt 전체 줄을 만듭니다(파일이 없을 때 생성하는 템플릿).</summary>
        public static List<string> BuildConfigLines(ConfigValues values)
        {
            values = values ?? new ConfigValues();
            var lines = new List<string>(HeaderComment);
            foreach (var setting in Settings)
            {
                if (setting.BlankLineBefore) lines.Add(string.Empty);
                lines.AddRange(setting.Comment);
                lines.Add(setting.Key + "=" + setting.Format(values));
            }
            return lines;
        }

        public static ParseResult ParseLines(IEnumerable<string> lines)
        {
            var result = new ParseResult();
            if (lines == null) return result;

            // 수치 설정의 마지막 원래 값 (범위 조정 감지용, 중복 키는 마지막 값이 이긴다)
            Dictionary<Setting, (string Key, string Raw, double Parsed)> numericInputs = null;
            var appliedValues = new Dictionary<Setting, string>();
            foreach (var line in lines)
            {
                if (line != null)
                {
                    ApplyConfigLine(line, result, appliedValues, ref numericInputs);
                }
            }

            result.Values.Sanitize();
            RecordAdjustedValues(result, numericInputs);
            return result;
        }

        private static void ApplyConfigLine(
            string line,
            ParseResult result,
            Dictionary<Setting, string> appliedValues,
            ref Dictionary<Setting, (string Key, string Raw, double Parsed)> numericInputs)
        {
            string trimmed = TextNormalizer.ToHalfWidth(line.TrimStart('\uFEFF')).Trim();
            if (string.IsNullOrEmpty(trimmed) || IsCommentStart(trimmed, 0)) return;

            int sepIdx = trimmed.IndexOfAny(KeyValueSeparators);
            string key = sepIdx < 0 ? string.Empty : trimmed.Substring(0, sepIdx).Trim();
            if (key.Length == 0)
            {
                result.UnreadableLines.Add(trimmed);
                return;
            }
            string val = StripInlineComment(trimmed.Substring(sepIdx + 1));

            result.SeenKeys.Add(key);
            if (!SettingsByKey.TryGetValue(key, out var setting))
            {
                result.UnknownKeys.Add(key);
                return;
            }
            if (!setting.TryApply(result.Values, val))
            {
                result.InvalidValues.Add((key, val));
                return;
            }

            string applied = setting.Format(result.Values);
            if (appliedValues.TryGetValue(setting, out string earlier) && !string.Equals(earlier, applied, StringComparison.Ordinal))
            {
                result.ConflictingKeys.RemoveAll(c => c.Key == setting.Key);
                result.ConflictingKeys.Add((setting.Key, val));
            }
            appliedValues[setting] = applied;
            if (setting.Numeric != null)
            {
                numericInputs ??= new Dictionary<Setting, (string, string, double)>();
                numericInputs[setting] = (key, val, setting.Numeric(result.Values));
            }
        }

        private static void RecordAdjustedValues(
            ParseResult result,
            Dictionary<Setting, (string Key, string Raw, double Parsed)> numericInputs)
        {
            if (numericInputs == null) return;
            foreach (var setting in Settings)
            {
                if (!numericInputs.TryGetValue(setting, out var input)) continue;
                if (setting.Numeric(result.Values) != input.Parsed)
                {
                    result.AdjustedValues.Add((input.Key, input.Raw, setting.Format(result.Values)));
                }
            }
        }

        // info.txt와 같은 구분자를 받는다(config.txt만 '='만 받아 'AutoPlay: 1'이 조용히 무시됐다).
        private static readonly char[] KeyValueSeparators = { '=', ':' };

        private static bool IsCommentStart(string text, int index)
        {
            char c = text[index];
            return c == '#' || c == ';' || (c == '/' && index + 1 < text.Length && text[index + 1] == '/');
        }

        /// <summary>
        /// 값 뒤에 붙은 주석(<c>1  # 켜짐</c>, <c>0.8 // 속도</c>, <c>1 ; 메모</c>)과 감싼 따옴표를 뗍니다.
        /// 모든 설정 값은 불리언·수치라 <c>#</c>·<c>;</c>·<c>//</c>가 값의 일부일 수 없습니다.
        /// </summary>
        private static string StripInlineComment(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (IsCommentStart(value, i))
                {
                    value = value.Substring(0, i);
                    break;
                }
            }
            return value.Trim().Trim('"', '\'').Trim();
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
            result = 0f;
            if (string.IsNullOrWhiteSpace(val)) return false;
            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && float.IsFinite(parsed))
            {
                result = parsed;
                return true;
            }
            int comma = val.IndexOf(',');
            if (comma > 0 && comma == val.LastIndexOf(',') && val.IndexOf('.') < 0 &&
                float.TryParse(val.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && float.IsFinite(parsed))
            {
                result = parsed;
                return true;
            }
            return false;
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
                if (Math.Abs(lower.Length - known.Length) >= bestDistance) continue;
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
