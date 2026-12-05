#!/usr/bin/env python3
"""
훅 대상 시그니처 대조 (docs/handover/update-playbook.md 3단계).

게임 업데이트 후 SignatureDumper로 Decompiled/를 다시 만든 뒤 실행하면, 게임을 켜기 전에
"어떤 훅이 깨질지"를 알려줍니다. Hooks/*.cs의 [HarmonyPatch(typeof(T), nameof(T.M) | "M")]마다:

  MISSING        대상 메서드가 덤프에 없음(삭제·개명·오버로드 불일치) → SafePatcher/HarmonyGuard가 건너뛰거나 실패 처리
  OVERLOADED     같은 이름 메서드가 여럿 → Harmony 모호성 예외. [HarmonyPatch]에 인자 타입 배열을 지정해야 함
  PARAM          Prefix/Postfix가 '이름'으로 받는 파라미터가 대상 시그니처에 없음 → 패치 단계 예외
                 (object[] __args로 받는 훅은 이름에 의존하지 않으므로 검사하지 않음, docs/handover/rationale-and-design.md)
  GUARD_MISMATCH Prepare()의 HasPatchTarget(...) 대상이 [HarmonyPatch] 대상과 불일치
  SKIP           대상 타입이 덤프에 없음(Unity 엔진 타입 등) — 정보용

사용:  python tools/check_hook_targets.py            (저장소 루트에서, Decompiled/ 필요)
       python tools/check_hook_targets.py --verbose  (정상 훅의 대상 시그니처도 출력)
       python tools/check_hook_targets.py --json     (구조화된 JSON 리포트 출력)
종료 코드: 문제(MISSING/OVERLOADED/PARAM/GUARD_MISMATCH)가 있으면 1, Decompiled/ 없음이면 2.
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HOOKS_DIR = os.path.join(ROOT, "DEFLATE custom chart", "Hooks")
DUMP_DIR = os.path.join(ROOT, "Decompiled")

PATCH_RE = re.compile(
    r'\[HarmonyPatch\(typeof\(([\w.]+)\),\s*(?:nameof\([\w.]+\.(\w+)\)|"(\w+)")(?:\s*,\s*(?:new(?:\s+Type)?\[\]\s*\{([^}]*)\}|(Type\.EmptyTypes)))?\s*\)\]'
)
HOOK_METHOD_RE = re.compile(
    r'(?:\[(HarmonyPrefix|HarmonyPostfix|HarmonyFinalizer)\]\s*)?(?:public|private|internal)\s+static\s+\w+\s+(\w+)\s*\(([^)]*)\)'
)
GUARD_RE = re.compile(
    r'HasPatchTarget\(\s*typeof\(([\w.]+)\),\s*(?:nameof\([\w.]+\.(\w+)\)|"(\w+)")(?:\s*,[^)]*)?\)'
)
TYPEOF_RE = re.compile(r'typeof\(\s*([^)]+?)\s*\)')
# Harmony가 이름과 무관하게 채우는 특수 파라미터
SPECIAL_PARAM = re.compile(r'^(__\w+|___\w+)$')

TYPE_ALIASES = {
    "Int32": "int",
    "UInt32": "uint",
    "Int64": "long",
    "UInt64": "ulong",
    "Int16": "short",
    "UInt16": "ushort",
    "Byte": "byte",
    "SByte": "sbyte",
    "Single": "float",
    "Double": "double",
    "Decimal": "decimal",
    "Boolean": "bool",
    "Char": "char",
    "String": "string",
    "Object": "object",
}


def normalize_type_name(type_expr):
    t = type_expr.strip()
    for prefix in ("ref ", "out ", "in ", "params "):
        if t.startswith(prefix):
            t = t[len(prefix):].strip()
    t = t.rstrip("&").strip()
    array_suffix = ""
    while t.endswith("]"):
        lb = t.rfind("[")
        if lb < 0:
            break
        array_suffix = t[lb:] + array_suffix
        t = t[:lb].strip()
    if "<" in t and t.endswith(">"):
        lt = t.find("<")
        head = t[:lt].strip().split(".")[-1]
        inner = t[lt + 1:-1]
        args = ", ".join(normalize_type_name(arg) for arg in split_params(inner))
        return f"{TYPE_ALIASES.get(head, head)}<{args}>{array_suffix}"
    if "." in t:
        t = t.split(".")[-1]
    return TYPE_ALIASES.get(t, t) + array_suffix


def extract_overload_types(raw):
    if raw is None:
        return None
    types = [normalize_type_name(m.group(1)) for m in TYPEOF_RE.finditer(raw)]
    return types


def split_params(param_list):
    params = []
    cur = []
    depth = 0
    for ch in param_list:
        if ch in "<([":
            depth += 1
        elif ch in ">)]" and depth > 0:
            depth -= 1
        elif ch == "," and depth == 0:
            item = "".join(cur).strip()
            if item:
                params.append(item)
            cur = []
            continue
        cur.append(ch)
    tail = "".join(cur).strip()
    if tail:
        params.append(tail)
    return params


def dump_param_types(param_list):
    types = []
    for p in split_params(param_list):
        p_no_def = p.split("=")[0].strip()
        parts = p_no_def.rsplit(None, 1)
        if len(parts) == 2:
            types.append(normalize_type_name(parts[0]))
        elif parts:
            types.append(normalize_type_name(parts[0]))
    return types


def index_dump(dump_dir=DUMP_DIR):
    """타입 이름(중첩이면 바깥+안쪽 모두) → 덤프 파일 경로 목록."""
    index = {}
    for dirpath, _, files in os.walk(dump_dir):
        for f in files:
            if not f.endswith(".cs"):
                continue
            stem = f[:-3]
            for name in {stem, stem.split("+")[-1]}:
                index.setdefault(name, []).append(os.path.join(dirpath, f))
    return index


def method_decls(path, method):
    with open(path, encoding="utf-8", errors="replace") as fp:
        text = fp.read()
    pat = re.compile(r'^\s*(?:public|private|protected|internal)[^;{=]*?\s' + re.escape(method) + r'\s*\(([^)]*)\)', re.M)
    return [m.group(0).strip() for m in pat.finditer(text)], [m.group(1) for m in pat.finditer(text)]


def param_names(param_list):
    names = []
    for p in split_params(param_list):
        p = p.split("=")[0].strip()
        if not p:
            continue
        names.append(p.split()[-1])
    return names


def parse_hooks(hooks_dir=HOOKS_DIR):
    """(파일, 대상 타입, 대상 메서드, 오버로드 타입 목록|None, [(Prefix|Postfix, [파라미터 이름])], [(가드 타입, 가드 메서드)]) 목록."""
    hooks = []
    for f in sorted(os.listdir(hooks_dir)):
        if not f.endswith(".cs"):
            continue
        with open(os.path.join(hooks_dir, f), encoding="utf-8") as fp:
            text = fp.read()
        matches = list(PATCH_RE.finditer(text))
        for i, m in enumerate(matches):
            end = matches[i + 1].start() if i + 1 < len(matches) else len(text)
            body = text[m.end():end]
            methods = []
            for hm in HOOK_METHOD_RE.finditer(body):
                attr_kind, m_name, m_params = hm.group(1), hm.group(2), hm.group(3)
                if attr_kind:
                    kind = attr_kind.replace("Harmony", "")
                elif m_name in ("Prefix", "Postfix", "Finalizer"):
                    kind = m_name
                else:
                    continue
                methods.append((kind, param_names(m_params)))
            guards = [(gm.group(1), gm.group(2) or gm.group(3)) for gm in GUARD_RE.finditer(body)]
            overload_types = [] if m.group(5) is not None else extract_overload_types(m.group(4))
            hooks.append((f, m.group(1), m.group(2) or m.group(3), overload_types, methods, guards))
    return hooks


def analyze_hooks(hooks_dir=HOOKS_DIR, dump_dir=DUMP_DIR):
    dump = index_dump(dump_dir)
    hooks = parse_hooks(hooks_dir)
    problems = 0
    ok_count = 0
    skip_count = 0
    items = []

    for f, typ, method, overload_types, hook_methods, guards in hooks:
        where = f"{typ}.{method}  ({f})"
        hook_problem = False
        for g_type, g_method in guards:
            if g_type != typ or g_method != method:
                items.append({
                    "status": "GUARD_MISMATCH",
                    "file": f,
                    "type": typ,
                    "method": method,
                    "where": where,
                    "message": f"Prepare()의 HasPatchTarget({g_type}.{g_method})가 [HarmonyPatch] 대상과 불일치",
                    "decls": [],
                })
                problems += 1
                hook_problem = True

        files = dump.get(typ) or dump.get(typ.split(".")[-1])
        if not files:
            items.append({
                "status": "SKIP",
                "file": f,
                "type": typ,
                "method": method,
                "where": where,
                "message": "덤프에 타입 없음",
                "decls": [],
            })
            skip_count += 1
            continue

        decls, params = [], []
        for path in files:
            d, p = method_decls(path, method)
            decls += d
            params += p

        if overload_types is not None and decls:
            filtered_decls, filtered_params = [], []
            for d, p in zip(decls, params):
                if dump_param_types(p) == overload_types:
                    filtered_decls.append(d)
                    filtered_params.append(p)
            decls, params = filtered_decls, filtered_params

        if not decls:
            items.append({
                "status": "MISSING",
                "file": f,
                "type": typ,
                "method": method,
                "where": where,
                "message": "대상 메서드가 덤프에 없음",
                "decls": [],
            })
            problems += 1
            continue
        if len(decls) > 1:
            items.append({
                "status": "OVERLOADED",
                "file": f,
                "type": typ,
                "method": method,
                "where": where,
                "message": f"{len(decls)}개 오버로드 발견",
                "decls": list(decls),
            })
            problems += 1
            hook_problem = True

        available = set()
        for p in params:
            available.update(param_names(p))
        for kind, names in hook_methods:
            if "__args" in names:
                continue  # 타입 바인딩(HookArgs)이라 이름 변경에 영향 없음
            for n in names:
                if SPECIAL_PARAM.match(n) or n in available:
                    continue
                items.append({
                    "status": "PARAM",
                    "file": f,
                    "type": typ,
                    "method": method,
                    "where": where,
                    "message": f"{kind}의 '{n}'이 대상 시그니처에 없음: {decls[0]}",
                    "decls": list(decls),
                })
                problems += 1
                hook_problem = True

        if not hook_problem:
            ok_count += 1
            items.append({
                "status": "OK",
                "file": f,
                "type": typ,
                "method": method,
                "where": where,
                "message": decls[0] if len(decls) == 1 else "",
                "decls": list(decls),
            })

    return {
        "total": len(hooks),
        "ok": ok_count,
        "skip": skip_count,
        "problems": problems,
        "items": items,
    }


def main(argv=None):
    args = sys.argv[1:] if argv is None else argv
    verbose = "--verbose" in args
    as_json = "--json" in args
    if not os.path.isdir(DUMP_DIR):
        if as_json:
            print(json.dumps({"error": "missing_dump_dir", "dump_dir": DUMP_DIR}, ensure_ascii=False, indent=2))
        else:
            print(f"Decompiled/ 폴더가 없습니다: {DUMP_DIR}\n먼저 `dotnet run --project SignatureDumper -c Release --framework net8.0`로 덤프하세요.")
        return 2

    report = analyze_hooks(HOOKS_DIR, DUMP_DIR)
    if as_json:
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 1 if report["problems"] else 0

    for item in report["items"]:
        status = item["status"]
        where = item["where"]
        if status == "GUARD_MISMATCH":
            print(f"GUARD_MISMATCH {where} — {item['message']}")
        elif status == "SKIP":
            print(f"SKIP       {where} — {item['message']}")
        elif status == "MISSING":
            print(f"MISSING    {where}")
        elif status == "OVERLOADED":
            print(f"OVERLOADED {where} — {len(item['decls'])}개")
            for d in item["decls"]:
                print(f"             {d}")
        elif status == "PARAM":
            print(f"PARAM      {where} — {item['message']}")
        elif status == "OK" and verbose and len(item["decls"]) == 1:
            print(f"OK         {where}: {item['decls'][0]}")

    problems = report["problems"]
    print(f"\n총 {report['total']}개 훅 (OK {report['ok']} / SKIP {report['skip']} / 문제 {problems}건)"
          + (" — docs/handover/update-playbook.md(단일 지점 수정)로 대응하세요." if problems else " — 모든 훅 대상이 덤프와 일치"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
