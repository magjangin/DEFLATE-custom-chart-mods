# DEFLATE — 게임 업데이트 대응 & 복구 플레이북

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 분량 경량화를 위해 원문을 손실 없이 분리한 상세 문서입니다.

---

## 6. 게임 업데이트 대응 & 복구 플레이북 (Update Survival Playbook)

게임 패치 이후 일부 기능이 동작하지 않거나 경고가 뜰 때 다음 순서대로 복구합니다. (2026-11-19 1.2 대응을 이 순서로 수행함)

1. **로그 1차 진단 (`<GameDir>/MelonLoader/Latest.log`, 이전 실행은 `MelonLoader/Logs/`):**
   - `[GameCompat]` → `불일치!`면 게임이 바뀐 것. 현재 게임 버전/Build ID를 확인합니다.
   - `[SafePatcher] 훅 적용 요약` → `실패 N`과 실패 훅 이름, 바로 위의 개별 오류(대상 없음/모호성/파라미터명/본문 JIT 실패)를 확인합니다.
   - `[HarmonyGuard]` → `Prepare()`에서 대상 메서드를 못 찾아 건너뛴 훅.
   - `[GetValueResilient]` / `[SetValueResilient]` / `[InvokeMethodResilient]` → `WarnOnce`로 1회만 기록된 변경 필드/프로퍼티.
   - `[커스텀 차트] … 호출되지 않았습니다` / `주입된 노트 N개 ≠ BMS` → 훅은 적용됐지만 게임이 레인 로드 경로를 바꿔 BMS 주입이 빠진 것(v1.1.5~, [rationale-and-design.md](rationale-and-design.md) §3-⑤ ⑪). `SafePatcher` 실패 0이어도 이 경고가 있으면 깨진 것입니다.
2. **어셈블리 갱신 & 시그니처 재덤프:**
   - **Steam 경유로** 게임을 1회 실행(`Start-Process "steam://rungameid/3921360"`)해 MelonLoader가 `MelonLoader/Il2CppAssemblies/`를 재생성하게 합니다. MelonLoader를 재설치했거나 버전을 올린 직후에는 이 폴더가 아예 없어 빌드가 불가능합니다.
   - 재덤프 전에 기존 `Decompiled/`를 스크래치 폴더에 복사해 둡니다(구/신 비교용, `Decompiled/`는 gitignore 대상).
   - `dotnet run --project SignatureDumper -c Release --framework net8.0` — 덤프 폴더에 원본 경로·SHA256을 적은 `Decompiled/dump-info.json`도 남깁니다(풀코스 4회차~). 다음 단계의 대조기가 이 값으로 **재덤프를 잊은 낡은 덤프**를 잡아냅니다(`STALE_DUMP`).
