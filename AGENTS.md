# DEFLATE Custom Chart & Song Injector Mod (AGENTS.md)

**DEFLATE (`dizzylab.castor`, Steam App ID `3921360`)** 커스텀 차트(BMS)·에셋 주입 MelonLoader 모드입니다.
- **기준 환경:** 게임 **`1.2`** / Build ID **`27472588`** (`GameAssembly.dll` 2026-12-18) · Unity `2022.3.62f2 (7670c08855a9)` (Il2Cpp x64) · MelonLoader **v0.7.5** (0.7.3도 검증됨) (`net6`, `hostfxr`)
  - **업데이트 대응 완료 (2026-12-19):** 이전 기준은 Build `26402105`(2026-11-06). Build **`27472588`**(`GameAssembly.dll` 2026-12-18, `31,737,856` bytes)로 업데이트된 뒤 게임을 1회 실행해 `MelonLoader/Il2CppAssemblies/`를 재생성(2026-12-19, 819타입)하고 `SignatureDumper` 재덤프 → `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`(문제 0) → `GameCompat.cs` 기준을 `27472588`로 갱신했다. ISIL 사전 분석으로 `GameDataCloudSync.StartUpload` 우회 경로를 차단(v1.3.2)했고, `FavControl.PlayAudioWhenReady`가 3인자(`+requestVersion`)로 확장된 것을 확인했다.

- **게시본:** 현행(v1.4.18) — 이 줄은 `tools/bump_version.py`가 읽고 고치는 전용 표식이다. 실기 기록은 아래 줄에 쓰고 이 줄의 표기 모양은 바꾸지 말 것(2026-12-26에 두 번 지워져 CI가 실패함).
- **실기 확인 상태 (2026-12-27):** **v1.4.5는 게시 전에 스모크 PASS**(BMS 552노트 = 게임 552, 라인바 296, BGM·BGA 정상, 훅 적용 54·실패 0). 직전 **v1.3.3**을 Build `27472588` 게임에서 돌려 **무인 스모크 테스트 PASS**(곡 목록 UI `FavControl.SelectItem` → 플레이 버튼 `GotoGameplayScene` → 로딩 씬 → 인게임, BMS 552노트 = 게임 552, 라인바 296, 커스텀 BGM 재생·BGA OK, 훅 실패 0). `[GameCompat] 일치`, `[SafePatcher] 성공 54 / 건너뜀 12(설정 가드) / 실패 0`. v1.3.2는 사용자가 커스텀 곡을 직접 골라 끝까지 플레이해 확인했고, v1.4.0·v1.4.1은 2026-12-26에 게임을 켜서 `[GameCompat] 일치`, 훅 성공 54 / 건너뜀 12 / 실패 0, 커스텀 곡 스캔까지 확인했고(곡 플레이는 미확인), v1.4.2는 **2026-12-26에 게시본으로 곡 플레이까지 PASS**(BMS 552노트 = 게임 552, 라인바 296, 커스텀 BGM 재생·BGA OK, 훅 54 / 12 / 0). v1.4.4도 **2026-12-27에 게시본으로 곡 플레이까지 PASS**(결과 수치 같음). 다만 점검에 쓰는 곡에는 `#STOP`이 없어, v1.4.4에서 고친 정지 해석은 단위 테스트로만 확인했다. 해석기 대조(v1.4.1, 2026-12-26): 무작위 채보 7,700개를 따로 만든 기준 계산과 비교해 차이 0.00ms, 공식 채보 355개(노트 236,369개) 왕복에서 다른 노트 2개(알려진 형식 한계). 스모크는 `python tools/smoke/run.py`로 돌린다(약 2분, 무음). 타이틀 로그인 메뉴의 `Offline mode`를 점검용 도우미 모드가 대신 고르고, 끝나면 `config.txt`와 `Mods\`를 되돌린다([update-playbook.md](docs/handover/update-playbook.md) 5단계).
- **설치본 (2027-01-02):** 게시본 v1.4.18과 같은 파일이다(SHA256 `E1898A49…`). 게시 전 `tools/smoke/run.py` PASS(BMS 552노트 = 게임 552, 라인바 296, 드롭 0, 훅 성공 54·실패 0). 아래는 v1.4.9 때의 기록이다. `tools/release.ps1`이 빌드하면서 `Mods\`에 넣는다. 게시 전 MelonLoader 0.7.5에서 `tools/smoke/run.py` PASS(BMS 552노트 = 게임 552, 라인바 296, 드롭 0, BGM·BGA 재생, 훅 실패 0). 분기(`#RANDOM`·`#SWITCH`)가 있는 채보는 단위 시험으로만 확인했다. v1.4.6에서는 롱노트를 `hold 시작`·`hold 끝`으로만 적은 시험 곡(롱노트 20 + 단타 40)도 게임 안에서 노트 60개, 화면에서 긴 노트로 확인.

