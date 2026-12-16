using System;
using System.Reflection;

namespace DEFLATE_custom_chart.Core.Wrapper
{
    /// <summary>
    /// 예외를 던지지 않는 멤버 조회 (순수 .NET — 게임/Unity/MelonLoader 타입 미참조, 단위 테스트 링크 대상).
    /// <para>
    /// 예전 <see cref="Il2CppReflectionHelper"/>는 <c>Type.GetProperty(name, … | IgnoreCase)</c>를 썼는데, 대소문자만 다른 멤버가
    /// 한 타입에 둘 이상 있으면(예: 정확히 일치하는 <c>Score</c>와 <c>score</c>가 공존) .NET이 정확 일치가 있어도
    /// <see cref="AmbiguousMatchException"/>을 던진다. Il2CppInterop은 원본 필드를 같은 이름의 프로퍼티로 노출하므로
    /// 게임 업데이트로 필드 <c>score</c>와 프로퍼티 <c>Score</c>가 함께 생기는 순간 이 예외가 캐시 팩토리(<c>GetOrAdd</c>) 밖으로 새어
    /// 내성 읽기/쓰기/호출 전체가 실패했다. 인덱서(<c>Item</c>)·파라미터 있는 같은 이름 메서드도 같은 예외를 낼 수 있었다(v1.1.28 수정).
    /// </para>
    /// <para>
    /// 조회 순서: ① 상속 체인 전체(파생 → 기반)에서 대소문자 <b>정확</b> 일치 → ② 없으면 타입별 대소문자 무시 <b>유일</b> 일치
    /// (한 타입에 대소문자 무시 후보가 여럿이면 어느 것이 맞는지 알 수 없으므로 그 타입은 건너뛴다). 찾지 못하면 null.
    /// </para>
    /// </summary>
    public static class MemberLookup
    {
        public const BindingFlags DeclaredInstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        /// <summary>인덱서가 아닌 인스턴스 프로퍼티를 찾습니다.</summary>
        public static PropertyInfo FindProperty(Type type, string name)
        {
            return Find(type, name, t => t.GetProperties(DeclaredInstanceFlags), p => p.GetIndexParameters().Length == 0);
        }

        /// <summary>인스턴스 필드를 찾습니다.</summary>
        public static FieldInfo FindField(Type type, string name)
        {
            return Find(type, name, t => t.GetFields(DeclaredInstanceFlags), f => true);
        }

        /// <summary>파라미터가 없고 제네릭이 아닌 인스턴스 메서드를 찾습니다.</summary>
        public static MethodInfo FindParameterlessMethod(Type type, string name)
        {
            return Find(type, name, t => t.GetMethods(DeclaredInstanceFlags),
                m => !m.ContainsGenericParameters && m.GetParameters().Length == 0);
        }

        private const BindingFlags AnyDeclaredMethodFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        /// <summary>
        /// 상속 체인에서 지정한 이름·파라미터 시그니처와 일치하는 메서드 존재 여부를 예외 없이 검사합니다.
        /// 파생 타입에서 <see cref="TypeLoadException"/> 등이 발생해도 기반 타입 탐색을 계속합니다.
        /// </summary>
        public static bool HasMethodWithSignature(Type targetType, string methodName, Type[] parameterTypes)
        {
            if (targetType == null || string.IsNullOrEmpty(methodName)) return false;
            bool checkParams = parameterTypes != null;

            for (Type t = targetType; t != null && t != typeof(object); t = t.BaseType)
            {
                MethodInfo[] methods;
                try { methods = t.GetMethods(AnyDeclaredMethodFlags); }
                catch { continue; }

                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo candidate = methods[i];
                    if (candidate == null || !string.Equals(candidate.Name, methodName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!checkParams) return true;
                    try
                    {
                        if (MatchesParameterTypes(candidate.GetParameters(), parameterTypes)) return true;
                    }
                    catch { }
                }
            }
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

        private static T Find<T>(Type type, string name, Func<Type, T[]> getMembers, Func<T, bool> accept) where T : MemberInfo
        {
            if (type == null || string.IsNullOrEmpty(name)) return null;

            for (int pass = 0; pass < 2; pass++)
            {
                StringComparison comparison = pass == 0 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
                for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                {
                    T[] members;
                    try { members = getMembers(t); }
                    catch { continue; } // 로드 불가 타입(TypeLoadException 등) → 기반 타입 계속

                    T match = null;
                    int count = 0;
                    foreach (T member in members)
                    {
                        if (member == null || !string.Equals(member.Name, name, comparison)) continue;
                        bool accepted;
                        try { accepted = accept(member); }
                        catch { accepted = false; }
                        if (!accepted) continue;
                        if (pass == 0) return member;
                        if (match == null) match = member;
                        count++;
                    }

                    // 대소문자 무시는 유일할 때만 채택한다.
                    if (count == 1) return match;
                }
            }
            return null;
        }
    }
}
