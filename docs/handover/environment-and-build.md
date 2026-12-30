# DEFLATE — 게임 환경, 정적 분석, 빌드 및 릴리즈

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 경량화를 위해 §1·§2·§8·릴리즈 규칙을 손실 없이 분리한 상세 문서입니다.

---

## 1. 대상 게임 버전 & 환경 고정 여부

- **게임명:** DEFLATE (`dizzylab.castor`) — Steam App ID **`3921360`**
- **배포 플랫폼:** Steam (PC)
- **기준 게임 빌드:** 게임 버전 **`1.2`** / Steam Build ID **`27472588`** (`GameAssembly.dll` 2026-12-18 갱신분, 2026-12-19 Interop 재생성·재덤프로 기준 갱신. 이전 기준 `26402105`)
  - 이 값은 `Core/GameCompat.cs`의 `Reference*` 상수와 **항상 같이** 갱신합니다. 불일치 시 시작 로그에 `[GameCompat] … → 불일치!` 경고가 뜹니다.
- **Unity 버전:** `2022.3.62f2 (7670c08855a9)` (64-bit)
- **런타임 백엔드:** **Unity Il2Cpp (x64)**
- **모드 로더:** MelonLoader **v0.7.5** (`net6` 런타임, 호스트는 시스템 .NET `hostfxr` 사용). v0.6대에서 개발되었고 0.7.3·0.7.5에서 API 호환 확인(0.7.3은 `GameCompat.PreviousMelonLoaderVersion`이라 경고하지 않음). 기준 버전은 `GameCompat.ReferenceMelonLoaderVersion`이며 다르면 시작 로그에 `[GameCompat] MelonLoader … 불일치!`가 뜹니다(v1.1.2~).
- **버전 고정 & Steam 업데이트 관리 (사실관계 주의):**
  - 현재 `steamapps/appmanifest_3921360.acf`의 `AutoUpdateBehavior`는 `0`(항상 최신 유지)이며, 실제로 2026-11-06 자동 업데이트(1.2)로 모드가 깨졌습니다.
  - `AutoUpdateBehavior`를 `1`로 바꾸면 "실행할 때만 업데이트"가 될 뿐 **Steam으로 실행하는 순간 업데이트는 적용됩니다.** 완전 고정 수단이 아니므로, 업데이트를 감지하는 `[GameCompat]` 경고와 [update-playbook.md](update-playbook.md)를 1차 방어선으로 삼습니다.
  - 이전 빌드로의 롤백은 DepotDownloader로 특정 매니페스트를 받아 별도 폴더에 두는 방식만 확실합니다(원본 설치 폴더 덮어쓰기는 Steam 검증 시 되돌려짐).

---

## 2. 게임 런타임 백엔드 & 디컴파일/정적 분석 경로