---

## 상시 불변 규칙

1. **빌드 동기화:** `Core/GameCompat.cs`의 `Reference*`와 본 문서 기준 빌드를 항상 일치시킨다. `.acf` `AutoUpdateBehavior=1`도 Steam 실행 시 업데이트를 막지 못하므로 `[GameCompat]`과 `update-playbook.md`로 대응한다(현재 `.acf`는 `0`, 고정 안 함). 이전 빌드가 필요하면 DepotDownloader로 매니페스트를 받아 별도 폴더에 둔다([environment-and-build.md](docs/handover/environment-and-build.md) §1).
2. **오프라인 분석(`SignatureDumper`):** `Il2CppAssemblies/`를 `System.Reflection`으로 정적 분석한다(`--framework net8.0` 필수). `Outer+Inner.cs` 형식 변경 때문에 구/신 덤프 diff 대신 `tools/check_hook_targets.py`를 쓴다. 덤퍼가 남기는 `Decompiled/dump-info.json`(원본 SHA256)으로 대조기가 재덤프를 잊은 낡은 덤프를 `STALE_DUMP`로 막는다. `Decompiled/`(디컴파일 산출물)는 커밋 금지(gitignore).
3. **빌드·실행 제약:** `Il2CppAssemblies\` 생성을 위해 게임 1회 실행 후 빌드하며, 게임 실행은 `steam://rungameid/3921360`만 사용한다(exe 직접 실행 시 중복 인스턴스 Fatal error).
4. **업데이트 내성·세이브 보호:** `HarmonyDontPatchAll` + `SafePatcher` 격리, `MemberFallbacks.cs` 단일 후보 관리, 게임 열거형 노출 금지(`ToString()` 이름 판정), `BlockSave=1`/커스텀 곡 활성 시 로컬·클라우드 세이브를 차단한다.
5. **릴리스 규칙:** `DeflateMod.Version`(`Core/DeflateMod.cs`), `Properties/AssemblyInfo.cs`, `CHANGELOG.md` 3곳 버전(+문서 현행 마커)을 `tools/bump_version.py`로 동기화한다. 패치 번호가 50에 도달·초과하면 마이너(중간) 버전을 올리고 패치를 0으로 롤오버한다(`python tools/bump_version.py --next`). GitHub 릴리스는 zip 금지, `.dll` 파일만 개별 첨부한다.
6. **텍스트 편집 위생:** 셸 heredoc에 Python/C# 문자열을 넣으면 `\b`·`\r` 같은 이스케이프가 실제 제어 문자로 바뀔 수 있고(v1.1.27·v1.1.33·v1.1.34 작업 중 실제 발생), CRLF 파일을 LF 기준으로 치환하면 `\r\r\n`이 생긴다. 편집 스크립트는 파일로 작성해 실행하고 BOM·줄바꿈을 보존하며, `python -m unittest discover -s tools -p "test_*.py"`의 `test_repo_hygiene.py`(제어 문자·짝 없는 CR·`.ps1` BOM)로 확인한다.
7. **게임 안 .NET은 Invariant 모드:** `string.Normalize`와 `new CultureInfo("…")`가 동작하지 않는다(예외도 없음). 글자 정규화는 `Core/TextNormalizer.cs`를 쓰고, 테스트 프로젝트의 `InvariantGlobalization`을 끄지 않는다([dead-ends.md](docs/handover/dead-ends.md) §5-24).
8. **보호 구역 (Do-Not-Touch):** `[HarmonyPatch]` 대상 타입·메서드·시그니처, 패치 클래스명, `MelonInfo`/`MelonGame`, 훅 순서, 의도된 이름 바인딩 5곳(`PlayAudioWhenReady`, `UpdateSongDurationScrollbar`, `EnsureAudioSourceBound`, `BindAudioClipWhenReady`, `SetSelected`), `SafeGenerateStarImages`, `TextNormalizer`, `BlockSave`/`StartUpload`·`IsTrackUnlockedOrFree` 동작, `BmsControlFlow.cs`(8개 형제 모드 공용), BMS 타이밍·`BmsLaneMapper` 공식, `TargetSha256`/`dump-info.json` 검증을 임의로 변경하지 않는다.

