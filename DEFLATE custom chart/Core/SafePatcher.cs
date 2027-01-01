using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MelonLoader;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// MelonLoader 자동 <c>PatchAll()</c>을 대체하는 패치 클래스 단위 격리 패처.
    ///
    /// <b>왜 필요한가:</b> Harmony의 <c>PatchAll()</c>은 패치 클래스를 어셈블리 정의 순서대로 처리하다가
    /// 하나라도 예외(대상 메서드 삭제·개명, 오버로드 추가로 인한 모호성, 파라미터명 변경 등)를 던지면
    /// <b>그 뒤의 모든 훅이 적용되지 않은 채</b> 중단됩니다. <c>nameof(...)</c>로 쓴 대상명도 컴파일 시점에
    /// 문자열로 박제되므로, 게임 업데이트 뒤 재빌드 전의 DLL에서는 문자열 기반 훅과 똑같이 깨질 수 있습니다.
    ///
    /// <b>무엇을 하나:</b>
    /// <list type="number">
    /// <item>패치 클래스마다 <c>CreateClassProcessor(type).Patch()</c>를 개별 try/catch로 실행해 실패를 그 클래스로 한정.</item>
    /// <item>패치 전 Prefix/Postfix 등의 본문을 <see cref="RuntimeHelpers.PrepareMethod(RuntimeMethodHandle)"/>로 미리 JIT해,
    ///   게임에서 사라진 필드/프로퍼티/타입을 참조하는 훅을 <b>적용 전에</b> 걸러냄(최선 노력 검사).
    ///   훅 본문이 깨진 채 적용되면 호출 시점 JIT 예외가 훅 내부 try/catch 바깥에서 터져,
    ///   Prefix의 경우 원본 메서드까지 실행되지 못하기 때문.</item>
    /// <item>마지막에 적용/건너뜀/실패 요약을 1회 출력 → 업데이트 직후 <c>Latest.log</c>에서 <c>[SafePatcher]</c>로 즉시 진단.</item>
    /// </list>
    /// <c>Prepare()</c>가 false를 돌려 건너뛴 훅은 오류가 아니라 '건너뜀'으로 집계됩니다.
    /// </summary>
    public static class SafePatcher
    {
        private static readonly string[] PatchMethodNames = { "Prefix", "Postfix", "Finalizer", "Transpiler" };

        public sealed class Report
        {
            public int Applied;
            public int Skipped;
            public readonly List<string> Failed = new List<string>();
            public readonly List<string> SkippedNames = new List<string>();
        }

        /// <summary>마지막 <see cref="PatchAll"/> 결과. 진단/로그용.</summary>
        public static Report LastReport { get; private set; }

        public static Report PatchAll(HarmonyLib.Harmony harmony, Assembly assembly)
        {
            var report = new Report();
            LastReport = report;
            if (harmony == null || assembly == null) return report;

            if (!TryCollectTypes(assembly, out Type[] allTypes)) return report;
            List<Type> patchTypes = FilterHarmonyPatchTypes(allTypes);

            foreach (var type in patchTypes)
            {
                ApplyPatchClass(harmony, type, report);
            }

            WarnBrokenHelpers(allTypes);
            LogSummary(report, patchTypes.Count);
            return report;
        }

        /// <summary>일부 타입을 못 읽어도 읽힌 타입은 그대로 쓴다(못 읽은 자리는 null).</summary>
        private static bool TryCollectTypes(Assembly assembly, out Type[] allTypes)
        {
            try
            {
                allTypes = AccessTools.GetTypesFromAssembly(assembly);
                return true;
            }
            catch (ReflectionTypeLoadException rtlex)
            {
                MelonLogger.Error($"[SafePatcher] 패치 클래스 수집 중 타입 로드 예외 ({rtlex.LoaderExceptions?.Length ?? 0}개):");
                if (rtlex.LoaderExceptions != null)
                {
                    foreach (var lex in rtlex.LoaderExceptions)
                    {
                        if (lex != null) MelonLogger.Error($"  - {lex.GetType().Name}: {lex.Message}");
                    }
                }
                allTypes = rtlex.Types;
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SafePatcher] 패치 클래스 목록 수집 실패: {ex.GetType().Name}: {ex.Message}");
                allTypes = null;
                return false;
            }
        }

        private static void ApplyPatchClass(HarmonyLib.Harmony harmony, Type type, Report report)
        {
            string name = DescribeType(type);
            if (!TryPrejitPatchMethods(type, out string jitError))
            {
                report.Failed.Add(name);
                MelonLogger.Error($"[SafePatcher] '{name}' 훅 본문이 현재 게임에 없는 멤버를 참조해 적용하지 않습니다: {jitError}");
                return;
            }

            try
            {
                var patched = harmony.CreateClassProcessor(type).Patch();
                if (patched == null || patched.Count == 0)
                {
                    report.Skipped++;
                    report.SkippedNames.Add(name);
                }
                else
                {
                    report.Applied++;
                }
            }
            catch (Exception ex)
            {
                report.Failed.Add(name);
                Exception root = ex;
                while (root.InnerException != null) root = root.InnerException;
                MelonLogger.Error($"[SafePatcher] '{name}' 패치 실패 (나머지 훅은 계속 적용): {root.GetType().Name}: {root.Message}");
            }
        }

        private static void LogSummary(Report report, int total)
        {
            string summary = $"[SafePatcher] 훅 적용 요약: 성공 {report.Applied} / 건너뜀(Prepare=false) {report.Skipped} / 실패 {report.Failed.Count} (총 {total})";
            if (report.Failed.Count > 0)
            {
                MelonLogger.Warning(summary);
                MelonLogger.Warning($"[SafePatcher] 실패 훅: {string.Join(", ", report.Failed)} → docs/handover/update-playbook.md 참고");
            }
            else
            {
                MelonLogger.Msg(summary);
            }
            if (report.SkippedNames.Count > 0)
            {
                MelonLogger.Msg($"[SafePatcher] 건너뛴 훅: {string.Join(", ", report.SkippedNames)}");
            }
        }

        /// <summary>패치 클래스의 Prefix/Postfix/Finalizer/Transpiler(이름 또는 Harmony 속성 지정)를 미리 JIT합니다.</summary>
        private static bool TryPrejitPatchMethods(Type patchType, out string error)
        {
            error = null;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;

            MethodInfo[] methods;
            try
            {
                methods = patchType.GetMethods(flags);
            }
            catch (Exception ex)
            {
                error = $"GetMethods → {ex.GetType().Name}: {ex.Message}";
                return false;
            }

            foreach (var method in methods)
            {
                if (!IsPatchMethod(method) || method.ContainsGenericParameters) continue;
                try
                {
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
                }
                catch (Exception ex)
                {
                    error = $"{method.Name} → {ex.GetType().Name}: {ex.Message}";
                    return false;
                }
            }
            return true;
        }

        private static bool IsPatchMethod(MethodInfo method)
        {
            if (method == null) return false;
            if (Array.IndexOf(PatchMethodNames, method.Name) >= 0) return true;
            try
            {
                return method.GetCustomAttributes(typeof(HarmonyPrefix), false).Length > 0
                    || method.GetCustomAttributes(typeof(HarmonyPostfix), false).Length > 0
                    || method.GetCustomAttributes(typeof(HarmonyFinalizer), false).Length > 0
                    || method.GetCustomAttributes(typeof(HarmonyTranspiler), false).Length > 0;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SafePatcher] '{method.DeclaringType?.Name}.{method.Name}' 패치 속성 검사 실패(건너뜀): {ex.GetType().Name}: {ex.Message}");
                return false;
            }
        }

        /// <summary>Harmony가 직접 부르는 보조 훅(적용 단계에서 실패가 드러나므로 헬퍼 검사에서는 다시 보지 않음).</summary>
        private static readonly string[] HarmonyHookNames = { "Prepare", "TargetMethod", "TargetMethods", "Cleanup" };

        private static readonly HashSet<string> InspectedCoreHelperNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "HwaAssetManager", "ChartDiagnostics", "SmokeTest", "CustomTrackWrapper",
            "CustomSongEntry", "CustomSongLibrary", "GameCompat"
        };

        /// <summary>
        /// 훅 컨테이너(…Hooks 정적 클래스)·그 안의 중첩 패치 클래스의 보조 메서드와 게임 타입에 직접 의존하는 핵심 헬퍼(HwaAssetManager 등)를 미리 JIT해,
        /// 게임 업데이트로 깨진 헬퍼를 경고만 합니다.
        /// 헬퍼는 여러 훅이 공유하므로 훅을 막지 않고, 어떤 헬퍼가 깨졌는지 로그로 알려 수정 지점을 좁힙니다.
        /// 람다/코루틴 등 컴파일러 생성 타입은 의도적으로 실패를 흡수하는 백업 경로(directGetter 등)이므로 제외합니다.
        /// </summary>
        private static void WarnBrokenHelpers(Type[] allTypes)
        {
            if (allTypes == null) return;
            try
            {
                for (int i = 0; i < allTypes.Length; i++)
                {
                    var type = allTypes[i];
                    if (ShouldInspectHelperType(type, out bool isNestedHooksType))
                    {
                        PrejitHelperMethods(type, isNestedHooksType);
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SafePatcher] 헬퍼 사전 검사 중 예외: {ex.Message}");
            }
        }

        private static bool ShouldInspectHelperType(Type type, out bool isNestedHooksType)
        {
            isNestedHooksType = false;
            if (type == null || type.Namespace == null || type.Name.IndexOf('<') >= 0) return false;
            bool inHooksNamespace = type.Namespace.EndsWith(".Hooks", StringComparison.Ordinal);
            // 중첩 패치 클래스(…Hooks.X_Patch) 안의 보조 메서드(CreateTrackBlock, BuildBmsLineBarEvents 등)는
            // Prefix/Postfix만 미리 JIT하는 TryPrejitPatchMethods에도, 최상위 타입만 보던 이 검사에도 빠져 있었다(풀코스 3회차).
            // 패치 메서드는 이미 검사했으므로 중첩 타입에서는 보조 메서드만 본다.
            isNestedHooksType = type.IsNested && inHooksNamespace;
            if (type.IsNested) return isNestedHooksType;
            if (inHooksNamespace) return true;
            return (type.Namespace.EndsWith(".Core", StringComparison.Ordinal) || type.Namespace.EndsWith(".Core.Wrapper", StringComparison.Ordinal))
                && InspectedCoreHelperNames.Contains(type.Name);
        }

        private static void PrejitHelperMethods(Type type, bool isNestedHooksType)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            MethodInfo[] methods;
            try
            {
                methods = type.GetMethods(flags);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SafePatcher] 헬퍼 '{type.Name}' 메서드 열거 실패: {ex.GetType().Name}: {ex.Message}");
                return;
            }

            foreach (var method in methods)
            {
                if (method.ContainsGenericParameters || method.Name.IndexOf('<') >= 0) continue;
                if (isNestedHooksType && (IsPatchMethod(method) || Array.IndexOf(HarmonyHookNames, method.Name) >= 0)) continue;
                try
                {
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SafePatcher] 헬퍼 '{DescribeType(type)}.{method.Name}'가 현재 게임에 없는 멤버를 참조합니다 (이 헬퍼를 쓰는 훅이 동작하지 않을 수 있음): {ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        private static List<Type> FilterHarmonyPatchTypes(Type[] types)
        {
            var result = new List<Type>();
            if (types == null) return result;
            for (int i = 0; i < types.Length; i++)
            {
                var t = types[i];
                if (t == null) continue;
                try
                {
                    if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
                    {
                        result.Add(t);
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SafePatcher] '{t.Name}' 패치 속성 검사 실패(건너뜀): {ex.GetType().Name}: {ex.Message}");
                }
            }
            return result;
        }

        private static string DescribeType(Type type)
        {
            return type.DeclaringType != null ? $"{type.DeclaringType.Name}.{type.Name}" : type.Name;
        }
    }
}
