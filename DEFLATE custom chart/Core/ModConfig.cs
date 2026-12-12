using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using MelonLoader.Utils;

namespace DEFLATE_custom_chart.Core
{
    public class ModConfig
    {
        // 기본값·허용 범위·config.txt 키/주석은 모두 ModConfigParser(ConfigValues·Settings 표)에 있다 — 여기에 다시 쓰지 않는다(v1.1.30).
        // 1. 기본 설정
        public bool AutoPlay { get; private set; }
        public bool AutoMode => AutoPlay; // 하위 호환용

        public bool BlockSave { get; private set; }

        // 3. 눈송이 흔들림 노트 연출 (NoteSway)
        public bool NoteSway { get; private set; }
        public float NoteSwayAmplitude { get; private set; }
        public float NoteSwaySpeed { get; private set; }
        public bool NoteSwayDamping { get; private set; }
        public float NoteSwayDampingTime { get; private set; }

        /// <summary>매 프레임 계산 병목 제거를 위해 사전 계산된 각주파수 (NoteSwaySpeed × 10π).</summary>
        public float NoteSwayAngularFreq { get; private set; }

        // 4. 카오스 노트 스피드 (NoteSpeedChaos)
        public bool NoteSpeedChaos { get; private set; }
        public float NoteSpeedChaosMin { get; private set; }
        public float NoteSpeedChaosMax { get; private set; }
        public bool NoteSpeedChaosPerLane { get; private set; }

        // 5. 무인 스모크 테스트 (게임 업데이트 후 검증용, 평소에는 0)
        public bool SmokeTest { get; private set; }

        // 6. 로그 상세도 (0 = 요약, 1 = 상세, 2 = 디버그) — ModLog 참고
        public int LogLevel { get; private set; }

        /// <summary>이 인스턴스를 만든 원본 값 (저장 템플릿·빠진 키 덧붙이기에서 같은 형식으로 쓰기 위함).</summary>
        private ModConfigParser.ConfigValues _values;

        public ModConfig()
        {
            ApplyValues(new ModConfigParser.ConfigValues());
        }

        private ModConfig(ModConfigParser.ConfigValues values)
        {
            ApplyValues(values);
        }

        private void ApplyValues(ModConfigParser.ConfigValues v)
        {
            v.Sanitize();
            _values = v;
            AutoPlay = v.AutoPlay;
            BlockSave = v.BlockSave;
            NoteSway = v.NoteSway;
            NoteSwayAmplitude = v.NoteSwayAmplitude;
            NoteSwaySpeed = v.NoteSwaySpeed;
            NoteSwayDamping = v.NoteSwayDamping;
            NoteSwayDampingTime = v.NoteSwayDampingTime;
            NoteSwayAngularFreq = v.NoteSwayAngularFreq;
            NoteSpeedChaos = v.NoteSpeedChaos;
            NoteSpeedChaosMin = v.NoteSpeedChaosMin;
            NoteSpeedChaosMax = v.NoteSpeedChaosMax;
            NoteSpeedChaosPerLane = v.NoteSpeedChaosPerLane;
            SmokeTest = v.SmokeTest;
            LogLevel = v.LogLevel;
        }

        private static string ConfigFilePath =>
            Path.Combine(MelonEnvironment.GameRootDirectory, "savecustomkey", "config.txt");

        public static ModConfig Instance { get; private set; } = new ModConfig();

        public static void Initialize()
        {
            try
            {
                string rootDir = MelonEnvironment.GameRootDirectory;
                if (string.IsNullOrEmpty(rootDir)) return;

                string dirPath = Path.Combine(rootDir, "savecustomkey");
                if (!Directory.Exists(dirPath))
                {
                    Directory.CreateDirectory(dirPath);
                    MelonLogger.Msg($"[ModConfig] 디렉토리 생성: {dirPath}");
                }

                if (File.Exists(ConfigFilePath))
                {
                    var seenKeys = LoadFromTxt();
                    AppendMissingKeys(seenKeys);
                    MelonLogger.Msg($"[ModConfig] config.txt 설정 파일 로드 완료 (AutoPlay={Instance.AutoPlay}, NoteSway={Instance.NoteSway}, BlockSave={Instance.BlockSave}, LogLevel={Instance.LogLevel}{(Instance.SmokeTest ? ", SmokeTest=ON" : "")})");
                    return;
                }

                // 파일이 없으면 기본값으로 템플릿 주석 포함 config.txt 새로 작성
                Instance = new ModConfig();
                Save();
                MelonLogger.Msg($"[ModConfig] 기본 설정 파일 생성됨: {ConfigFilePath}");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ModConfig] 설정 초기화 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 옛 버전이 만든 config.txt에는 새로 생긴 키(LogLevel, SmokeTest 등)가 없어 사용자가 존재를 모른다.
        /// 사용자 주석·값은 그대로 두고, 빠진 키만 현재 값(=기본값)으로 파일 끝에 덧붙인다.
        /// </summary>
        private static void AppendMissingKeys(HashSet<string> seenKeys)
        {
            try
            {
                // 옛 이름(AutoMode 등)으로 적힌 키도 정식 키가 있는 것으로 본다.
                var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var key in seenKeys)
                {
                    present.Add(ModConfigParser.CanonicalKey(key) ?? key);
                }
                var missing = new List<string>();
                foreach (var key in ModConfigParser.KnownKeys)
                {
                    if (!present.Contains(key)) missing.Add(key);
                }
                if (missing.Count == 0) return;

                var lines = new List<string> { "", $"# Added by v{DeflateMod.Version} (missing keys, default values)" };
                foreach (var key in missing)
                {
                    lines.Add($"{key}={FormatValue(key)}");
                }
                // 원본이 CP949일 수 있으므로 덧붙이는 줄은 ASCII만 쓴다(인코딩이 섞여도 깨지지 않게). UTF-16 파일은 UTF-16으로 이어 쓴다.
                TextDecoder.AppendLines(ConfigFilePath, lines);
                MelonLogger.Msg($"[ModConfig] config.txt에 없던 설정 {missing.Count}개를 기본값으로 추가했습니다: {string.Join(", ", missing)}");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[ModConfig] 빠진 설정 키 추가 실패(무시하고 계속): {ex.Message}");
            }
        }