3. **변경점 특정:**
   - `dotnet build -c Release`의 컴파일 오류가 가장 정확한 1차 목록입니다(단, 선언부 오류가 있으면 C#이 메서드 본문 오류 보고를 생략하므로 고친 뒤 반복 빌드).
   - 훅 대상 시그니처 대조(저장소 루트): `python tools/check_hook_targets.py` (`--verbose`면 정상 훅의 대상 시그니처도 출력, `--json`이면 구조화된 JSON 리포트 출력). 예전 bash 스니펫을 대체하며, 오버로드 타입 배열(`new Type[] { ... }`) 필터링과 이름으로 받는 Prefix/Postfix 파라미터(`isSelected`, `__instance` 제외 등)가 새 시그니처에 있는지까지 봅니다([rationale-and-design.md](rationale-and-design.md) §3-⑨). `python -m unittest discover -s tools -p "test_*.py"`로 파싱 규칙 회귀를 확인하며, `tools/release.ps1`도 빌드 전에 Python/C# 단위 테스트·(`Decompiled/` 존재 시) 훅 대조·`SignatureDumper` 멀티타깃 빌드를 자동 검증합니다.
     `MISSING`(대상 삭제·개명), `OVERLOADED`(Harmony 모호성 예외 — `[HarmonyPatch]`에 인자 타입 배열 지정 필요), `PARAM`(파라미터 개명 → 훅 파라미터 수정 또는 `HookArgs`로 전환), `PARAM_TYPE`(이름 바인딩 파라미터·`__result` 타입 변경), `ARGS_AMBIGUOUS`(`__args`에서 타입으로 고르는 인자가 새 시그니처에 둘 이상 → 이름 바인딩으로 전환), `GUARD_MISMATCH`(`Prepare()`의 `HasPatchTarget` 대상과 `[HarmonyPatch]` 대상 불일치), `UNPARSED`(대조기가 읽지 못한 `[HarmonyPatch …]` 형식 — `MethodType` 지정·맨 `[HarmonyPatch]`+`TargetMethod` 등. 형식을 맞추거나 `PATCH_RE`를 넓힘), `STALE_DUMP`(덤프 원본 SHA256 ≠ 지금 `Il2CppAssemblies/Assembly-CSharp.dll` → 재덤프 후 다시 실행). 종료 코드 1이면 문제 있음. `dump-info.json`이 없는 예전 덤프는 `덤프 확인: … 확인할 수 없습니다` 안내만 나옵니다.
   - 게임 없이 도는 부분(BMS 파서·인코딩)은 `dotnet test tests/DEFLATE.CustomChart.Tests`로 회귀를 확인합니다.
4. **단일 지점 수정:**
   - 필드/프로퍼티 이름 변경 → `DEFLATE custom chart/Core/Wrapper/MemberFallbacks.cs`의 해당 후보 배열에 새 이름 추가 (모든 래퍼/훅에 자동 전파).
   - 메서드 이름/시그니처 변경 → 해당 훅의 `[HarmonyPatch]` 및 `Prepare()` 대상명 갱신.
   - 열거형/타입 이동 → 게임 타입을 직접 참조하지 않고 이름·리플렉션 기반으로 전환([dead-ends.md](dead-ends.md) §5-6).
   - 대응이 끝나면 `Core/GameCompat.cs`의 `Reference*` 상수와 [environment-and-build.md](environment-and-build.md) §1 기준 빌드 표기를 새 빌드로 갱신.
5. **빌드 & 런타임 검증:**
   - `dotnet build -c Release` (경고 0 / 오류 0) → `Get-FileHash "<GameDir>Mods\DEFLATE custom chart.dll"`과 `Latest.log`의 `SHA256 Hash:` 일치 확인.
   - 로그에서 `[GameCompat] … → 일치`, `[SafePatcher] … 실패 0`, `[커스텀 곡 라이브러리] hwa/ 스캔 완료` 확인.
   - **무인 스모크 테스트(권장):** `python tools/smoke/run.py --dll "<시험할 DLL>"` (약 2분, 무음, 종료 코드 `0` = 통과). 타이틀의 `Offline mode`도 모드가 고르고(`SmokeTest=1`일 때만), 끝나면 게임을 끄고 `config.txt`를 되돌린다. `--dll`로 넣은 DLL은 그대로 남는다. v1.4.5 이하의 DLL을 시험할 때는 `Offline mode`를 직접 골라야 한다.
   - **손으로 돌릴 때:** `<GameDir>savecustomkey\config.txt`를 백업 → 맨 끝에 `SmokeTest=1` 추가 → Steam 경유 실행 → `Offline mode`는 모드가 고름(타이틀이 뜨고 약 15초 뒤) → `Latest.log`에서 `[SmokeTest] PASS` 확인(줄 끝이 `훅 실패 0`인지도 확인 — 아니면 PASS여도 해당 훅 기능이 빠진 상태) → **config.txt 원복**. v1.1.85부터 켜져 있는 동안 게임 전체가 소리 없이 돕니다. 메뉴 선택 후 약 25초면 판정이 나옵니다([rationale-and-design.md](rationale-and-design.md) §3-⑥, [dead-ends.md](dead-ends.md) §5-18). 테스트 중에는 게임을 조작하지 마세요(사용자 입력이 끼면 로딩 씬 경로로 진입해 점검이 건너뛰어집니다).
   - **수동 게임플레이 체크리스트:** 곡 선택 화면에 커스텀 곡 표시(`[곡 목록 주입 완료]`) → 커서 이동 시 커버/BGM·BGA 프리뷰 → 플레이 진입 시 로딩 UI 메타데이터(`[로딩 씬 커스텀 UI 주입]`) → `[HwaAssetManager] 컨텍스트 전환` → 인게임 `[★ HWA BMS 노트 주입 ★]` 레인별 로그와 실제 노트/라인바 → 결과 화면.

---
