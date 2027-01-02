#!/usr/bin/env python3
"""
훅 대상 시그니처 대조 (docs/handover/update-playbook.md 3단계).

게임 업데이트 후 SignatureDumper로 Decompiled/를 다시 만든 뒤 실행하면, 게임을 켜기 전에
"어떤 훅이 깨질지"를 알려줍니다. Hooks/*.cs의 [HarmonyPatch(typeof(T), nameof(T.M) | "M")]마다:

  MISSING        대상 메서드가 덤프에 없음(삭제·개명·오버로드 불일치) → SafePatcher/HarmonyGuard가 건너뛰거나 실패 처리
  OVERLOADED     같은 이름 메서드가 여럿 → Harmony 모호성 예외. [HarmonyPatch]에 인자 타입 배열을 지정해야 함
  PARAM          Prefix/Postfix가 '이름'으로 받는 파라미터가 대상 시그니처에 없음 → 패치 단계 예외
                 (object[] __args로 받는 훅은 이름에 의존하지 않으므로 검사하지 않음, docs/handover/rationale-and-design.md)
  PARAM_TYPE     이름은 맞지만 타입이 다름(예: bool → int), 또는 __result 타입이 반환 타입과 다름
                 → Harmony가 잘못된 IL을 만들거나 값이 깨짐 (object로 받는 파라미터는 호환으로 본다)
  ARGS_AMBIGUOUS object[] __args에서 타입으로 고르는 인자(HookArgs.First<T>/FirstInt/FirstValue)의 타입이
                 대상 시그니처에 둘 이상 있음 → 첫 번째가 골라져 순서에 의존(이름 바인딩을 쓸 것)
  GUARD_MISMATCH Prepare()의 HasPatchTarget(...) 대상이 [HarmonyPatch] 대상과 불일치
  UNPARSED       위 형식으로 읽지 못한 [HarmonyPatch …] 특성(MethodType 지정, 맨 [HarmonyPatch]+TargetMethod 등)
                 → 대조에서 조용히 빠지지 않도록 문제로 센다. 형식을 맞추거나 PATCH_RE를 넓힐 것
  STALE_DUMP     Decompiled/dump-info.json에 적힌 덤프 원본(Il2CppAssemblies/Assembly-CSharp.dll)의 SHA256이
                 지금 파일과 다름 → 게임·MelonLoader 업데이트 뒤 재덤프를 잊은 낡은 덤프와 대조한 것(결과를 믿을 수 없음)
  SKIP           대상 타입이 덤프에 없음(Unity 엔진 타입 등) — 정보용

사용:  python tools/check_hook_targets.py            (저장소 루트에서, Decompiled/ 필요)
       python tools/check_hook_targets.py --verbose  (정상 훅의 대상 시그니처 + 이름 바인딩 훅 목록도 출력)
       python tools/check_hook_targets.py --json     (구조화된 JSON 리포트 출력)
종료 코드: 문제(MISSING/OVERLOADED/PARAM/PARAM_TYPE/ARGS_AMBIGUOUS/GUARD_MISMATCH/UNPARSED/STALE_DUMP)가 있으면 1,
          Decompiled/ 없음이면 2. dump-info.json이 없는 예전 덤프는 신선도를 알 수 없다는 안내만 출력한다.
"""
import hashlib
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
HOOKS_DIR = os.path.join(ROOT, "DEFLATE custom chart", "Hooks")
DUMP_DIR = os.path.join(ROOT, "Decompiled")
# SignatureDumper가 덤프 폴더에 남기는 원본 기록 (SignatureDumper.Writers.cs WriteDumpInfo)
DUMP_INFO_NAME = "dump-info.json"