- **런타임 백엔드:** Il2Cpp (C# 코드가 C++ 네이티브 바이너리 `GameAssembly.dll`로 AOT 컴파일됨).
- **시그니처 분석 도구:** 프로젝트 내 독립 콘솔 툴 **`SignatureDumper`** (`SignatureDumper/`)
  - **원칙:** 게임 런타임(CECIL, 키 트리거)에 의존하지 않고, MelonLoader가 생성한 `MelonLoader/Il2CppAssemblies/` 내 어셈블리(`Assembly-CSharp.dll`, `Il2CppSonicBloom.Koreo.dll` 등)를 `System.Reflection`으로 순수 오프라인 정적 분석.
  - **출력 경로:** `Decompiled/Il2Cpp/` 및 `Decompiled/Il2Cppdizzylab/`
  - **스켈레톤 복원 범위:** 클래스 접근 제어자, 상속/인터페이스, 파라미터(`ref`/`out`/기본값), Getter/Setter 프로퍼티 스켈레톤 복원 (메서드 바디는 네이티브 컴파일되어 존재하지 않음).
  - **실행:** `dotnet run --project SignatureDumper -c Release --framework net8.0` (`net472`/`net8.0` 멀티 타깃이라 `--framework` 없이 실행하면 실패).
  - **덤프 원본 기록 (`Decompiled/dump-info.json`, 풀코스 4회차~):** 원본 `Assembly-CSharp.dll`의 경로·SHA256·크기·수정 시각, 타입 수, 덤프 시각. `tools/check_hook_targets.py`가 원본의 지금 SHA256과 비교해 다르면 `STALE_DUMP`(문제)로 멈춥니다 — 게임·MelonLoader 업데이트 뒤 재덤프를 잊고 낡은 덤프와 대조해 "모든 훅 일치"가 나오던 사각지대를 막습니다. 2026-12-17 재덤프 결과는 이전(11-19) 덤프 809개 파일과 바이트 단위로 같았습니다.
  - **출력 형식 주의:** 현재 덤퍼는 중첩 타입을 `Outer+Inner.cs` 파일(상단 `// Nested in: Outer` 주석)로 분리하고 Il2Cpp 제네릭/델리게이트를 `Il2CppSystem.…`으로 완전 한정해 씁니다. 2026-11 이전 덤프는 중첩 타입을 최상위로 평탄화했으므로, 구 덤프와 처음 diff하면 파일 수백 개가 '변경'으로 보이는 노이즈가 생깁니다 → [update-playbook.md](update-playbook.md)의 **훅 대상 시그니처 대조 스크립트(`tools/check_hook_targets.py`)**로 비교하세요.

---

## 8. 빌드 명령, 사전 조건 및 배포 경로

### 빌드 사전 조건
- `<GameDir>MelonLoader\Il2CppAssemblies\` 폴더가 존재해야 모드 DLL이 컴파일됩니다.
- MelonLoader를 새로 설치하거나 게임을 재설치한 직후에는 **게임을 최소 1회 실행**해야 해당 폴더가 자동 생성됩니다.

### 빌드·실행 명령
```powershell
# 기본 게임 경로(H:\steam\steamapps\common\DEFLATE\)로 빌드 및 자동 배포
dotnet build -c Release

# 다른 게임 설치 경로 지정 빌드
dotnet build -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\DEFLATE\"

# 독립 시그니처 덤퍼 빌드/실행 (멀티 타깃이라 실행 시 --framework 필수)
dotnet build SignatureDumper/SignatureDumper.csproj -c Release
dotnet run --project SignatureDumper -c Release --framework net8.0

# 게임 실행은 반드시 Steam 경유 (exe 직접 실행 시 중복 인스턴스 Fatal error)
Start-Process "steam://rungameid/3921360"
```

### 릴리즈 (`tools/release.ps1`, 게임이 설치된 PC에서 실행)
```powershell
.\tools\release.ps1            # 버전 일치 확인 + C#·Python 단위 테스트 + 훅 대조 + SignatureDumper 빌드 + Release 빌드(-warnaserror) → dist\DEFLATE custom chart.dll + 노트 초안
.\tools\release.ps1 -Publish   # 위 + gh 로그인·main=origin/main·깨끗한 트리·태그/릴리스 미존재(로컬·원격) 확인 → 태그 v<버전> 푸시 → gh release create (DLL 직접 업로드) → remote 'local'(백업 미러)이 있으면 main·태그도 푸시
```
- **릴리스 노트 인코딩 (풀코스 4회차~):** 노트 초안은 BOM 없는 UTF-8로 씁니다. 그 전에는 PS 5.1 `Set-Content -Encoding utf8`이 BOM을 붙여 GitHub 릴리스 본문이 U+FEFF로 시작했습니다(v1.3.0까지의 본문, 첫 줄이 `###` 제목이면 제목으로 렌더링되지 않음). 지난 릴리스 본문은 고치지 않았습니다.
- **백업 미러 (`local`):** `-Publish`는 게시가 끝난 뒤 remote `local`(예: `H:\local-repos\DEFLATE custom chart.git`)이 있으면 `git push local main v<버전>`을 하고, 실패하면 경고만 남깁니다(이전에는 origin에만 올라가 미러가 v1.3.0 태그와 그 뒤 커밋을 놓쳤음).
- **게시 사전 점검 (v1.1.36~):** 되돌릴 수 없는 태그 푸시 전에 `gh` 설치·`gh auth status`·원격 태그(`git ls-remote --tags origin`)·기존 릴리스(`gh release view`)를 확인합니다. 그래도 태그 푸시 뒤 `gh release create`만 실패했다면 태그를 지우지 말고 `gh release create v<버전> "dist\DEFLATE custom chart.dll" --title "DEFLATE Custom Chart v<버전>" --notes-file dist\release-notes-v<버전>.md`로 마저 올리세요. 이전 버전 노트 초안(`dist/release-notes-v*.md`)은 스크립트가 지웁니다.
- **CI에서 못 돌리는 스크립트의 보호:** `tools/test_release_script.py`가 `release.ps1`의 단계 순서(품질 관문 → 빌드, 사전 점검 → 태그 → 푸시 → 릴리스 → 미러 푸시(실패해도 경고만), DLL만 첨부, 노트 BOM 없음)를, `tools/test_repo_hygiene.py`가 비 ASCII `.ps1`의 UTF-8 BOM(없으면 PS 5.1이 CP949로 읽어 한글이 깨짐)을 검사합니다.
- **버전 동기화 3곳:** `Core/DeflateMod.cs`의 `DeflateMod.Version`(MelonInfo·시작 배너가 사용), `Properties/AssemblyInfo.cs`, `CHANGELOG.md` 최상단 `## [버전]`. 하나라도 다르거나 태그가 이미 있으면 스크립트가 멈춥니다.
- **버전 올리기 (`tools/bump_version.py`, v1.1.27~ / `--next` v1.2.0~):** `python tools/bump_version.py --next`는 패치 번호가 50에 도달·초과하면 마이너(중간) 버전을 올리고 패치를 0으로 롤오버(`1.1.85` → `1.2.0`)하며, 위 3곳과 문서 현행 마커(`AGENTS.md` `v1.1.0~vX`, `docs/README.md` `1~N차`, `CUSTOM_CHART_FOUNDATION.md` `vX 현행`)를 BOM·CRLF를 보존한 채 갱신하고 `CHANGELOG.md`에 빈 섹션을 넣습니다. 본문과 `audit-history.md` 감사 기록을 쓴 뒤 `--check`로 확인하세요(`release.ps1` 1단계와 CI의 `test_bump_version.py`가 같은 검사를 합니다).
- **릴리즈 에셋:** `DEFLATE custom chart.dll` 하나만 직접 올립니다(게임 파일·디컴파일 산출물 금지). `dist/`는 gitignore 대상입니다.
- **CI 제약:** 빌드는 게임 interop DLL이 필요해 클라우드/CI에서는 불가합니다(GitHub Actions는 오프라인 C# 단위 테스트 + `SignatureDumper` net8.0 빌드 + `tools/*.py` 문법 검사(`py_compile`), `python -m unittest discover -s tools -p "test_*.py"`, 문서 상대 링크·앵커 검사(`python tools/check_docs.py`), 버전 마커 검사(`python tools/bump_version.py --check`) 실행). 워크플로 `uses:`는 반드시 `owner/repo@ref` 형식이어야 하며(v1.1.19~v1.1.26 `setup-dotnet@v4` 소유자 누락으로 CI 전체가 0초 실패), `tools/test_ci_workflow.py`가 이를 검사합니다.
- **구조화 훅 리포트:** `python tools/check_hook_targets.py --json`으로 CI/스크립트 파싱용 JSON 요약 및 항목 목록을 얻을 수 있습니다.

### 배포 경로
- 빌드 완료 시 `.csproj`의 `DeployToMods` 타깃에 의해 자동 복사: `$(GameDir)Mods\DEFLATE custom chart.dll`
- 커스텀 곡 및 에셋 배치 경로: `$(GameDir)hwa\` (하위 앨범 폴더 또는 단독 곡 폴더)
- 사용자 설정 파일: `$(GameDir)savecustomkey\config.txt`

---

## GitHub 릴리스 배포 규칙

- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)
