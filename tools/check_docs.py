"""Markdown 문서의 상대 링크 검사 (게임·네트워크 불필요, 표준 라이브러리만 사용).

문서를 `docs/handover/`로 나누고 옮기는 동안(v1.1.2x) 상대 링크가 여러 번 깨졌고, 매번 사람이 눈으로 찾아 고쳤다.
저장소의 모든 `*.md`에서 `[텍스트](대상)`·`[id]: 대상` 링크를 모아, 대상 파일/폴더가 실제로 있는지 확인한다.

usage:
  python tools/check_docs.py            # 깨진 링크가 있으면 목록을 출력하고 종료코드 1

규칙:
  - `http(s)://`, `mailto:` 등 스킴이 있는 링크는 건너뛴다(네트워크 불필요).
  - `?쿼리`는 뗀다. `#앵커`는 대상이 Markdown이면 제목에서 만든 GitHub 앵커(소문자화 → 글자·숫자·`_`·`-`·공백 외 제거
    → 공백을 `-`로, 중복은 `-1`, `-2`…)와 대조한다. 같은 문서 안 앵커(`#...`만 있는 링크)도 같은 규칙으로 본다.
  - `/`로 시작하면 저장소 루트 기준, 그 밖에는 문서 파일 위치 기준. `%20` 등은 디코딩한다.
  - 펜스 코드 블록(```)과 인라인 코드(`...`) 안의 링크 모양 문자열은 무시한다.
  - `.gitignore` 대상 폴더(`Decompiled/`, `dist/`, `bin/`, `obj/` 등)의 문서는 검사하지 않는다.
"""
import argparse
import os
import re
import subprocess
import sys
from urllib.parse import unquote

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

SKIP_DIRS = {".git", ".vs", "bin", "obj", "dist", "Decompiled", "DecompiledKoreo", "node_modules", "__pycache__", "TestResults"}

INLINE_LINK_RE = re.compile(r"!?\[(?:[^\[\]]|\[[^\[\]]*\])*\]\(\s*<?([^)\s>]+)>?(?:\s+\"[^\"]*\")?\s*\)")
REFERENCE_DEF_RE = re.compile(r"^\s{0,3}\[[^\]]+\]:\s*<?(\S+?)>?(?:\s+.*)?$")
# 스킴 링크만 건너뛴다. `Foo.cs:42`(줄 번호)를 스킴으로 오인하지 않도록 `://` 또는 알려진 스킴만 본다.
SCHEME_RE = re.compile(r"^(?:[A-Za-z][A-Za-z0-9+.-]*://|mailto:|tel:|data:)", re.IGNORECASE)
FENCE_RE = re.compile(r"^\s{0,3}(`{3,}|~{3,})(.*)$")
INLINE_CODE_RE = re.compile(r"(`+)(.+?)\1")
LINE_SUFFIX_RE = re.compile(r":\d+(?:-\d+)?$")
HEADING_RE = re.compile(r"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$")
HEADING_LINK_RE = re.compile(r"!?\[([^\]]*)\]\([^)]*\)")
SLUG_DROP_RE = re.compile(r"[^\w\- ]")


def list_markdown_files(root=ROOT):
    """저장소의 Markdown 파일 상대 경로 목록 (git이 있으면 추적 파일만)."""
    try:
        out = subprocess.run(["git", "ls-files", "-z", "--", "*.md"], cwd=root, capture_output=True, check=True)
        files = [p for p in out.stdout.decode("utf-8").split("\0") if p and os.path.isfile(os.path.join(root, p))]
        if files:
            return sorted(files)
    except (OSError, subprocess.CalledProcessError):
        pass
    found = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in SKIP_DIRS]
        for name in filenames:
            if name.lower().endswith(".md"):
                found.append(os.path.relpath(os.path.join(dirpath, name), root).replace(os.sep, "/"))
    return sorted(found)


class _FenceTracker:
    """CommonMark 펜스 코드 블록 상태 추적기 (여는 길이 이상의 같은 문자로만 닫힘)."""

    def __init__(self):
        self._char = None
        self._length = 0

    def consume(self, line):
        """이 줄이 코드 펜스 경계이거나 펜스 내부이면 True를 돌려준다."""
        m = FENCE_RE.match(line)
        if m:
            marker, rest = m.group(1), m.group(2)
            if self._char is None:
                # 백틱 펜스의 info string에는 백틱이 올 수 없다(인라인 코드 줄 오인 방지).
                if marker[0] != "`" or "`" not in rest:
                    self._char, self._length = marker[0], len(marker)
                    return True
            elif marker[0] == self._char and len(marker) >= self._length and not rest.strip():
                self._char, self._length = None, 0
                return True
        return self._char is not None


