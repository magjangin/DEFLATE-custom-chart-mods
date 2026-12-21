"""릴리즈 버전 일괄 갱신 · 정합성 검사 (게임·네트워크 불필요, 표준 라이브러리만 사용).

릴리즈마다 손으로 고치던 버전 표기(3곳)와 문서 현행 마커(4곳)를 한 번에 바꾸고, 어긋나면 알려 준다.
v1.1.0~v1.1.26 동안 이 위치들을 매번 수동으로 맞췄고, 하나라도 빠지면 `release.ps1`이 늦게(테스트·빌드 후) 실패하거나
문서만 옛 버전으로 남았다.

사용법:
  python tools/bump_version.py 1.2.0 --round 85             # 6곳 갱신 + CHANGELOG 최상단에 빈 섹션 추가
  python tools/bump_version.py --next                       # 다음 버전 자동 계산(패치 50 이상 시 마이너+1, 0으로 롤오버)
  python tools/bump_version.py --check                      # 모든 위치가 같은 버전인지 검사 (불일치 시 종료코드 1)

갱신 위치:
  - `DEFLATE custom chart/Core/DeflateMod.cs`         `const string Version = "x.y.z"`
  - `DEFLATE custom chart/Properties/AssemblyInfo.cs` `AssemblyVersion`/`AssemblyFileVersion("x.y.z.0")`
  - `CHANGELOG.md`                                    최상단 `## [x.y.z] - 날짜` (없으면 템플릿 삽입, 본문은 사람이 쓴다)
  - `AGENTS.md`                                       감사 이력 행 `v1.1.0~vx.y.z` + 실기 확인 상태 줄 `현행(vx.y.z)`
  - `docs/README.md`                                  `1~N차 심층 감사`
  - `docs/CUSTOM_CHART_FOUNDATION.md`                 `vx.y.z 현행`
검사(`--check`)는 위 위치 + `docs/handover/audit-history.md` 마지막 `## N. M차 심층 감사 기록 (…, vx.y.z)`까지 대조한다
(감사 기록 본문 작성 누락을 릴리즈 전에 잡기 위함).

파일 인코딩(BOM 유무)과 줄바꿈(CRLF/LF)은 원본 그대로 보존한다.
"""
import argparse
import datetime
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

VERSION_RE = re.compile(r"^\d+\.\d+\.\d+$")
PATCH_ROLLOVER_LIMIT = 50

MOD_CS = os.path.join("DEFLATE custom chart", "Core", "DeflateMod.cs")
ASM_INFO = os.path.join("DEFLATE custom chart", "Properties", "AssemblyInfo.cs")
CHANGELOG = "CHANGELOG.md"
AGENTS = "AGENTS.md"
DOCS_README = os.path.join("docs", "README.md")
FOUNDATION = os.path.join("docs", "CUSTOM_CHART_FOUNDATION.md")
GAME_COMPAT = os.path.join("DEFLATE custom chart", "Core", "GameCompat.cs")
AUDIT_HISTORY = os.path.join("docs", "handover", "audit-history.md")

MOD_VERSION_RE = re.compile(r'(const string Version = ")(\d+\.\d+\.\d+)(")')
ASM_VERSION_RE = re.compile(r'(Assembly(?:File)?Version\(")(\d+\.\d+\.\d+)(\.\d+"\))')
CHANGELOG_TOP_RE = re.compile(r"^## \[(\d+\.\d+\.\d+)\]", re.MULTILINE)
AGENTS_RANGE_RE = re.compile(r"(v\d+\.\d+\.\d+~v)(\d+\.\d+\.\d+)")
# 실기 확인 상태 줄의 "v1.1.5~현행(vx.y.z)". v1.3.0 때 이 마커만 갱신 대상에서 빠져 v1.2.19로 남았다(풀코스 1회차에서 발견).
AGENTS_CURRENT_RE = re.compile(r"(현행\(v)(\d+\.\d+\.\d+)(\))")
DOCS_ROUND_RE = re.compile(r"(1~)(\d+)(차 심층 감사)")
FOUNDATION_RE = re.compile(r"(v)(\d+\.\d+\.\d+)( 현행)")
AUDIT_SECTION_RE = re.compile(r"^## \d+\. (\d+)차 심층 감사 기록 \([^)]*?v(\d+\.\d+\.\d+)\)", re.MULTILINE)