        private static string FormatValue(string key)
        {
            return ModConfigParser.FormatValue(Instance._values, key) ?? string.Empty;
        }

        private static HashSet<string> LoadFromTxt()
        {
            string[] lines = TextDecoder.ReadAllLines(ConfigFilePath, TextDecoder.Preference.Korean);
            var parsed = ModConfigParser.ParseLines(lines);

            Instance = new ModConfig(parsed.Values);
            WarnUnknownKeys(parsed.UnknownKeys);
            WarnInvalidValues(parsed.InvalidValues);
            WarnAdjustedValues(parsed.AdjustedValues);
            WarnUnreadableLines(parsed.UnreadableLines);
            WarnConflictingKeys(parsed.ConflictingKeys);
            return parsed.SeenKeys;
        }

        /// <summary>
        /// 철자가 틀린 키(예: <c>NoteSwy=1</c>)는 예전에는 조용히 무시돼, 사용자는 설정이 왜 안 먹는지 알 수 없었다.
        /// 모르는 키를 한 번에 알리고, 편집 거리 2 이내의 비슷한 키가 있으면 함께 제안한다.
        /// </summary>
        private static void WarnUnknownKeys(List<string> unknownKeys)
        {
            if (unknownKeys.Count == 0) return;
            var parts = new List<string>(unknownKeys.Count);
            foreach (var key in unknownKeys)
            {
                string suggestion = ModConfigParser.SuggestKey(key);
                parts.Add(suggestion != null ? $"'{key}'('{suggestion}'?)" : $"'{key}'");
            }
            MelonLogger.Warning($"[ModConfig] config.txt에 알 수 없는 설정 키가 있어 무시했습니다: {string.Join(", ", parts)}");
        }

        private static void WarnInvalidValues(List<(string Key, string RawValue)> invalidValues)
        {
            if (invalidValues.Count == 0) return;
            var parts = new List<string>(invalidValues.Count);
            foreach (var item in invalidValues)
            {
                parts.Add($"{item.Key}='{item.RawValue}'");
            }
            MelonLogger.Warning($"[ModConfig] config.txt에 잘못된 설정 값이 있어 기본값을 사용합니다: {string.Join(", ", parts)}");
        }

        /// <summary>형식은 맞지만 허용 범위를 벗어나 조정된 값을 알린다(예: LogLevel=5 → 2). 예전에는 조용히 잘랐다.</summary>
        private static void WarnAdjustedValues(List<(string Key, string RawValue, string AppliedValue)> adjustedValues)
        {
            if (adjustedValues.Count == 0) return;
            var parts = new List<string>(adjustedValues.Count);
            foreach (var item in adjustedValues)
            {
                parts.Add($"{item.Key}={item.RawValue} → {item.AppliedValue}");
            }
            MelonLogger.Warning($"[ModConfig] config.txt 설정 값이 허용 범위를 벗어나 조정했습니다: {string.Join(", ", parts)}");
        }

        private static void WarnUnreadableLines(List<string> unreadableLines)
        {
            if (unreadableLines.Count == 0) return;
            const int MaxShown = 5;
            var parts = new List<string>(Math.Min(unreadableLines.Count, MaxShown));
            foreach (var line in unreadableLines)
            {
                if (parts.Count == MaxShown) break;
                parts.Add($"'{(line.Length > 40 ? line.Substring(0, 40) + "…" : line)}'");
            }
            string more = unreadableLines.Count > MaxShown ? $" 외 {unreadableLines.Count - MaxShown}줄" : string.Empty;
            MelonLogger.Warning($"[ModConfig] config.txt에서 '키=값' 형식이 아니라 읽지 못한 줄이 있습니다(설명은 앞에 #을 붙이세요): {string.Join(", ", parts)}{more}");
        }

        private static void WarnConflictingKeys(List<(string Key, string UsedValue)> conflictingKeys)
        {
            if (conflictingKeys.Count == 0) return;
            var parts = new List<string>(conflictingKeys.Count);
            foreach (var item in conflictingKeys)
            {
                parts.Add($"{item.Key}={item.UsedValue}");
            }
            MelonLogger.Warning($"[ModConfig] config.txt에 같은 설정이 서로 다른 값으로 여러 번 있어 마지막 값을 씁니다: {string.Join(", ", parts)}");
        }

        public static void Save()
        {
            string tmp = ConfigFilePath + ".tmp";
            try
            {
                string dirPath = Path.GetDirectoryName(ConfigFilePath);
                if (!string.IsNullOrEmpty(dirPath) && !Directory.Exists(dirPath))
                {
                    Directory.CreateDirectory(dirPath);
                }

                // 템플릿(주석·키 순서·값 형식)은 ModConfigParser.BuildConfigLines 한 곳에서 만든다(단위 테스트로 왕복 검증).
                var lines = ModConfigParser.BuildConfigLines(Instance._values);
                // 쓰다가 게임이 꺼져도 반쯤 쓴 config.txt가 남지 않게 임시 파일에 다 쓴 뒤 바꿔 넣는다.
                File.WriteAllLines(tmp, lines);
                File.Move(tmp, ConfigFilePath, true);
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                MelonLogger.Error($"[ModConfig] 설정 저장 실패: {ex.Message}");
            }
        }
    }
}
