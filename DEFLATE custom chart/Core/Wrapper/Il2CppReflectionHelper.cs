using System;
using System.Collections.Concurrent;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;

namespace DEFLATE_custom_chart.Core.Wrapper
{
    /// <summary>
    /// 게임 패치 및 업데이트로 인한 Il2Cpp 클래스/프로퍼티/필드 변경 시
    /// 모드가 예외로 튕기지 않고 백업 리플렉션과 가드로 안전하게 동작하도록 지원하는 내성 강화 유틸리티
    /// </summary>
    public static class Il2CppReflectionHelper
    {
        private const BindingFlags DeclaredInstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly;

        private static readonly ConcurrentDictionary<(Type, string), PropertyInfo> PropertyCache = new ConcurrentDictionary<(Type, string), PropertyInfo>();
        private static readonly ConcurrentDictionary<(Type, string), FieldInfo> FieldCache = new ConcurrentDictionary<(Type, string), FieldInfo>();
        private static readonly ConcurrentDictionary<(Type, string), MethodInfo> MethodCache = new ConcurrentDictionary<(Type, string), MethodInfo>();
        private static readonly ConcurrentDictionary<string, byte> LoggedWarnings = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);

        // 백업 리플렉션에서 실제로 찾은 멤버/메서드를 (대상 타입, 기본 이름[, 반환 타입])별로 O(1) 캐싱해 매 호출마다 후보 배열을 재탐색하지 않는다.
        private sealed class ResolvedMember
        {
            public PropertyInfo Property;
            public FieldInfo Field;
        }
        private static readonly ResolvedMember MissingMemberSentinel = new ResolvedMember();
        private static void MissingMethodMarker() { }
        private static readonly MethodInfo MissingMethodSentinel =
            typeof(Il2CppReflectionHelper).GetMethod(nameof(MissingMethodMarker), BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly ConcurrentDictionary<(Type, string, Type), ResolvedMember> ResolvedReadMemberCache = new ConcurrentDictionary<(Type, string, Type), ResolvedMember>();
        private static readonly ConcurrentDictionary<(Type, string), ResolvedMember> ResolvedWriteMemberCache = new ConcurrentDictionary<(Type, string), ResolvedMember>();
        private static readonly ConcurrentDictionary<(Type, string), MethodInfo> ResolvedMethodCache = new ConcurrentDictionary<(Type, string), MethodInfo>();

        /// <summary>
        /// 게임 업데이트로 <b>구조적으로</b> 깨진 직접 접근(람다) 목록. (대상 런타임 타입, 멤버 이름, 'g'/'s'/'i' = 읽기/쓰기/호출)
        ///
        /// 직접 접근 람다는 참조 멤버가 사라지면 호출될 때마다 JIT 단계에서 <see cref="MissingMemberException"/>/<see cref="TypeLoadException"/>을
        /// 다시 던집니다(JIT 실패는 캐시되지 않음). 예전에는 업데이트 후 곡 목록 생성(원곡 약 116곡 × 래퍼 멤버 18개)마다 수천 번의 예외가
        /// 나며 화면이 멈칫할 수 있었습니다. 한 번 구조적으로 실패한 직접 접근은 기억해 두고 곧장 백업 리플렉션으로 갑니다.
        /// NullReference·Il2Cpp 객체 수거 같은 <b>일시적</b> 실패는 기록하지 않습니다(다음 호출에서 다시 직접 접근).
        /// </summary>
        private static readonly ConcurrentDictionary<(Type, string, char), byte> BrokenDirectAccess = new ConcurrentDictionary<(Type, string, char), byte>();

        private static void WarnOnce(string warnKey, string message)
        {
            if (LoggedWarnings.TryAdd(warnKey, 0))
            {
                MelonLogger.Warning(message);
            }
        }

        /// <summary>업데이트로 멤버·타입이 사라져 생기는 예외인지 (재시도해도 같은 결과).</summary>
        internal static bool IsStructuralFailure(Exception ex)
        {
            return ex is MissingMemberException || ex is TypeLoadException || ex is BadImageFormatException;
        }

        private static bool IsDirectAccessBroken(object target, string memberName, char kind)
        {
            if (BrokenDirectAccess.IsEmpty || string.IsNullOrEmpty(memberName)) return false;
            return BrokenDirectAccess.ContainsKey((target.GetType(), memberName, kind));
        }

        /// <summary>구조적 실패면 기록하고 경고 문구에 덧붙일 안내를, 아니면 빈 문자열을 돌려줍니다.</summary>
        private static string RecordDirectAccessFailure(object target, string memberName, char kind, Exception ex)
        {
            if (!IsStructuralFailure(ex) || string.IsNullOrEmpty(memberName)) return string.Empty;
            BrokenDirectAccess.TryAdd((target.GetType(), memberName, kind), 0);
            return " 게임 업데이트로 멤버가 사라진 것으로 보고, 이번 실행 동안 이 멤버는 직접 접근을 생략합니다(MemberFallbacks.cs에 새 이름 추가 권장).";
        }

        /// <summary>
        /// Harmony 패치 클래스의 Prepare()에서 대상 메서드의 실제 존재 여부를 사전 확인합니다.
        /// 게임 업데이트로 비핵심/문자열 바인딩 메서드가 삭제되거나 이름이 바뀌어도
        /// MelonLoader의 PatchAll() 전체가 중단되지 않고 해당 훅만 안전하게 건너뛰도록 보호합니다.
        /// </summary>
        public static bool HasPatchTarget(Type targetType, string methodName)
        {
            return HasPatchTarget(targetType, methodName, null);
        }

        /// <summary>
        /// 지정한 파라미터 타입 시그니처를 포함한 대상 메서드 존재 여부를 사전 확인합니다.
        /// <paramref name="parameterTypes"/>가 <c>null</c>이면 이름만 일치하는 메서드를 찾고,
        /// 빈 배열(<see cref="Type.EmptyTypes"/>)이면 매개변수 0개 오버로드만 일치시킵니다.
        /// </summary>
        public static bool HasPatchTarget(Type targetType, string methodName, params Type[] parameterTypes)
        {
            if (targetType == null || string.IsNullOrEmpty(methodName)) return false;

            const BindingFlags anyMethodFlags =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            bool checkParams = parameterTypes != null;
            string signature = checkParams
                ? $"{methodName}({string.Join(", ", Array.ConvertAll(parameterTypes, t => t?.Name ?? "null"))})"
                : methodName;

            try
            {
                for (Type t = targetType; t != null && t != typeof(object); t = t.BaseType)
                {
                    var methods = t.GetMethods(anyMethodFlags);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        var candidate = methods[i];
                        if (!string.Equals(candidate.Name, methodName, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (!checkParams || MatchesParameterTypes(candidate.GetParameters(), parameterTypes))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                WarnOnce($"harmony_err:{targetType.FullName}:{signature}",
                    $"[HarmonyGuard] '{targetType.Name}.{signature}' 탐색 중 예외 ({ex.GetType().Name}): {ex.Message}");
                return false;
            }

            WarnOnce($"harmony_miss:{targetType.FullName}:{signature}",
                $"[HarmonyGuard] 패치 대상 메서드를 찾지 못해 훅을 건너뜁니다: '{targetType.Name}.{signature}' (게임 업데이트로 시그니처가 변경되었을 수 있습니다)");
            return false;
        }

        private static bool MatchesParameterTypes(ParameterInfo[] parameters, Type[] expectedTypes)
        {
            if (parameters == null || parameters.Length != expectedTypes.Length) return false;
            for (int i = 0; i < expectedTypes.Length; i++)
            {
                if (parameters[i].ParameterType != expectedTypes[i]) return false;
            }
            return true;
        }

        /// <summary>
        /// Il2CppObjectBase 인스턴스 또는 object를 안전하게 T 타입으로 Cast합니다.
        /// </summary>
        public static T SafeCast<T>(object obj) where T : Il2CppObjectBase
        {
            if (obj == null) return null;
            if (obj is T directMatch) return directMatch;

            if (obj is Il2CppObjectBase il2cppObj)
            {
                try
                {
                    return il2cppObj.TryCast<T>();
                }
                catch (Exception ex)
                {
                    WarnOnce($"safecast:{obj.GetType().FullName}:{typeof(T).FullName}",
                        $"[SafeCast] {obj.GetType().Name} -> {typeof(T).Name} Il2Cpp TryCast 실패: {ex.Message}");
                }
            }
            return null;
        }

        /// <summary>
        /// 직접 프로퍼티/필드 읽기를 우선 시도하고, 실패 시 백업 룩업 및 리플렉션 탐색으로 안전하게 값을 구합니다.
        /// </summary>
        public static T GetValueResilient<T>(object target, Func<T> directGetter, string directPropertyName, string[] fallbackNames, T defaultValue = default)
        {
            if (target == null) return defaultValue;

            // 1. 직접 접근 (Fast Path)
            if (directGetter != null && !IsDirectAccessBroken(target, directPropertyName, 'g'))
            {
                try
                {
                    T result = directGetter();
                    return result != null ? result : defaultValue;
                }
                catch (Exception ex)
                {
                    string note = RecordDirectAccessFailure(target, directPropertyName, 'g', ex);
                    WarnOnce($"get:{target.GetType().FullName}:{directPropertyName}",
                        $"[GetValueResilient] 직접 접근 '{directPropertyName}' 실패 ({ex.GetType().Name}), 백업 리플렉션을 시도합니다.{note}");
                }
            }

            Type targetType = target.GetType();
            var readCacheKey = (targetType, directPropertyName, typeof(T));
            if (!string.IsNullOrEmpty(directPropertyName) &&
                ResolvedReadMemberCache.TryGetValue(readCacheKey, out var cachedMember))
            {
                if (ReferenceEquals(cachedMember, MissingMemberSentinel))
                {
                    return defaultValue;
                }
                if (TryReadResolvedMember(target, cachedMember, out T cachedVal))
                {
                    return cachedVal != null ? cachedVal : defaultValue;
                }
            }

            bool foundAnyCandidate = false;

            if (!string.IsNullOrEmpty(directPropertyName))
            {
                if (TryReadMember(target, targetType, directPropertyName, out T directVal, out var directResolved, out bool directFound))
                {
                    ResolvedReadMemberCache.TryAdd(readCacheKey, directResolved);
                    return directVal != null ? directVal : defaultValue;
                }
                foundAnyCandidate |= directFound;
            }

            if (fallbackNames != null)
            {
                for (int i = 0; i < fallbackNames.Length; i++)
                {
                    string name = fallbackNames[i];
                    if (string.IsNullOrEmpty(name)) continue;
                    if (TryReadMember(target, targetType, name, out T fallbackVal, out var fallbackResolved, out bool fallbackFound))
                    {
                        if (!string.IsNullOrEmpty(directPropertyName))
                        {
                            ResolvedReadMemberCache.TryAdd(readCacheKey, fallbackResolved);
                        }
                        return fallbackVal != null ? fallbackVal : defaultValue;
                    }
                    foundAnyCandidate |= fallbackFound;
                }
            }

            if (!foundAnyCandidate && !string.IsNullOrEmpty(directPropertyName))
            {
                ResolvedReadMemberCache.TryAdd(readCacheKey, MissingMemberSentinel);
            }

            return defaultValue;
        }

        /// <summary>
        /// 직접 프로퍼티/필드 쓰기를 우선 시도하고, 실패 시 백업 룩업 및 리플렉션 탐색으로 안전하게 값을 주입합니다.
        /// </summary>
        public static bool SetValueResilient(object target, Action directSetter, string directPropertyName, string[] fallbackNames, object value)
        {
            if (target == null) return false;

            // 1. 직접 접근 (Fast Path)
            if (directSetter != null && !IsDirectAccessBroken(target, directPropertyName, 's'))
            {
                try
                {
                    directSetter();
                    return true;
                }
                catch (Exception ex)
                {
                    string note = RecordDirectAccessFailure(target, directPropertyName, 's', ex);
                    WarnOnce($"set:{target.GetType().FullName}:{directPropertyName}",
                        $"[SetValueResilient] 직접 접근 '{directPropertyName}' 주입 실패 ({ex.GetType().Name}), 백업 리플렉션을 시도합니다.{note}");
                }
            }

            Type targetType = target.GetType();
            if (!string.IsNullOrEmpty(directPropertyName) &&
                ResolvedWriteMemberCache.TryGetValue((targetType, directPropertyName), out var cachedMember))
            {
                if (ReferenceEquals(cachedMember, MissingMemberSentinel))
                {
                    return false;
                }
                if (TryWriteResolvedMember(target, cachedMember, value))
                {
                    return true;
                }
            }

            bool foundAnyCandidate = false;

            if (!string.IsNullOrEmpty(directPropertyName))
            {
                if (TryWriteMember(target, targetType, directPropertyName, value, out var directResolved, out bool directFound))
                {
                    ResolvedWriteMemberCache.TryAdd((targetType, directPropertyName), directResolved);
                    return true;
                }
                foundAnyCandidate |= directFound;
            }

            if (fallbackNames != null)
            {
                for (int i = 0; i < fallbackNames.Length; i++)
                {
                    string name = fallbackNames[i];
                    if (string.IsNullOrEmpty(name)) continue;
                    if (TryWriteMember(target, targetType, name, value, out var fallbackResolved, out bool fallbackFound))
                    {
                        if (!string.IsNullOrEmpty(directPropertyName))
                        {
                            ResolvedWriteMemberCache.TryAdd((targetType, directPropertyName), fallbackResolved);
                        }
                        return true;
                    }
                    foundAnyCandidate |= fallbackFound;
                }
            }

            if (!foundAnyCandidate && !string.IsNullOrEmpty(directPropertyName))
            {
                ResolvedWriteMemberCache.TryAdd((targetType, directPropertyName), MissingMemberSentinel);
            }

            WarnOnce($"setfail:{targetType.FullName}:{directPropertyName}",
                $"[SetValueResilient] '{targetType.Name}' 객체에서 '{directPropertyName}' 프로퍼티/필드를 찾지 못해 값 주입에 실패했습니다.");
            return false;
        }

        /// <summary>
        /// 매개변수 없는 메서드를 직접 호출 우선으로 실행하고, 실패 시 상속 체인까지 백업 리플렉션으로 탐색해 호출합니다.
        /// </summary>
        public static bool InvokeMethodResilient(object target, Action directCall, string methodName, string[] fallbackNames = null)
        {
            if (target == null) return false;

            if (directCall != null && !IsDirectAccessBroken(target, methodName, 'i'))
            {
                try
                {
                    directCall();
                    return true;
                }
                catch (Exception ex)
                {
                    string note = RecordDirectAccessFailure(target, methodName, 'i', ex);
                    WarnOnce($"invoke:{target.GetType().FullName}:{methodName}",
                        $"[InvokeMethodResilient] 직접 호출 '{methodName}' 실패 ({ex.GetType().Name}), 백업 리플렉션을 시도합니다.{note}");
                }
            }

            Type targetType = target.GetType();
            if (!string.IsNullOrEmpty(methodName) &&
                ResolvedMethodCache.TryGetValue((targetType, methodName), out var cachedMethod))
            {
                if (ReferenceEquals(cachedMethod, MissingMethodSentinel))
                {
                    return false;
                }
                if (TryInvokeMethod(target, targetType, cachedMethod))
                {
                    return true;
                }
            }

            bool foundAnyCandidate = false;

            if (!string.IsNullOrEmpty(methodName))
            {
                if (TryInvokeParameterlessMethod(target, targetType, methodName, out var directResolved, out bool directFound))
                {
                    ResolvedMethodCache.TryAdd((targetType, methodName), directResolved);
                    return true;
                }
                foundAnyCandidate |= directFound;
            }

            if (fallbackNames != null)
            {
                for (int i = 0; i < fallbackNames.Length; i++)
                {
                    string name = fallbackNames[i];
                    if (string.IsNullOrEmpty(name)) continue;
                    if (TryInvokeParameterlessMethod(target, targetType, name, out var fallbackResolved, out bool fallbackFound))
                    {
                        if (!string.IsNullOrEmpty(methodName))
                        {
                            ResolvedMethodCache.TryAdd((targetType, methodName), fallbackResolved);
                        }
                        return true;
                    }
                    foundAnyCandidate |= fallbackFound;
                }
            }

            if (!foundAnyCandidate && !string.IsNullOrEmpty(methodName) && MissingMethodSentinel != null)
            {
                ResolvedMethodCache.TryAdd((targetType, methodName), MissingMethodSentinel);
            }

            WarnOnce($"invokefail:{targetType.FullName}:{methodName}",
                $"[InvokeMethodResilient] '{targetType.Name}' 객체에서 '{methodName}' 메서드를 호출하지 못했습니다.");
            return false;
        }

        private static bool TryReadResolvedMember<T>(object target, ResolvedMember member, out T value)
        {
            if (member.Property != null)
            {
                try
                {
                    if (ValueConversionHelper.TryConvertValue(member.Property.GetValue(target), out value))
                    {
                        return true;
                    }
                }
                catch { }
            }
            if (member.Field != null)
            {
                try
                {
                    if (ValueConversionHelper.TryConvertValue(member.Field.GetValue(target), out value))
                    {
                        return true;
                    }
                }
                catch { }
            }
            value = default;
            return false;
        }

        private static bool TryReadMember<T>(object target, Type targetType, string name, out T value, out ResolvedMember resolved, out bool memberFound)
        {
            memberFound = false;
            PropertyInfo prop = FindPropertyResilient(targetType, name);
            if (prop != null && prop.CanRead)
            {
                memberFound = true;
                try
                {
                    if (ValueConversionHelper.TryConvertValue(prop.GetValue(target), out value))
                    {
                        resolved = new ResolvedMember { Property = prop };
                        return true;
                    }
                }
                catch { }
            }

            FieldInfo field = FindFieldResilient(targetType, name);
            if (field != null)
            {
                memberFound = true;
                try
                {
                    if (ValueConversionHelper.TryConvertValue(field.GetValue(target), out value))
                    {
                        resolved = new ResolvedMember { Field = field };
                        return true;
                    }
                }
                catch { }
            }

            value = default;
            resolved = null;
            return false;
        }

        private static bool TryWriteResolvedMember(object target, ResolvedMember member, object value)
        {
            if (member.Property != null && member.Property.CanWrite)
            {
                try
                {
                    if (ValueConversionHelper.TryAdaptValueForTargetType(value, member.Property.PropertyType, out object adapted))
                    {
                        member.Property.SetValue(target, adapted);
                        return true;
                    }
                }
                catch { }
            }
            if (member.Field != null && !member.Field.IsInitOnly && !member.Field.IsLiteral)
            {
                try
                {
                    if (ValueConversionHelper.TryAdaptValueForTargetType(value, member.Field.FieldType, out object adapted))
                    {
                        member.Field.SetValue(target, adapted);
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool TryWriteMember(object target, Type targetType, string name, object value, out ResolvedMember resolved, out bool memberFound)
        {
            memberFound = false;
            PropertyInfo prop = FindPropertyResilient(targetType, name);
            if (prop != null && prop.CanWrite)
            {
                memberFound = true;
                try
                {
                    if (ValueConversionHelper.TryAdaptValueForTargetType(value, prop.PropertyType, out object adapted))
                    {
                        prop.SetValue(target, adapted);
                        resolved = new ResolvedMember { Property = prop };
                        return true;
                    }
                }
                catch { }
            }

            FieldInfo field = FindFieldResilient(targetType, name);
            if (field != null && !field.IsInitOnly && !field.IsLiteral)
            {
                memberFound = true;
                try
                {
                    if (ValueConversionHelper.TryAdaptValueForTargetType(value, field.FieldType, out object adapted))
                    {
                        field.SetValue(target, adapted);
                        resolved = new ResolvedMember { Field = field };
                        return true;
                    }
                }
                catch { }
            }

            resolved = null;
            return false;
        }

        private static bool TryInvokeParameterlessMethod(object target, Type targetType, string name, out MethodInfo resolved, out bool methodFound)
        {
            MethodInfo method = FindMethodResilient(targetType, name);
            methodFound = method != null;
            if (method == null)
            {
                resolved = null;
                return false;
            }

            if (TryInvokeMethod(target, targetType, method))
            {
                resolved = method;
                return true;
            }

            resolved = null;
            return false;
        }

        private static bool TryInvokeMethod(object target, Type targetType, MethodInfo method)
        {
            try
            {
                method.Invoke(target, null);
                return true;
            }
            catch (Exception ex)
            {
                WarnOnce($"invokerefl:{targetType.FullName}:{method.Name}",
                    $"[InvokeMethodResilient] 리플렉션 '{method.Name}' 호출 실패: {ex.Message}");
                return false;
            }
        }

        private static PropertyInfo FindPropertyResilient(Type type, string name)
        {
            return PropertyCache.GetOrAdd((type, name), key =>
            {
                for (Type t = key.Item1; t != null && t != typeof(object); t = t.BaseType)
                {
                    PropertyInfo prop = t.GetProperty(key.Item2, DeclaredInstanceFlags);
                    if (prop != null) return prop;
                }
                return null;
            });
        }

        private static FieldInfo FindFieldResilient(Type type, string name)
        {
            return FieldCache.GetOrAdd((type, name), key =>
            {
                for (Type t = key.Item1; t != null && t != typeof(object); t = t.BaseType)
                {
                    FieldInfo field = t.GetField(key.Item2, DeclaredInstanceFlags);
                    if (field != null) return field;
                }
                return null;
            });
        }

        private static MethodInfo FindMethodResilient(Type type, string name)
        {
            return MethodCache.GetOrAdd((type, name), key =>
            {
                for (Type t = key.Item1; t != null && t != typeof(object); t = t.BaseType)
                {
                    MethodInfo method = t.GetMethod(key.Item2, DeclaredInstanceFlags, null, Type.EmptyTypes, null);
                    if (method != null) return method;
                }
                return null;
            });
        }
    }
}