COMPAT_CONST_RE = re.compile(r'public const string Reference(GameVersion|UnityVersion|SteamBuildId|MelonLoaderVersion) = "([^"]+)";')

CHANGELOG_TEMPLATE = (
    "## [{version}] - {date}{nl}{nl}"
    "기준 게임 빌드는 그대로입니다: DEFLATE **{game_version}** (Steam Build `{build_id}`), Unity `{unity_version}`, MelonLoader **{melon_version}**.{nl}{nl}"
    "### (주제를 적어 주세요){nl}"
    "- (변경 사항){nl}{nl}"
    "### 테스트 & 품질{nl}"
    "- (테스트 결과){nl}{nl}"
)


def read_reference_env(root=ROOT):
    """Core/GameCompat.cs에서 기준 게임/엔진/빌드/로더 버전을 읽는다(없으면 안내 자리표시자)."""
    defaults = {
        "GameVersion": "?",
        "UnityVersion": "?",
        "SteamBuildId": "?",
        "MelonLoaderVersion": "?",
    }
    path = os.path.join(root, GAME_COMPAT)
    if not os.path.isfile(path):
        return defaults
    text = TextFile(root, GAME_COMPAT).text
    for key, value in COMPAT_CONST_RE.findall(text):
        defaults[key] = value
    return defaults


class TextFile:
    """BOM·줄바꿈을 보존하며 읽고 쓰는 텍스트 파일."""

    def __init__(self, root, rel):
        self.path = os.path.join(root, rel)
        self.rel = rel.replace(os.sep, "/")
        with open(self.path, "rb") as fp:
            raw = fp.read()
        self.bom = raw.startswith(b"\xef\xbb\xbf")
        self.text = raw.decode("utf-8-sig")
        self.original = self.text
        self.newline = "\r\n" if "\r\n" in self.text else "\n"

    @property
    def changed(self):
        return self.text != self.original

    def save(self):
        data = self.text.encode("utf-8")
        if self.bom:
            data = b"\xef\xbb\xbf" + data
        with open(self.path, "wb") as fp:
            fp.write(data)


def parse_version(value):
    if not VERSION_RE.match(value or ""):
        raise ValueError(f"버전 형식은 x.y.z 이어야 합니다: {value!r}")
    return tuple(int(part) for part in value.split("."))


def next_version(current_version, patch_limit=PATCH_ROLLOVER_LIMIT):
    """다음 릴리즈 버전을 계산한다. 패치 번호가 patch_limit(50)에 도달/초과하면 마이너 버전을 올린다."""
    if patch_limit < 1:
        raise ValueError(f"patch_limit는 1 이상이어야 합니다: {patch_limit}")
    major, minor, patch = parse_version(current_version)
    if patch + 1 >= patch_limit:
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def read_state(root=ROOT):
    """현재 저장소의 버전 표기를 위치별로 읽는다. 찾지 못한 위치는 None."""

    def first(rel, regex, group=2):
        m = regex.search(TextFile(root, rel).text)
        return m.group(group) if m else None

    asm_text = TextFile(root, ASM_INFO).text
    asm_versions = [m.group(2) for m in ASM_VERSION_RE.finditer(asm_text)]
    changelog = CHANGELOG_TOP_RE.search(TextFile(root, CHANGELOG).text)
    round_text = first(DOCS_README, DOCS_ROUND_RE)
    audit_sections = AUDIT_SECTION_RE.findall(TextFile(root, AUDIT_HISTORY).text)
    last_audit = audit_sections[-1] if audit_sections else (None, None)
    return {
        "DeflateMod.Version": first(MOD_CS, MOD_VERSION_RE),
        "AssemblyVersion": asm_versions[0] if len(asm_versions) > 0 else None,
        "AssemblyFileVersion": asm_versions[1] if len(asm_versions) > 1 else None,
        "CHANGELOG": changelog.group(1) if changelog else None,
        "AGENTS.md": first(AGENTS, AGENTS_RANGE_RE),
        "AGENTS.md 실기 상태": first(AGENTS, AGENTS_CURRENT_RE),
        "CUSTOM_CHART_FOUNDATION.md": first(FOUNDATION, FOUNDATION_RE),
        "audit-history.md": last_audit[1],
        "round:docs/README.md": int(round_text) if round_text else None,
        "round:audit-history.md": int(last_audit[0]) if last_audit[0] else None,
    }


