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

        [Fact]
        public void TryResolveDifficultyIndex는_열거형_이름과_숫자_폴백을_안전하게_해석한다()
        {
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex(SampleMode.Easy, out int e1));
            Assert.Equal(0, e1);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex("normal", out int n1));
            Assert.Equal(1, n1);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex(" HD ", out int h1));
            Assert.Equal(2, h1);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex("ez", out int e2));
            Assert.Equal(0, e2);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex("nm", out int n2));
            Assert.Equal(1, n2);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex(2, out int h2));
            Assert.Equal(2, h2);
            Assert.True(ValueConversionHelper.TryResolveDifficultyIndex("1", out int n3));
            Assert.Equal(1, n3);

            Assert.False(ValueConversionHelper.TryResolveDifficultyIndex(null, out _));
            Assert.False(ValueConversionHelper.TryResolveDifficultyIndex("unknown", out _));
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

    public class SteamManifestParserTests
    {
        [Fact]
        public void ReadAcfValue는_대소문자_무관하게_키_값을_추출하고_없으면_null을_반환한다()
        {
            const string acf = "\"AppState\"\n{\n\t\"buildid\"\t\t\"26402105\"\n\t\"AutoUpdateBehavior\"\t\"0\"\n}";
            Assert.Equal("26402105", SteamManifestParser.ReadAcfValue(acf, "BuildID"));
            Assert.Equal("0", SteamManifestParser.ReadAcfValue(acf, "AutoUpdateBehavior"));
            Assert.Null(SteamManifestParser.ReadAcfValue(acf, "MissingKey"));
            Assert.Null(SteamManifestParser.ReadAcfValue(null, "buildid"));
        }

        [Fact]
        public void IsUpdatePending은_TargetBuildID와_StateFlags_bit2를_정확히_판별한다()
        {
            const string upToDate = "\"buildid\" \"26402105\"\n\"TargetBuildID\" \"0\"\n\"StateFlags\" \"4\"";
            Assert.False(SteamManifestParser.IsUpdatePending(upToDate, "26402105", out _));

            const string pendingByTarget = "\"buildid\" \"26402105\"\n\"TargetBuildID\" \"26500000\"\n\"StateFlags\" \"4\"";
            Assert.True(SteamManifestParser.IsUpdatePending(pendingByTarget, "26402105", out string target));
            Assert.Equal("26500000", target);

            const string pendingByFlag = "\"buildid\" \"26402105\"\n\"TargetBuildID\" \"0\"\n\"StateFlags\" \"6\"";
            Assert.True(SteamManifestParser.IsUpdatePending(pendingByFlag, "26402105", out _));
        }

        [Fact]
        public void IsAutoUpdateEnabled는_AutoUpdateBehavior가_0일_때만_true다()
        {
            Assert.True(SteamManifestParser.IsAutoUpdateEnabled("\"AutoUpdateBehavior\" \"0\""));
            Assert.False(SteamManifestParser.IsAutoUpdateEnabled("\"AutoUpdateBehavior\" \"1\""));
            Assert.False(SteamManifestParser.IsAutoUpdateEnabled(string.Empty));
        }

        [Fact]
        public void IsUnknownOrEqual은_물음표와_대소문자_일치를_허용한다()
        {
            Assert.True(SteamManifestParser.IsUnknownOrEqual("?", "1.2"));
            Assert.True(SteamManifestParser.IsUnknownOrEqual("1.2", "1.2"));
            Assert.True(SteamManifestParser.IsUnknownOrEqual("abc", "ABC"));
            Assert.False(SteamManifestParser.IsUnknownOrEqual("1.3", "1.2"));
        }

        [Fact]
        public void ReadAcfValue는_줄_경계를_지켜_다른_줄의_키값을_오인하지_않는다()
        {
            const string acf = "\"AppState\"\n{\n\t\"name\"\t\t\"buildid\"\n\t\"other\"\t\t\"wrong\"\n\t\"buildid\"\t\t\"26402105\"\n}";
            Assert.Equal("26402105", SteamManifestParser.ReadAcfValue(acf, "buildid"));
        }
    }
}
