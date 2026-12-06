"""GitHub Actions 워크플로 정적 검사 (게임·네트워크 불필요).

v1.1.19~v1.1.26 동안 `uses: setup-dotnet@v4`(소유자 `actions/` 누락)로 워크플로 파일 자체가 무효가 되어
CI가 잡(job) 하나 없이 0초 만에 실패했는데, 아무도 알아채지 못했다. 로컬 `unittest`로 같은 실수를 막는다.
"""
import os
import re
import unittest

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORKFLOW_DIR = os.path.join(ROOT, ".github", "workflows")

# owner/repo[/path]@ref  또는  ./로컬-액션  또는  docker://이미지
USES_VALUE_RE = re.compile(r"^(?:[\w.-]+/[\w.-]+(?:/[\w./-]+)?@[\w.-]+|\./[\w./-]+|docker://\S+)$")
USES_LINE_RE = re.compile(r"^\s*-?\s*uses:\s*(\S+)\s*$")


def iter_uses(text):
    """워크플로 텍스트에서 (줄 번호, uses 값)을 순서대로 돌려준다."""
    for lineno, line in enumerate(text.splitlines(), start=1):
        m = USES_LINE_RE.match(line)
        if m:
            yield lineno, m.group(1).strip("'\"")


def invalid_uses(text):
    return [(lineno, value) for lineno, value in iter_uses(text) if not USES_VALUE_RE.match(value)]


class WorkflowUsesTests(unittest.TestCase):
    def test_invalid_uses_detects_missing_owner(self):
        text = "steps:\n  - uses: actions/checkout@v4\n  - uses: setup-dotnet@v4\n"
        self.assertEqual(invalid_uses(text), [(3, "setup-dotnet@v4")])

    def test_valid_forms_pass(self):
        text = (
            "steps:\n"
            "  - uses: actions/setup-dotnet@v4\n"
            "  - uses: 'actions/setup-python@v5'\n"
            "  - uses: github/codeql-action/init@v3\n"
            "  - uses: ./.github/actions/local\n"
            "  - uses: docker://alpine:3.20\n"
        )
        self.assertEqual(invalid_uses(text), [])

    def test_repository_workflows_are_valid(self):
        self.assertTrue(os.path.isdir(WORKFLOW_DIR), WORKFLOW_DIR)
        checked = 0
        for name in sorted(os.listdir(WORKFLOW_DIR)):
            if not name.endswith((".yml", ".yaml")):
                continue
            with open(os.path.join(WORKFLOW_DIR, name), encoding="utf-8") as fp:
                text = fp.read()
            bad = invalid_uses(text)
            self.assertEqual(bad, [], f"{name}: 잘못된 uses 값 {bad} (owner/repo@ref 형식이어야 함)")
            checked += len(list(iter_uses(text)))
        self.assertGreater(checked, 0, "검사한 uses 줄이 없습니다")


if __name__ == "__main__":
    unittest.main()