def check(root=ROOT):
    """불일치 목록을 돌려준다(빈 리스트면 정상)."""
    state = read_state(root)
    problems = [f"{where}: 버전 표기를 찾지 못했습니다" for where, value in state.items() if value is None]
    reference = state["DeflateMod.Version"]
    for where, value in state.items():
        if where.startswith("round:") or value is None or reference is None:
            continue
        if value != reference:
            problems.append(f"{where}: {value} (DeflateMod.Version={reference})")
    docs_round, audit_round = state["round:docs/README.md"], state["round:audit-history.md"]
    if docs_round is not None and audit_round is not None and docs_round != audit_round:
        problems.append(f"docs/README.md 감사 차수 1~{docs_round}차 ≠ audit-history.md 마지막 기록 {audit_round}차")
    return problems


def _sub_exact(file, regex, repl, expected):
    new_text, count = regex.subn(repl, file.text)
    if count != expected:
        raise RuntimeError(f"{file.rel}: 치환 대상 {expected}곳을 기대했지만 {count}곳을 찾았습니다 ({regex.pattern})")
    file.text = new_text


def bump(version, date=None, audit_round=None, root=ROOT, dry_run=False):
    """버전을 갱신하고 바뀐 파일의 상대 경로 목록을 돌려준다."""
    new = parse_version(version)
    date = date or datetime.date.today().isoformat()
    datetime.date.fromisoformat(date)  # 형식 검증

    mod = TextFile(root, MOD_CS)
    current_match = MOD_VERSION_RE.search(mod.text)
    if not current_match:
        raise RuntimeError(f"{mod.rel}: 현재 버전을 찾지 못했습니다")
    current = parse_version(current_match.group(2))
    if new < current:
        raise ValueError(f"버전을 낮출 수 없습니다: {current_match.group(2)} → {version}")

    docs = TextFile(root, DOCS_README)
    if audit_round is None:
        round_match = DOCS_ROUND_RE.search(docs.text)
        if not round_match:
            raise RuntimeError(f"{docs.rel}: 감사 차수(1~N차)를 찾지 못했습니다")
        if new[:2] != current[:2]:
            raise ValueError("major/minor가 바뀌면 감사 차수를 추정할 수 없습니다: --round를 지정하세요")
        audit_round = int(round_match.group(2)) + (new[2] - current[2])
    if audit_round < 1:
        raise ValueError(f"감사 차수는 1 이상이어야 합니다: {audit_round}")

    asm = TextFile(root, ASM_INFO)
    changelog = TextFile(root, CHANGELOG)
    agents = TextFile(root, AGENTS)
    foundation = TextFile(root, FOUNDATION)

    _sub_exact(mod, MOD_VERSION_RE, lambda m: m.group(1) + version + m.group(3), 1)
    _sub_exact(asm, ASM_VERSION_RE, lambda m: m.group(1) + version + m.group(3), 2)
    _sub_exact(agents, AGENTS_RANGE_RE, lambda m: m.group(1) + version, 1)
    _sub_exact(agents, AGENTS_CURRENT_RE, lambda m: m.group(1) + version + m.group(3), 1)
    _sub_exact(docs, DOCS_ROUND_RE, lambda m: m.group(1) + str(audit_round) + m.group(3), 1)
    _sub_exact(foundation, FOUNDATION_RE, lambda m: m.group(1) + version + m.group(3), 1)

    top = CHANGELOG_TOP_RE.search(changelog.text)
    if top is None:
        raise RuntimeError(f"{changelog.rel}: '## [x.y.z]' 섹션을 찾지 못했습니다")
    if top.group(1) != version:
        env = read_reference_env(root)
        template = CHANGELOG_TEMPLATE.format(
            version=version,
            date=date,
            nl=changelog.newline,
            game_version=env["GameVersion"],
            build_id=env["SteamBuildId"],
            unity_version=env["UnityVersion"],
            melon_version=env["MelonLoaderVersion"],
        )
        changelog.text = changelog.text[: top.start()] + template + changelog.text[top.start():]

    changed = [f for f in (mod, asm, changelog, agents, docs, foundation) if f.changed]
    if not dry_run:
        for f in changed:
            f.save()
    return [f.rel for f in changed]


