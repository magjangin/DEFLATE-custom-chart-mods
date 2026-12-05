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


if __name__ == "__main__":
    unittest.main()
