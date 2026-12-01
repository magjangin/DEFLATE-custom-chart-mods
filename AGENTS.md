# DEFLATE Custom Chart & Song Injector Mod — Handover Hub (AGENTS.md)

> **DEFLATE (`dizzylab.castor`)** 커스텀 차트 & 곡 주입기 모드 핵심 허브 문서입니다.  
> 상세 설계·Dead Ends·업데이트 복구·전체 감사 기록은 `docs/handover/`로 분리되어 있습니다.

---

## 1. 대상 게임 버전 & 환경 고정 여부
- **게임명:** DEFLATE (`dizzylab.castor`) — Steam App ID **`3921360`**
- **배포 플랫폼:** Steam (PC)
- **기준 게임 빌드:** 게임 버전 **`1.2`** / Steam Build ID **`26402105`** (GameAssembly.dll 2026-11-06 갱신분)
  - 이 값은 `Core/GameCompat.cs`의 `Reference*` 상수와 **항상 같이** 갱신합니다. 불일치 시 시작 로그에 `[GameCompat] … → 불일치!` 경고가 뜹니다.
- **Unity 버전:** `2022.3.62f2 (7670c08855a9)` (64-bit)
- **런타임 백엔드:** **Unity Il2Cpp (x64)**
- **모드 로더:** MelonLoader **v0.7.3 Open-Beta** (`net6` 런타임, 호스트는 시스템 .NET hostfxr 사용). v0.6대에서 개발되었고 0.7.3에서도 API 호환 확인. 기준 버전은 `GameCompat.ReferenceMelonLoaderVersion`이며 다르면 시작 로그에 `[GameCompat] MelonLoader … 불일치!`가 뜹니다(v1.1.2~).
- **버전 고정 & Steam 업데이트 관리 (사실관계 주의):**
  - 현재 `steamapps/appmanifest_3921360.acf`의 `AutoUpdateBehavior`는 `0`(항상 최신 유지)이며, 실제로 2026-11-06 자동 업데이트(1.2)로 모드가 깨졌습니다.
  - `AutoUpdateBehavior`를 `1`로 바꾸면 "실행할 때만 업데이트"가 될 뿐 **Steam으로 실행하는 순간 업데이트는 적용됩니다.** 완전 고정 수단이 아니므로, 업데이트를 감지하는 `[GameCompat]` 경고와 [update-playbook.md](docs/handover/update-playbook.md)를 1차 방어선으로 삼습니다.
  - 이전 빌드로의 롤백은 DepotDownloader로 특정 매니페스트를 받아 별도 폴더에 두는 방식만 확실합니다(원본 설치 폴더 덮어쓰기는 Steam 검증 시 되돌려짐).

---

