import json
import os
import sys
import tempfile
import unittest

TOOLS_DIR = os.path.dirname(os.path.abspath(__file__))
if TOOLS_DIR not in sys.path:
    sys.path.insert(0, TOOLS_DIR)

import check_hook_targets as cht  # noqa: E402


class CheckHookTargetsTests(unittest.TestCase):
    def test_normalize_type_name_aliases_modifiers_and_generics(self):
        self.assertEqual(cht.normalize_type_name("ref System.Int32&"), "int")
        self.assertEqual(cht.normalize_type_name("out System.String"), "string")
        self.assertEqual(cht.normalize_type_name("in Boolean"), "bool")
        self.assertEqual(cht.normalize_type_name("params Single"), "float")
        self.assertEqual(cht.normalize_type_name("Game.Outer.Inner"), "Inner")
        self.assertEqual(cht.normalize_type_name("System.Action<string>"), "Action<string>")

    def test_split_params_preserves_nested_generic_commas(self):
        raw = "Dictionary<string, int> map, Action<int, bool> cb, int count = 0"
        self.assertEqual(
            cht.split_params(raw),
            ["Dictionary<string, int> map", "Action<int, bool> cb", "int count = 0"],
        )

    def test_dump_param_types_ignores_defaults_and_extracts_types(self):
        raw = "System.String title, ref System.Int32 count = 1, bool flag = false"
        self.assertEqual(cht.dump_param_types(raw), ["string", "int", "bool"])

    def test_extract_overload_types(self):
        self.assertIsNone(cht.extract_overload_types(None))
        self.assertEqual(
            cht.extract_overload_types("typeof(System.Int32), typeof(Game.TrackInfo)"),
            ["int", "TrackInfo"],
        )

    def test_analyze_hooks_end_to_end_statuses(self):
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)

            with open(os.path.join(dump_dir, "SampleCtrl.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
public class SampleCtrl
{
    public void Play(string songId, int diff) {}
    public void Load(int index) {}
    public void Load(string key) {}
    public void OverloadedNoFilter(int x) {}
    public void OverloadedNoFilter(string y) {}
}
"""
                )

            with open(os.path.join(hooks_dir, "SampleHooks.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
[HarmonyPatch(typeof(SampleCtrl), nameof(SampleCtrl.Play))]
public static class OkHook
{
    public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(SampleCtrl), nameof(SampleCtrl.Play));
    public static bool Prefix(SampleCtrl __instance, object[] __args) => true;
    [HarmonyPostfix]
    public static void After(string songId) {}
}

[HarmonyPatch(typeof(SampleCtrl), "Load", new Type[] { typeof(int) })]
public static class OverloadFilteredOk
{
    public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(SampleCtrl), "Load", typeof(int));
    public static void Prefix(int index) {}
}

[HarmonyPatch(typeof(SampleCtrl), "OverloadedNoFilter")]
public static class AmbiguousHook
{
    public static void Prefix(int x) {}
}

[HarmonyPatch(typeof(SampleCtrl), "DeletedMethod")]
public static class MissingHook
{
    public static void Prefix() {}
}

[HarmonyPatch(typeof(SampleCtrl), "Play")]
public static class BadParamAndGuardHook
{
    public static bool Prepare() => Il2CppReflectionHelper.HasPatchTarget(typeof(SampleCtrl), "WrongName");
    public static void Prefix(string renamedParam) {}
}

[HarmonyPatch(typeof(UnityEngine.Video.VideoPlayer), "Play")]
public static class EngineSkipHook
{
    public static void Prefix() {}
}
"""
                )

            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            self.assertEqual(report["total"], 6)
            self.assertEqual(report["ok"], 2)
            self.assertEqual(report["skip"], 1)
            # AmbiguousHook(OVERLOADED) + MissingHook(MISSING) + BadParamAndGuardHook(GUARD_MISMATCH + PARAM)
            self.assertEqual(report["problems"], 4)

            statuses = [item["status"] for item in report["items"]]
            self.assertEqual(statuses.count("OK"), 2)
            self.assertEqual(statuses.count("SKIP"), 1)
            self.assertEqual(statuses.count("OVERLOADED"), 1)
            self.assertEqual(statuses.count("MISSING"), 1)
            self.assertEqual(statuses.count("GUARD_MISMATCH"), 1)
            self.assertEqual(statuses.count("PARAM"), 1)

    def test_normalize_type_name_nested_generics_and_arrays(self):
        self.assertEqual(
            cht.normalize_type_name("Il2CppSystem.Action<System.Boolean, System.String>"),
            "Action<bool, string>",
        )
        self.assertEqual(
            cht.normalize_type_name("System.Collections.Generic.Dictionary<System.String, Game.TrackInfo>[]"),
            "Dictionary<string, TrackInfo>[]",
        )
        self.assertEqual(cht.normalize_type_name("System.Int32[,]"), "int[,]")

    def test_analyze_hooks_zero_arg_and_generic_overloads(self):
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)

            with open(os.path.join(dump_dir, "OverloadTarget.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
public class OverloadTarget
{
    public void Run() {}
    public void Run(int count) {}
    public void Subscribe(Il2CppSystem.Action<bool, string> cb) {}
    public void Subscribe(int mode) {}
}
"""
                )

            with open(os.path.join(hooks_dir, "OverloadHooks.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
[HarmonyPatch(typeof(OverloadTarget), "Run", Type.EmptyTypes)]
public static class ZeroArgEmptyTypesHook
{
    public static void Prefix() {}
}

[HarmonyPatch(typeof(OverloadTarget), "Run", new Type[] { })]
public static class ZeroArgArrayHook
{
    public static void Prefix() {}
}

[HarmonyPatch(typeof(OverloadTarget), "Subscribe", new Type[] { typeof(Il2CppSystem.Action<System.Boolean, System.String>) })]
public static class GenericOverloadHook
{
    public static void Prefix(Il2CppSystem.Action<bool, string> cb) {}
}
"""
                )

            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            self.assertEqual(report["total"], 3)
            self.assertEqual(report["ok"], 3)
            self.assertEqual(report["problems"], 0)


    def test_param_type_and_result_type_mismatch(self):
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)
            with open(os.path.join(dump_dir, "TypedTarget.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
public class TypedTarget
{
    public void Select(int isSelected) {}
    public bool IsUnlocked(string id) {}
    public void Tick(ref float time) {}
    public System.Boolean Check(Game.Track track) {}
}
"""
                )
            with open(os.path.join(hooks_dir, "TypedHooks.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
[HarmonyPatch(typeof(TypedTarget), "Select")]
public static class WrongTypeHook
{
    public static void Postfix(TypedTarget __instance, bool isSelected) {}
}

[HarmonyPatch(typeof(TypedTarget), "IsUnlocked")]
public static class WrongResultHook
{
    public static bool Prefix(object[] __args, ref int __result) => true;
}

[HarmonyPatch(typeof(TypedTarget), "Tick")]
public static class RefOkHook
{
    public static void Prefix(ref float time) {}
}

[HarmonyPatch(typeof(TypedTarget), "Check")]
public static class ObjectAndResultOkHook
{
    public static void Postfix(object track, ref bool __result) {}
}
"""
                )
            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            statuses = sorted(item["status"] for item in report["items"])
            self.assertEqual(statuses, ["OK", "OK", "PARAM_TYPE", "PARAM_TYPE"])
            self.assertEqual(report["problems"], 2)
            messages = " ".join(item["message"] for item in report["items"] if item["status"] == "PARAM_TYPE")
            self.assertIn("'isSelected' 타입 bool ≠ 대상 타입 int", messages)
            self.assertIn("__result 타입 int ≠ 반환 타입 bool", messages)
            bound = {(entry["where"].split()[0], tuple(entry["params"])) for entry in report["name_bound"]}
            self.assertIn(("TypedTarget.Select", ("isSelected",)), bound)
            self.assertIn(("TypedTarget.Tick", ("time",)), bound)

    def test_args_ambiguous_when_selected_type_repeats(self):
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)
            with open(os.path.join(dump_dir, "BlockCtrl.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
public class BlockCtrl
{
    public void SetSelected(bool isSelected, bool animated = true) {}
    public void Load(string trackId, LaneController lane, int sample) {}
}
"""
                )
            with open(os.path.join(hooks_dir, "BlockHooks.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
[HarmonyPatch(typeof(BlockCtrl), "SetSelected")]
public static class AmbiguousArgsHook
{
    public static void Postfix(BlockCtrl __instance, object[] __args)
    {
        if (!HookArgs.FirstValue(__args, false)) return;
    }
}

[HarmonyPatch(typeof(BlockCtrl), "Load")]
public static class UniqueArgsHook
{
    public static void Postfix(object[] __args)
    {
        var id = HookArgs.First<string>(__args);
        var lane = HookArgs.First<LaneController>(__args);
        int sample = HookArgs.FirstInt(__args, -1);
    }
}
"""
                )
            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            statuses = {item["where"].split()[0]: item["status"] for item in report["items"]}
            self.assertEqual(statuses["BlockCtrl.SetSelected"], "ARGS_AMBIGUOUS")
            self.assertEqual(statuses["BlockCtrl.Load"], "OK")
            self.assertEqual(report["problems"], 1)
            self.assertEqual(report["name_bound"], [])

    def test_args_selected_types_and_literal_inference(self):
        body = (
            "HookArgs.First<Il2CppSystem.String>(__args); HookArgs.FirstValue(__args, true); "
            "HookArgs.FirstValue(__args, 0f); HookArgs.FirstInt(__args, -1); HookArgs.FirstValue<double>(__args, x); "
            "HookArgs.DescribeStrings(__args)"
        )
        self.assertEqual(cht.args_selected_types(body), ["bool", "double", "float", "int", "string"])
        self.assertEqual(cht.literal_type("1.5"), "double")
        self.assertIsNone(cht.literal_type("someVariable"))
        self.assertEqual(cht.return_type_of("public static System.Collections.Generic.List<int> Get(int a)", "Get"), "List<int>")

    def test_unparsed_patch_attributes_are_counted_as_problems(self):
        # 예전에는 PATCH_RE에 안 맞는 형식이 총 개수에서 조용히 빠져 "문제 0건"으로 보였다.
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)
            with open(os.path.join(dump_dir, "SampleCtrl.cs"), "w", encoding="utf-8") as f:
                f.write("public class SampleCtrl\n{\n    public void Play(string songId) {}\n}\n")
            with open(os.path.join(hooks_dir, "MixedHooks.cs"), "w", encoding="utf-8") as f:
                f.write(
                    """
[HarmonyPatch(typeof(SampleCtrl), nameof(SampleCtrl.Play))]
public static class ParsedHook
{
    public static void Prefix() {}
}

[HarmonyPatch(typeof(SampleCtrl), nameof(SampleCtrl.Volume), MethodType.Getter)]
public static class GetterHook
{
    public static void Postfix() {}
}

[HarmonyPatch]
public static class TargetMethodHook
{
    static System.Reflection.MethodBase TargetMethod() => null;
}
"""
                )
            self.assertEqual([(f, n) for f, n, _ in cht.find_unparsed_patches(hooks_dir)],
                             [("MixedHooks.cs", 8), ("MixedHooks.cs", 14)])
            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            self.assertEqual(report["total"], 3)
            self.assertEqual(report["ok"], 1)
            self.assertEqual(report["problems"], 2)
            unparsed = [item for item in report["items"] if item["status"] == "UNPARSED"]
            self.assertEqual([item["where"] for item in unparsed], ["MixedHooks.cs:8", "MixedHooks.cs:14"])
            self.assertIn("MethodType.Getter", unparsed[0]["message"])

    def test_dump_freshness_detects_stale_dump(self):
        with tempfile.TemporaryDirectory() as tmp:
            hooks_dir = os.path.join(tmp, "Hooks")
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(hooks_dir)
            os.makedirs(dump_dir)
            source = os.path.join(tmp, "Assembly-CSharp.dll")
            with open(source, "wb") as f:
                f.write(b"v1 interop")
            info_path = os.path.join(dump_dir, cht.DUMP_INFO_NAME)

            # 기록 없음(예전 덤퍼) → 안내만, 문제 아님
            self.assertEqual(cht.dump_freshness(dump_dir)["status"], "UNKNOWN")
            self.assertEqual(cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)["problems"], 0)

            def write_info(src, sha):
                # SignatureDumper는 BOM 없는 UTF-8로 쓰지만 BOM이 붙어도 읽혀야 한다
                with open(info_path, "w", encoding="utf-8-sig") as f:
                    json.dump({"source": src, "sourceSha256": sha, "dumpedAtUtc": "2026-12-17T00:00:00Z"}, f)

            write_info(source, cht.file_sha256(source).upper())
            fresh = cht.dump_freshness(dump_dir)
            self.assertEqual(fresh["status"], "FRESH")
            self.assertEqual(fresh["source"], source)

            with open(source, "wb") as f:
                f.write(b"v2 interop after game update")
            self.assertEqual(cht.dump_freshness(dump_dir)["status"], "STALE")
            report = cht.analyze_hooks(hooks_dir=hooks_dir, dump_dir=dump_dir)
            self.assertEqual(report["problems"], 1)
            self.assertEqual(report["dump"]["status"], "STALE")

            write_info(os.path.join(tmp, "other-pc", "Assembly-CSharp.dll"), "00")
            self.assertEqual(cht.dump_freshness(dump_dir)["status"], "UNKNOWN")

            with open(info_path, "w", encoding="utf-8") as f:
                f.write("{ broken")
            self.assertEqual(cht.dump_freshness(dump_dir)["status"], "UNKNOWN")

    def test_dump_info_name_matches_signature_dumper(self):
        writers = os.path.join(cht.ROOT, "SignatureDumper", "SignatureDumper.Writers.cs")
        with open(writers, encoding="utf-8-sig") as f:
            text = f.read()
        self.assertIn(f'DumpInfoFileName = "{cht.DUMP_INFO_NAME}"', text)
        for key in ('\\"source\\"', '\\"sourceSha256\\"'):
            self.assertIn(key, text, "체커가 읽는 키를 SignatureDumper가 써야 함")

    def test_return_type_of_does_not_corrupt_substring_in_return_type(self):
        self.assertEqual(cht.return_type_of("public Player Play(int mode)", "Play"), "Player")
        self.assertEqual(cht.return_type_of("private static StartInfo Start()", "Start"), "StartInfo")
        self.assertEqual(cht.return_type_of("public virtual System.Boolean IsReady()", "IsReady"), "bool")

    def test_dump_freshness_handles_oserror_while_hashing(self):
        from unittest import mock

        with tempfile.TemporaryDirectory() as tmp:
            dump_dir = os.path.join(tmp, "Decompiled")
            os.makedirs(dump_dir)
            source = os.path.join(tmp, "Assembly-CSharp.dll")
            with open(source, "wb") as f:
                f.write(b"locked")
            with open(os.path.join(dump_dir, cht.DUMP_INFO_NAME), "w", encoding="utf-8") as f:
                json.dump({"source": source, "sourceSha256": "abc"}, f)
            with mock.patch.object(cht, "file_sha256", side_effect=PermissionError("locked")):
                result = cht.dump_freshness(dump_dir)
            self.assertEqual(result["status"], "UNKNOWN")
            self.assertIn("읽지 못해", result["message"])


if __name__ == "__main__":
    unittest.main()
