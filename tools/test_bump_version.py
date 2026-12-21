"""tools/bump_version.py 단위 테스트 (게임·네트워크 불필요)."""
import contextlib
import io
import os
import shutil
import tempfile
import unittest

import bump_version as bv


def _write(root, rel, text, bom=False, crlf=True):
    path = os.path.join(root, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if crlf:
        text = text.replace("\n", "\r\n")
    data = text.encode("utf-8")
    if bom:
        data = b"\xef\xbb\xbf" + data
    with open(path, "wb") as fp:
        fp.write(data)


def _read_bytes(root, rel):
    with open(os.path.join(root, rel), "rb") as fp:
        return fp.read()


class BumpVersionTests(unittest.TestCase):
    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="bump_version_test_")
        _write(self.root, bv.MOD_CS, 'class DeflateMod {\n    public const string Version = "1.1.26";\n}\n', crlf=False)
        _write(self.root, bv.ASM_INFO,
               '[assembly: AssemblyVersion("1.1.26.0")]\n[assembly: AssemblyFileVersion("1.1.26.0")]\n', bom=True)
        _write(self.root, bv.CHANGELOG, "# 변경 이력\n\n소개 문단.\n\n## [1.1.26] - 2026-12-05\n\n- 이전 내용\n")
        _write(self.root, bv.AGENTS, "- 실기 상태: v1.1.5~현행(v1.1.26)은 미실기\n| 감사 이력 | x | v1.1.0~v1.1.26 심층 감사 |\n")
        _write(self.root, bv.DOCS_README, "   - 초기 검증부터 1~25차 심층 감사까지의 이력\n")
        _write(self.root, bv.FOUNDATION, "> 기준 빌드: (v1.1.26 현행)\n")
        _write(self.root, bv.AUDIT_HISTORY, "## 34. 25차 심층 감사 기록 (2026-12-05, v1.1.26)\n\n본문\n")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def test_fixture_is_consistent(self):
        self.assertEqual(bv.check(self.root), [])

    def test_bump_updates_all_locations_and_infers_round(self):
        changed = bv.bump("1.1.27", date="2026-12-06", root=self.root)
        self.assertEqual(len(changed), 6)
        state = bv.read_state(self.root)
        for key in ("DeflateMod.Version", "AssemblyVersion", "AssemblyFileVersion", "CHANGELOG", "AGENTS.md",
                    "AGENTS.md 실기 상태", "CUSTOM_CHART_FOUNDATION.md"):
            self.assertEqual(state[key], "1.1.27", key)
        self.assertEqual(state["round:docs/README.md"], 26)
        changelog = bv.TextFile(self.root, bv.CHANGELOG).text
        self.assertIn("## [1.1.27] - 2026-12-06", changelog)
        self.assertLess(changelog.index("## [1.1.27]"), changelog.index("## [1.1.26]"))

    def test_check_requires_audit_history_record(self):
        bv.bump("1.1.27", date="2026-12-06", root=self.root)
        problems = bv.check(self.root)
        self.assertTrue(any("audit-history.md" in p for p in problems), problems)
        _write(self.root, bv.AUDIT_HISTORY,
               "## 34. 25차 심층 감사 기록 (2026-12-05, v1.1.26)\n\n## 35. 26차 심층 감사 기록 (2026-12-06, v1.1.27)\n")
        self.assertEqual(bv.check(self.root), [])

    def test_preserves_bom_and_line_endings(self):
        bv.bump("1.1.27", date="2026-12-06", root=self.root)
        asm = _read_bytes(self.root, bv.ASM_INFO)
        self.assertTrue(asm.startswith(b"\xef\xbb\xbf"))
        self.assertIn(b'AssemblyFileVersion("1.1.27.0")]\r\n', asm)
        mod = _read_bytes(self.root, bv.MOD_CS)
        self.assertFalse(mod.startswith(b"\xef\xbb\xbf"))
        self.assertNotIn(b"\r\n", mod)
        changelog = _read_bytes(self.root, bv.CHANGELOG)
        self.assertNotIn(b"\n", changelog.replace(b"\r\n", b""))

    def test_rebump_same_version_does_not_duplicate_changelog(self):
        bv.bump("1.1.27", date="2026-12-06", root=self.root)
        self.assertEqual(bv.bump("1.1.27", date="2026-12-06", root=self.root), [])
        self.assertEqual(bv.TextFile(self.root, bv.CHANGELOG).text.count("## [1.1.27]"), 1)

    def test_refuses_downgrade_and_bad_format(self):
        with self.assertRaises(ValueError):
            bv.bump("1.1.25", root=self.root)
        with self.assertRaises(ValueError):
            bv.bump("1.1", root=self.root)
        self.assertEqual(bv.read_state(self.root)["DeflateMod.Version"], "1.1.26")

    def test_minor_change_requires_explicit_round(self):
        with self.assertRaises(ValueError):
            bv.bump("1.2.0", root=self.root)
        bv.bump("1.2.0", date="2026-12-06", audit_round=26, root=self.root)
        self.assertEqual(bv.read_state(self.root)["round:docs/README.md"], 26)

    def test_dry_run_writes_nothing(self):
        before = _read_bytes(self.root, bv.MOD_CS)
        changed = bv.bump("1.1.27", date="2026-12-06", root=self.root, dry_run=True)
        self.assertEqual(len(changed), 6)
        self.assertEqual(_read_bytes(self.root, bv.MOD_CS), before)

    def test_check_detects_stale_agents_current_marker(self):
        """v1.3.0 때처럼 AGENTS.md 실기 상태 줄의 현행(v…)만 남으면 --check가 잡아야 한다."""
        _write(self.root, bv.AGENTS, "- 실기 상태: v1.1.5~현행(v1.1.25)은 미실기\n| 감사 이력 | x | v1.1.0~v1.1.26 심층 감사 |\n")
        problems = bv.check(self.root)
        self.assertEqual(len(problems), 1)
        self.assertIn("AGENTS.md 실기 상태", problems[0])

    def test_check_detects_partial_mismatch(self):
        _write(self.root, bv.FOUNDATION, "> 기준 빌드: (v1.1.25 현행)\n")
        problems = bv.check(self.root)
        self.assertEqual(len(problems), 1)
        self.assertIn("CUSTOM_CHART_FOUNDATION.md", problems[0])

    def test_next_version_rolls_over_minor_at_patch_limit(self):
        self.assertEqual(bv.next_version("1.1.26"), "1.1.27")
        self.assertEqual(bv.next_version("1.1.48"), "1.1.49")
        self.assertEqual(bv.next_version("1.1.49"), "1.2.0")
        self.assertEqual(bv.next_version("1.1.85"), "1.2.0")
        self.assertEqual(bv.next_version("1.2.0"), "1.2.1")
        with self.assertRaises(ValueError):
            bv.next_version("1.2.0", patch_limit=0)

    def test_cli_next_rolls_over_and_increments_round(self):
        _write(self.root, bv.MOD_CS, 'class DeflateMod {\n    public const string Version = "1.1.49";\n}\n', crlf=False)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):  # 테스트 출력에 "갱신: …" 줄이 섞이지 않게
            rc = bv.main(["--next", "--date", "2026-12-16", "--root", self.root])
        self.assertIn("갱신:", out.getvalue())
        self.assertEqual(rc, 0)
        state = bv.read_state(self.root)
        self.assertEqual(state["DeflateMod.Version"], "1.2.0")
        self.assertEqual(state["round:docs/README.md"], 26)

    def test_changelog_template_uses_game_compat_reference(self):
        _write(self.root, bv.GAME_COMPAT,
               'public const string ReferenceGameVersion = "1.2";\n'
               'public const string ReferenceUnityVersion = "2022.3.62f2";\n'
               'public const string ReferenceSteamBuildId = "27472588";\n'
               'public const string ReferenceMelonLoaderVersion = "0.7.3";\n')
        bv.bump("1.1.27", date="2026-12-21", root=self.root)
        changelog = bv.TextFile(self.root, bv.CHANGELOG).text
        self.assertIn("Steam Build `27472588`", changelog)
        self.assertIn("DEFLATE **1.2**", changelog)
        self.assertIn("Unity `2022.3.62f2`", changelog)
        self.assertIn("MelonLoader **0.7.3**", changelog)

    def test_repository_versions_are_consistent(self):
        """실제 저장소: 코드 3곳·CHANGELOG·문서 마커·감사 기록이 모두 같은 버전이어야 한다."""
        self.assertEqual(bv.check(), [])


if __name__ == "__main__":
    unittest.main()