## 2. 게임 런타임 백엔드 & 디컴파일/정적 분석 경로
- **런타임 백엔드:** Il2Cpp (C# 코드가 C++ 네이티브 바이너리 `GameAssembly.dll`로 AOT 컴파일됨).
- **시그니처 분석 도구:** 프로젝트 내 독립 콘솔 툴 **`SignatureDumper`** (`SignatureDumper/`)
  - **원칙:** 게임 런타임(CECIL, 키 트리거)에 의존하지 않고, MelonLoader가 생성한 `MelonLoader/Il2CppAssemblies/` 내 어셈블리(`Assembly-CSharp.dll`, `Il2CppSonicBloom.Koreo.dll` 등)를 `System.Reflection`으로 순수 오프라인 정적 분석.
  - **출력 경로:** `Decompiled/Il2Cpp/` 및 `Decompiled/Il2Cppdizzylab/`
  - **스켈레톤 복원 범위:** 클래스 접근 제어자, 상속/인터페이스, 파라미터(`ref`/`out`/기본값), Getter/Setter 프로퍼티 스켈레톤 복원 (메서드 바디는 네이티브 컴파일되어 존재하지 않음).
  - **실행:** `dotnet run --project SignatureDumper -c Release --framework net8.0` (net472/net8.0 멀티 타깃이라 `--framework` 없이 실행하면 실패).
  - **출력 형식 주의:** 현재 덤퍼는 중첩 타입을 `Outer+Inner.cs` 파일(상단 `// Nested in: Outer` 주석)로 분리하고 Il2Cpp 제네릭/델리게이트를 `Il2CppSystem.…`으로 완전 한정해 씁니다. 2026-11 이전 덤프는 중첩 타입을 최상위로 평탄화했으므로, 구 덤프와 처음 diff하면 파일 수백 개가 '변경'으로 보이는 노이즈가 생깁니다 → [update-playbook.md](docs/handover/update-playbook.md)의 **훅 대상 시그니처 대조 스크립트**로 비교하세요.

---

## 4. 핵심 후킹 타깃 시그니처 & 주입 파이프라인

| 후킹 클래스 & 메서드 | 타이밍 | 역할 및 주입 로직 |
| :--- | :--- | :--- |
| `MainTrackList.Start` | Postfix | `High` 우선순위로 원본 `WindShifter` 복제 및 O(1) 등록, `Normal` 커버 주입, `Last` 카탈로그 로깅 |
| `TrackListBlockCtrl.SetSelected` | Postfix | 곡 목록 커서 이동 시 현재 활성 트랙(`HwaAssetManager.Active`) 갱신 및 커버 적용. 1.2에서 시그니처가 `(bool isSelected, bool animated = true)`로 확장됨 — Postfix는 `isSelected`만 받아도 Harmony 바인딩 유지 |
| `MainTrackList.GotoSceneData` | Prefix / Postfix | Prefix: `ApplyMetaToGameData`로 커스텀 메타데이터 주입. Postfix: `EnterGameplay`. ⚠ 1.2 **사용자 플레이 경로에서는 호출되지 않음**(로딩 씬 경유) — 메타데이터는 `LoadingGamePlay` 훅이 담당 |
| `MainTrackList.GoToScene` | Prefix | 진단 전용: 전환 씬 이름 로깅(`[씬 전환 탐지]`) |
| `TrackAssetManager.LoadAudioClip` / `LoadVideoURL` | Prefix (`__args`) | 활성 커스텀 곡의 **숙주 Key와 일치하는 요청만** 커스텀 BGM/BGA로 대체(곡 선택·인게임 공통, §3-②). 1.2 인게임 BGA는 이 경로로 적용됨 |
| `SimpleRandomVideo.LoadVideoSmart` | Prefix | 곡 선택/결과/인게임 BGA VideoPlayer에 커스텀 MP4 URL 주입 |
| `LoadingGamePlay.Start` | Postfix | `EnterGameplay`, 로딩 UI 메타데이터 주입(오타 필드 폴백 포함) |
| `RhythmGameController.Start` | Prefix / Postfix | Prefix: `EnterGameplay`(최후 안전망). Postfix: 인게임 BGM 0ms 즉시 할당(`EnsureInGameCustomBgm`), 오토플레이(`AutoMode` 또는 스모크 테스트) 강제, 판정 파라미터 로깅, 스모크 테스트 점검 예약 |
| `RhythmGameController.InitializeKoreographyTracks` | Postfix | `dropEventSamples`에 O(1) 드롭 레인 노트 주입(`PopulateCustomDropEvents`) 및 원본 잔여 이벤트 정리 |
| `RhythmGameController.LoadDropEventTimesFromKore` | Postfix (`__args`) | 루프 리셋/재로드 시 숙주 드롭 노트가 복원되지 않도록 `PopulateCustomDropEvents`로 차단·재주입 |
| `RhythmGameController.LoadKoreographyEvents` | Postfix (`__args`) | **[핵심]** 게임 레인(`hihat_1~4`, `snare_left`/`kick_left`/`kick_right`/`snare_right`, `drop`)별로 BMS 노트를 O(1) 인덱스로 주입. 노트는 파싱 시 **채널=열, 키음=하이햇/킥·스네어**로 정확히 한 레인에 배정(`docs/bms_mapping_spec.md`) |
| `RhythmGameController.ReplaceLaneEventsFromTrack` / `AtSample` | Postfix | 재시작·모드 전환 시 레인 이벤트가 원본 차트로 복원되지 않도록 커스텀 BMS 노트 재주입 |
| `RhythmGameController.LoadLineBarEvents` / `ReplaceLineBarEventsFromTrack` / `AtSample` | Postfix | BMS 마디/박자 기반 커스텀 라인바 이벤트 주입 및 재시작 복원 방지 |
| `GameData.SaveGameData` / `SaveGamePlayDataToFile` / `UpdateGamePlayData` / `SaveLocalOnlyData` / `SaveCharBlockStates` / `QueueDeferredSave` / `FlushDeferredSaveIfNeeded` & `GameDataCloudSync.ScheduleAutoUpload` / `HandleGameDataSaved` / `UploadLatestSave` | Prefix | `BlockSave=1` 또는 커스텀 곡 활성(`ShouldBlockSave`) 시 상시 차단 — `BlockSave=0`의 순정 곡 저장·클라우드 동기화는 정상 유지 (`UploadLatestSave`는 실패 콜백을 즉시 호출해 UI 무한 대기 방지) |
| `Key_indicator.Start` | Prefix | 곡 시작 시 거슬리는 키 가이드 UI 강제 숨김 |

---

## 8. 빌드 명령, 사전 조건 및 배포 경로

### 빌드 사전 조건
- `<GameDir>MelonLoader\Il2CppAssemblies\` 폴더가 존재해야 모드 DLL이 컴파일됩니다.
- MelonLoader를 새로 설치하거나 게임을 재설치한 직후에는 **게임을 최소 1회 실행**해야 해당 폴더가 자동 생성됩니다.

### 빌드 명령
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
.\tools\release.ps1            # 버전 일치 확인 + 단위 테스트 + 훅 대조 + Release 빌드(-warnaserror) → dist\DEFLATE custom chart.dll + 노트 초안
.\tools\release.ps1 -Publish   # 위 + main=origin/main·깨끗한 트리 확인 → 태그 v<버전> 푸시 → gh release create (DLL 직접 업로드)
```
- 버전은 세 곳을 같이 올립니다: `Core/DeflateMod.cs`의 `DeflateMod.Version`(MelonInfo·시작 배너가 사용), `Properties/AssemblyInfo.cs`, `CHANGELOG.md` 최상단 `## [버전]`. 하나라도 다르거나 태그가 이미 있으면 스크립트가 멈춥니다.
- 릴리즈 에셋은 `DEFLATE custom chart.dll` 하나만 직접 올립니다(게임 파일·디컴파일 산출물 금지). `dist/`는 gitignore 대상.
- 빌드는 게임 interop DLL이 필요해 클라우드/CI에서는 불가합니다.

### 배포 경로
- 빌드 완료 시 `.csproj`의 `DeployToMods` 타깃에 의해 다음 경로로 자동 복사됩니다:
  `$(GameDir)Mods\DEFLATE custom chart.dll`
- 커스텀 곡 및 에셋 배치 경로:
  `$(GameDir)hwa\` (하위 앨범 폴더 또는 단독 곡 폴더)
- 사용자 설정 파일:
  `$(GameDir)savecustomkey\config.txt`

---

## GitHub 릴리스 배포 규칙

- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)

---

## 주제별 상세 문서 (`docs/handover/`)

| 문서 | 언제 읽는가 |
|---|---|
| [rationale-and-design.md](docs/handover/rationale-and-design.md) | 런타임 복제 주입, `CustomTrackWrapper`, BMS 시간 공식, 업데이트 내성, 스모크 테스트 구조를 볼 때 |
| [dead-ends.md](docs/handover/dead-ends.md) | IL2CPP 패치·BMS 파싱·BGM/BGA·타이밍 문제로 막혔을 때 |
| [update-playbook.md](docs/handover/update-playbook.md) | 게임이 새 빌드로 업데이트되어 훅·오프셋 점검이 필요할 때 |
| [audit-history.md](docs/handover/audit-history.md) | v1.1.0~v1.1.15 감사 내역, 스모크/단위 테스트 변경 이력을 확인할 때 |