def main(argv=None):
    parser = argparse.ArgumentParser(description="DEFLATE 모드 릴리즈 버전 일괄 갱신·검사")
    parser.add_argument("version", nargs="?", help="새 버전 (x.y.z)")
    parser.add_argument("--next", action="store_true", dest="auto_next",
                        help=f"현재 버전에서 다음 버전 자동 계산 (패치 {PATCH_ROLLOVER_LIMIT} 이상 시 마이너+1, 감사 차수 +1)")
    parser.add_argument("--date", help="CHANGELOG 날짜 (기본: 오늘, YYYY-MM-DD)")
    parser.add_argument("--round", type=int, dest="audit_round", help="심층 감사 차수 (기본: 패치 번호 차이만큼 증가)")
    parser.add_argument("--check", action="store_true", help="모든 위치의 버전이 일치하는지 검사만 한다")
    parser.add_argument("--dry-run", action="store_true", help="바뀔 파일만 출력하고 쓰지 않는다")
    parser.add_argument("--root", default=ROOT, help=argparse.SUPPRESS)
    args = parser.parse_args(argv)

    if args.check:
        problems = check(args.root)
        if problems:
            print("버전 불일치:")
            for problem in problems:
                print(f"  - {problem}")
            return 1
        print(f"버전 일치: {read_state(args.root)['DeflateMod.Version']} (코드·CHANGELOG·문서 마커·감사 기록)")
        return 0

    target_version = args.version
    audit_round = args.audit_round
    if args.auto_next:
        if target_version:
            parser.error("버전 인자와 --next는 함께 사용할 수 없습니다")
        state = read_state(args.root)
        cur = state["DeflateMod.Version"]
        if not cur:
            print("오류: 현재 버전을 찾지 못했습니다", file=sys.stderr)
            return 2
        target_version = next_version(cur)
        if audit_round is None and state["round:docs/README.md"] is not None:
            audit_round = state["round:docs/README.md"] + 1

    if not target_version:
        parser.error("새 버전을 지정하거나 --next / --check를 사용하세요")
    try:
        changed = bump(target_version, args.date, audit_round, args.root, args.dry_run)
    except (ValueError, RuntimeError) as exc:
        print(f"오류: {exc}", file=sys.stderr)
        return 2
    prefix = "(dry-run) " if args.dry_run else ""
    for rel in changed:
        print(f"{prefix}갱신: {rel}")
    print(f"{prefix}다음 단계: CHANGELOG 본문과 docs/handover/audit-history.md 감사 기록을 작성한 뒤 --check로 확인하세요.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
