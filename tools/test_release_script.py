"""tools/release.ps1 정적 검사 (게임·네트워크·PowerShell 불필요).

release.ps1은 게임이 설치된 PC에서만 돌고 CI에서는 실행할 수 없어, 되돌릴 수 없는 단계(태그 푸시·릴리스 생성)의
안전장치가 리팩터링 중 빠지거나 순서가 뒤바뀌어도 다음 릴리스 때에야 드러난다. 핵심 순서만 텍스트로 고정한다.
"""
import os
import re
import unittest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RELEASE_PS1 = os.path.join(ROOT, "tools", "release.ps1")


def read_script(path=RELEASE_PS1):
    with open(path, encoding="utf-8-sig") as fp:
        return fp.read()


def code_lines(text):
    """주석(`#` 줄·`<# … #>` 블록)을 뺀 (줄 번호, 내용) 목록."""
    result = []
    in_block = False
    for lineno, line in enumerate(text.splitlines(), start=1):
        stripped = line.strip()
        if in_block:
            if "#>" in stripped:
                in_block = False
            continue
        if stripped.startswith("<#"):
            in_block = "#>" not in stripped
            continue
        if not stripped or stripped.startswith("#"):
            continue
        result.append((lineno, stripped))
    return result


def first_line(lines, pattern):
    regex = re.compile(pattern)
    for lineno, line in lines:
        if regex.search(line):
            return lineno
    return None


class ReleaseScriptTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.lines = code_lines(read_script())

    def line(self, pattern):
        lineno = first_line(self.lines, pattern)
        self.assertIsNotNone(lineno, f"release.ps1에 `{pattern}` 단계가 없음")
        return lineno

    def test_code_lines_skips_comments(self):
        text = "<#\nfoo\n#>\n# 주석\n$a = 1\n  # 들여쓴 주석\n$b = 2\n<# 한 줄 #>\n$c = 3\n"
        self.assertEqual([line for _, line in code_lines(text)], ["$a = 1", "$b = 2", "$c = 3"])

    def test_preflight_checks_run_before_tag_push(self):
        tag_create = self.line(r"git tag -a ")
        tag_push = self.line(r"git push origin \$tag")
        release_create = self.line(r"gh release create ")
        self.assertLess(tag_create, tag_push)
        self.assertLess(tag_push, release_create)
        for pattern in (r"gh auth status", r"git ls-remote --tags origin", r"gh release view \$tag",
                        r"git tag --list \$tag", r"git status --porcelain", r"rev-parse origin/main"):
            self.assertLess(self.line(pattern), tag_create, f"`{pattern}`는 태그 생성 전에 있어야 함")

    def test_quality_gates_run_before_build_and_publish(self):
        build = self.line(r"\$buildArgs = @\(\"build\"")
        for pattern in (r"bump_version\.py.*--check", r"dotnet test", r"unittest discover", r"check_docs\.py",
                        r"check_hook_targets\.py"):
            self.assertLess(self.line(pattern), build, f"`{pattern}`는 모드 빌드 전에 있어야 함")
        self.assertIn("-warnaserror", " ".join(line for _, line in self.lines if "$buildArgs = @(" in line))

    def test_native_stderr_is_unwrapped(self):
        # PS 5.1에서 stderr 빈 줄이 "System.Management.Automation.RemoteException"으로 찍히던 방식 재발 방지
        self.assertIsNone(first_line(self.lines, r'ForEach-Object \{ "\$_" \}'))
        self.assertIsNotNone(first_line(self.lines, r"function ConvertTo-OutputLine"))

    def test_release_attaches_dll_only(self):
        release = [line for _, line in self.lines if line.startswith("Invoke-Native \"gh release create\"")]
        self.assertEqual(len(release), 1)
        self.assertIn("$distDll", release[0])
        self.assertNotRegex(release[0], r"\.zip")

    def test_release_notes_are_written_without_bom(self):
        # PS 5.1 Set-Content -Encoding utf8은 BOM을 붙여 릴리스 본문이 U+FEFF로 시작했다(v1.3.0).
        self.assertIsNone(first_line(self.lines, r"(Set-Content|Out-File|Add-Content)\b.*\$notesFile"))
        write = self.line(r"WriteAllText\(\$notesFile")
        self.assertIn("UTF8Encoding($false)", dict(self.lines)[write])
        self.assertLess(write, self.line(r"gh release create "))

    def test_local_mirror_push_follows_release_and_is_non_fatal(self):
        release_create = self.line(r"gh release create ")
        push_local = self.line(r"git push local main \$tag")
        self.assertGreater(push_local, release_create, "백업 미러 푸시는 게시가 끝난 뒤")
        self.assertLess(self.line(r'\(git remote\) -contains "local"'), push_local, "remote 'local'이 없는 PC에서는 건너뜀")
        push_line = dict(self.lines)[push_local]
        self.assertFalse(push_line.startswith("Invoke-Native"), "미러 푸시 실패로 게시 결과를 실패 처리하면 안 됨")


if __name__ == "__main__":
    unittest.main()