PATCH_RE = re.compile(
    r'\[HarmonyPatch\(typeof\(([\w.]+)\),\s*(?:nameof\([\w.]+\.(\w+)\)|"(\w+)")(?:\s*,\s*(?:new(?:\s+Type)?\[\]\s*\{([^}]*)\}|(Type\.EmptyTypes)))?\s*\)\]'
)
# PATCH_RE가 못 읽는 형식까지 포함한 모든 [HarmonyPatch(…)] / [HarmonyPatch] 특성 시작 위치
ANY_PATCH_ATTR_RE = re.compile(r'\[HarmonyPatch\s*[(\]]')
HOOK_METHOD_RE = re.compile(
    r'(?:\[(HarmonyPrefix|HarmonyPostfix|HarmonyFinalizer)\]\s*)?(?:public|private|internal)\s+static\s+\w+\s+(\w+)\s*\(([^)]*)\)'
)
GUARD_RE = re.compile(
    r'HasPatchTarget\(\s*typeof\(([\w.]+)\),\s*(?:nameof\([\w.]+\.(\w+)\)|"(\w+)")(?:\s*,[^)]*)?\)'
)
TYPEOF_RE = re.compile(r'typeof\(\s*([^)]+?)\s*\)')
# 훅 본문에서 __args를 타입으로 고르는 호출: First<T>(__args) / FirstInt(__args, …) / FirstValue[<T>](__args, 기본값)
ARGS_FIRST_RE = re.compile(r'HookArgs\.First<\s*([\w.<>, ]+?)\s*>\(\s*__args\s*\)')
ARGS_FIRST_INT_RE = re.compile(r'HookArgs\.FirstInt\(\s*__args\b')
ARGS_FIRST_VALUE_RE = re.compile(r'HookArgs\.FirstValue(?:<\s*(\w+)\s*>)?\(\s*__args\s*,\s*([^),]+)\)')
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


def param_types_by_name(param_list):
    """파라미터 이름 → 정규화된 타입 (ref/out/in/params와 기본값은 뗀다)."""
    result = {}
    for p in split_params(param_list):
        p = p.split("=")[0].strip()
        parts = p.rsplit(None, 1)
        if len(parts) == 2:
            result[parts[1]] = normalize_type_name(parts[0])
    return result


def return_type_of(decl, method):
    """덤프 선언 문자열에서 반환 타입(정규화)을 꺼낸다. 못 찾으면 None."""
    head = decl.split("(", 1)[0].strip()
    head = re.sub(r"(?:<[^>]*>)?\s*$", "", head)
    head = re.sub(r"\b" + re.escape(method) + r"\s*$", "", head)
    tokens = head.split()
    modifiers = {"public", "private", "protected", "internal", "static", "virtual", "override",
                 "abstract", "sealed", "extern", "unsafe", "new", "async", "readonly"}
    candidates = [tok for tok in tokens if tok not in modifiers]
    return normalize_type_name(candidates[-1]) if candidates else None


def literal_type(literal):
    """FirstValue(__args, 기본값)의 기본값 리터럴로 값 타입을 추정한다."""
    lit = literal.strip()
    if lit in ("true", "false"):
        return "bool"
    if re.fullmatch(r'-?\d+(\.\d*)?[fF]', lit):
        return "float"
    if re.fullmatch(r'-?\d+\.\d*([dD])?', lit) or re.fullmatch(r'-?\d+[dD]', lit):
        return "double"
    if re.fullmatch(r'-?\d+', lit) or lit.startswith("int."):
        return "int"
    if lit.startswith("float."):
        return "float"
    return None


def args_selected_types(body):
    """훅 클래스 본문에서 __args로 타입 선택하는 인자 타입 목록(정규화)."""
    types = [normalize_type_name(m.group(1)) for m in ARGS_FIRST_RE.finditer(body)]
    types += ["int"] * len(ARGS_FIRST_INT_RE.findall(body))
    for m in ARGS_FIRST_VALUE_RE.finditer(body):
        inferred = normalize_type_name(m.group(1)) if m.group(1) else literal_type(m.group(2))
        if inferred:
            types.append(inferred)
    return sorted(set(types))


def types_compatible(hook_type, target_type):
    """훅 파라미터 타입이 대상 타입을 받을 수 있는지(정규화 이름 비교, object는 무엇이든 받음)."""
    if hook_type is None or target_type is None:
        return True
    return hook_type == target_type or hook_type == "object"


def parse_hooks(hooks_dir=HOOKS_DIR):
    """(파일, 대상 타입, 대상 메서드, 오버로드 타입 목록|None, [(Prefix|Postfix, [파라미터 이름], {이름: 타입})], [(가드 타입, 가드 메서드)]) 목록."""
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
                methods.append((kind, param_names(m_params), param_types_by_name(m_params)))
            guards = [(gm.group(1), gm.group(2) or gm.group(3)) for gm in GUARD_RE.finditer(body)]
            overload_types = [] if m.group(5) is not None else extract_overload_types(m.group(4))
            hooks.append((f, m.group(1), m.group(2) or m.group(3), overload_types, methods, guards, args_selected_types(body)))
    return hooks


