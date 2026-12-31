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
                "// 슬래시 주석도 무시",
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

        [Theory]
        [InlineData("AutoPlay=1  # 켜짐")]
        [InlineData("AutoPlay = true // 켜 둠")]
        [InlineData("AutoPlay=on;메모")]
        [InlineData("AutoPlay: 1")]
        [InlineData("AutoPlay=\"1\"")]
        [InlineData("ＡｕｔｏＰｌａｙ＝１")]
        [InlineData("AutoPlay：켜짐　＃ 전각 주석")]
        [InlineData("AutoPlay=\u110F\u1167\u110C\u1175\u11B7")] // 자모 분리(NFD) "켜짐"
        public void 줄_끝_주석_콜론_따옴표_전각_글자를_받아들인다(string line)
        {
            var result = ModConfigParser.ParseLines(new[] { line });
            Assert.True(result.Values.AutoPlay);
            Assert.Contains("AutoPlay", result.SeenKeys);
            Assert.Empty(result.InvalidValues);
            Assert.Empty(result.UnknownKeys);
            Assert.Empty(result.UnreadableLines);
        }

        [Theory]
        [InlineData("켬", true)]
        [InlineData("사용", true)]
        [InlineData("활성", true)]
        [InlineData("예", true)]
        [InlineData("开", true)]
        [InlineData("启用", true)]
        [InlineData("有効", true)]
        [InlineData("t", true)]
        [InlineData("끔", false)]
        [InlineData("사용안함", false)]
        [InlineData("사용 안 함", false)]
        [InlineData("미사용", false)]
        [InlineData("아니오", false)]
        [InlineData("关", false)]
        [InlineData("禁用", false)]
        [InlineData("無効", false)]
        [InlineData("f", false)]
        public void 다른_모드가_받는_켜짐_꺼짐_낱말을_받아들인다(string raw, bool expected)
        {
            var result = ModConfigParser.ParseLines(new[] { "AutoPlay=" + raw, "BlockSave=" + raw });
            Assert.Empty(result.InvalidValues);
            Assert.Equal(expected, result.Values.AutoPlay);
            Assert.Equal(expected, result.Values.BlockSave);
        }

        [Fact]
        public void 수치_뒤의_주석은_값과_범위_조정_기록에_섞이지_않는다()
        {
            var result = ModConfigParser.ParseLines(new[] { "NoteSwayAmplitude=32.5 # 픽셀", "LogLevel=9 // 최대" });
            Assert.Equal(32.5f, result.Values.NoteSwayAmplitude);
            Assert.Equal(new[] { ("LogLevel", "9", "2") }, result.AdjustedValues);
        }

        [Fact]
        public void 키_값으로_읽히지_않는_줄은_모아서_알린다()
        {
            var result = ModConfigParser.ParseLines(new[] { "AutoPlay 1", "=1", "", "   ", "# 주석", "; 주석", "//주석", "BlockSave=1" });
            Assert.Equal(new[] { "AutoPlay 1", "=1" }, result.UnreadableLines);
            Assert.False(result.Values.AutoPlay);
            Assert.True(result.Values.BlockSave);
        }

        [Fact]
        public void 같은_설정이_다른_값으로_반복되면_마지막_값을_쓰고_알린다()
        {
            var result = ModConfigParser.ParseLines(new[] { "AutoPlay=1", "LogLevel=1", "AutoMode=0", "LogLevel=1", "NoteSway=0", "NoteSway=off" });
            Assert.False(result.Values.AutoPlay);
            Assert.Equal(new[] { ("AutoPlay", "0") }, result.ConflictingKeys); // 값이 같으면 충돌이 아니다

            result = ModConfigParser.ParseLines(new[] { "LogLevel=0", "LogLevel=1", "LogLevel=2" });
            Assert.Equal(new[] { ("LogLevel", "2") }, result.ConflictingKeys);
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

        [Fact]
        public void 저장_템플릿은_모든_키를_한번씩_담고_그대로_다시_읽힌다()
        {
            var defaults = new ModConfigParser.ConfigValues();
            var lines = ModConfigParser.BuildConfigLines(defaults);
            Assert.StartsWith("# ", lines[0]);

            foreach (var key in ModConfigParser.KnownKeys)
            {
                Assert.Single(lines, l => l.StartsWith(key + "=", StringComparison.Ordinal));
            }

            var reparsed = ModConfigParser.ParseLines(lines);
            Assert.Empty(reparsed.UnknownKeys);
            Assert.Empty(reparsed.InvalidValues);
            Assert.Empty(reparsed.AdjustedValues);
            Assert.Equal(ModConfigParser.KnownKeys.Length, reparsed.SeenKeys.Count);
            foreach (var key in ModConfigParser.KnownKeys)
            {
                Assert.Equal(ModConfigParser.FormatValue(defaults, key), ModConfigParser.FormatValue(reparsed.Values, key));
            }
        }

        [Fact]
        public void 기본값이_아닌_값도_저장_후_왕복한다()
        {
            var parsed = ModConfigParser.ParseLines(new[]
            {
                "AutoPlay=1", "BlockSave=0", "NoteSwayAmplitude=32.5", "NoteSpeedChaosMin=0.75",
                "NoteSpeedChaosMax=2.25", "LogLevel=1", "NoteSpeedChaosPerLane=0"
            });
            var reparsed = ModConfigParser.ParseLines(ModConfigParser.BuildConfigLines(parsed.Values));

            Assert.True(reparsed.Values.AutoPlay);
            Assert.False(reparsed.Values.BlockSave);
            Assert.Equal(32.5f, reparsed.Values.NoteSwayAmplitude);
            Assert.Equal(0.75f, reparsed.Values.NoteSpeedChaosMin);
            Assert.Equal(2.25f, reparsed.Values.NoteSpeedChaosMax);
            Assert.Equal(1, reparsed.Values.LogLevel);
            Assert.False(reparsed.Values.NoteSpeedChaosPerLane);
            Assert.Equal("32.5", ModConfigParser.FormatValue(reparsed.Values, "NoteSwayAmplitude"));
            Assert.Equal("1", ModConfigParser.FormatValue(reparsed.Values, "autoplay"));
        }

        [Fact]
        public void 범위를_벗어난_수치는_조정되고_AdjustedValues로_보고된다()
        {
            var result = ModConfigParser.ParseLines(new[]
            {
                "LogLevel=99",
                "NoteSwayAmplitude=-5",
                "NoteSpeedChaosMin=1.5",
                "NoteSpeedChaosMax=1.0",
                "NoteSwaySpeed=0.5",
            });

            Assert.Contains(("LogLevel", "99", "2"), result.AdjustedValues);
            Assert.Contains(("NoteSwayAmplitude", "-5", "0"), result.AdjustedValues);
            Assert.Contains(("NoteSpeedChaosMax", "1.0", "1.5"), result.AdjustedValues);
            Assert.DoesNotContain(result.AdjustedValues, a => a.Key == "NoteSwaySpeed" || a.Key == "NoteSpeedChaosMin");
            Assert.Empty(result.InvalidValues);
        }

        [Fact]
        public void 옛_이름과_대소문자는_정식_키로_바뀐다()
        {
            Assert.Equal("AutoPlay", ModConfigParser.CanonicalKey("automode"));
            Assert.Equal("LogLevel", ModConfigParser.CanonicalKey("loglevel"));
            Assert.Null(ModConfigParser.CanonicalKey("NoteSwy"));
            Assert.Null(ModConfigParser.CanonicalKey(null));
            Assert.Null(ModConfigParser.FormatValue(new ModConfigParser.ConfigValues(), "AutoMode2"));
            Assert.DoesNotContain("AutoMode", ModConfigParser.KnownKeys);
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
            Assert.False(ValueConversionHelper.TryResolveDifficultyIndex(-1, out _));
            Assert.False(ValueConversionHelper.TryResolveDifficultyIndex(99, out _));
            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType(1.5, typeof(SampleMode), out _));
        }
    }

    public class ValueConversionCultureTests
    {
        private enum Mode { Drum = 1 }

        [Fact]
        public void 문자열_변환은_소수점_콤마_로캘에서도_InvariantCulture를_쓴다()
        {
            var previous = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                // 독일어처럼 소수점이 콤마인 로캘: 1.5.ToString() == "1,5" (예전 동작). 테스트는 게임처럼 Invariant 모드라 "de-DE"를 만들 수 없어 직접 꾸민다.
                var comma = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                System.Globalization.CultureInfo.CurrentCulture = comma;
                Assert.Equal("1,5", 1.5f.ToString());
                Assert.True(ValueConversionHelper.TryConvertValue(1.5f, out string text));
                Assert.Equal("1.5", text);
                Assert.True(ValueConversionHelper.TryAdaptValueForTargetType(-2.25, typeof(string), out object adapted));
                Assert.Equal("-2.25", adapted);
                Assert.Equal("Drum", ValueConversionHelper.ToInvariantString(Mode.Drum));
                Assert.Equal("abc", ValueConversionHelper.ToInvariantString("abc"));
                Assert.Null(ValueConversionHelper.ToInvariantString(null));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previous;
            }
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

            // currentBuildId가 비어 있거나 "?"(미확인)일 때는 TargetBuildID 불일치로 오탐하지 않는다.
            Assert.False(SteamManifestParser.IsUpdatePending(pendingByTarget, string.Empty, out _));
            Assert.False(SteamManifestParser.IsUpdatePending(pendingByTarget, null, out _));
            Assert.False(SteamManifestParser.IsUpdatePending(pendingByTarget, "?", out _));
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

    public class MemberLookupTests
    {
#pragma warning disable CS0649, CS0169, CS0414, IDE0051 // 리플렉션 조회 대상 픽스처
        private class CaseCollision
        {
            public int score;
            public int Score { get; set; }
            public int OnlyLower { get; set; }
            public int Value;
            public int value { get; set; }
            public int this[int index] => index;
            public void Play() { }
            public void play() { }
            public void Play(int speed) { }
            public void Stop() { }
            public void Generic<T>() { }
        }

        private class BaseType
        {
            public int baseField;
            public int Inherited { get; set; }
            public void Reset() { }
        }

        private class Derived : BaseType
        {
            public int inherited { get; set; }
            public int Own { get; set; }
        }
#pragma warning restore CS0649, CS0169, CS0414, IDE0051

        [Fact]
        public void 대소문자만_다른_멤버가_공존해도_예외없이_정확_일치를_고른다()
        {
            // 예전 GetProperty(IgnoreCase)는 이 경우 AmbiguousMatchException을 던졌다.
            Assert.Equal("Score", MemberLookup.FindProperty(typeof(CaseCollision), "Score").Name);
            Assert.Equal("score", MemberLookup.FindField(typeof(CaseCollision), "score").Name);
            Assert.Equal("value", MemberLookup.FindProperty(typeof(CaseCollision), "value").Name);
            Assert.Equal("Play", MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "Play").Name);
            Assert.Equal("play", MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "play").Name);
        }

        [Fact]
        public void 대소문자_무시는_유일할_때만_채택하고_모호하면_null()
        {
            Assert.Equal("OnlyLower", MemberLookup.FindProperty(typeof(CaseCollision), "onlylower").Name);
            Assert.Equal("Stop", MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "STOP").Name);
            Assert.Null(MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "PLAY")); // Play/play 모호
        }

        [Fact]
        public void 인덱서_파라미터_메서드_제네릭_메서드는_제외한다()
        {
            Assert.Null(MemberLookup.FindProperty(typeof(CaseCollision), "Item"));
            Assert.Null(MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "Generic"));
            Assert.Null(MemberLookup.FindParameterlessMethod(typeof(CaseCollision), "Missing"));
        }

        [Fact]
        public void 상속_체인에서는_정확_일치를_대소문자_무시보다_우선한다()
        {
            Assert.Equal(typeof(BaseType), MemberLookup.FindProperty(typeof(Derived), "Inherited").DeclaringType);
            Assert.Equal(typeof(Derived), MemberLookup.FindProperty(typeof(Derived), "inherited").DeclaringType);
            Assert.Equal("baseField", MemberLookup.FindField(typeof(Derived), "BASEFIELD").Name);
            Assert.Equal("Reset", MemberLookup.FindParameterlessMethod(typeof(Derived), "reset").Name);
            Assert.Equal("Own", MemberLookup.FindProperty(typeof(Derived), "own").Name);
        }

        [Fact]
        public void null_입력은_예외없이_null()
        {
            Assert.Null(MemberLookup.FindProperty(null, "Score"));
            Assert.Null(MemberLookup.FindField(typeof(CaseCollision), null));
            Assert.Null(MemberLookup.FindParameterlessMethod(typeof(CaseCollision), string.Empty));
        }

        private enum SampleEnum { None = 0, Hard = 2 }

        [Fact]
        public void TryAdaptValueForTargetType은_유효하지_않은_열거형_문자열을_예외없이_거부한다()
        {
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType("hard", typeof(SampleEnum), out object ok));
            Assert.Equal(SampleEnum.Hard, ok);
            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType("NotAMember", typeof(SampleEnum), out object bad));
            Assert.Null(bad);
        }

        [Fact]
        public void HookArgs_DescribeStrings는_빈배열과_혼합인자를_포맷한다()
        {
            Assert.Equal("(없음)", HookArgs.DescribeStrings(null));
            Assert.Equal("(없음)", HookArgs.DescribeStrings(new object[] { 123, true }));
            Assert.Equal("'a', 'b'", HookArgs.DescribeStrings(new object[] { "a", 42, "b" }));
        }

        [Fact]
        public void HasMethodWithSignature는_상속체인과_파라미터_시그니처를_정확히_검사한다()
        {
            Assert.True(MemberLookup.HasMethodWithSignature(typeof(CaseCollision), "Play", null));
            Assert.True(MemberLookup.HasMethodWithSignature(typeof(CaseCollision), "Play", Type.EmptyTypes));
            Assert.False(MemberLookup.HasMethodWithSignature(typeof(CaseCollision), "Play", new[] { typeof(string) }));
            Assert.True(MemberLookup.HasMethodWithSignature(typeof(Derived), "Reset", Type.EmptyTypes));
            Assert.False(MemberLookup.HasMethodWithSignature(null, "Play", null));
            Assert.False(MemberLookup.HasMethodWithSignature(typeof(Derived), "", null));
        }

        [Fact]
        public void ModConfigParser는_단일_소수점_콤마_실수값을_허용한다()
        {
            var res = ModConfigParser.ParseLines(new[] { "NoteSwaySpeed=0,8", "NoteSwayAmplitude=15,5" });
            Assert.Empty(res.InvalidValues);
            Assert.Equal(0.8f, res.Values.NoteSwaySpeed, 3);
            Assert.Equal(15.5f, res.Values.NoteSwayAmplitude, 3);
        }

        [Fact]
        public void ModConfigParser는_null_줄을_건너뛰고_조정된_수치를_기록한다()
        {
            var res = ModConfigParser.ParseLines(new[] { null, "LogLevel=5", "AutoPlay=1", null });
            Assert.True(res.Values.AutoPlay);
            Assert.Equal(2, res.Values.LogLevel);
            Assert.Equal(new[] { ("LogLevel", "5", "2") }, res.AdjustedValues);
        }

        [Fact]
        public void TryConvertValue_통합변환은_null_Nullable_열거형_부동소수거부를_정확히_처리한다()
        {
            Assert.True(ValueConversionHelper.TryConvertValue<string>(null, out string s));
            Assert.Null(s);
            Assert.True(ValueConversionHelper.TryConvertValue<int?>(null, out int? ni));
            Assert.Null(ni);
            Assert.False(ValueConversionHelper.TryConvertValue<int>(null, out _));

            Assert.True(ValueConversionHelper.TryConvertValue("hard", out SampleEnum eStr));
            Assert.Equal(SampleEnum.Hard, eStr);
            Assert.True(ValueConversionHelper.TryConvertValue(2, out SampleEnum eInt));
            Assert.Equal(SampleEnum.Hard, eInt);
            Assert.False(ValueConversionHelper.TryConvertValue(2.0f, out SampleEnum _));
            Assert.False(ValueConversionHelper.TryConvertValue(2.0d, out SampleEnum _));
            Assert.False(ValueConversionHelper.TryConvertValue(2.0m, out SampleEnum _));
        }

        [Fact]
        public void TryAdaptValueForTargetType_null_타입과_값타입_null을_안전하게_거부한다()
        {
            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType("x", null, out object a));
            Assert.Null(a);
            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType(null, typeof(int), out object b));
            Assert.Null(b);
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType(null, typeof(int?), out object c));
            Assert.Null(c);
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType(null, typeof(string), out object d));
            Assert.Null(d);
        }

        [Fact]
        public void TryConvertValue_와_TryAdaptValueForTargetType_은_불변문화권_문자열을_생성한다()
        {
            Assert.True(ValueConversionHelper.TryConvertValue(1.5d, out string converted));
            Assert.Equal("1.5", converted);
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType(2.25f, typeof(string), out object adapted));
            Assert.Equal("2.25", adapted);
        }

        [Fact]
        public void TryAdaptValueForTargetType_Nullable_열거형_및_정수_변환을_지원한다()
        {
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType("HARD", typeof(SampleEnum?), out object ne));
            Assert.Equal(SampleEnum.Hard, ne);
            Assert.True(ValueConversionHelper.TryAdaptValueForTargetType("42", typeof(int?), out object nInt));
            Assert.Equal(42, nInt);
            Assert.False(ValueConversionHelper.TryAdaptValueForTargetType("invalid", typeof(SampleEnum?), out object bad));
            Assert.Null(bad);
        }
    }
}
