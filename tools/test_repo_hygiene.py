"""저장소 텍스트 파일 위생 검사 (게임·네트워크 불필요).

셸 이스케이프 실수로 `tools\\bump_version.py`의 `\\b`가 백스페이스(U+0008)로 바뀌어 스크립트 경로·정규식이
조용히 깨진 일이 있었다(v1.1.27·v1.1.33 작업 중, 둘 다 커밋 전에 발견). 눈에 보이지 않는 제어 문자가
추적 파일에 들어가면 이 테스트가 실패한다.

v1.1.36: CRLF 파일에 LF 기준 치환을 하다 `\r\r\n`(짝 없는 CR)이 생긴 일(v1.1.34 작업 중)과, BOM 없는 UTF-8 `.ps1`을
Windows PowerShell 5.1이 ANSI(CP949)로 읽어 한글 문자열·주석이 깨지는 문제도 함께 검사한다.
"""
import os
import re
import subprocess
import unittest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEXT_EXTENSIONS = (".cs", ".py", ".ps1", ".md", ".yml", ".yaml", ".csproj", ".props", ".targets", ".json", ".txt", ".gitignore", ".gitattributes", ".sln")
ALLOWED_CONTROL = {"\t", "\n", "\r"}


def tracked_text_files(root=ROOT):
    try:
        out = subprocess.run(["git", "ls-files", "-z"], cwd=root, capture_output=True, check=True)
    except (OSError, subprocess.CalledProcessError):
        return []
    files = [p for p in out.stdout.decode("utf-8").split("\0") if p]
    return [p for p in files if p.lower().endswith(TEXT_EXTENSIONS) or os.path.basename(p) in TEXT_EXTENSIONS]


def control_characters(text):
    """(줄, 열, 코드포인트) 목록: 탭·개행 외의 C0 제어 문자와 DEL."""
    found = []
    for lineno, line in enumerate(text.splitlines(), start=1):
        for col, ch in enumerate(line, start=1):
            if (ord(ch) < 0x20 and ch not in ALLOWED_CONTROL) or ord(ch) == 0x7F:
                found.append((lineno, col, f"U+{ord(ch):04X}"))
    return found


def stray_carriage_returns(text):
    """LF가 뒤따르지 않는 CR의 줄 번호 목록 (`splitlines`는 단독 CR도 줄 끝으로 봐서 위 검사로는 안 잡힌다)."""
    found = []
    lineno = 1
    for i, ch in enumerate(text):
        if ch == "\r" and (i + 1 >= len(text) or text[i + 1] != "\n"):
            found.append(lineno)
        elif ch == "\n":
            lineno += 1
    return found


def needs_bom(rel, data):
    """Windows PowerShell 5.1은 BOM 없는 스크립트를 시스템 ANSI 코드 페이지로 읽는다 — ASCII 밖 글자가 있으면 BOM 필수."""
    if not rel.lower().endswith(".ps1"):
        return False
    if data.startswith(b"\xef\xbb\xbf"):
        return False
    return any(b >= 0x80 for b in data)


class RepoHygieneTests(unittest.TestCase):
    def test_control_character_detection(self):
        self.assertEqual(control_characters("a\tb\r\nc"), [])
        self.assertEqual(control_characters("tools\x08ump\nok\x1b"), [(1, 6, "U+0008"), (2, 3, "U+001B")])

    def test_tracked_text_files_have_no_control_characters(self):
        files = tracked_text_files()
        if not files:
            self.skipTest("git ls-files를 쓸 수 없음")
        problems = []
        for rel in files:
            path = os.path.join(ROOT, rel)
            if not os.path.isfile(path):
                continue
            with open(path, "rb") as fp:
                text = fp.read().decode("utf-8", errors="replace")
            for lineno, col, code in control_characters(text):
                problems.append(f"{rel}:{lineno}:{col} {code}")
        self.assertEqual(problems, [], "보이지 않는 제어 문자")

    def test_stray_carriage_return_detection(self):
        self.assertEqual(stray_carriage_returns("a\r\nb\nc"), [])
        self.assertEqual(stray_carriage_returns("a\r\r\nb\rc\r"), [1, 2, 2])

    def test_tracked_text_files_have_no_stray_carriage_returns(self):
        files = tracked_text_files()
        if not files:
            self.skipTest("git ls-files를 쓸 수 없음")
        problems = []
        for rel in files:
            path = os.path.join(ROOT, rel)
            if not os.path.isfile(path):
                continue
            with open(path, "rb") as fp:
                text = fp.read().decode("utf-8", errors="replace")
            problems.extend(f"{rel}:{lineno}" for lineno in stray_carriage_returns(text))
        self.assertEqual(problems, [], "짝 없는 CR(\\r) — 줄바꿈 치환 실수")

    def test_bom_rule(self):
        self.assertTrue(needs_bom("tools/x.ps1", "한글".encode("utf-8")))
        self.assertFalse(needs_bom("tools/x.ps1", b"\xef\xbb\xbf" + "한글".encode("utf-8")))
        self.assertFalse(needs_bom("tools/x.ps1", b"ascii only"))
        self.assertFalse(needs_bom("tools/x.py", "한글".encode("utf-8")))

    def test_powershell_scripts_with_non_ascii_have_bom(self):
        files = tracked_text_files()
        if not files:
            self.skipTest("git ls-files를 쓸 수 없음")
        problems = []
        for rel in files:
            path = os.path.join(ROOT, rel)
            if not os.path.isfile(path):
                continue
            with open(path, "rb") as fp:
                if needs_bom(rel, fp.read()):
                    problems.append(rel)
        self.assertEqual(problems, [], "BOM 없는 비 ASCII .ps1 — PowerShell 5.1에서 한글이 깨짐")


class InvariantGlobalizationTests(unittest.TestCase):
    """MelonLoader의 .NET은 Invariant 모드라 string.Normalize가 조용히 아무 일도 하지 않는다(v1.1.83, dead-ends.md 24번)."""

    NORMALIZE_CALL = re.compile(r"\.(?:Normalize|IsNormalized)\s*\(")

    def test_call_detection(self):
        self.assertTrue(self.NORMALIZE_CALL.search("line.Normalize(NormalizationForm.FormKC)"))
        self.assertIsNone(self.NORMALIZE_CALL.search('/// <see cref="string.Normalize"/>'))

    def test_mod_sources_do_not_call_string_normalize(self):
        checked, bad = 0, []
        for rel in tracked_text_files():
            if not (rel.startswith("DEFLATE custom chart/") and rel.endswith(".cs")):
                continue
            checked += 1
            with open(os.path.join(ROOT, rel), encoding="utf-8-sig") as fp:
                for lineno, line in enumerate(fp, start=1):
                    if not line.lstrip().startswith("//") and self.NORMALIZE_CALL.search(line):
                        bad.append(f"{rel}:{lineno}")
        self.assertGreater(checked, 0, "검사한 모드 소스가 없습니다")
        self.assertEqual(bad, [], "게임 안에서는 동작하지 않습니다. TextNormalizer를 쓰세요")

    def test_test_project_runs_in_invariant_mode(self):
        path = os.path.join(ROOT, "tests", "DEFLATE.CustomChart.Tests", "DEFLATE.CustomChart.Tests.csproj")
        with open(path, encoding="utf-8-sig") as fp:
            self.assertIn("<InvariantGlobalization>true</InvariantGlobalization>", fp.read())


if __name__ == "__main__":
    unittest.main()