def find_unparsed_patches(hooks_dir=HOOKS_DIR):
    """PATCH_RE로 읽지 못한 [HarmonyPatch …] 특성 목록 [(파일, 줄 번호, 줄 내용)].

    parse_hooks는 PATCH_RE에 맞는 특성만 보므로, 다른 형식으로 쓴 훅은 예전에는 총 개수에서 조용히 빠졌다.
    """
    found = []
    for f in sorted(os.listdir(hooks_dir)):
        if not f.endswith(".cs"):
            continue
        with open(os.path.join(hooks_dir, f), encoding="utf-8") as fp:
            text = fp.read()
        parsed = {m.start() for m in PATCH_RE.finditer(text)}
        for m in ANY_PATCH_ATTR_RE.finditer(text):
            if m.start() in parsed:
                continue
            lineno = text.count("\n", 0, m.start()) + 1
            line_end = text.find("\n", m.start())
            found.append((f, lineno, text[m.start():line_end if line_end >= 0 else len(text)].strip()))
    return found


def file_sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as fp:
        for chunk in iter(lambda: fp.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def dump_freshness(dump_dir=DUMP_DIR):
    """덤프가 지금 게임 어셈블리로 만든 것인지: {"status": FRESH|STALE|UNKNOWN, "message", "source"}.

    STALE만 문제로 센다. 기록이 없거나(예전 덤퍼 산출물) 원본이 이 PC에 없으면 UNKNOWN(안내만).
    """
    path = os.path.join(dump_dir, DUMP_INFO_NAME)
    if not os.path.isfile(path):
        return {"status": "UNKNOWN", "source": None,
                "message": f"{DUMP_INFO_NAME} 없음(예전 덤퍼 산출물) — 덤프가 지금 게임과 같은지 확인할 수 없습니다. 재덤프하면 검사가 켜집니다."}
    try:
        with open(path, encoding="utf-8-sig") as fp:
            info = json.load(fp)
    except (OSError, ValueError) as e:
        return {"status": "UNKNOWN", "source": None, "message": f"{DUMP_INFO_NAME}를 읽지 못함: {e}"}
    source = info.get("source") if isinstance(info, dict) else None
    recorded = info.get("sourceSha256") if isinstance(info, dict) else None
    if not source or not recorded:
        return {"status": "UNKNOWN", "source": source, "message": f"{DUMP_INFO_NAME}에 source/sourceSha256 없음"}
    if not os.path.isfile(source):
        return {"status": "UNKNOWN", "source": source, "message": f"덤프 원본이 이 PC에 없어 비교하지 못함: {source}"}
    try:
        current_sha = file_sha256(source)
    except OSError as e:
        return {"status": "UNKNOWN", "source": source, "message": f"덤프 원본을 읽지 못해 비교하지 못함: {source} ({e})"}
    if current_sha.lower() != str(recorded).lower():
        return {"status": "STALE", "source": source,
                "message": f"덤프 뒤에 원본이 바뀜(게임·MelonLoader 업데이트?): {source} — "
                           "`dotnet run --project SignatureDumper -c Release --framework net8.0`로 재덤프 후 다시 실행하세요."}
    return {"status": "FRESH", "source": source,
            "message": f"덤프 원본과 일치: {source} (덤프 {info.get('dumpedAtUtc', '?')})"}


def analyze_hooks(hooks_dir=HOOKS_DIR, dump_dir=DUMP_DIR):
    dump = index_dump(dump_dir)
    hooks = parse_hooks(hooks_dir)
    unparsed = find_unparsed_patches(hooks_dir)
    freshness = dump_freshness(dump_dir)
    problems = 0
    ok_count = 0
    skip_count = 0
    items = []
    name_bound = []  # 이름 바인딩 인벤토리 (게임이 파라미터 이름을 바꾸면 깨질 수 있는 훅)

    if freshness["status"] == "STALE":
        problems += 1

    for f, lineno, line in unparsed:
        items.append({
            "status": "UNPARSED",
            "file": f,
            "type": None,
            "method": None,
            "where": f"{f}:{lineno}",
            "message": f"이 형식은 대조하지 못함(검사 누락): {line}",
            "decls": [],
        })
        problems += 1

    for f, typ, method, overload_types, hook_methods, guards, selected_types in hooks:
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
        # 타입 대조는 대상이 하나로 정해질 때만 (오버로드 모호성은 위에서 이미 보고)
        target_types = param_types_by_name(params[0]) if len(params) == 1 else {}
        target_return = return_type_of(decls[0], method) if len(decls) == 1 else None
        if len(params) == 1 and selected_types:
            target_type_list = dump_param_types(params[0])
            for sel in selected_types:
                count = target_type_list.count(sel)
                if count > 1:
                    items.append({
                        "status": "ARGS_AMBIGUOUS",
                        "file": f,
                        "type": typ,
                        "method": method,
                        "where": where,
                        "message": f"__args에서 {sel} 타입으로 고르지만 대상에 {sel} 인자가 {count}개(첫 번째가 선택됨): {decls[0]}",
                        "decls": list(decls),
                    })
                    problems += 1
                    hook_problem = True
        for kind, names, hook_types in hook_methods:
            if "__result" in hook_types and target_return is not None:
                hook_result = hook_types["__result"]
                if target_return == "void" or not types_compatible(hook_result, target_return):
                    items.append({
                        "status": "PARAM_TYPE",
                        "file": f,
                        "type": typ,
                        "method": method,
                        "where": where,
                        "message": f"{kind}의 __result 타입 {hook_result} ≠ 반환 타입 {target_return}: {decls[0]}",
                        "decls": list(decls),
                    })
                    problems += 1
                    hook_problem = True
            if "__args" in names:
                continue  # 타입 바인딩(HookArgs)이라 이름 변경에 영향 없음
            bound = [n for n in names if not SPECIAL_PARAM.match(n)]
            if bound:
                name_bound.append({"where": where, "kind": kind, "params": bound})
            for n in bound:
                if n not in available:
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
                elif n in target_types and not types_compatible(hook_types.get(n), target_types[n]):
                    items.append({
                        "status": "PARAM_TYPE",
                        "file": f,
                        "type": typ,
                        "method": method,
                        "where": where,
                        "message": f"{kind}의 '{n}' 타입 {hook_types.get(n)} ≠ 대상 타입 {target_types[n]}: {decls[0]}",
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
        "total": len(hooks) + len(unparsed),
        "ok": ok_count,
        "skip": skip_count,
        "problems": problems,
        "items": items,
        "name_bound": name_bound,
        "dump": freshness,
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

    dump = report["dump"]
    if dump["status"] == "STALE":
        print(f"STALE_DUMP {dump['message']}")
    elif dump["status"] == "UNKNOWN" or verbose:
        print(f"덤프 확인: {dump['message']}")

    for item in report["items"]:
        status = item["status"]
        where = item["where"]
        if status == "UNPARSED":
            print(f"UNPARSED   {where} — {item['message']}")
        elif status == "GUARD_MISMATCH":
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
        elif status == "PARAM_TYPE":
            print(f"PARAM_TYPE {where} — {item['message']}")
        elif status == "ARGS_AMBIGUOUS":
            print(f"ARGS_AMBIGUOUS {where} — {item['message']}")
        elif status == "OK" and verbose and len(item["decls"]) == 1:
            print(f"OK         {where}: {item['decls'][0]}")

    if verbose and report["name_bound"]:
        print("\n이름 바인딩 훅 (게임이 파라미터 이름을 바꾸면 PARAM으로 깨짐 — ref 수정·매 프레임·같은 타입 인자 여럿인 훅 외에는 object[] __args 권장):")
        for entry in report["name_bound"]:
            print(f"  {entry['kind']:<9}{entry['where']}: {', '.join(entry['params'])}")

    problems = report["problems"]
    print(f"\n총 {report['total']}개 훅 (OK {report['ok']} / SKIP {report['skip']} / 문제 {problems}건)"
          + (" — docs/handover/update-playbook.md(재덤프·단일 지점 수정)로 대응하세요." if problems else " — 모든 훅 대상이 덤프와 일치"))
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