---

## 빌드 · 테스트 · 배포 명령

```powershell
# 빌드 및 자동 배포 (기본: H:\steam\steamapps\common\DEFLATE\)
dotnet build -c Release
dotnet build -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\DEFLATE\"

# 배포 없이 검증 빌드
dotnet build -c Release -warnaserror -p:SkipDeploy=true

# 시그니처 덤퍼 (--framework 필수)
dotnet build SignatureDumper/SignatureDumper.csproj -c Release
dotnet run --project SignatureDumper -c Release --framework net8.0

# 단위 테스트 (C# 408 / Python 55) · 훅 대조 · 게임 실행
dotnet test tests/DEFLATE.CustomChart.Tests
python -m unittest discover -s tools -p "test_*.py"
python tools/check_hook_targets.py
python tools/check_docs.py
Start-Process "steam://rungameid/3921360"

# 릴리즈 (게임 설치 PC 전용, CI 불가) — 버전 7곳 일괄 갱신 후 CHANGELOG·audit-history 본문 작성
python tools/bump_version.py --next
python tools/bump_version.py --check
.\tools\release.ps1
.\tools\release.ps1 -Publish
```

- **배포 경로:** `$(GameDir)Mods\DEFLATE custom chart.dll` (`DeployToMods`) · 곡 `$(GameDir)hwa\` · 설정 `$(GameDir)savecustomkey\config.txt`

---

## 상세 문서 라우팅 (`docs/`)

| 작업 영역 | 문서 | 포함 내용 |
|---|---|---|
| 환경 · 분석 · 빌드 · 릴리즈 | [environment-and-build.md](docs/handover/environment-and-build.md) | App/Build ID, Unity/MelonLoader, `.acf`/롤백, `SignatureDumper`, 배포·릴리즈 |
| 후킹 타깃 & 주입 | [hook-targets.md](docs/handover/hook-targets.md) | 곡 목록·씬·BGM/BGA·BMS 레인/라인바·드롭·잠금해제·세이브 차단 16개 핵심 훅 그룹(66패치) |
| 설계 의도 & 내성 | [rationale-and-design.md](docs/handover/rationale-and-design.md) | 런타임 복제, 씬 컨텍스트, 11계층 내성, 스모크/단위 테스트, `LogLevel` |
| 실패 사례 | [dead-ends.md](docs/handover/dead-ends.md) | IL2CPP/Harmony/BMS/BGM/BGA/스모크 테스트 함정과 해결책 |
| 업데이트 복구 | [update-playbook.md](docs/handover/update-playbook.md) | 로그 진단 → 재덤프 → `check_hook_targets.py` → 단일 지점 수정 → 검증 |
| 감사 이력 | [audit-history.md](docs/handover/audit-history.md) | v1.1.0~v1.4.18 심층 감사 및 테스트 변경 이력 |
| BMS 매핑 규격 | [bms_mapping_spec.md](docs/bms_mapping_spec.md) | BMS 채널(`16`/`11`~`14`)·키음 기반 레인, 홀드·라인바 규격 |
| 기술 문서 색인 | [docs/README.md](docs/README.md) | `CUSTOM_CHART_FOUNDATION.md`, `custom_asset_modding_guide.md`, `drop_note_analysis.md` |
