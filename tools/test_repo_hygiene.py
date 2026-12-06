"""저장소 텍스트 파일 위생 검사 (게임·네트워크 불필요).

셸 이스케이프 실수로 `tools\\bump_version.py`의 `\\b`가 백스페이스(U+0008)로 바뀌어 스크립트 경로·정규식이
조용히 깨진 일이 있었다(v1.1.27·v1.1.33 작업 중, 둘 다 커밋 전에 발견). 눈에 보이지 않는 제어 문자가
추적 파일에 들어가면 이 테스트가 실패한다.
"""
import os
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


if __name__ == "__main__":
    unittest.main()
