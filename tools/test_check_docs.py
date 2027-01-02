"""tools/check_docs.py 단위 테스트 (게임·네트워크 불필요)."""
import os
import shutil
import tempfile
import unittest

import check_docs as cd


class CheckDocsTests(unittest.TestCase):
    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="check_docs_test_")
        self._write("docs/guide.md", "# 가이드\n\n## 설정 (`config.txt`)\n\n## 설정 (`config.txt`)\n\n### API & Hooks\n")
        self._write("src/Foo.cs", "class Foo {}\n")
        self._write("my file.txt", "x\n")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def _write(self, rel, text):
        path = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fp:
            fp.write(text)

    def _check(self, text, rel="README.md"):
        self._write(rel, text)
        broken, checked = cd.check(self.root, files=[rel])
        return [(b[2], b[3]) for b in broken], checked

    def test_existing_relative_root_and_encoded_links_pass(self):
        broken, checked = self._check(
            "[가이드](docs/guide.md) [루트](/src/Foo.cs) [공백](my%20file.txt) [폴더](docs/) "
            "[줄](src/Foo.cs:1) ![이미지](src/Foo.cs)\n[ref]: docs/guide.md\n")
        self.assertEqual(broken, [])
        self.assertGreaterEqual(checked, 6)

    def test_missing_targets_are_reported(self):
        broken, _ = self._check("[없음](docs/missing.md)\n[ref]: nowhere/x.md\n[`코드 텍스트`](src/Bar.cs)\n")
        self.assertEqual(broken, [("docs/missing.md", "대상 없음"), ("nowhere/x.md", "대상 없음"), ("src/Bar.cs", "대상 없음")])

    def test_external_links_and_code_are_skipped(self):
        broken, checked = self._check(
            "[웹](https://example.com/a.md) [메일](mailto:a@b.c)\n"
            "`[코드](not/real.md)`\n"
            "```\n[펜스](not/real.md)\n```\n")
        self.assertEqual(broken, [])
        self.assertEqual(checked, 0)

    def test_anchors_follow_github_slugs_including_duplicates(self):
        broken, _ = self._check(
            "[a](docs/guide.md#가이드) [b](docs/guide.md#설정-configtxt) [c](docs/guide.md#설정-configtxt-1) "
            "[d](docs/guide.md#api--hooks) [e](docs/guide.md#없는-앵커) [f](docs/guide.md#설정-configtxt-2)\n")
        self.assertEqual(broken, [("docs/guide.md#없는-앵커", "앵커 없음"), ("docs/guide.md#설정-configtxt-2", "앵커 없음")])

    def test_same_document_anchor(self):
        broken, _ = self._check("# 제목 하나\n\n[위로](#제목-하나) [없음](#제목-둘)\n")
        self.assertEqual(broken, [("#제목-둘", "앵커 없음")])

    def test_line_number_link_is_not_treated_as_scheme(self):
        broken, checked = self._check("[줄](Foo.cs:42)\n")
        self.assertEqual(checked, 1)
        self.assertEqual(broken, [("Foo.cs:42", "대상 없음")])

    def test_nested_fence_requires_matching_or_longer_closer(self):
        broken, checked = self._check(
            "````markdown\n"
            "```\n"
            "[안쪽](missing/inner.md)\n"
            "```\n"
            "``` trailing\n"
            "[아직안쪽](missing/still-inner.md)\n"
            "# 펜스안제목\n"
            "````\n"
            "[밖](docs/missing.md)\n"
            "[펜스링크](#펜스안제목)\n")
        self.assertEqual(checked, 2)
        self.assertEqual(broken, [("docs/missing.md", "대상 없음"), ("#펜스안제목", "앵커 없음")])

    def test_tilde_fence_and_backtick_info_string_edge_cases(self):
        broken, checked = self._check(
            "~~~\n"
            "```\n"
            "[물결안](missing/tilde.md)\n"
            "~~~~\n"
            "```text`not-fence [진짜링크](docs/missing.md)\n")
        self.assertEqual(checked, 1)
        self.assertEqual(broken, [("docs/missing.md", "대상 없음")])

    def test_repository_docs_have_no_broken_links(self):
        broken, checked = cd.check()
        self.assertEqual(broken, [], "깨진 문서 링크")
        self.assertGreater(checked, 0)


if __name__ == "__main__":
    unittest.main()
