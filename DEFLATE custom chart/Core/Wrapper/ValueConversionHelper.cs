using System;
using System.Globalization;

namespace DEFLATE_custom_chart.Core.Wrapper
{
    /// <summary>
    /// 백업 리플렉션 읽기/쓰기 시 타입 안전 변환 유틸리티 (순수 .NET — Il2Cpp/MelonLoader 미참조, 단위 테스트 대상).
    /// </summary>
    internal static class ValueConversionHelper
    {
        private static bool TryConvertEnum(Type enumType, object value, out object converted)
        {
            if (value is string s)
            {
                if (Enum.TryParse(enumType, s, true, out object parsed))
                {
                    converted = parsed;
                    return true;
                }
                converted = null;
                return false;
            }

            if (value is float || value is double || value is decimal)
            {
                converted = null;
                return false;
            }

            try
            {
                converted = Enum.ToObject(enumType, value);
                return true;
            }
            catch
            {
                converted = null;
                return false;
            }
        }

        internal static bool TryConvertValue<T>(object val, out T result)
        {
            if (val == null)
            {
                result = default;
                return !typeof(T).IsValueType || Nullable.GetUnderlyingType(typeof(T)) != null;
            }

            if (val is T typedVal)
            {
                result = typedVal;
                return true;
            }

            if (typeof(T) == typeof(string))
            {
                result = (T)(object)ToInvariantString(val);
                return true;
            }

            try
            {
                Type underlying = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
                if (underlying.IsEnum)
                {
                    if (TryConvertEnum(underlying, val, out object converted))
                    {
                        result = (T)converted;
                        return true;
                    }
                    result = default;
                    return false;
                }

                result = (T)Convert.ChangeType(val, underlying, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                result = default;
                return false;
            }
        }

        /// <summary>
        /// 값을 문화권과 무관한 문자열로 바꿉니다. 예전에는 <c>val.ToString()</c>이라 독일어 등 소수점 콤마 로캘에서
        /// 게임 float 필드가 <c>"1,5"</c>로 바뀌어, 그 문자열을 다시 숫자로 읽는 쪽(InvariantCulture)과 어긋났습니다(v1.1.32 수정).
        /// 열거형은 <see cref="IFormattable"/> 기본 형식("G")이라 이름이 그대로 나옵니다.
        /// </summary>
        internal static string ToInvariantString(object value)
        {
            if (value == null) return null;
            return value is IFormattable formattable
                ? formattable.ToString(null, CultureInfo.InvariantCulture)
                : value.ToString();
        }

        internal static bool TryResolveDifficultyIndex(object rawDifficulty, out int difficultyIndex)
        {
            if (rawDifficulty == null)
            {
                difficultyIndex = 0;
                return false;
            }

            string text = rawDifficulty.ToString()?.Trim();
            if (!string.IsNullOrEmpty(text))
            {
                if (text.Equals("Easy", StringComparison.OrdinalIgnoreCase) ||
                    text.Equals("EZ", StringComparison.OrdinalIgnoreCase))
                {
                    difficultyIndex = 0;
                    return true;
                }
                if (text.Equals("Normal", StringComparison.OrdinalIgnoreCase) ||
                    text.Equals("NM", StringComparison.OrdinalIgnoreCase))
                {
                    difficultyIndex = 1;
                    return true;
                }
                if (text.Equals("Hard", StringComparison.OrdinalIgnoreCase) ||
                    text.Equals("HD", StringComparison.OrdinalIgnoreCase))
                {
                    difficultyIndex = 2;
                    return true;
                }
            }

            if (TryConvertValue(rawDifficulty, out difficultyIndex) && difficultyIndex >= 0 && difficultyIndex <= 2)
            {
                return true;
            }

            difficultyIndex = 0;
            return false;
        }

        internal static bool TryAdaptValueForTargetType(object value, Type memberType, out object adapted)
        {
            if (memberType == null)
            {
                adapted = null;
                return false;
            }

            if (value == null)
            {
                if (!memberType.IsValueType || Nullable.GetUnderlyingType(memberType) != null)
                {
                    adapted = null;
                    return true;
                }
                adapted = null;
                return false;
            }

            if (memberType.IsInstanceOfType(value))
            {
                adapted = value;
                return true;
            }

            if (memberType == typeof(string))
            {
                adapted = ToInvariantString(value);
                return true;
            }

            try
            {
                Type underlying = Nullable.GetUnderlyingType(memberType) ?? memberType;
                if (underlying.IsEnum)
                {
                    return TryConvertEnum(underlying, value, out adapted);
                }

                adapted = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                adapted = null;
                return false;
            }
        }
    }
}