def iter_links(text):
    """(줄 번호, 링크 대상)을 돌려준다. 코드 블록·인라인 코드는 건너뛴다."""
    fence = _FenceTracker()
    for lineno, line in enumerate(text.splitlines(), start=1):
        if fence.consume(line):
            continue
        stripped = INLINE_CODE_RE.sub("", line)
        for m in INLINE_LINK_RE.finditer(stripped):
            yield lineno, m.group(1)
        ref = REFERENCE_DEF_RE.match(stripped)
        if ref:
            yield lineno, ref.group(1)


def github_slug(heading_text):
    """GitHub가 제목에 붙이는 앵커 id (한글 등 유니코드 글자는 그대로 둔다)."""
    text = HEADING_LINK_RE.sub(lambda m: m.group(1), heading_text)
    return SLUG_DROP_RE.sub("", text.strip().lower()).replace(" ", "-")


def heading_anchors(text):
    """문서의 모든 제목 앵커 집합 (중복 제목은 -1, -2 접미사)."""
    anchors = set()
    counts = {}
    fence = _FenceTracker()
    for line in text.splitlines():
        if fence.consume(line):
            continue
        m = HEADING_RE.match(line)
        if not m:
            continue
        slug = github_slug(m.group(2))
        n = counts.get(slug, 0)
        counts[slug] = n + 1
        anchors.add(slug if n == 0 else f"{slug}-{n}")
    return anchors


def split_target(target):
    """링크 대상을 (경로, 앵커)로 나눈다. 쿼리는 버린다."""
    path, _, anchor = target.partition("#")
    return unquote(path.split("?", 1)[0]), unquote(anchor)


def resolve_target(doc_rel, target, root=ROOT):
    """검사할 로컬 경로를 돌려준다. 같은 문서 앵커면 문서 자신, 검사 대상이 아니면 None."""
    if not target or SCHEME_RE.match(target):
        return None
    path, _ = split_target(target)
    if not path:
        return os.path.normpath(os.path.join(root, doc_rel)) if target.startswith("#") else None
    if path.startswith("/"):
        base = root
        path = path.lstrip("/")
    else:
        base = os.path.join(root, os.path.dirname(doc_rel))
    return os.path.normpath(os.path.join(base, path))


def target_exists(full_path):
    if os.path.exists(full_path):
        return True
    # `Foo.cs:42`처럼 줄 번호가 붙은 링크
    trimmed = LINE_SUFFIX_RE.sub("", full_path)
    return trimmed != full_path and os.path.exists(trimmed)


def _anchors_of(path, cache):
    if path not in cache:
        try:
            with open(path, encoding="utf-8-sig") as fp:
                cache[path] = heading_anchors(fp.read())
        except OSError:
            cache[path] = set()
    return cache[path]


def check(root=ROOT, files=None):
    """(깨진 링크 목록 [(문서, 줄, 대상, 이유)], 검사한 링크 수)."""
    broken = []
    checked = 0
    anchor_cache = {}
    for rel in files if files is not None else list_markdown_files(root):
        full = os.path.join(root, rel)
        if not os.path.isfile(full):
            continue
        with open(full, encoding="utf-8-sig") as fp:
            text = fp.read()
        for lineno, target in iter_links(text):
            resolved = resolve_target(rel, target, root)
            if resolved is None:
                continue
            checked += 1
            doc = rel.replace(os.sep, "/")
            if not target_exists(resolved):
                broken.append((doc, lineno, target, "대상 없음"))
                continue
            _, anchor = split_target(target)
            if anchor and resolved.lower().endswith(".md") and os.path.isfile(resolved):
                if anchor.lower() not in _anchors_of(resolved, anchor_cache):
                    broken.append((doc, lineno, target, "앵커 없음"))
    return broken, checked


def main(argv=None):
    parser = argparse.ArgumentParser(description="Markdown 상대 링크 검사")
    parser.add_argument("--root", default=ROOT, help=argparse.SUPPRESS)
    args = parser.parse_args(argv)

    broken, checked = check(args.root)
    if broken:
        print(f"깨진 문서 링크 {len(broken)}개 (검사 {checked}개):")
        for rel, lineno, target, reason in broken:
            print(f"  {rel}:{lineno}: {target} ({reason})")
        return 1
    print(f"문서 링크 {checked}개 모두 유효")
    return 0


if __name__ == "__main__":
    sys.exit(main())
