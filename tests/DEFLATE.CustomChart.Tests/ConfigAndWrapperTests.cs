using System;
using DEFLATE_custom_chart.Core;
using DEFLATE_custom_chart.Core.Wrapper;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public class ModConfigParserTests
    {
        [Fact]
        public void 정상_설정과_한글_영문_유연한_불리언을_파싱한다()
        {
            var result = ModConfigParser.ParseLines(new[]
            {
                "# 주석",
                "\uFEFFAutoPlay=켜짐",
                "BlockSave=off",
                "NoteSway=참",
                "NoteSwayAmplitude=32.5",
                "LogLevel=2",
                "SmokeTest=1"
            });

            Assert.True(result.Values.AutoPlay);
            Assert.False(result.Values.BlockSave);
            Assert.True(result.Values.NoteSway);
            Assert.Equal(32.5f, result.Values.NoteSwayAmplitude);
            Assert.Equal(2, result.Values.LogLevel);
            Assert.True(result.Values.SmokeTest);
            Assert.Empty(result.UnknownKeys);
            Assert.Empty(result.InvalidValues);
        }

        [Fact]
        public void AutoMode_하위호환과_수치_클램프_비유한_방어를_적용한다()
        {
            var result = ModConfigParser.ParseLines(new[]
            {
                "AutoMode=true",
                "NoteSpeedChaosMin=2.5",
                "NoteSpeedChaosMax=1.0",
                "NoteSwayAmplitude=Infinity",
                "LogLevel=99"
            });

            Assert.True(result.Values.AutoPlay);
            Assert.Equal(2.5f, result.Values.NoteSpeedChaosMin);
            Assert.Equal(2.5f, result.Values.NoteSpeedChaosMax);
            Assert.Equal(20.0f, result.Values.NoteSwayAmplitude);
            Assert.Equal(2, result.Values.LogLevel);
            Assert.Contains(("NoteSwayAmplitude", "Infinity"), result.InvalidValues);
        }

        [Fact]
        public void 알수없는_키_제안과_잘못된_값_수집이_동작한다()
        {
            var result = ModConfigParser.ParseLines(new[]
            {
                "NoteSwy=1",
                "AutoPlay=maybe",
                "LogLevel=abc"
            });

            Assert.Single(result.UnknownKeys, "NoteSwy");
            Assert.Equal("NoteSway", ModConfigParser.SuggestKey("NoteSwy"));
            Assert.Equal(2, result.InvalidValues.Count);
            Assert.False(result.Values.AutoPlay);
            Assert.Equal(0, result.Values.LogLevel);
        }

        [Fact]
        public void 중복키_마지막값_주석등호_범위하한클램프_먼오타제안없음을_처리한다()
        {
            var result = ModConfigParser.ParseLines(new[]
            {
                "# NoteSway=1 (주석 안의 등호는 무시)",
                "LogLevel=2",
                "LogLevel=-5",
                "NoteSpeedChaosMin=0.01",
                "AutoPlay=false",
                "AutoPlay=on"
            });

            Assert.True(result.Values.AutoPlay);
            Assert.False(result.Values.NoteSway);
            Assert.Equal(0, result.Values.LogLevel);
            Assert.Equal(0.1f, result.Values.NoteSpeedChaosMin);
            Assert.Null(ModConfigParser.SuggestKey("CompletelyDifferentKeyName"));
        }
    }

    public class ValueConversionHelperTests
    {
        private enum SampleMode { Easy = 0, Normal = 1, Hard = 2 }

        [Fact]
        public void TryConvertValue는_null_보존과_Enum_및_문화권_무관_변환을_지원한다()
        {
            Assert.True(ValueConversionHelper.TryConvertValue<string>(null, out string sVal));
            Assert.Null(sVal);

            Assert.True(ValueConversionHelper.TryConvertValue<int?>(null, out int? nVal));
            Assert.Null(nVal);

            Assert.False(ValueConversionHelper.TryConvertValue<int>(null, out _));

            Assert.True(ValueConversionHelper.TryConvertValue("Hard", out SampleMode enumFromStr));
            Assert.Equal(SampleMode.Hard, enumFromStr);

            Assert.True(ValueConversionHelper.TryConvertValue(1, out SampleMode enumFromInt));
            Assert.Equal(SampleMode.Normal, enumFromInt);

            Assert.True(ValueConversionHelper.TryConvertValue("12.5", out float fVal));
            Assert.Equal(12.5f, fVal);
        }

        [Fact]
        public void TryConvertValue는_잘못된_문자열_Enum_변환불가_객체에서_예외_없이_false를_반환한다()
        {
            Assert.False(ValueConversionHelper.TryConvertValue("not_a_number", out int _));
            Assert.False(ValueConversionHelper.TryConvertValue("UnknownDifficulty", out SampleMode _));
            Assert.False(ValueConversionHelper.TryConvertValue(new object(), out int _));
            Assert.False(ValueConversionHelper.TryConvertValue(new object(), out SampleMode _));
        }

        [Fact]
        public void TryAdaptValueForTargetType은_대상_타입에_맞게_안전하게_변환한다()
        {
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType(null, typeof(string), out object nullStr));
            Assert.Null(nullStr);

            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType(null, typeof(int), out _));

            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType("Normal", typeof(SampleMode), out object enumObj));
            Assert.Equal(SampleMode.Normal, enumObj);

            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType("42", typeof(int), out object intObj));
            Assert.Equal(42, intObj);
        }
    }

    public class HookArgsTests
    {
        [Fact]
        public void 타입_기반_인자_탐색과_문자열_요약이_정확하다()
        {
            object[] args = { 123, "track_01", true, "second" };

            Assert.Equal("track_01", HookArgs.First<string>(args));
            Assert.Equal(123, HookArgs.FirstInt(args, -1));
            Assert.True(HookArgs.FirstValue(args, false));
            Assert.Equal("'track_01', 'second'", HookArgs.DescribeStrings(args));

            Assert.Null(HookArgs.First<string>(null));
            Assert.Equal(-1, HookArgs.FirstInt(Array.Empty<object>(), -1));
            Assert.Equal("(없음)", HookArgs.DescribeStrings(new object[] { 1, 2 }));
        }
    }
}
