# 변경 이력

버전 기준은 `DEFLATE custom chart/Core/DeflateMod.cs`의 `DeflateMod.Version`입니다. 릴리즈는 `tools/release.ps1`이 이 값과 이 파일 최상단 `## [버전]`, `Properties/AssemblyInfo.cs`가 같은지 확인한 뒤 만듭니다.

## [1.4.20] - 2027-01-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 리팩토링 (10회차 풀코스 재실행)
- `Core/ModConfig.cs`: 경고 포매터 5종(`WarnUnknownKeys`, `WarnInvalidValues`, `WarnAdjustedValues`, `WarnUnreadableLines`, `WarnConflictingKeys`)의 중복 조립 로직을 제네릭 `WarnList<T>` 헬퍼로 통합했습니다(출력 문구 및 `MaxShown` 동작 불변).
- `Hooks/SongListHooks.cs`: `MainTrackList_Start_Patch`의 커스텀 트랙 요약 로깅을 `LogCustomTrackCatalog`로 분리하고, `DiffCtrl_SelectNextDifficulty_Patch`/`SelectPreviousDifficulty_Patch`의 중복 외부 `try/catch`를 정리했습니다(`[HarmonyPatch]`·시그니처·의도된 이름 바인딩 불변).
- `tools/check_docs.py`: `iter_links`/`heading_anchors`에 중복된 펜스 코드 블록 상태 추적을 `_FenceTracker`로 통합하고 CommonMark 닫는 펜스 길이 규칙(`len(marker) >= open_len`, 후행 공백만 허용, 백틱 info string 보호)을 적용했습니다.
- `Core/Bms/BmsParser.cs`·`Hooks/NoteHooks.cs`: `ParseFile`/`Parse` 기본 샘플레이트 리터럴을 `DefaultSampleRate` 상수로 통일하고, `NoteObject_Initialize_Patch`의 속도 배율 계산을 `ComputeSpeedMultiplier` 헬퍼로 분리했습니다(계산식·`BlockSave`/`StartUpload`/`IsTrackUnlockedOrFree` 불변).

### 수정 · 성능 최적화 · 안전성 보강
- `Core/Bms/BmsParser.LongNotes.cs`: `GroupNotes`에 선택적 `Predicate<BmsNote> filter`를 추가해 `PairLongNotesFromLnChannels`·`PairLongNotes`가 무관한 채널 리스트를 불필요하게 할당·폐기하지 않도록 개선했습니다.
- `Core/CustomSongLibrary.cs`: `Scan()` 단독 호출 시 `MelonEnvironment.GameRootDirectory`가 비어 있어도 `ArgumentNullException`이 나지 않도록 가드를 추가했습니다.
- `Core/SteamManifestParser.cs`: `ReadAcfValue`가 첫 줄 선두 UTF-8 BOM(`\uFEFF`)을 건너뛰어 BOM 포함 `appmanifest_*.acf`의 첫 줄 키를 누락하지 않도록 보강했습니다.
- `SignatureDumper/SignatureDumper.Writers.cs`: `SanitizeFileName`이 호스트 OS와 무관하게 Windows 금지 문자를 치환하도록 보강하고, `WriteCSharpSignatures`/`WriteSummaryText` 정렬에 `StringComparer.Ordinal` 및 동률 타이브레이커를 명시해 출력 결정론을 확보했습니다.

### 테스트 & 문서
- `tests/DEFLATE.CustomChart.Tests`(+5: ACF BOM, `ModConfigParser` 왕복·충돌·읽기 불가·조정 경고, `ResolveLevel` 경계, LN 채널/일반 단타 혼재 필터링, `#LNOBJ` + `5x` 공존) → **413/413** 통과.
- `tools/test_check_docs.py`(+2: 중첩 펜스 닫는 길이 규칙, 물결 펜스·백틱 info string 경계) → Python **57/57** 통과.
- 4개 언어 `README*.md` 및 `AGENTS.md` 테스트 수치를 `413/57`로 동기화했습니다.

### 확인
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시).
- `DEFLATE custom chart` Release(`-warnaserror -p:SkipDeploy=true`)·`SignatureDumper`(`net8.0`/`net472`) 경고 0/오류 0, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건` (`dump=FRESH`), `check_docs.py` 242개 링크 유효, `bump_version.py --check` 통과.

## [1.4.19] - 2027-01-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 리팩토링 (10회차 풀코스)
- `Core/Wrapper/Il2CppReflectionHelper.cs`: `TryReadResolvedMember`/`TryReadMember`와 `TryWriteResolvedMember`/`TryWriteMember`의 중복 프로퍼티·필드 읽기/쓰기 try/catch 블록을 `TryReadProperty`/`TryReadField`/`TryWriteProperty`/`TryWriteField` 헬퍼로 통합했습니다.
- `Core/Bms/BmsParser.Timeline.cs` (599줄): BGM 채널·오브젝트 처리 메서드 9개를 `Core/Bms/BmsParser.Bgm.cs` `partial` 파일로 분할하고, `BmsParser.IsAllZeros`가 `IsAllZerosSpan`을 재사용하도록 중복을 제거했습니다.
- `Hooks/InGameRhythmHooks.LaneAndLineBar.cs`: `ReplaceLaneEventsFromTrack`/`AtSample` 및 `ReplaceLineBarEventsFromTrack`/`AtSample`의 중복 `Postfix` 본문을 `ReplaceLaneEvents`/`ReplaceLineBarEvents` 헬퍼로 통합했습니다(`[HarmonyPatch]`·시그니처·`HookArgs`·`try/catch` 경계 불변).

### 수정 · 예외 격리 · 성능 최적화
- `Core/HwaAssetManager.cs` 등 4파일: `HasLiveTexture(Sprite)` 헬퍼로 파괴된 Unity 커버 텍스처 접근 예외를 일관 격리하고, `PlayClipOnSource`의 파괴된 `AudioSource` 예외가 `onLoaded` 콜백을 건너뛰지 않도록 격리했습니다.
- `Core/TextDecoder.cs`: `StartsWith`의 `params byte[]` 힙 할당(파일당 최대 5회)을 2/3/4바이트 무할당 오버로드로 제거했습니다.
- `Core/ChartDiagnostics.cs`: 정렬된 샘플 목록에 대한 `CountNear`를 O(N log M) 이진 탐색에서 O(N + M) 투포인터 스캔(`long` 오버플로 방어)으로 바꿨습니다.
- `SignatureDumper/SignatureDumper.cs`·`Program.cs`: `*_Data` 폴더 및 `Decompiled/` 파일 열거에 예외 격리를 추가했습니다.
- `tools/check_hook_targets.py`: `return_type_of`에서 메서드 이름이 반환 타입의 부분 문자열일 때 반환 타입이 훼손되던 버그를 수정하고, `dump_freshness`의 `file_sha256`에 `OSError` 가드를 추가했습니다.

### 테스트 & 문서
- `tests/DEFLATE.CustomChart.Tests`(+3: 5종 BOM/짧은 바이트 경계, 영상 제작자 키 경계, BGM 00채널/백슬래시 경로) → **408/408** 통과.
- `tools/test_check_hook_targets.py`(+2: `return_type_of` 부분 일치, `dump_freshness` `OSError`) → Python **55/55** 통과.
- 4개 언어 `README*.md` 테스트 수치(408/55)와 `AGENTS.md` 보호 구역(Do-Not-Touch)을 동기화했습니다.

### 확인
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시).
- `DEFLATE custom chart` Release(`-warnaserror -p:SkipDeploy=true`)·`SignatureDumper`(`net8.0`) 경고 0/오류 0, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건` (`dump=FRESH`), `check_docs.py` 242개 링크 유효, `bump_version.py --check` 통과.

## [1.4.18] - 2027-01-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 수정
- `#WAV`는 두 글자 번호, `#BPM`·`#STOP`은 세 글자 번호를 쓰는 채보(또는 반대)에서 변속·정지가 통째로 빠지던 것을 고쳤습니다. 번호 폭을 노트용과 변속·정지용으로 따로 정합니다(`BmsParser.DetectIdWidths`).
- BMS 머리줄의 이름과 값 사이가 전각 공백(　)이나 줄바꿈 없는 공백이면 그 줄을 못 읽던 것을 고쳤습니다.

### 테스트 & 품질
- 무작위로 만든 채보 3,000곡의 노트 시각이 따로 계산한 값과 모두 같습니다. `tests/DEFLATE.CustomChart.Tests` 405/405 통과.

### 확인
- 이 버전으로 게임을 켜서 확인했습니다. 커스텀 곡 하나를 자동으로 연주해 채보의 노트 552개가 게임에도 552개 들어갔고, 배경음과 영상이 나왔으며 훅 실패는 0개입니다. 두 글자 `#WAV`와 세 글자 `#BPM`을 섞은 채보는 단위 시험으로만 확인했습니다. 손으로 직접 친 판정은 확인하지 않았습니다.

## [1.4.17] - 2027-01-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 수정 & 개선
- `SongAssetRules.BuildFileUri`: `///hwa/song.ogg`처럼 슬래시 3개 이상으로 시작하는 경로를 UNC 호스트(`file://hwa/...`)로 오판하던 경계 조건을 `IsUncPath`로 수정했습니다(회귀 테스트 1건 추가).
- `BmsParser.FindEarliestBgmChannelTime`: BGM 01채널 줄이 여러 개일 때 `IsConstantBpmTimeline`을 매번 재스캔하지 않도록 1회 계산 후 `CalculateTimeAtTickCore`로 전달합니다.
- `Il2CppReflectionHelper.RecordDirectAccessFailure`의 중복 `<summary>` 주석을 제거했습니다.

### 리팩토링
- 600줄 초과 파일 2개(`SmokeTest.cs` 608줄, `BmsParserEdgeCaseTests.cs` 665줄)를 각각 `partial` 파일(`SmokeTest.Selection.cs`, `BmsParserEdgeCaseTests.Extended.cs`)로 분할해 저장소 내 모든 C# 파일을 600줄 이하로 정리했습니다.

### 테스트 & 품질
- 2026-12-31 Linux CI 실패 건(`TextDecoderTests.BuildFileUri는_확장경로_UNC_퍼센트리터럴_구분자전용_경계를_안전하게_처리한다`)은 `0ea7cb5`·`f9e3e1e`에서 수정 및 `windows-latest` 러너 전환(`f55df12`) 완료됨을 재확인했습니다.
- `tests/DEFLATE.CustomChart.Tests` 401/401 통과(+1), Python 도구 시험 53/53 통과, `check_docs.py` 242개 링크 유효, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건` (`dump=FRESH`), Release 모드 빌드·`SignatureDumper`(`net8.0`) 경고 0/오류 0. 인게임 실행은 생략.

## [1.4.16] - 2027-01-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 리팩토링
- 플레이 동작은 그대로입니다. 무인 점검(`SmokeTest.SelectAndPlay`)을 네 단계로, 곡 주입(`CreateTrackBlock`)·로딩 화면(`ApplyLoadingUiMetadata`)을 작은 함수로 나눴습니다.
- 개발용 `SignatureDumper`의 긴 함수 두 개와 형식 이름 조건문을 나누고 표로 바꿨습니다.

### 테스트 & 품질
- `SignatureDumper`로 뽑은 C# 파일 819개가 이전과 모두 같습니다. 훅 66개 대상 확인 문제 0건.
- `tests/DEFLATE.CustomChart.Tests` 400개, Python 도구 시험 53개 통과.

## [1.4.15] - 2027-01-01

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 개선
- 같은 곡 폴더를 다른 커스텀 차트 모드와 함께 쓸 수 있게, `info.txt`의 이름표를 일곱 모드가 같은 목록으로 읽습니다. 중국어·일본어로 적은 제목·부제·아티스트 줄을 새로 받고, 일본어 원곡·일러스트 표기는 아티스트로 잘못 읽지 않습니다.

### 리팩토링
- 커스텀 배경음 적용(`EnsureInGameCustomBgm`)과 훅 적용(`SafePatcher.PatchAll`)의 긴 함수를 단계별로 나누고, 멤버 찾기(`Il2CppReflectionHelper`)의 같은 반복 두 벌을 `TryCandidates`로 합쳤습니다.

### 테스트 & 품질
- 곡 정보·ACF 무작위 입력 80,000건을 이전 버전과 견줘, 새로 받는 이름표를 빼면 결과가 같습니다.
- `tests/DEFLATE.CustomChart.Tests` 400개(9개 추가), Python 도구 시험 53개 통과.

## [1.4.14] - 2027-01-01

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 리팩토링
- 리팩토링 중심이며 플레이 동작은 그대로입니다. 곡 자산 읽기(`CustomSongEntry.Assets`), 곡 정보 해석(`SongInfoParser`), 글자 인코딩 판별(`TextDecoder`), 함수 찾기(`Il2CppReflectionHelper`), 레인·판정선 훅(`InGameRhythmHooks.LaneAndLineBar`), 노트 훅(`NoteHooks`)의 긴 함수를 단계별로 나눴습니다.

### 테스트 & 품질
- 무작위 채보·바이트·곡 정보 180,000건을 이전 버전과 견줘 결과가 같습니다.
- `tests/DEFLATE.CustomChart.Tests` 391개, Python 도구 시험 53개 통과.

## [1.4.13] - 2026-12-31

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

### 리팩토링
- `BmsControlFlow.cs`의 100줄 넘는 분기 처리 함수를 `BranchState` 클래스로 나눴습니다. `#RANDOM`·`#IF`·`#SWITCH`를 읽는 결과는 그대로입니다(이전 버전과 제어 구문 6,000개, 실제·무작위 채보 1,500여 개를 견줘 차이 0). 여덟 모드가 namespace만 다른 같은 파일을 씁니다.
- `CustomSongEntry.LoadBgmCoroutine`에서 음원 요청을 만들어 보내는 부분을 `TryStartBgmRequest`로 나눴습니다. 실패하면 로그가 두 종류에서 하나로 줄어듭니다.

### 테스트 & 품질
- CI를 `windows-latest`에서 돌립니다. 지금까지 기록된 최근 CI 실패 다섯 건 중 세 건이 윈도우 경로·파일 잠금 시험이 리눅스에서만 어긋난 것이었습니다. 모드는 윈도우에서만 돕니다.
- `tests/DEFLATE.CustomChart.Tests` 391개 통과.

## [1.4.12] - 2026-12-31

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.5**.

플레이 동작은 그대로이며, 3차 10회차 풀코스 감사·리팩토링(p3 1~9회차) 변경 사항입니다.

### 리팩토링
- **긴 메서드 분리 (`Core/Bms/BmsParser.cs`, `Core/Bms/BmsParser.Timeline.cs`, `Core/CustomSongEntry.cs`, `SignatureDumper/SignatureDumper.Writers.cs`, `Core/ChartDiagnostics.cs`, `Hooks/AssetManagerHooks.cs`):** `Parse`, `HandleBgmObjects`, `ScanFiles`, `WriteTypeDeclaration`, `DumpOnce`, `MainTrackList.Start` 커버 적용 로직을 역할별 헬퍼로 나눴습니다.
- **중복 로직·상수 통합 (`Core/Wrapper/Il2CppReflectionHelper.cs`, `Core/SongAssetRules.cs`, `Core/Bms/BmsParser.cs`):** `TryInvokeDirect`·`ShouldTryCandidate` 헬퍼, 확장/UNC 접두사 상수, `BmsParser.DefaultSampleRate`(`44100`) 상수를 통합했습니다.

### 수정 & 보강
- **예외 격리·Unity 생존 가드 (`Core/CustomSongLibrary.cs`, `Hooks/SongInjectorHooks.cs`, `Core/SmokeTest.cs`):** 재스캔 시 기존 리소스 해제를 엔트리별로 격리하고, `IsCustomBlock` 생존 가드·`DestroySafely` 통합·인게임 프로브 개별 예외 격리를 추가했습니다.
- **업데이트 내성·덤퍼 안전성 (`Core/SafePatcher.cs`, `SignatureDumper/SignatureDumper.cs`):** `IsPatchMethod`의 속성 조회와 `PopulateTypeMembers`의 멤버별 조회를 예외 격리했습니다.
- **성능 최적화 (`SignatureDumper/SignatureDumper.Writers.cs`, `Core/Bms/BmsParser.Timeline.cs`):** `WriteSummaryText` 네임스페이스 단일 패스 집계, `AppendJsonStringArray` 직출력(LINQ 제거), `FirstObjectTick` 스팬 무할당 비교를 적용했습니다.
- **크로스플랫폼 경로·Linux CI 호환성 (`Core/SongAssetRules.cs`, `tests/DEFLATE.CustomChart.Tests/`):** `0ea7cb5`의 확장 경로(`//?/`, `//./`) 처리를 유지하면서 비-Windows 환경의 UNC(`//...`)·Windows 드라이브(`X:/...`) 경로도 `Path.GetFullPath`를 건너뛰도록 보강했고(Windows 동작 불변), 임시 파일 삭제를 `File.Exists`로 가드했습니다.

### 테스트 & 품질
- `tests/DEFLATE.CustomChart.Tests`에 장치 접두사·소문자 드라이브·포워드 슬래시 확장 UNC·`AppendLines` 단파일·`DefaultSampleRate`·BGM 3자리 소문자 01채널 회귀 테스트 8건을 추가했습니다(총 **391개** 통과).
- 4개 언어 `README*.md`의 단위 테스트 수를 `383` → `391`로 동기화했습니다.

## [1.4.11] - 2026-12-31

플레이 동작은 그대로이며, 2차 10회차 풀코스 감사·리팩토링(p2 1~9회차) 변경 사항입니다.

### 리팩토링
- **긴 메서드 분리 (`Core/SmokeTest.cs`, `Core/CustomSongLibrary.cs`, `Hooks/InGameRhythmHooks.cs`, `SignatureDumper/SignatureDumper.cs`):** `SelectAndPlay`, `ProbeInGame`, `Scan`, `RhythmGameController.Start`, `ClearHostTrack`, `AnalyzeType`를 역할별 헬퍼로 나눴습니다.
- **중복 헬퍼 통합 (`Core/Wrapper/ValueConversionHelper.cs`, `Hooks/AssetManagerHooks.cs`):** `TryConvertValue`/`TryAdaptValueForTargetType`의 공통 비-null 변환을 `TryConvertNonNullToTargetType`으로, `Bank_PV_Ctrl` 두 패치의 중복 조회를 `GetPvVideoPlayer`로 통합했습니다.

### 수정 & 보강
- **네이티브 정리·Pointer 비교·소유자 확인 예외 격리 (`Core/CustomSongEntry.Assets.cs`, `Hooks/InGameRhythmHooks.cs`, `Core/SmokeTest.cs`):** `DestroyObjectSafely`/`DisposeWebRequestSafely`/`HasSameUnityPointer`를 도입해 정리·비교 예외가 후속 정리나 루프를 막지 않게 하고, `FindSongListUi`의 `owner.Pointer` 비교를 `try/catch` 안으로 옮겼습니다.
- **리플렉션 진단·덤퍼 내성 보강 (`Core/Wrapper/Il2CppReflectionHelper.cs`, `SignatureDumper/SignatureDumper.Writers.cs`):** 침묵하던 리플렉션 읽기/쓰기 `catch`에 `ModLog.Debug` 로그를 추가하고, `WriteDumpInfo` 공유 읽기(`FileShare.ReadWrite | FileShare.Delete`) 및 네임스페이스 경로 정제(`BuildSafeNamespacePath`)를 적용했습니다.
- **성능 & 문화권 안전성 (`SignatureDumper/SignatureDumper.cs`, `SignatureDumper/SignatureDumper.Writers.cs`, `Core/TextDecoder.cs`):** `ParamArrayAttribute` 판별을 `IsDefined`로 무할당화하고 `WriteSummaryText` 집계를 단일 패스로 줄였으며, `ReadAllBytesShared`의 `CanSeek` 가드·`CodePages` 등록 락·덤퍼 타임스탬프 `InvariantCulture`를 보강했습니다.

### 테스트 & 문서
- `tests/DEFLATE.CustomChart.Tests`에 변환 통합·`ReadAllBytesShared` 쓰기 공유·병렬 `Decode`·AppleDouble/시스템 폴더·확장/UNC URI 경계 회귀 테스트 8건을 추가했습니다(총 **383개** 통과).
- 4개 언어 `README*.md`의 단위 테스트 수를 `375` → `383`으로 동기화했습니다.

## [1.4.10] - 2026-12-31

플레이 동작은 그대로이며, 10회차 풀코스 감사·리팩토링(1~9회차) 변경 사항입니다.

### 리팩토링
- **파서·롱노트·설정 파싱 긴 메서드 분리 (`Core/Bms/BmsParser.cs`, `BmsParser.Timeline.cs`, `BmsParser.LongNotes.cs`, `Core/ModConfigParser.cs`):** `DetectNoteValueWidth`, `CalculateTimeAtTickCore`, `GenerateNotes`, `PairLongNotesFromLnChannels`, `PairLongNotes`, `ParseLines`를 작은 단계별 헬퍼로 나눴습니다.
- **에셋 스캔·인게임 주입·곡 복제·SafePatcher 긴 메서드 분리 (`Core/CustomSongEntry.cs`, `Hooks/InGameRhythmHooks.LaneAndLineBar.cs`, `Hooks/SongInjectorHooks.cs`, `Core/SafePatcher.cs`):** `ScanFiles`, `BuildBmsLaneEvents`, `BuildBmsLineBarEvents`, `MainTrackList.Start` 주입, `WarnBrokenHelpers`를 역할별 메서드로 분리했습니다.
- **중복 코드 통합:** `GroupNotes`, `BmsLaneMapper.MatchGameLane`, `HwaAssetManager.PlayClipOnSource`, `CustomSongEntry.DisposeBgmRequest`, `LoadingSceneHooks.SetLoadingText`로 중복 로직을 하나로 합쳤습니다.

### 수정 & 보강
- **정리 경로 예외 격리 & 디버그 로그 (`Hooks/InGameRhythmHooks.MediaAndPlayback.cs`, `Hooks/SongInjectorHooks.cs`, `Core/CustomSongEntry.Assets.cs`):** 실패 정리(`Destroy`) 예외가 나머지 곡 주입이나 호출부로 새지 않게 격리하고, BGM 실패 콜백 음소거 해제 예외에 디버그 로그를 남겼습니다.
- **커버 텍스처 생존 가드 (`Core/HwaAssetManager.cs`):** `ApplyMetaToGameData`, `ApplyCustomCover`, `ApplyCustomCoverToHierarchy`에서 `sprite.texture != null` 확인을 추가하고, MelonLoader 0.7.5 `Assembly-CSharp.dll` 기준으로 `Decompiled/` 재덤프 및 66훅 대조(`64 OK / 2 SKIP / 문제 0건`)를 완료했습니다.
- **성능 & 문화권 안전성 (`Core/Bms/BmsParser.Timeline.cs`, `BmsParser.LongNotes.cs`, `Hooks/InGameRhythmHooks.LaneAndLineBar.cs`, `SignatureDumper/SignatureDumper.cs`):** `HandleBgmObjects`의 BGM 최소 시각 계산을 단일 패스로 줄이고, `RemoveAll` 델리게이트와 중복 `playingKoreo` 분기를 정리했으며, `SignatureDumper`의 열거형 값 변환에 `CultureInfo.InvariantCulture`를 명시했습니다.
- **파일 I/O 안전성 (`Core/GameCompat.cs`, `Core/CustomSongEntry.cs`):** `appmanifest_3921360.acf` 읽기를 `TextDecoder.ReadAllBytesShared`(쓰기 공유 허용)로 전환하고, `ResolveSongFilePath`를 예외 격리해 잘못된 차트 경로 하나가 나머지 난이도 차트 읽기를 막지 않게 했습니다.

### 테스트 & 문서
- `tests/DEFLATE.CustomChart.Tests`에 리팩토링 경로·`BGM` 지연 경고/복수 제외·`DetectNoteValueWidth`·`ResolveLaneId`·`ReadAllBytesShared`·`ModConfigParser` `null` 줄 회귀 테스트 11건을 추가했습니다(총 **375개** 통과, Linux 크로스플랫폼 안전·`InvariantGlobalization` 유지).
- 4개 언어 `README*.md`의 단위 테스트 수를 `361` → `375`로 동기화했습니다.

## [1.4.9] - 2026-12-30

MelonLoader 0.7.5에서 뜨던 안내가 사라지고, 플레이 동작은 그대로입니다.

### 변경
- **MelonLoader 0.7.5를 확인된 버전으로 등록 (`Core/GameCompat.cs`):** 0.7.5(2026-12-21 정식판)로 켜면 "확인하지 않은 버전" 안내가 나왔습니다. 이제 0.7.5와 0.7.3 모두 안내 없이 켜집니다.

### 리팩토링
- 키음 이름으로 롱노트 짝을 찾는 함수(`BmsParser.LongNotes.cs`)를 표시·레인별 짝 찾기로 나눴습니다. 무작위로 만들거나 일부러 망가뜨린 채보 3,000개에서 고치기 전과 결과가 모두 같습니다.

### 검증
- **게임에서 확인(2026-12-30, MelonLoader 0.7.5):** 자동 점검 PASS(채보 노트 552개 = 게임 552개, 라인바 296, 빠진 노트 0, 배경음·영상 재생, 훅 실패 0).

## [1.4.8] - 2026-12-29

플레이 동작은 그대로이고, 코드 구조만 정리한 버전입니다.

### 리팩토링
- 헤더 읽기(`BmsParser.Header.cs`)와 변속·정지 시간표 만들기(`BmsParser.Timeline.cs`)의 긴 함수를 단계별로 나눴습니다. 무작위 채보 3,000개, 일부러 망가뜨린 채보 1,500개, 설치된 실제 채보 29개에서 고치기 전과 결과가 모두 같습니다.

### 검증
- **게임에서 확인(2026-12-29):** `tools/smoke/run.py` PASS(BMS 552노트 = 게임 552, 라인바 296, 드롭 0, BGM·BGA 재생, 훅 실패 0).

## [1.4.7] - 2026-12-28

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 수정
- **`#SWITCH`의 모든 `#CASE` 노트가 겹쳐 들어가던 문제 (`Core/Bms/BmsControlFlow.cs`):** `#RANDOM`/`#IF`만 알고 `#SWITCH`를 몰랐습니다. 이제 1번(`#SETSWITCH n`이면 n번) `#CASE`만 읽습니다. 이 모드에만 있던 분기 처리(`BranchState`)는 걷어내고 리듬게임 모드 여덟 곳이 함께 쓰는 파일로 바꿨습니다.

### 테스트 & 품질
- 회귀 테스트 1건 추가(총 364건 통과). 무작위로 만든 분기 구조 20만 개를 따로 계산한 답과 맞춰 모두 같았고, 짝이 깨진 입력 30만 개에서 예외가 없었습니다. 설치된 곡에는 분기가 있는 채보가 없어 지금 곡은 달라지지 않습니다.

## [1.4.6] - 2026-12-28

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 수정
- **다른 게임 모드에서 가져온 차트의 롱노트가 단타 두 개로 나오던 문제 (`Core/Bms/BmsParser.LongNotes.cs`):** 롱노트를 `#WAV` 이름으로 알아보는데 모드마다 받는 이름이 달랐습니다. STARGAZER 차트의 `hold 시작`·`hold 끝`을 이제 이 모드도 읽습니다. 쓰던 `홀드 시작`·`홀드 끝`은 그대로입니다.

### 변경
- **점검용 도우미 모드를 본 모드에 합침 (`Core/SmokeTest.cs`, `tools/smoke`):** `SmokeTest=1`이면 타이틀의 `Offline mode`도 모드가 고릅니다. 전에는 자동 점검 때만 넣는 `zz_smoke_offline.dll`이 이 일을 해서 로그에 모드가 두 개로 보였습니다. `SmokeTest=0`(기본)에서는 아무것도 달라지지 않습니다.
- **인게임 실기 (2026-12-27 17:57):** `python tools/smoke/run.py --dll …` PASS(1분 20초), `1 Mod loaded`. BMS 552노트 = 게임 552, 라인바 296, 커스텀 BGM·BGA 재생, 훅 성공 54 / 건너뜀 12 / 실패 0.

### 테스트 & 품질
- 회귀 테스트 2건 추가(총 363건 통과). 무작위 차트 3,900개를 격자 배율·빈 마디·BPM과 마디 길이를 함께 바꾼 변형과 비교해 노트 시각이 모두 같았습니다(최대 오차 0.0003ms).

## [1.4.5] - 2026-12-27

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 수정
- **다른 프로그램이 열어 둔 곡 파일을 못 읽던 문제 (`Core/TextDecoder.cs`):** 편집기나 변환기가 채보·`info.txt`·커버를 쓰기로 열어 둔 채 곡을 고르면 "다른 프로세스에서 사용 중"으로 실패해 채보나 커버 없이 시작했습니다. 이제 열려 있어도 읽습니다. `config.txt`는 전처럼 저장이 끝난 뒤에 읽습니다(반쯤 저장된 파일을 읽으면 아직 안 쓰인 설정이 기본값으로 바뀝니다).
- 회귀 테스트 1건 추가(총 361건 통과).

## [1.4.4] - 2026-12-27

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 값이 0이거나 잘못된 `#STOP` 정의가 엉뚱한 정지로 바뀌던 문제
- **`Core/Bms/BmsParser.Timeline.cs`·`BmsParser.Header.cs`·`BmsDiagnostics.cs`:** `#STOPFF 0`처럼 정의는 있는데 값이 0·음수·읽을 수 없는 글자이면 그 정의를 버렸고, 이어서 "정의가 없는 번호"로 보고 번호 자체를 16진수 정지값(FF → 255)으로 읽었습니다. 정지가 없어야 할 곳에서 뒤의 노트가 모두 밀렸습니다. 이제 버린 번호를 기억해 정지 없이 지나갑니다. 정의가 아예 없는 번호를 16진수로 읽는 옛 방식은 그대로입니다.
- **영향 범위:** 설치된 실제 곡에서는 이런 정의가 없어 노트 시각이 바뀌지 않습니다.

### 테스트 & 품질
- 회귀 테스트 7건 추가(총 360건 통과). 규격 구석 채보 75개와 극단 채보 52개를 커스텀 모드 여덟 곳의 해석기에 똑같이 넣어 대조했고, 이 문제만 갈렸습니다.
- 시스템 언어를 터키어·독일어·태국어·아랍어로 바꿔도 테스트가 모두 통과합니다.
- **인게임 실기 (2026-12-27 16:16, 게시 뒤):** `python tools/smoke/run.py` PASS. BMS 552노트 = 게임 552, 드롭 0, 커스텀 BGM·BGA 재생, 훅 성공 54 / 건너뜀 12 / 실패 0. 이 곡에는 `#STOP`이 없어 위 정지 수정은 게임 안에서 따로 보지 않았습니다.

## [1.4.3] - 2026-12-27

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 커스텀 모드 일곱 곳의 해석기 대조 — 곡 크레딧·설정 낱말
- **원곡·자켓 크레딧이 곡 제목·아티스트를 덮던 문제 (`Core/SongInfoParser.cs`):** 같은 항목은 마지막 값을 쓰므로, 뒤에 적은 `원곡 아티스트`, `Jacket Artist`, `Original Title`이 곡 정보를 덮었습니다. 이제 무시하고, `Album Title`·`앨범 제목`은 앨범으로 읽습니다.
- **설정 파일의 켜기/끄기 낱말을 다른 커스텀 모드와 맞춤 (`Core/ModConfigParser.cs`):** `사용`·`켬`·`끔`·`미사용`·`启用` 등 다른 모드에서 되던 낱말을 받습니다.
- **빌드:** `-p:SkipDeploy=true`로 빌드하면 게임 폴더의 `Mods`에 복사하지 않습니다(검증 빌드가 설치본을 덮어쓰지 않게).

### 테스트 & 품질
- 회귀 테스트 25건 추가(총 353건 통과). 무작위 변속·정지·마디 길이 채보 4,000개(노트 741,960개)를 따로 만든 계산식과 대조해 가장 큰 오차 0.003ms, 깨뜨린 채보 47,000회에서 예외 0.
- `dotnet build -c Release -warnaserror -p:SkipDeploy=true`: 경고 0 / 오류 0. 설치된 곡 정보는 고치기 전과 결과가 같습니다.

## [1.4.2] - 2026-12-26

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 10회차 심층 풀코스 — 확장 경로 URI·음수 난이도·NFD BGM 인식·덤퍼 안전성 보강
- **`Core/SongAssetRules.cs` (`BuildFileUri`):** Windows 확장 길이 경로(`\\?\C:\…`, `\\?\UNC\…`, `\\.\…`)가 `file://?/…` 형태의 잘못된 URI로 변환되던 결함을 수정하고, 구분자만 있는 빈 경로(`//`, `\\`)는 빈 문자열을 반환하도록 가드했습니다.
- **`Core/Bms/BmsParser.Timeline.cs` (`HandleBgmObjects`):** `TextDecoder`를 거치지 않고 `BmsParser.Parse()`를 직접 호출할 때도 `#WAV` 파일명의 자모 분리(NFD) 표기가 NFC `BgmFileName`과 동일하게 매칭되도록 `TextNormalizer.Compose`를 적용했습니다.
- **`Core/SongInfoParser.cs` (`TryParseLevel`):** `hard = -5`, `hard = ★-3` 같은 단독 음수 난이도 표기가 `-`를 건너뛰어 양수(`5`, `3`)로 오인되던 결함을 수정해 읽을 수 없는 난이도로 거부하도록 했습니다.
- **`SignatureDumper/Program.cs` (`AnalyzeMultiplayer`):** 정규식에 `RegexOptions.CultureInvariant` 및 5초 타임아웃(`RegexMatchTimeoutException` 예외 처리)을 추가했습니다.
- **`SignatureDumper/SignatureDumper.Writers.cs` (`SanitizeFileName`, `WriteSummaryText`):** Windows 예약 장치명(`CON`, `PRN`, `AUX`, `NUL`, `CONIN$`, `CONOUT$`, `COM1..9`, `LPT1..9`), 끝 점/공백, 빈 파일명 안전 처리를 추가하고 `ToUpper()`를 `ToUpperInvariant()`로 교체했습니다.
- **문서 동기화 (`README*.md`):** 4개 언어 README의 C# 단위 테스트 수(`321` → `328`)를 현행화했습니다.

### 테스트 & 품질
- `dotnet build -c Release -warnaserror -p:SkipDeploy=true`: 경고 0 / 오류 0.
- `SignatureDumper` Release 빌드(`-warnaserror`): 경고 0 / 오류 0.
- `dotnet test tests/DEFLATE.CustomChart.Tests -c Release`: **328/328** 통과(회귀 테스트 7건 추가), 확장 퍼즈 30,000회(4/4) 통과.
- `python -m unittest discover -s tools -p "test_*.py"`: **53/53** 통과.
- `python tools/check_hook_targets.py` (`64 OK / 2 SKIP`, 문제 0건) · `python tools/check_docs.py` (242개 링크 유효) · `python tools/bump_version.py --check` 통과. **인게임 실기는 미실행.**

## [1.4.1] - 2026-12-26

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 10회차 심층 풀코스 — BMS 3자리 노트폭 오인 방지·비유한 타임라인 경계 가드·문서 동기화
- **`Core/Bms/BmsParser.cs` (`DetectNoteValueWidth`):** `#BPM001 NaN`·`#BPMTAG foo`·`#STOP001 0`·`#STOP001 -5`처럼 값이 유효한 양수 숫자가 아닌 3자리 `#BPMxxx`/`#STOPxxx` 줄이 `noteWidth = 3`으로 감지되어 2자리 차트의 모든 노트가 잘려 사라지던 결함을 수정했습니다(`BmsParser.Header.cs`의 v1.4.0 유효성 기준과 통일).
- **`Core/Bms/BmsParser.Timeline.cs` (`BuildBpmTimeline` / `CalculateTimeAtTickCore`):** 누적 시간 덧셈 오버플로 가드를 `double.IsFinite(prevTime + deltaTime)`로 강화(`stopSec` 가드와 일관화)하고, 동일 틱 정지 직전 시각(`earliestPreStop`) 반환 경로에도 `double.IsFinite` 가드를 추가해 `NaN`/`Infinity` 전파를 차단했습니다.
- **문서 동기화 (`README*.md`):** 4개 언어 README의 C# 단위 테스트 수(`308` → `321`)를 현행화했습니다.

### 테스트 & 품질
- `dotnet build -c Release -warnaserror -p:SkipDeploy=true`: 경고 0 / 오류 0.
- `SignatureDumper` Release 빌드(`-warnaserror`): 경고 0 / 오류 0.
- `dotnet test tests/DEFLATE.CustomChart.Tests -c Release`: **321/321** 통과(회귀 테스트 5건 추가), 확장 퍼즈 30,000회(4/4) 통과.
- `python -m unittest discover -s tools -p "test_*.py"`: **53/53** 통과.
- `python tools/check_hook_targets.py` (`64 OK / 2 SKIP`, 문제 0건) · `python tools/check_docs.py` (242개 링크 유효) · `python tools/bump_version.py --check` 통과. **인게임 실기는 미실행.**

## [1.4.0] - 2026-12-26

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 10회차 풀코스 — BGM 대기 세대 가드·HUD 로그 캐시 리셋·파서 경계값 보강
- **`Core/CustomSongEntry.Assets.cs` (`LoadBgmCoroutine`):** 이미 로딩 중인 BGM을 기다리는 대기 코루틴에도 `_loadGeneration` 세대 가드를 추가해, 대기 중 `ResetLoadedAssets()`가 호출된 뒤 새 클립이나 실패 콜백이 어긋나게 적용되는 경합 조건을 차단했습니다.
- **`Hooks/HUDHooks.cs` / `Hooks/SongListHooks.cs`:** 곡 목록 진입 시 `HUDHooks.ResetLogCache()`를 호출해 상세 로그 모드(`LogLevel >= 1`)에서 곡 재진입 시 이전 곡의 HUD 중복 억제 상태가 잔류하지 않도록 보강했습니다.
- **`Core/Bms/BmsParser.Header.cs`:** `#BPM001 NaN`·`#STOP001 0` 같은 무효 정의 줄이 `diagnostics.BpmKeyWidths`/`StopKeyWidths`에 기록되지 않도록 유효성 검사 통과 후에만 추가하도록 수정했습니다(3자리 `#WAV001` 차트에서 유효한 2자리 `08`/`09` 채널폭 해석 보호).
- **`Core/Bms/BmsParser.Timeline.cs` (`BuildBpmTimeline`):** `#STOP01 1e308`처럼 `stopSec`가 `+Infinity`로 넘치는 극대 정지 값이 `0초`로 무음 축소되지 않고 경고와 함께 상한(`3600.0초`)으로 제한되도록 수정했습니다.

### 테스트 & 품질
- `dotnet test tests/DEFLATE.CustomChart.Tests -c Release`: **316/316** 통과(회귀 테스트 2건 추가).
- `dotnet build -c Release -warnaserror -p:SkipDeploy=true`: 경고 0 / 오류 0.
- `python tools/check_hook_targets.py` (`64 OK / 2 SKIP`, 문제 0건) · `python -m unittest discover -s tools -p "test_*.py"` (**53/53**) · `python tools/check_docs.py` (242개 링크 유효) · `python tools/bump_version.py --check` 통과. **인게임 실기는 미실행.**

## [1.3.8] - 2026-12-24

> **게임에서 확인 (2026-12-25):** 부팅, 훅 성공 54·실패 0, 곡 목록 주입까지. 타이틀의 `Offline mode`는 사람이 눌러야 해서 곡 플레이는 확인하지 않음.

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 10회차 풀코스 감사 — 파서 경계값·BGM 요청 수명·훅 예외 격리
- **`Core/Bms/BmsParser.cs` (`DetectNoteValueWidth`):** 공백/값이 없는 줄(`#WAVXYZ`, `#BPMFOO`, `#STOPPER`, `#BPM001   `, `#WAV001\t`)이 3자리 확장 노트폭(`noteWidth = 3`)으로 오인되지 않도록 `ParseLine`과 동일하게 비공백 값 존재 여부를 확인했습니다.
- **`Core/Bms/BmsParser.Timeline.cs` (`BuildBpmTimeline` / `HandleBgmObjects`):** 비정상 `#STOPxx`(예: `1e300`)로 이후 모든 노트·라인바가 `int.MaxValue` 샘플에 포화되지 않도록 정지 시간 상한(`MaxStopDurationSeconds = 3600.0`)과 경고 기록, `prevTime + stopSec` 유한성 가드를 추가했습니다. `HandleBgmObjects`의 BGM 지연 경고 조건도 `double.IsFinite`로 강화했습니다.
- **`Core/CustomSongEntry.Assets.cs` (`LoadBgmCoroutine`):** `www.SendWebRequest()` 호출 자체를 `try/catch`로 감싸(및 null 반환 검사) 요청 시작 시점 예외 시 `www.Dispose()`·`_isBgmLoading = false`·`onFailed` 통지가 누락되지 않도록 보호하고, 세대 일치 가드(`currentGen == _loadGeneration`)를 일관화했습니다.
- **`Hooks/InGameRhythmHooks.cs` / `Hooks/SongListHooks.cs`:** `RhythmGameController.Start` `Prefix`와 `MainTrackList.GotoSceneData` `Postfix`에 `try/catch` 예외 격리를 추가해 모든 Harmony 훅의 예외가 원본 게임을 중단시키지 않도록 마감했습니다.

### 테스트 & 품질
- `dotnet build -c Release -warnaserror -p:SkipDeploy=true`: 경고 0 / 오류 0 (게임 설치 폴더 미수정).
- `dotnet test tests/DEFLATE.CustomChart.Tests -c Release`: **314/314** 통과(회귀 테스트 6건 추가).
- `python tools/check_hook_targets.py`: 66훅 `64 OK / 2 SKIP`, 문제 0건.
- `python -m unittest discover -s tools -p "test_*.py"`: **53/53** 통과. `check_docs.py`·`bump_version.py --check` 통과. **인게임 실기는 미실행.**

## [1.3.7] - 2026-12-24

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 이름에 `%41` 같은 조각이 든 폴더의 BGM·BGA가 열리지 않던 문제 수정
- **`Core/SongAssetRules.cs` `BuildFileUri`:** `new Uri(path).AbsoluteUri`는 경로 안의 `%41` 같은 조각을 이스케이프로 풀어 버려(.NET 6 실측: `a%41b` → `aAb`) 없는 파일을 요청했습니다. 이제 경로를 구간마다 직접 인코딩하고, 드라이브 문자와 네트워크 폴더(`\\서버`)의 호스트 이름은 그대로 둡니다. 공백·한글·`#`·`?`와 `100%`처럼 뒤에 16진수가 오지 않는 이름의 주소는 이전과 같습니다.
- GRC2 v0.11.5·sxtg2 v1.6.10·STARGAZER에서 먼저 고친 것과 같은 결함입니다.

### 테스트 & 품질
- `dotnet test tests/DEFLATE.CustomChart.Tests`: **308/308** 통과(회귀 테스트 3건 추가), Python **53/53** 통과.
- `dotnet build -c Release -warnaserror`: 경고 0 / 오류 0. `python tools/check_hook_targets.py`: 66훅 `64 OK / 2 SKIP`, 문제 0건. **인게임 실기는 미실행.**

## [1.3.6] - 2026-12-23

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 파서 경계값 & 비동기 실패 콜백 예외 격리 (풀코스 5회차)
- **`Core/Bms/BmsParser.Timeline.cs`:** `BuildBpmTimeline`·`IsConstantBpmTimeline`·`CalculateTimeAtTickCore`·`AddBarLine`에 `float.IsFinite`/`double.IsFinite` 가드를 추가해 비유한 틱·BPM·정지 시간 입력에서도 `NaN`/`Infinity`가 전파되지 않고 안전한 0 이상 유한 값으로 계산되도록 방어했습니다.
- **`Core/CustomSongEntry.Assets.cs`:** `LoadBgmCoroutine`의 `onFailed` 호출 4곳을 `InvokeFailedSafely`로 감싸 `ApplyLoadedBgm`의 `onLoaded` 보호와 일관화했습니다(파괴된 UI 콜백 예외가 코루틴 정리 흐름을 벗어나지 않도록 격리).

### 테스트 & 품질
- `dotnet build -c Release -warnaserror`: 경고 0 / 오류 0.
- `SignatureDumper` Release 빌드(`-warnaserror`): 경고 0 / 오류 0.
- `dotnet test tests/DEFLATE.CustomChart.Tests`: **305/305** 통과(회귀 테스트 1건 추가), Python **53/53** 통과.
- `python tools/check_hook_targets.py`: 66훅 `64 OK / 2 SKIP`, 문제 0건. `check_docs.py`·`bump_version.py --check` 통과. **인게임 실기는 미실행.**

## [1.3.5] - 2026-12-23

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 파서 — 3자리 키음 차트의 변속·정지 (풀코스 5회차, 다른 모드 파서와 대조)
- **변속·정지 위치 (`Core/Bms/BmsParser.Timeline.cs` `ResolveTimelineChannelWidth`):** `#WAV001`처럼 키음 이름이 3자리인 차트에서 2자리 `#BPMxx`/`#STOPxx`를 쓰는 08·09 줄의 길이가 6의 배수면 값을 세 글자씩 끊어 읽었습니다. 변속·정지가 다른 자리로 옮겨지거나 사라져 그 뒤 노트의 시각이 통째로 밀렸습니다(무작위 차트에서 변속만 0.7초, 변속·정지·변박을 섞으면 12초까지). 이제 파일에 적힌 정의 이름이 전부 2자리면 데이터도 2자리로 읽습니다. iBMSC 계열 편집기는 3자리 차트에서도 이 줄들을 2자리로 저장합니다.
- **표시용 지시어 (`IsNonSlotWavDirective`, `IsBpmRangeDirective`):** `#WAVPAN`·`#BPMMAX`·`#BPMMIN` 줄이 있는 2자리 차트를 3자리로 잘못 판정해 노트가 사라지던 문제를 고쳤습니다.
- 변속·정지가 없는 차트와 이름을 3자리(`#BPM001`)로 적은 차트의 결과는 그대로입니다. 실제 차트의 결과도 v1.3.4와 같습니다.

### 테스트 & 품질
- `dotnet build -c Release -warnaserror`: 경고 0 / 오류 0.
- `dotnet test tests/DEFLATE.CustomChart.Tests`: **304/304** 통과(회귀 테스트 4건 추가), Python **53/53** 통과.
- `python tools/check_hook_targets.py`: 66훅 `64 OK / 2 SKIP`, 문제 0건. `check_docs.py`·`bump_version.py --check` 통과.
- 무작위 차트(변속·정지·변박·3자리·겹친 줄 조합별 40~120개)의 노트 시각이 독립 기준 계산과 0.01ms 안에서 일치. **인게임 실기는 미실행.**

## [1.3.4] - 2026-12-21

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 정확성 · 예외 격리 · 업데이트 내성 · 도구/문서 정합성 (풀코스 5회차)
- **`Hooks/InGameRhythmHooks.cs` / `Hooks/InGameRhythmHooks.MediaAndPlayback.cs`:**
  - `EnsureInGameCustomBgm` 비동기 BGM 로딩 콜백에 `_inGamePlayGeneration` 세대 가드를 추가해, 이전 곡의 지연 콜백이 다음 곡의 `_inGameBgmLoadPending`을 조기 해제하거나 로딩 중 `audioCom.mute`를 풀던 경합 조건을 차단했습니다.
  - `ClearHostTrack`의 백업 트랙 중복 확인에 `saved.Track != null` 가드를 추가했습니다.
- **`Core/HwaAssetManager.cs`:** `LoadCustomBgmForEntryCoroutine`의 `requestedEntry == null` 조기 반환 경로에서도 `onFailed` 콜백 예외를 격리해 코루틴 이탈을 방지했습니다(하단 경로와 일관화).
- **`Core/ChartDiagnostics.cs`:** `DumpLane`의 `laneType` 직접 접근 람다(`() => lane.laneType`)를 `null`로 바꿔 `InGameRhythmHooks.ReadLaneTypeValue`와 동일하게 열거형 타입 의존을 제거했습니다.
- **`tools/bump_version.py`:** `CHANGELOG_TEMPLATE`에 구 Build `26402105`가 하드코딩돼 있던 문제를 `Core/GameCompat.cs`의 `Reference*` 상수 동적 로드로 수정하고 회귀 테스트(`test_changelog_template_uses_game_compat_reference`)를 추가했습니다.
- **문서 동기화:** 4개 언어 `README*.md`의 테스트 수(`295/52` → `300/53`)와 `BlockSave` 차단 목록(`GameDataCloudSync.StartUpload` 추가), `docs/handover/rationale-and-design.md`의 훅 대조 기준(`Build 27472588`, `64 OK / 2 SKIP`)을 갱신했습니다.

### 테스트 & 품질
- `dotnet build -c Release -warnaserror`: 경고 0 / 오류 0 (Build `27472588` `Il2CppAssemblies` 기준).
- `SignatureDumper` Release 빌드(`-warnaserror`): 경고 0 / 오류 0.
- `dotnet test tests/DEFLATE.CustomChart.Tests`: **300/300** 통과.
- `python -m unittest discover -s tools -p "test_*.py"`: **53/53** 통과.
- `python tools/check_hook_targets.py`: 66훅 `64 OK / 2 SKIP`, 문제 0건.
- `python tools/check_docs.py` 및 `python tools/bump_version.py --check`: 통과.
- 인게임 실기는 미실행(직전 v1.3.3에서 Build `27472588` 무인 스모크 PASS).

## [1.3.3] - 2026-12-19

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `27472588`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 무인 스모크 테스트 — 곡 목록 UI·플레이 버튼 경로로 전환 (`Core/SmokeTest.cs`, `Core/SmokeNavigation.cs`)
v1.3.2에 남긴 한계(새 빌드에서 스모크가 커스텀 곡을 켜지 못함)를 풀었습니다. 게임에서 **`[SmokeTest] PASS`** 를 확인했습니다(아래).
- **곡 고르기:** `MainTrackList.Next()`/`Last()` 대신 사용자가 목록에서 고르는 것과 같은 `FavControl.SelectItem(위치)`를 부릅니다. 새 빌드에서 커스텀 곡을 켜는 `TrackListBlockCtrl.SetSelected`는 이 경로에서만 불립니다. 위치는 `FavControl.items`의 블록 `UniqueID`(모드가 커스텀 곡을 켜는 판정과 같은 ID), 못 읽으면 `IndexInTrackList`로 찾습니다(`SmokeNavigation.FindCustomItemPosition`, 정렬로 UI 순서가 달라도 맞음). 켜진 `FavControl`이 없으면 타이틀 화면의 곡 목록(#1)으로 보고 `Offline mode` 뒤의 새 목록을 기다립니다.
- **화면이 자리 잡은 뒤 고르기:** 게임은 곡 목록에 들어온 뒤 `FavControl.DelayedStart`에서 정렬 복원 → `InitializeList` → 지난번 곡 `SelectItem`을 늦게 합니다. 목록 준비 3초 만에 고르면 이 복원에 덮였습니다(활성 True → 10초 뒤 False). 이제 `canEnterGameplay`·복원·이동이 끝날 때까지(최대 20초) 기다리고, 고른 뒤 3초 동안 선택(커스텀 곡 활성 + `NowIndex`)이 유지되는지 확인해 최대 3번 다시 고릅니다. 상태 줄(`NowIndex`·활성·`canEnterGameplay`·`isMoving` 등)을 로그에 남깁니다.
- **플레이 버튼 경로:** `MainTrackList.GotoSceneData()` 직접 호출 대신 `FavControl.GotoGameplayScene()`(→ `DelayedSceneTransition` → 저장 → 로딩 씬)을 부릅니다. 예전 방식이 로딩 씬을 건너뛰던 한계가 사라졌습니다. 30초 안에 인게임이 시작되지 않으면(잠금·난이도 가드 등) FAIL로 기록합니다.
- **판정에서 `MainTrackList.hasKoreHandle` 제외:** 새 빌드는 곡 데이터를 `FavControl.changeTrack` → `GameData.SetTargetKore`로 로드해 이 값이 True가 되지 않습니다(선택 유지 30초 동안 계속 False). 상태 줄에만 남깁니다.
- v1.3.2의 `SmokeNavigation.Direction`/`MaxSteps`(순환하지 않는 `Next()`/`Last()` 대응)는 이동 방식이 바뀌어 지웠습니다.

### 실기 확인 (2026-12-19 20:41)
- `[SmokeTest] PASS — 커스텀 곡 활성=True | BGM 커스텀=True('music') 재생중=True t=8.8→9.8s | BMS 노트 주입 552개/9레인 (차트 552개) · 라인바 296개 · 드롭 0개 | 게임 AllNoteCount 552 | 활성 노트 4 | BGA=OK | 컨텍스트=인게임 | 훅 실패 0 (적용 54)` — 타이틀 목록 대기 → `Offline mode` → 곡 목록 UI 준비 → 1번째 시도에서 선택 유지 → 플레이 버튼 → 로딩 씬 → 인게임.

### 테스트 & 품질
- `dotnet build -c Release` 경고 0 / 오류 0 (Build `27472588` `Il2CppAssemblies` 기준).
- `dotnet test tests/DEFLATE.CustomChart.Tests` 300/300(스모크 위치 찾기 5개로 교체), `python -m unittest discover -s tools -p "test_*.py"` 52/52 통과.
- `python tools/check_hook_targets.py` 66훅 `64 OK / 2 SKIP`, `check_docs.py`·`bump_version.py --check` 통과.

## [1.3.2] - 2026-12-19

기준 게임 빌드: DEFLATE **1.2** (Steam Build **`27472588`**, `GameAssembly.dll` 2026-12-18), Unity `2022.3.62f2`, MelonLoader **0.7.3**. 이전 기준 `26402105`에서 올렸습니다.

### Build `27472588` ISIL 사전 분석 & 클라우드 업로드 우회 차단
- **`Hooks/NoteHooks.cs` (`GameDataCloudSync_StartUpload_Patch`):** `dump_game_isil`로 분석한 Build `27472588` ISIL에서 신규 중앙 업로드 진입점 `GameDataCloudSync.StartUpload(bool isAutomatic, Action<bool, string> onComplete = null)`이 `<ShowConflictDialog>b__66_0`, `<AutoUploadDelayedCoroutine>d__73.MoveNext`, `<CheckRoutine>d__90.MoveNext`(2곳)에서 기존 `UploadLatestSave`/`KeepLocalSave`를 거치지 않고 직접 호출되는 것을 확인했습니다. `BlockSave=1` 또는 커스텀 곡 활성 시 우회 업로드되지 않도록 문자열 대상 `"StartUpload"` + `Prepare()` 가드 + `BlockCloudCallbackPrefix` 훅을 추가했습니다(구 빌드 `26402105`에서도 `Prepare()`가 안전하게 건너뜀).
- **Build `27472588` ISIL 점검 결과:**
  - `FavControl.PlayAudioWhenReady`: 2인자 `(audioSource, clip)` → **3인자** `(audioSource, clip, int requestVersion)`으로 확장됨. 기존 Prefix는 `audioSource`와 `ref clip`만 바인딩하므로 Harmony 바인딩은 유지됨.
  - `RhythmGameController.LoadKoreographyEvents`(9회 호출), `<WaitAndInitialize>d__285.MoveNext`(9회 호출), `LoadDropEventTimesFromKore` 등 핵심 BMS 노트 주입 경로 및 나머지 63개 `Assembly-CSharp` 훅 대상 시그니처 정상 유지.
  - 신규 `RhythmGameController.PreloadClipIfUnloaded(AudioClip)`은 `loadState == Unloaded`일 때만 `LoadAudioData()`를 호출하므로 커스텀 클립을 덮어쓰지 않음.

### Build `27472588` Interop 재생성 & 실기 확인 (2026-12-19)
- 게임을 Steam으로 1회 실행해 `MelonLoader/Il2CppAssemblies/`를 재생성(819타입)하고 `SignatureDumper`로 재덤프했습니다. `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`(문제 0) — 위에서 예상한 `StartUpload` `MISSING`이 해소됐습니다.
- **`Core/GameCompat.cs`:** 기준 Steam Build를 `26402105` → **`27472588`**로 올렸습니다. 게임 로그 `[GameCompat] … → 일치`.
- **실기:** `[SafePatcher] 성공 54 / 건너뜀(Prepare=false) 12 / 실패 0 (총 66)` — 건너뛴 12개는 모두 `LogLevel=0`·`NoteSway=False` 설정 가드입니다. 사용자가 곡 목록에서 커스텀 곡 `どりーむもーど`(Easy)를 직접 골라 끝까지 플레이: `[커스텀 차트] … BMS 노트 552개 → 주입 … 라인바 296 | 음악 'music' 44100Hz | BGA 있음`, 주입 누락 경고 없음. v1.1.4 이후 처음으로 게임에서 돌린 버전입니다.

### 무인 스모크 테스트 — 새 빌드의 곡 목록 이동 대응 (`Core/SmokeTest.cs`, 신규 `Core/SmokeNavigation.cs`)
- **순환하지 않는 `Next()`/`Last()`:** Build `27472588`의 `MainTrackList.Next()`는 `NowIndex + 1 < tracks.Length`일 때만, `Last()`는 `NowIndex >= 1`일 때만 움직입니다(ISIL 확인). 스모크 테스트는 목록이 순환한다고 보고 '가까운 쪽'으로 `Last()`를 골라 0번에서 헛돌았고, 이를 '타이틀 로그인 메뉴 대기'로 안내해 FAIL했습니다. 목표 쪽으로 곧게 가도록 바꾸고(`SmokeNavigation.Direction`), 이동 상한을 목록 길이 이상으로 잡았습니다(`SmokeNavigation.MaxSteps`). 단위 테스트 8개 추가(303개).
- **곡 데이터 없이 플레이 확정 금지:** 이동을 고치자 타이틀 배경용 목록(#1)에서도 커서가 커스텀 곡까지 가고, Koreography 핸들 없이 `GotoSceneData()`를 불러 네이티브 `NullReferenceException`이 났습니다. 이제 핸들과 커스텀 곡 활성이 둘 다 준비되지 않으면 플레이를 확정하지 않고 새 곡 목록(`Offline mode` 선택 후 #2)을 기다립니다. 예전 PASS 로그는 모두 둘 다 `True`였습니다.
- **남은 한계:** 새 빌드에서 커스텀 곡을 켜는 `TrackListBlockCtrl.SetSelected`는 곡 목록 UI(`FavControl.SelectItem`·`RefreshSelectionVisuals` 등)만 부르고 `MainTrackList.Next()`/`ChangeTrack()`은 부르지 않습니다. 그래서 스모크 테스트는 실제 곡 선택 목록(#2)에서도 `커스텀 곡 활성 False`로 기다리다 FAIL합니다(모드 본체 문제 아님 — 위 실기 확인). 다음 과제: 스모크 이동을 `FavControl` 경로로 바꾸기([dead-ends.md](docs/handover/dead-ends.md) §5-25).

### 테스트 & 품질
- `dotnet build -c Release` 경고 0 / 오류 0 (Build `27472588` `Il2CppAssemblies` 기준).
- `dotnet test tests/DEFLATE.CustomChart.Tests` 303/303, `python -m unittest discover -s tools -p "test_*.py"` 52/52 통과.
- `python tools/check_docs.py` 및 `python tools/bump_version.py --check` 통과.
- `python tools/check_hook_targets.py`: 재덤프(Build `27472588`) 기준 66훅 `64 OK / 2 SKIP`, 문제 0건.

## [1.3.1] - 2026-12-17

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

풀코스 5회 반복(2026-12-17)으로 모은 변경입니다. 모드 DLL에 들어간 변경은 3회차(`SafePatcher` 사전 JIT 경고 범위 확대, 경고만 늘어남)와 5회차(BMS 진단 경고 문구)뿐이고, 나머지는 테스트·오프라인 도구(훅 대조기·SignatureDumper·릴리스 스크립트)·문서입니다. 게임에서는 아직 돌려 보지 않았습니다(마지막 실기 v1.1.4).

### 풀코스 1회차 — 릴리스 도구의 AGENTS.md 실기 상태 마커 누락
- **`tools/bump_version.py`:** `AGENTS.md` 실기 확인 상태 줄의 `현행(vX.Y.Z)` 마커를 갱신·검사 대상에 넣었습니다. v1.3.0 릴리스 때 이 마커만 갱신 대상 밖이라 `현행(v1.2.19)`로 남아 있었습니다(이제 `--check`가 잡음).
- **`tools/test_bump_version.py`:** 위 마커 불일치 검출 테스트를 추가하고, `--next` CLI 테스트가 테스트 출력에 `갱신: …` 줄을 흘리던 것을 `redirect_stdout`으로 막았습니다.
- **`AGENTS.md`:** 실기 상태 마커를 `현행(v1.3.0)`으로 바로잡고, 릴리즈 명령 주석의 버전 위치 수를 7곳으로 고쳤습니다.

### 풀코스 2회차 — BMS 분기 지시어 회귀 테스트
- **`tests/…/BmsParserTests.cs`:** `#ELSEIF`(앞 분기를 이미 골랐으면 같은 값이라도 건너뜀)와 비활성 분기 안의 중첩 `#IF`/`#ELSE`(통째로 무시) 테스트 2개를 추가했습니다. 지금까지 `#IF`/`#ELSE`/`#SETRANDOM`만 테스트돼 있었습니다. 파서 코드는 바꾸지 않았습니다(두 테스트 모두 기존 동작으로 통과).

### 풀코스 3회차 — 중첩 패치 클래스 보조 메서드 사전 JIT 검사
- **`Core/SafePatcher.cs`:** 게임 업데이트로 깨진 헬퍼를 시작 로그에서 알리는 `WarnBrokenHelpers`가 최상위 타입만 보고, 패치 사전 JIT(`TryPrejitPatchMethods`)는 Prefix/Postfix만 봐서 **중첩 패치 클래스 안의 보조 메서드**(`MainTrackList_Start_InjectCopy_Patch.CreateTrackBlock`/`ScanOriginalTracks`, `…ReplaceLaneEventsFromTrackAtSample_Patch.BuildBmsLineBarEvents`, `…ChangeDrumModeScore_Patch.PopulateCustomDropEvents`, `MainTrackList_GotoSceneData_Patch.ApplyCustomDiffDisplay` 등 17개)는 어느 검사에도 걸리지 않았습니다. 이제 `…Hooks` 네임스페이스의 중첩 타입도 검사하되 이미 본 패치 메서드와 `Prepare`/`TargetMethod(s)`/`Cleanup`은 건너뛰고, 경고에 `바깥클래스.패치클래스.메서드`를 적습니다. 경고만 하며 훅 적용 여부는 바뀌지 않습니다.
- 매 프레임 훅(`NoteObject_UpdateNotePosition_Patch`)과 훅별 `Prepare()` 가드 분포를 다시 점검했고 고칠 것 없음.

### 풀코스 4회차 — 오프라인 도구(훅 대조기·SignatureDumper·release.ps1)와 인수인계 문서
- **`tools/check_hook_targets.py` — 낡은 덤프 검출(`STALE_DUMP`):** 대조기는 `Decompiled/`가 지금 게임 어셈블리로 만든 것인지 몰라서, 게임·MelonLoader 업데이트 뒤 재덤프를 잊으면 옛 덤프와 비교해 "모든 훅 일치"를 냈습니다. 이제 `SignatureDumper`가 덤프 폴더에 `dump-info.json`(원본 경로·SHA256·크기·수정 시각·타입 수·덤프 시각)을 남기고, 대조기가 원본의 지금 SHA256과 다르면 `STALE_DUMP`로 실패합니다. 기록이 없는 예전 덤프나 원본이 없는 PC는 안내만 합니다.
- **`tools/check_hook_targets.py` — 못 읽는 특성 보고(`UNPARSED`):** `PATCH_RE` 형식이 아닌 `[HarmonyPatch …]`(`MethodType` 지정, 맨 `[HarmonyPatch]`+`TargetMethod` 등)는 총 개수에서 조용히 빠졌습니다. 이제 `파일:줄`과 함께 문제로 셉니다(지금 65개는 모두 해석됨).
- **`SignatureDumper/`:** 위 `dump-info.json` 기록(`WriteDumpInfo`, BOM 없는 UTF-8). 실제 게임 어셈블리로 재덤프한 결과 이전(11-19) 덤프 809개 파일과 바이트 단위로 같았습니다.
- **`tools/release.ps1`:** ① 릴리스 노트 초안을 BOM 없는 UTF-8로 씁니다 — PS 5.1 `Set-Content -Encoding utf8`이 BOM을 붙여 GitHub 릴리스 본문이 U+FEFF로 시작하고 있었습니다(v1.3.0 본문에서 확인, 지난 본문은 그대로 둠). ② `-Publish`가 게시 뒤 remote `local`(백업 미러)이 있으면 `main`과 태그도 푸시합니다(실패해도 경고만). 미러는 v1.3.0 태그와 그 뒤 4커밋이 빠져 있었고 이번에 맞췄습니다.
- **테스트:** 대조기 3개(`UNPARSED`, 덤프 신선도, Python·C# 파일 이름 일치)·릴리스 스크립트 2개(노트 BOM 없음, 미러 푸시가 게시 뒤·비치명) 추가 → Python 52개.
- **문서:** `AGENTS.md` 규칙 1에 DepotDownloader 롤백·`.acf` 현재 값, 규칙 2에 덤프 신선도·`Decompiled/` 커밋 금지를 보충(인수인계 6대 항목 ①②). `update-playbook.md` 3단계 상태 목록에 빠져 있던 `PARAM_TYPE`·`ARGS_AMBIGUOUS`와 새 `UNPARSED`·`STALE_DUMP`를 추가, `rationale-and-design.md` §⑨의 CI 설명을 실제 워크플로와 맞춤.
- CI 워크플로(`offline-tests.yml`)는 다시 읽었고 고칠 것 없음(최근 실행 모두 성공).

### 풀코스 5회차 — 남은 Core 파일·프로젝트 설정 감사, BMS 진단 문구
- **`Core/Bms/BmsDiagnostics.cs`:** 읽을 수 없는 마디 배율이 5개를 넘을 때 나머지를 `외 N종`으로 적었습니다. 항목 하나가 마디 줄 하나라 `외 N개`가 맞습니다(채널·번호 묶음의 `종`과 혼동). 회귀 테스트 1개 추가.
- 앞 회차에서 안 본 `Core/Wrapper/MemberLookup.cs`·`HookArgs.cs`·`Il2CppReflectionHelper.cs`(캐시·구조적 실패 기억)·`Core/GameCompat.cs`·`SteamManifestParser.cs`·`ModConfig.cs`·`DeflateMod.cs`·`SmokeTest.cs`, 두 `.csproj`·`.slnx`·`AssemblyInfo.cs`, 사용자용 `README.md`를 읽었고 그 밖에 고칠 것 없음.

### 테스트 & 품질
- C# 단위 테스트 **295개**(`295/295`, v1.3.0 대비 +3) + Python 툴링 `unittest` **52개**(`52/52`, +6) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `SignatureDumper` 빌드 경고 0, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP, 덤프 원본 SHA256 일치), `check_docs.py` 링크 모두 유효.

## [1.3.0] - 2026-12-17

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 마이너 버전 업(v1.2.19 → v1.3.0) 및 전수 검증 재배포
- 패치 번호가 10을 넘긴 `v1.2.19`를 마이너 버전 `v1.3.0`으로 올리고, 전수 감사(개선 필요 사항 0건 확인) 및 전체 빌드·테스트·훅 대조 검증을 거쳐 재배포했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 62개 링크 모두 유효.

## [1.2.19] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 20연속 심층 감사(v1.2.0~v1.2.19) 마감 및 인수인계·문서 정합성 최종 정리
- **`docs/handover/environment-and-build.md`:** `tools/bump_version.py --next` 패치 50 롤오버 규칙(`1.1.85` → `1.2.0`)을 릴리즈 문서에 반영했습니다.
- **`docs/README.md` & `AGENTS.md`:** `dead-ends.md` 함정 개수 고정 표기(23가지)를 일반 표현으로 정비하고, `AGENTS.md`의 실기 확인 상태(마지막 실기 v1.1.4, v1.1.5~v1.2.19 오프라인 검증)와 인수인계 6대 항목 정합성을 최종 확인했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`, v1.1.85 대비 +10건) + Python 툴링 `unittest` **46개**(`46/46`, +2건) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 62개 링크 모두 유효.

## [1.2.18] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### SignatureDumper 디렉터리 생성 캐싱 및 문서 검사기 삭제 파일 방어
- **`SignatureDumper/SignatureDumper.Writers.cs` & `Program.cs`:** 개별 `.cs` 출력 시 매 타입마다 `Directory.CreateDirectory`를 반복 호출하던 병목을 `HashSet<string>` 캐시로 제거하고, `AnalyzeMultiplayer`의 파일 읽기 예외를 파일 단위로 격리했습니다.
- **`tools/check_docs.py` & `tools/test_bump_version.py`:** `git ls-files` 결과에서 작업 트리상 삭제된 파일을 걸러내도록 `os.path.isfile` 가드를 추가하고, `next_version`의 잘못된 `patch_limit` 경계 테스트를 보강했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.17] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 클라우드 세이브 차단 콜백 예외 격리 및 NoteSway 0-오프셋 핫패스 최적화
- **`Hooks/NoteHooks.cs`:** `BlockCloudCallbackPrefix`에서 게임 콜백 호출이 예외를 던져 바깥 `catch → return true`로 낙하해 원본 클라우드 업로드가 실행되는 가능성을 차단하기 위해 콜백 호출을 내부 `try/catch`로 격리했습니다.
- `NoteObject_UpdateNotePosition_Patch`에서 `swayOffset == 0f`일 때 불필요한 `transform.localPosition` IL2CPP 읽기/쓰기를 건너뛰도록 최적화하고, `NoteSpeedChaos` 시드 계산에 `unchecked`를 명시했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.16] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 로딩·HUD·키 가이드 훅 스프라이트 생존 검사 및 중복 IL2CPP 조회 제거
- **`Hooks/LoadingSceneHooks.cs`:** 커버 스프라이트 대입 전 `texture != null` 생존 검사와 동일 스프라이트 중복 대입 방지를 추가하고, 불필요한 `new HwaMetaInfo()` 폴백 할당을 제거했습니다.
- **`Hooks/HUDHooks.cs` & `Hooks/KeyIndicatorHooks.cs`:** `cachedCover`와 `gameObject`의 중복 IL2CPP 프로퍼티 조회를 단일 로컬 변수로 정리하고, 이미 비활성화된 `Key_indicator`에 대한 중복 `SetActive(false)` 호출을 생략했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.15] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 곡 목록 훅 리플렉션 내성 통일 및 주입 루프 용량·null 안전성 보강
- **`Hooks/SongInjectorHooks.cs`:** 사본 생성 리스트 초기 용량(`pending.Count`) 지정, `injectWatch.Stop()` 정밀화, `CreateTrackBlock` 오류 로그의 `entry.Meta?.Title ?? entry.FolderName` null 방어를 통일했습니다.
- **`Hooks/SongListHooks.cs`:** `GoToTrack` 디버그 훅의 `TrackTitle`/`uniqueID` 직접 접근을 `Il2CppReflectionHelper.GetValueResilient`로 통일하고, 불필요한 `new HwaMetaInfo()` 폴백 할당을 제거했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.14] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### AssetManagerHooks 지연 IL2CPP 읽기 및 중복 프로퍼티 조회 제거
- **`Hooks/AssetManagerHooks.cs`:** `EnforceCustomBgaUrl`에서 `LogLevel=0`일 때도 `player.gameObject.name`을 읽던 비용을 `ModLog.Verbose` 지연 보간 안으로 옮겼습니다.
- `TrackAssetManager_LoadAudioClip_Patch`, `Panel_Result_GetPreviewClip_Patch`, `Panel_Result_Awake_Patch`의 중복 `Active`/`CustomBgmClip`/`CurrentMeta` 조회를 단일 로컬 변수로 정리했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.13] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 라인바 페이로드 딕셔너리 지연 할당 및 BGA 로그 IL2CPP 지연 읽기
- **`Hooks/InGameRhythmHooks.LaneAndLineBar.cs`:** `BuildBmsLaneEvents`/`BuildBmsLineBarEvents`에 `Notes`/`BarLines` null 가드를 추가하고, 원본 라인바가 비어 있을 때 페이로드 분류 딕셔너리 3종의 불필요한 할당을 지연시켰습니다. `DescribePayload` 숫자 포맷도 `CultureInfo.InvariantCulture`로 통일했습니다.
- **`Hooks/InGameRhythmHooks.MediaAndPlayback.cs`:** `PlayVideoWithOffset`에서 `LogLevel=0`일 때도 매번 `player.url` IL2CPP 프로퍼티를 읽던 비용을 `ModLog.Verbose` 지연 보간 안으로 옮겼습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.12] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 인게임 드롭 노트 음수 샘플 클램프 및 숙주 트랙 원복 null 가드
- **`Hooks/InGameRhythmHooks.cs`:** `ClearHostTrack`/`RestoreHostTracks`에 `track`/`mEventList`/`backup` null 가드를 추가하고, `PopulateCustomDropEvents`의 `bmsChart.Notes` null 가드와 음수 샘플 0 클램프를 보강했습니다.
- `_summaryLaneCounts`를 대소문자 무시(`OrdinalIgnoreCase`)로 통일하고 요약 로그 숫자 포맷에 `CultureInfo.InvariantCulture`를 적용했습니다.

### 테스트 & 품질
- C# 단위 테스트 **292개**(`292/292`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.11] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 텍스트 디코더 null 가드·인코딩 재사용 및 정규화 고속 분기
- **`Core/TextDecoder.cs`:** `AppendLines`의 `lines == null` 가드와 `OddRatioAsShiftJis`/`OddRatioAsCp949`의 null·빈 배열 가드를 추가하고, `DetectBomEncoding`의 `UTF8Encoding(false)`를 정적 `Utf8NoBom` 인스턴스로 재사용했습니다.
- **`Core/TextNormalizer.cs`:** `TryComposePair`에 `c > 0x309A` 조기 반환을 추가해 완성형 한글·한자·전각 문자가 결합 조건 분기를 타지 않고 즉시 통과하도록 최적화했습니다.

### 테스트 & 품질
- `LaneAndEncodingTests`에 `TextDecoder` 비율 헬퍼 null/빈 배열 가드 테스트 1건 추가(C# 단위 테스트 **292개**, `292/292` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.10] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### SafePatcher 타입 로드 예외 격리 및 스모크 테스트 드롭 노트 집계 버그 수정
- **`Core/SafePatcher.cs`:** `TryPrejitPatchMethods`, `WarnBrokenHelpers`, `FilterHarmonyPatchTypes`의 `GetMethods`/`GetCustomAttributes` 호출을 타입별 `try/catch`로 감싸 게임 업데이트로 특정 타입 로드가 깨져도 나머지 패치 수집과 헬퍼 검사가 중단되지 않도록 내성을 강화했습니다.
- **`Core/SmokeTest.cs` & `Core/ChartDiagnostics.cs`:** 드롭 노트가 포함된 커스텀 차트에서 `_injectedLaneEvents`만 비교해 거짓 FAIL이 발생하던 문제를 `_injectedLaneEvents + _injectedDropEvents` 합산으로 수정하고, `ChartDiagnostics.DumpOnce`의 시간 포맷에 `CultureInfo.InvariantCulture`를 적용했습니다.

### 테스트 & 품질
- C# 단위 테스트 **291개**(`291/291`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.9] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 설정 실수 소수점 콤마 지원 및 ACF 파서 무정규식 최적화
- **`Core/ModConfigParser.cs`:** `TryParseFloat`가 단일 콤마 소수점 표기(`0,8`)를 BMS 파서와 동일하게 허용하도록 개선하고, `SuggestKey`에 길이 차이 조기 가지치기를 추가해 불필요한 편집 거리 배열 할당을 줄였습니다.
- **`Core/SteamManifestParser.cs`:** `ReadAcfValue`의 `Regex.Match`를 정적 `LineBreaks` 기반 무정규식 라인 스캐너로 교체해 정규식 컴파일 비용과 백트래킹 위험을 제거했습니다.

### 테스트 & 품질
- `ConfigAndWrapperTests`에 `ModConfigParser` 소수점 콤마 실수값 파싱 테스트 1건 추가(C# 단위 테스트 **291개**, `291/291` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.8] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 프리뷰 BGM 코루틴 예외 격리 및 보간 로그 문화권 통일
- **`Core/HwaAssetManager.cs`:** `LoadCustomBgmForEntryCoroutine`의 `requireStillActive` 경로에서 `AudioSource` 재생 적용과 `onLoaded`/`onFailed` 콜백을 `try/catch`로 격리해 씬 전환 중 파괴된 `AudioSource`로 인한 코루틴 중단을 방지했습니다.
- **`Core/ModLog.cs` & `Core/DeflateMod.cs`:** `VerboseHandler`/`DebugHandler`에 `CultureInfo.InvariantCulture`를 적용해 로캘과 무관한 일관된 로그 출력을 보장하고, `DeflateMod.OnSceneWasLoaded`에 예외 격리를 추가했습니다.

### 테스트 & 품질
- C# 단위 테스트 **290개**(`290/290`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.7] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 차트 파일명 난이도 플랫폼 독립 판정 및 라이브러리/매처 null 방어
- **`Core/SongInfoParser.cs`:** `DetectChartDifficultyFromFileName`이 `\`·`/` 양쪽 구분자를 직접 분리하도록 수정해 Linux CI에서도 Windows 백슬래시 디렉터리명(`C:\easy_pack\song_hard.bms`)이 난이도로 오분류되지 않게 개선했습니다.
- **`Core/InjectedCloneMatcher.cs` & `Core/CustomSongLibrary.cs`:** `Pick`의 `albumOf`/`folderOf` 델리게이트 null 가드와 `Initialize`의 `GameRootDirectory` 빈 경로 가드를 추가했습니다.

### 테스트 & 품질
- `SongAssetRulesTests`에 백슬래시 디렉터리명 무시 난이도 판별 테스트 1건 추가(C# 단위 테스트 **290개**, `290/290` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.6] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 커버·BGA 선별 플랫폼 독립 경로 분리 및 BGM 캐시 콜백 예외 격리
- **`Core/SongAssetRules.cs`:** `CoverRank`/`BgaRank`가 `Path.GetFileNameWithoutExtension` 대신 `SplitFileNameAndExtension`(`\`·`/` 양쪽 지원)을 사용하도록 통합해 Linux 환경에서도 백슬래시 디렉터리명이 파일명 키워드로 오판되지 않게 하고, `FindByComposedName`에 `null`/빈 항목 가드를 추가했습니다.
- **`Core/CustomSongEntry.Assets.cs`:** `ApplyLoadedBgm`의 `onLoaded` 콜백 호출을 `try/catch`로 격리해 캐시 히트 경로에서 콜백 예외로 코루틴이 중단되지 않도록 보강했습니다.

### 테스트 & 품질
- `SongAssetRulesTests`에 백슬래시 디렉터리 경로(`C:\cover_dir\photo.jpg`, `C:\pv_folder\clip.m4v`) 케이스 2건 추가(C# 단위 테스트 **289개**, `289/289` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.5] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 난이도 범위 검증·열거형 변환 방어 및 래퍼 스프라이트 생존 가드
- **`Core/Wrapper/ValueConversionHelper.cs`:** `TryResolveDifficultyIndex`가 유효 난이도 범위(`0..2`) 밖의 정수(`-1`, `99` 등)를 성공으로 돌려주지 않고 `false`로 폴백하도록 강화하고, `TryConvertEnum`의 `Enum.ToObject` 비정수 입력 예외를 내부 격리했습니다.
- **`Core/Wrapper/CustomTrackWrapper.cs`:** `ApplyTo`에서 파괴된 텍스처를 가진 `CoverSprite` 주입을 막기 위해 `CoverSprite.texture != null` 생존 검사를 추가하고, `Description` 숫자 포맷에 `CultureInfo.InvariantCulture`를 적용했습니다.

### 테스트 & 품질
- `ConfigAndWrapperTests`에 난이도 범위 외 숫자 거부 및 비정수→Enum 거부 검증 보강(C# 단위 테스트 **287개**, `287/287` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.4] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 리플렉션 패치 대상 탐색 내성 강화 및 중복 후보 조회 제거
- **`Core/Wrapper/MemberLookup.cs`:** 상속 체인에서 타입별 예외 격리(`TypeLoadException` 등에도 기반 타입 계속 탐색)를 갖춘 순수 .NET `HasMethodWithSignature` 헬퍼를 추가하고, `Find` 정확 일치 패스의 즉시 반환을 적용했습니다.
- **`Core/Wrapper/Il2CppReflectionHelper.cs`:** `HasPatchTarget`이 `MemberLookup.HasMethodWithSignature`를 위임하도록 통합해 업데이트 시 부분 타입 로드 실패 내성을 높이고, `GetValueResilient`/`SetValueResilient`/`InvokeMethodResilient`의 `fallbackNames` 순회에서 이미 실패한 기본 이름과 동일한 후보의 중복 조회를 생략했습니다.

### 테스트 & 품질
- `ConfigAndWrapperTests`에 `MemberLookup.HasMethodWithSignature` 상속 체인·파라미터 시그니처 검증 테스트 1건 추가(C# 단위 테스트 **287개**, `287/287` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.3] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 레인 매퍼 플랫폼 독립 경로 파싱 및 진단 경계·할당 개선
- **`Core/Bms/BmsLaneMapper.cs`:** `GetFileNameWithoutExtensionSpan`이 `Path.GetFileName` 대신 `\`·`/` 양쪽 구분자를 직접 처리하도록 변경해 Linux CI에서도 Windows 백슬래시 디렉터리명이 키음 파일명으로 오판되지 않도록 수정했습니다.
- **`Core/Bms/BmsData.cs`:** `DescribeLaneDistribution`의 정수 포맷을 `CultureInfo.InvariantCulture`로 통일하고, `RebuildLaneIndex` 빈 노트 목록 조기 반환을 추가했습니다.
- **`Core/Bms/BmsDiagnostics.cs`:** `CountObjects`에 `width <= 0`/`null` 무한 루프 방어를 추가하고, `Describe`가 `MaxKeysShown` 초과 항목까지 `List<string>`을 할당하지 않고 `StringBuilder`로 직접 출력하도록 최적화했습니다.

### 테스트 & 품질
- `LaneAndEncodingTests`에 백슬래시 디렉터리 키음 판정 및 `CountObjects` 0 폭 방어 테스트 2건 추가(C# 단위 테스트 **286개**, `286/286` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.2] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 3자리 차트 2자리 08/09 채널 패딩 버그 수정 및 일정 BPM 판정 1회 캐싱
- **`Core/Bms/BmsParser.Timeline.cs`:** 3자리 `#WAV001` 차트에서 2자리 `#00108:01`/`#00109:01`을 쓸 때 `BpmTable`/`StopTable`의 3자리 패딩 키(`"001"`)와 맞지 않아 미정의 BPM/STOP으로 누락되던 버그를 수정했습니다. 또한 `ResolveTimelineChannelWidth`의 도달 불가 dead branch를 제거하고, `IsConstantBpmTimeline`을 매 노트·바라인마다 호출하던 병목을 진입 시 1회 사전 판정으로 개선했습니다.
- **`Core/Bms/BmsParser.LongNotes.cs`:** `PairLongNotes`에서 `#LNOBJ` 실제 출현 여부를 사전 확인해 미사용 차트의 불필요한 채널 그룹 Dictionary 할당을 생략했습니다.

### 테스트 & 품질
- `BmsParserEdgeCaseTests`에 3자리 `#WAV` + 2자리 `08`/`09` 채널 패딩 조회 회귀 테스트 1건 추가(C# 단위 테스트 **284개**, `284/284` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.1] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 헤더·숫자 파싱 할당 최적화 및 비정상 확장 BPM/STOP 경고 보강
- **`Core/Bms/BmsParser.cs`:** `TryParseBmsDouble`을 `ReadOnlySpan<char>`(`TrimQuotesSpan`) 경로로 전환해 일반 숫자 파싱의 중간 문자열 할당을 제거하고, `BranchState.ReadKeyword`에 `ToUpperInvariantIfNeeded`를 적용했습니다.
- **`Core/Bms/BmsParser.Header.cs`:** `TryExtractIndexedHeaderKeyValue`의 키 대문자·값 따옴표 정제 할당을 줄이고, `#BPMxx`/`#STOPxx`/`#STOP`에 0 이하·비숫자 값이 들어오면 조용히 버리지 않고 `chart.Warnings`에 원인을 기록하도록 보강했습니다.

### 테스트 & 품질
- `BmsParserEdgeCaseTests`에 비정상 확장 BPM/STOP 경고 회귀 테스트 1건 추가(C# 단위 테스트 **283개**, `283/283` 통과).
- Python 툴링 `unittest` **46개**(`46/46`), Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효.

## [1.2.0] - 2026-12-16

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 버전 롤오버 규칙 자동화, 대형 파일 분할 및 BMS 일정 BPM 고속 경로
- **`tools/bump_version.py` & `AGENTS.md`:** 패치 번호가 50에 도달·초과하면 마이너(중간) 버전을 올리고 패치를 0으로 롤오버하는 `next_version()`과 `--next` 옵션을 추가했습니다(`1.1.85` → `1.2.0`). `test_bump_version.py`에 롤오버 및 CLI `--next` 테스트 2건을 추가했습니다.
- **대형 파일 분할(`02cc906`):** 600줄을 초과하던 `BmsParser.cs`, `CustomSongEntry.cs`, `InGameRhythmHooks.cs`, `SignatureDumper.cs`, `BmsParserTests.cs`를 기능별 partial 파일로 분리해 유지보수성을 높였습니다.
- **BMS 타임라인 고속화(`1417db9`):** 변속·정지(`#BPMxx`/`#STOP`)가 없는 일정 BPM 차트용 고속 경로를 추가하고, 08/09 채널의 2자리·3자리 혼용 폭을 유연하게 지원합니다.

### 테스트 & 품질
- C# 단위 테스트 **282개**(`282/282`) + Python 툴링 `unittest` **46개**(`46/46`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.85] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 숙주 원곡 노트 원복, 소리 없는 스모크 테스트, 인수인계 정리
- **`Hooks/InGameRhythmHooks.cs`:** BMS가 없는 커스텀 곡을 플레이하면 사본의 바탕이 된 원곡의 차트 트랙을 비우는데, 이 차트는 게임이 캐시해 함께 쓰는 에셋입니다. 음악은 곡 목록으로 돌아올 때 되돌렸지만 노트는 되돌리지 않아, 같은 실행에서 그 원곡을 고르면 노트가 빠질 수 있었습니다. 비우기 전 내용을 보관했다가 함께 되돌립니다.
- **`Core/SmokeTest.cs`:** `SmokeTest=1`이면 게임 전체를 소리 없이 돌립니다(`AudioListener`와 영상 소리). 판정 기준은 그대로입니다.
- **문서:** `AGENTS.md`에 실기 확인 상태(마지막으로 게임에서 돌린 버전은 v1.1.4)와 Invariant 모드 규칙을 추가하고, 낡은 테스트 수·검증 상태 표기를 고쳤습니다.
- **게임에서 아직 확인하지 않음:** 위 두 코드 변경은 빌드와 코드 검토까지만 했습니다.

### 테스트 & 품질
- C# 단위 테스트 **282개**(`282/282`) + Python 툴링 `unittest` **44개**(`44/44`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.84] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 난이도 숫자 처리
- **`Core/SongInfoParser.cs`:**
  - `hard = 2026ver`처럼 난이도가 아닌 큰 숫자를 적으면 별 이미지를 2,026개 만들었고, 곡이나 난이도를 바꿀 때마다 되풀이했습니다. 0~99만 받고, 별 이미지는 30개까지만 만듭니다(옆의 숫자는 그대로 표시).
  - `easy = 없음`처럼 읽지 못한 난이도는 조용히 기본값 8이 됐습니다. 어느 줄인지 로그에 경고로 알립니다.
  - `info.txt`에 난이도가 없으면 차트의 `#PLAYLEVEL`을 씁니다(`info.txt` → `#PLAYLEVEL` → 8). 예전에는 읽기만 하고 쓰지 않았습니다. `#PLAYLEVEL 1`은 편집기들이 기본으로 써 넣는 값이라 적지 않은 것으로 봅니다.
- **테스트:** 9개 추가. **문서:** `README.md`.

### 테스트 & 품질
- C# 단위 테스트 **282개**(`282/282`) + Python 툴링 `unittest` **44개**(`44/44`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.83] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 게임 안에서 동작하지 않던 전각·자모 처리 수정 (v1.1.75·v1.1.82 보완)
- **원인:** MelonLoader가 게임 안에서 띄우는 .NET은 문화권 기능을 끈 모드(`System.Globalization.Invariant: true`)라 `string.Normalize`가 예외도 없이 원문을 그대로 돌려줍니다. 테스트는 보통 모드로 돌아 통과했지만, **게임 안에서는 v1.1.75의 전각 `config.txt` 읽기(`ＡｕｔｏＰｌａｙ＝１`)와 v1.1.82의 맥 파일(자모 분리) 지원이 동작하지 않았습니다.**
- **`Core/TextNormalizer.cs`(신설):** 한글 자모·가나 탁점·악센트 합치기와 전각 → 반각 변환을 표와 계산으로 직접 합니다. 완성형 한글 11,172자 전부와 무작위 문자열 20만 개를 실제 유니코드 정규화와 대조해 일치를 확인했습니다.
- **테스트를 게임과 같은 조건으로:** 테스트 프로젝트를 Invariant 모드로 바꿔, 같은 종류의 "테스트만 통과" 문제를 앞으로는 바로 잡습니다. `tools/test_repo_hygiene.py`가 모드 소스에서 `.Normalize(`를 다시 쓰거나 이 설정을 끄면 실패합니다.
- **테스트:** C# 3개·Python 3개 추가. **문서:** `docs/handover/dead-ends.md` 24번.

### 테스트 & 품질
- C# 단위 테스트 **273개**(`273/273`) + Python 툴링 `unittest` **44개**(`44/44`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.82] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 맥에서 만든 곡과 전각 콜론 info.txt
- **맥에서 압축한 곡(자모가 분리된 NFD 한글):** 글자는 같아 보여도 코드가 달라 `킥.wav`가 하이햇 레인으로 가고 `홀드 시작/끝`이 단타 2개가 됐습니다. 제목·커버·BGM·난이도 파일 이름 판정도 모두 빗나갔습니다. 파일을 읽을 때와 이름을 비교할 때 한 글자로 합칩니다(`TextDecoder.ComposeHangul`). `info.txt`에 적은 차트 파일 이름도 디스크의 실제 이름과 자모 분리 여부를 무시하고 찾습니다.
- **`info.txt`의 전각 글자:** `제목：봄`처럼 한글·일본어 입력 상태의 `：`·`＝`를 쓰면 그 줄이 조용히 무시됐습니다. 이제 읽습니다. `easy：８` 같은 전각 숫자도 됩니다. 제목 같은 값의 전각 글자는 만든 사람이 고른 모양이라 바꾸지 않습니다.
- **테스트:** `ComposedTextTests.cs` 7개. **문서:** `README.md`.

### 테스트 & 품질
- C# 단위 테스트 **270개**(`270/270`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.81] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 일본어 info.txt가 깨져 읽히던 문제와 한국어 키음 이름 오판
- **`Core/TextDecoder.cs`:**
  - 메모장 ANSI(Shift-JIS)로 저장한 일본어 `info.txt`의 제목이 거의 항상 `궠궘귞`처럼 깨졌습니다. Shift-JIS와 CP949로 둘 다 읽히면 먼저 되는 쪽이 아니라 **더 자연스럽게 읽히는 쪽**을 고릅니다. 무작위 일본어 제목(1~8글자)을 제대로 읽는 비율이 1~12%에서 100%로 올랐습니다.
  - 짧은 한국어(CP949) BMS도 같은 기준으로 봅니다. 1글자 29% → 96%, 2글자 84% → 99.8%.
  - 비ASCII가 `킥.wav`뿐인 CP949 차트가 UTF-8(`ű.wav`)로 읽혀 킥 레인 판정이 빠지던 문제를 수정했습니다. `Yūki` 같은 진짜 UTF-8은 그대로 둡니다.
- **테스트:** 사례 12개, 무작위 제목 4종 추가. **문서:** `docs/handover/dead-ends.md` 20번.

### 테스트 & 품질
- C# 단위 테스트 **263개**(`263/263`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.80] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 무작위 차트 시험 도입과 줄 순서에 따라 싱크가 달라지던 문제
- **`tests/…/BmsParserFuzzTests.cs`(신설):** 씨앗을 고정한 무작위 차트(변박·변속·정지·롱노트·겹침·깨진 글자·임의 바이트)로 파서의 성질을 확인합니다. 시간은 파서와 따로 짠 단순 계산과 대조합니다. 기본은 1초 안에 끝나고 환경 변수 `DEFLATE_FUZZ_ROUNDS`로 늘립니다(6만 회 × 4종 통과 확인).
- **찾아서 고친 것(`Core/Bms/BmsParser.cs`):**
  - 03 채널과 08 채널이 같은 자리에서 다른 BPM을 정하면 파일의 줄 순서에 따라 뒤쪽 싱크 전체가 달라졌습니다. 이제 항상 08이 쓰입니다(채널 순으로 저장된 보통 차트는 결과가 그대로입니다).
  - 길이 0 마디(`#xxx02:0`)에 변속이나 롱노트가 있으면 같은 시각에 모인 이벤트의 순서가 정해지지 않아 변속·롱노트 짝이 달라질 수 있었습니다. 마디 → 읽은 순서로 고정했습니다.
- **테스트:** 무작위 시험 4개 + 03/08 우선순위 1개. **문서:** `docs/bms_mapping_spec.md`.

### 테스트 & 품질
- C# 단위 테스트 **247개**(`247/247`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.79] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 같은 자리에 겹친 노트 정리
- **`Core/Bms/BmsParser.cs`:**
  - 같은 줄이 두 번 들어간 롱노트 채널(5x/6x)에서 시작끼리 짝지어져 롱노트가 단타 2개로 깨지던 문제를 수정했습니다. 같은 채널·자리·번호의 오브젝트는 짝짓기 전에 하나로 줄입니다(`RemoveRepeatedObjects`).
  - 1P/2P나 단타/롱노트 채널이 같은 레인 같은 자리에 겹치면 하나만 남깁니다(`MergeOverlappingNotes`). 레인 하나는 키 하나라 둘 다 칠 방법이 없어 반드시 미스가 났습니다. 롱노트를 우선하고 둘 다 롱노트면 긴 쪽을 남깁니다.
  - 뺀 개수와 첫 위치를 `[BMS 경고]`로 알립니다. 홀드 끝과 다음 홀드 시작이 맞닿은 차트는 건드리지 않습니다.
- **테스트:** 4개 추가(반복된 롱노트 줄, 분해능이 다른 같은 자리, 단타·롱노트 겹침, 맞닿은 홀드). **문서:** `docs/bms_mapping_spec.md`.

### 테스트 & 품질
- C# 단위 테스트 **242개**(`242/242`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.78] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 차트에서 조용히 버려지던 것들을 로그로 알리기
- **`Core/Bms/BmsDiagnostics.cs`(신설, 순수 .NET):** 파싱 중 읽었지만 쓰지 못한 것을 종류마다 한 줄로 묶어 `[BMS 경고]`로 남깁니다.
  - 게임에 레인이 없는 채널(`15`·`18`·`19` 등)의 노트 수와 채널별 개수. 7키 차트를 넣으면 노트가 아무 말 없이 사라졌습니다.
  - `#BPM` 정의가 없는 08 채널 번호, `#STOP` 정의가 없는 09 채널 번호, 읽을 수 없는 `#xxx02` 마디 배율, `#BPM` 헤더 누락·오타(130으로 계산), 지원하지 않는 `#LNTYPE`.
- **`Core/Bms/BmsParser.cs`:** BGM이 0초가 아닌 곳(01 채널 또는 노트 채널)에 놓였으면 몇 초 늦는지 알립니다. 게임은 BGM을 늘 0초부터 재생하므로 노트가 그만큼 늦게 나옵니다. 노트 시간은 바꾸지 않습니다.
- 파싱 결과(노트·시간)는 그대로이며 실제 배포 곡에서는 새 경고가 나오지 않습니다.
- **테스트:** 8개 추가, 15번 채널을 "조용히 무시"로 고정했던 테스트 1개는 새 동작에 맞게 나눔. **문서:** `docs/custom_asset_modding_guide.md` 트러블슈팅 2행.

### 테스트 & 품질
- C# 단위 테스트 **238개**(`238/238`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.77] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 2P 채널에 놓인 곡 BGM 오브젝트가 가짜 노트로 들어가던 문제
- **`Core/Bms/BmsParser.cs` (`BgmFileName`, `RemoveBgmObjects`), `Core/Bms/BmsData.cs` (`BgmObjectCount`):** 2P 채널(`#00021:016`, `#WAV016 music.ogg`)을 BGM 자리로 쓰는 차트에서 2P 지원을 시작한 v1.1.8부터 0초 자리에 칠 수 없는 가짜 노트가 하나씩 생성되던 문제를 수정했습니다. 곡 BGM 파일과 이름(확장자 제외)이 같은 `#WAV` 오브젝트를 노트에서 제외합니다.
  - 키음만 있는 폴더에서 가장 큰 키음이 BGM으로 뽑힌 경우를 보호하기 위해, 이름에 BGM 키워드(`music`/`bgm`…)가 없는 파일은 차트에 **1회만** 등장할 때만 BGM 오브젝트로 간주해 제거합니다.
- **`Core/CustomSongEntry.cs`:** 파서에 `BgmFilePath`를 넘기고, 제외된 BGM 오브젝트가 있으면 파싱 로그에 안내를 덧붙입니다.
- **테스트:** `BmsParserTests`에 5개 추가(경로/대소문자/확장자 차이 제거 3건 + BGM 미지정·키음 보호·BGM 키워드 다중 등장).

### 테스트 & 품질
- C# 단위 테스트 **230개**(`230/230`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.76] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### UTF-16으로 저장한 `config.txt`에 빠진 키를 덧붙이면 파일이 깨지던 문제
- **`Core/TextDecoder.cs` `AppendLines`(신설):** 파일의 BOM을 보고 같은 인코딩(UTF-16 LE/BE, UTF-32 LE/BE, 그 밖은 UTF-8)으로 이어 씁니다. 옛 버전이 바이트를 섞어 놓아 글자 경계가 어긋난 파일은 경계를 맞춘 뒤 씁니다.
- **`Core/ModConfig.cs`:** `AppendMissingKeys`가 `File.AppendAllLines`(늘 UTF-8) 대신 이것을 씁니다. 예전에는 메모장 "유니코드"로 저장한 파일 끝에 깨진 글자가 붙고, 덧붙인 키가 계속 "없는 키"로 보여 실행할 때마다 파일이 늘어났습니다.
- **테스트:** 인코딩 7종 왕복 + 이미 섞인 파일 1건. 늘 UTF-8로 쓰는 옛 동작으로 되돌리면 5건이 실패하는 것을 확인했습니다.

### 테스트 & 품질
- C# 단위 테스트 **225개**(`225/225`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.75] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `config.txt`를 더 너그럽게 읽고, 못 읽은 줄은 알리기
- **`Core/ModConfigParser.cs`:**
  - 값 뒤 주석(`AutoPlay=1  # 켜짐`, `//`, `;`)을 떼고 읽습니다. 예전에는 값 전체가 `1  # 켜짐`이 되어 "잘못된 값"으로 처리되고 기본값이 쓰였습니다.
  - `info.txt`처럼 `:` 구분자도 받습니다. 예전에는 `AutoPlay: 1`이 아무 안내 없이 무시된 뒤 빠진 키로 여겨져 `AutoPlay=0`이 파일 끝에 덧붙었습니다.
  - 전각 글자(`ＡｕｔｏＰｌａｙ＝１`)·자모 분리 한글·감싼 따옴표를 보통 글자로 맞춥니다.
  - `키=값`으로 읽히지 않는 줄(`UnreadableLines`)과 같은 설정이 다른 값으로 반복된 경우(`ConflictingKeys`)를 모아 돌려줍니다.
- **`Core/ModConfig.cs`:** 위 두 경우를 로그 경고로 알립니다.
- **테스트:** `ModConfigParserTests`에 11개 추가. **문서:** `README.md` 설정 절.

### 테스트 & 품질
- C# 단위 테스트 **217개**(`217/217`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.74] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 같은 제목·앨범의 곡이 둘 이상일 때 사본이 중복 주입되던 문제
- **`Core/InjectedCloneMatcher.cs`(신설, 순수 .NET):** 곡 목록에 이미 들어 있는 사본을 hwa/ 곡과 일대일로 짝짓는 규칙. 앨범이 맞고 아직 짝짓지 않은 곡 가운데 폴더 이름까지 같은 곡을 먼저 고릅니다.
- **`Hooks/SongInjectorHooks.cs` · `Core/CustomSongLibrary.cs`:** 예전 `FindByTitleAndAlbum`은 늘 첫 곡만 돌려줘, 같은 곡을 매퍼별 폴더로 나눠 두면 두 번째 사본이 버려지고 두 번째 곡은 "아직 주입 안 됨"으로 남아 사본이 또 만들어졌습니다. `MatchExistingClone`이 주입 때 등록한 ID → 제목·앨범·폴더 이름 순으로 찾고, 이미 짝지은 곡은 건너뜁니다.
- 사본 이름 표식(`_Custom_`)을 만드는 곳과 읽는 곳을 `InjectedCloneMatcher` 하나로 모았습니다.
- **테스트:** `InjectedCloneMatcherTests` 11개(같은 제목·앨범 2곡, 폴더 이름을 모를 때, 앨범 불일치, `(Clone)` 꼬리, 폴더 이름에 표식이 든 경우).

### 테스트 & 품질
- C# 단위 테스트 **206개**(`206/206`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.73] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `AssetManagerHooks` 오버라이드 콜백 예외 격리(숙주 곡 에셋 낙하 방지)
- **`Hooks/AssetManagerHooks.cs`:**
  - `TrackAssetManager.LoadAudioClip`의 캐시 즉시 경로와 `LoadVideoURL`은 커스텀 에셋으로 대체하기로 결정한 뒤 게임 콜백(`onSuccess`)을 Prefix의 바깥 `try` 안에서 직접 불렀습니다. 콜백이 던지면(씬 이탈로 파괴된 UI 등) `catch → return true`로 낙하해 **원본 로드가 숙주 곡 오디오·PV URL로 콜백을 한 번 더** 불러 커스텀 BGM/BGA 대신 숙주 곡이 재생될 수 있었습니다.
  - 새 `InvokeCallbackSafely`로 콜백 예외를 그 자리에서 끝내고 대체 결정 후에는 항상 `return false`합니다. 비동기 로드 경로의 `onSuccess`/`onFail` 람다도 같은 도우미로 통일했습니다.
- **문서:** `docs/handover/dead-ends.md` §5-3에 함정과 해결책 추가.

### 테스트 & 품질
- C# 단위 테스트 **195개**(`195/195`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.72] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### macOS AppleDouble(`._*`)·`.DS_Store` 및 시스템/숨김 폴더를 곡 스캔에서 제외
- **`Core/SongAssetRules.cs` 신규 판정:**
  - `IsIgnoredFileName`: macOS가 FAT/exFAT·zip에 남기는 AppleDouble(`._cover.png`, `._song.bms`)과 `.DS_Store`를 제외. 확장자는 진짜와 같지만 수 KB짜리 메타데이터라, 정렬상 진짜보다 앞서(`'.'` < 영문자) 같은 순위면 먼저 잡힌 쪽이 이기는 커버·BGA·BMS 선별에서 진짜를 밀어내 커버가 깨지거나 차트가 비어 보이던 문제를 막습니다.
  - `IsIgnoredDirectoryName`: `__MACOSX/`(Windows에서 macOS zip을 풀면 생김), `.git`·`.Trashes` 등 '.'로 시작하는 숨김 폴더, `$RECYCLE.BIN`, `System Volume Information`을 곡·앨범으로 훑지 않습니다. 할당 없는 `ReadOnlySpan` 판정.
- **적용 지점:** `CustomSongEntry.ScanFiles` 파일 루프, `CustomSongLibrary.Scan`의 하위 폴더·앨범 곡 폴더 루프(Verbose 로그로 건너뜀 표시).
- **테스트:** `SongAssetRulesTests`에 두 판정의 `InlineData` 14개 추가(Windows `\`·`/` 경로, 대소문자, `_intro.ogg`·`__intro/` 같은 오탐 방지 사례 포함). `README.md` 테스트 수 **195개**로 갱신.
- **문서:** `docs/custom_asset_modding_guide.md` 폴더 판정 규칙에 제외 대상 추가.

### 테스트 & 품질
- C# 단위 테스트 **195개**(`195/195`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.71] - 2026-12-12

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `CustomSongLibrary` 스캔 폴더 단위 예외 격리 및 카탈로그 요약 보장
- **`Core/CustomSongLibrary.cs` 업데이트·환경 내성:**
  - 곡 폴더 하나에서 `Directory.GetFiles`가 `UnauthorizedAccessException`·`PathTooLongException`·`IOException`을 던지면(권한 없는 폴더, 260자 초과 경로, 동기화 중인 클라우드 폴더 등) `Scan` 전체가 중단돼 **모든 커스텀 곡이 사라지던** 문제를 수정. 루트·단독 곡·앨범 곡 폴더를 `TryCreateIsolated`로 각각 격리해 그 폴더만 경고 후 건너뜁니다.
  - 읽지 못한 폴더는 앨범으로 다시 훑지 않고, 앨범 하위 폴더 조회 실패와 함께 `failedFolders`로 집계해 스캔 요약 줄에 "읽지 못해 건너뛴 폴더 N개"를 덧붙입니다.
  - `hwa/` 하위 폴더 목록 조회 자체가 실패해도 이미 잡은 루트 곡의 카탈로그 요약(`LogCatalog`)을 남기도록 해 "0곡처럼 보이는" 진단 공백을 없앴습니다.
- **문서:** `docs/custom_asset_modding_guide.md` 폴더 판정 규칙에 "읽지 못하는 폴더는 경고 후 건너뜀" 동작을 추가.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.70] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 15연속 심층 감사(v1.1.56~v1.1.70) 마감, `SteamManifestParser` 미확인 빌드 오탐 방지 및 문서 최신화
- **`Core/SteamManifestParser.cs` 경계 방어:**
  - `IsUpdatePending`에서 `currentBuildId == "?"`(미확인)일 때 `TargetBuildID` 불일치로 업데이트 대기를 오탐하지 않도록 가드를 추가하고 단위 테스트에 반영.
- **문서·전체 감사 정합성 최종 확인:**
  - `README.md` 단위 테스트 수(**181개**) 최신화 및 전 15회차(55~69차) 감사 이력·버전 마커(`DeflateMod`/`AssemblyInfo`/`CHANGELOG`/`AGENTS.md`/`docs/`) 일치 확인.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.69] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `InGameRhythmHooks` 중복 난이도 조회 제거·차트 컬렉션 null 가드 및 비동기 콜백 격리
- **`Hooks/InGameRhythmHooks.cs` 안정성 및 조회 최적화:**
  - `LogPlaySummaryOnce`에서 `GetCurrentDifficulty`를 1회만 호출해 `GetLoadedBmsChart(diff)`에 전달하고, `chart.Notes`/`chart.BarLines` null 가드를 추가.
  - `EnsureInGameCustomBgm` 비동기 BGM 로드 완료/실패 콜백에서 `instance.audioCom`을 단일 조회하고 `try/catch`로 감싸 씬 이탈 중 예외 전파를 차단.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.68] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SmokeTest` 코루틴 세대·0나눗셈 및 상태 복구 가드 보강
- **`Core/SmokeTest.cs` 안정성 보강:**
  - `SelectAndPlay`에서 `tracks.Length <= 0`일 때 `DivideByZeroException` 방어 가드를 추가.
  - `hasKoreHandle` 대기 루프 중 목록 세대 교체 시 즉시 탈출하도록 `generation != _generation` 검사를 추가.
  - `GotoSceneData` 호출 실패 시 `_playConfirmed = false`로 되돌려 `SmokeTest.IsRunning`이 참으로 고착되지 않게 수정.
  - `ProbeInGame`에서 초기 대기 직후 `controller == null`이면 추가 1초 대기를 건너뛰고 즉시 실패 기록.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.67] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `NoteHooks` 세이브 차단 중복 제거·직접 경로 복구 및 `audioCom` 캐싱
- **`Hooks/NoteHooks.cs` 구조 정리 및 핫패스 최적화:**
  - 세이브 차단 패치 8곳의 중복 `try/catch` 보일러플레이트를 `BlockSavePrefix`·`BlockCloudCallbackPrefix` 공통 헬퍼로 통합.
  - `NoteObject_Initialize_Patch`에 `() => __instance.noteType` 직접 경로를 복구해 `NoteSpeedChaos` 활성화 시 노트마다 발생하던 리플렉션 폴백 비용을 제거.
  - `NoteObject_UpdateNotePosition_Patch`에서 `gc.audioCom`을 로컬 변수로 단일 조회해 매 프레임 중복 IL2CPP 마샬링을 제거.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.66] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `AssetManagerHooks` 중복 제거·비동기 콜백 격리 및 배열 순회 최적화
- **`Hooks/AssetManagerHooks.cs` 구조 정리 및 예외 격리:**
  - `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` 패치의 중복 로직을 `TryOverrideSimpleRandomVideo` 공통 헬퍼로 통합.
  - `TrackAssetManager.LoadAudioClip` 비동기 로드 완료 콜백(`onSuccess`/`onFail`)을 `try/catch`로 감싸 씬 전환 중 대상 객체 파괴 시 코루틴 예외 전파를 차단.
  - `ApplyBgaOrMuteToPlayers`를 인덱스 기반 `for` 루프로 전환해 IL2CPP 배열 열거자 할당을 제거.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.65] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `HwaAssetManager` 직접 경로 복구·메타데이터 null 방어 및 배열 순회 최적화
- **`Core/HwaAssetManager.cs` 안전성 및 IL2CPP 조회 개선:**
  - `ReadGameDataDifficulty`에 `() => gd.nowDifficulty` 직접 경로를 복구해 리플렉션 폴백 비용을 제거.
  - `ApplyMetaToGameData`의 모든 문자열 메타데이터에 `?? string.Empty` 폴백을 적용해 `GameData`에 `null` 문자열이 주입되는 것을 방지.
  - `ApplyCustomCoverToHierarchy`의 `Image[]` 순회를 인덱스 기반 `for` 루프로 전환해 열거자 할당을 제거.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.64] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `ModConfig` 저장·초기화 안전성 및 `ModConfigParser` `//` 주석 지원
- **`Core/ModConfig.cs` 파일 I/O 안정성 보강:**
  - `Initialize`에 `MelonEnvironment.GameRootDirectory` 빈 값/null 가드 추가.
  - `Save`에서 저장 전 `savecustomkey` 폴더 생성을 보장하고, `File.Move` 실패 시 잔여 `.tmp` 임시 파일을 정리하도록 개선.
- **`Core/ModConfigParser.cs` 주석 호환 보강:**
  - `ParseLines`에서 `#`뿐만 아니라 `//`로 시작하는 주석 줄도 무시하도록 추가(단위 테스트 반영).

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.63] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SongInjectorHooks`·`SongListHooks` null/파괴 가드 및 직접 경로 복구
- **`Hooks/SongInjectorHooks.cs` 안전성 보강:**
  - `CreateTrackBlock` 진입 시 `sourceBlock`/`sourceWrapper`/`entry` 및 `gameObject`/`transform` null 가드를 추가하고, 예외 로그의 `entry.Meta?.Title` NRE 가능성을 제거.
  - `ScanOriginalTracks`의 `CloneNameMarker` 판정을 `StringComparison.Ordinal`로 통일.
- **`Hooks/SongListHooks.cs` IL2CPP 조회 최적화:**
  - `ReadDiffCtrlDifficulty`에 `() => diffCtrl.myDifficulty` 직접 경로를 복구해 리플렉션 폴백 비용을 제거하고, `GotoSceneData` Prefix의 `gameData`를 내성 캐시 변수로 단일 조회.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.62] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `LoadingSceneHooks`·`HUDHooks` 중복 IL2CPP 조회 제거 및 UI 텍스트 null 방어
- **`Hooks/LoadingSceneHooks.cs` 중복 조회 제거 및 텍스트 정규화:**
  - `ApplyLoadingUiMetadata`가 `GameData`를 반환하도록 변경해 `LoadingGamePlay.Start` Postfix의 중복 `gameData` IL2CPP 조회를 제거.
  - 로딩 UI `Text.text` 대입 시 `?? string.Empty` 폴백으로 `null` 문자열 주입을 방지.
- **`Hooks/HUDHooks.cs` 선행 로그 게이트 및 null 정규화:**
  - `ModLog.IsVerbose` 선행 확인으로 비활성 시 `cachedCover.name` 마샬링을 건너뛰고 `cachedTitle ?? string.Empty` 정규화 적용.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.61] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `CustomSongLibrary`·`CustomTrackWrapper` null·파괴 객체 가드 보강
- **`Core/CustomSongLibrary.cs` null 방어:**
  - `LogCatalog` 및 `FindByTitleAndAlbum`에 `e == null` 및 `e.Meta == null` 안전 가드를 추가.
- **`Core/Wrapper/CustomTrackWrapper.cs` IL2CPP 안전성 보강:**
  - `ApplySongMetadata`의 모든 문자열 메타데이터에 `?? string.Empty` 폴백을 적용해 Il2Cpp `MainTrackListBlock`에 `null` 문자열이 주입되는 것을 방지.
  - `Wrap`·`ApplyTo`에 파괴된 `UnityEngine.Object` 조기 반환 가드 추가.

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.60] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `ChartDiagnostics` null·직접 경로 보강 및 `TextDecoder` 경계 검증
- **`Core/ChartDiagnostics.cs` 안전성 및 직접 접근 복구:**
  - `PadName`에 `pad.transform == null` 가드 추가 (파괴 직후 `PadController` 접근 시 NRE 방지).
  - `DumpLane`의 `laneType` 조회에 람다 `directGetter` (`() => lane.laneType`)를 연결해 불필요한 리플렉션 폴백 비용을 제거.
- **`Core/TextDecoder.cs` 경계 방어 및 회귀 테스트:**
  - `ReadAllText` 빈 경로 `ArgumentException` 가드 명확화 및 `LooksLikeMisdecodedKorean` 인덱스 루프 정리.
  - `LaneAndEncodingTests`에 `LooksLikeMisdecodedKorean` 경계(4자 미만·50% 이하/초과) 및 빈 경로 테스트 추가(총 **181개**).

### 테스트 & 품질
- C# 단위 테스트 **181개**(`181/181`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.59] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SafePatcher` 어셈블리 타입 스캔 중복 제거 및 `GameCompat` 버전 포맷·경로 가드 보강
- **`Core/SafePatcher.cs` 중복 스캔 및 예외 누수 제거:**
  - `PatchAll`에서 수집한 `Type[]` 배열을 `WarnBrokenHelpers`로 그대로 전달해 어셈블리 타입 목록 중복 조회와 `ReflectionTypeLoadException` 재발생 가능성을 제거.
- **`Core/GameCompat.cs` 런타임 버전 및 경로 가드:**
  - `CheckMelonLoaderVersion`에서 `Version.ToString(3)` 대신 `Build < 0` 안전 포맷(`Major.Minor.Build`)을 사용해 예외로 인한 조용한 `"?"` 폴백을 방지.
  - `ReadSteamManifest`에서 `GameRootDirectory` null/빈 문자열 선행 가드 추가.

### 테스트 & 품질
- C# 단위 테스트 **180개**(`180/180`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.58] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SongAssetRules` Span 무할당 판별 및 `SongInfoParser.TryParseLevel` 안전성 보강
- **`Core/SongAssetRules.cs` 할당 제거 및 경계 방어:**
  - `CoverRank`·`BgaRank`·`IsSupportedImageExtension`에서 `Path.GetExtension`/`Path.GetFileNameWithoutExtension`의 `ReadOnlySpan<char>` 오버로드를 사용해 디렉터리 스캔 시 중간 문자열 할당을 제거.
  - `BuildFileUri`에서 공백 문자열(`IsNullOrWhiteSpace`)을 빈 문자열로 조기 반환.
- **`Core/SongInfoParser.cs` null 방어 및 호환 보강:**
  - `TryParseLevel`에 `string.IsNullOrEmpty(val)` null 가드와 `AsSpan` 기반 정수 파싱 적용, `sub_title` 언더스코어 키 인식 추가.
- **`tests/DEFLATE.CustomChart.Tests` 회귀 테스트 보강:**
  - `TryParseLevel` null/빈 문자열 방어, `sub_title` 파싱, `BuildFileUri` 공백 방어 테스트 추가(총 **180개**).

### 테스트 & 품질
- C# 단위 테스트 **180개**(`180/180`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.57] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `ValueConversionHelper` 무예외 Enum 변환 일원화 및 `HookArgs.DescribeStrings` 할당 절감
- **`Core/Wrapper/ValueConversionHelper.cs` 예외 제거 및 중복 통합:**
  - `TryAdaptValueForTargetType`의 `Enum.Parse`를 `Enum.TryParse` 기반 공통 `TryConvertEnum` 헬퍼로 통합해 유효하지 않은 열거형 문자열 변환 시 예외 발생을 제거.
- **`Core/Wrapper/HookArgs.cs` 할당 최적화:**
  - `DescribeStrings`의 `List<string>` 및 요소별 문자열 결합을 `StringBuilder` 단일 조립으로 교체해 중간 할당을 제거.
- **`tests/DEFLATE.CustomChart.Tests` 회귀 테스트 보강:**
  - `TryAdaptValueForTargetType` 무효 열거형 거부 및 `HookArgs.DescribeStrings` 포맷 테스트 2건 추가(총 **179개**).

### 테스트 & 품질
- C# 단위 테스트 **179개**(`179/179`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.56] - 2026-12-11

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `BmsChart.GetNotesForLane` 재인덱싱 추적 및 `BmsLaneMapper.ResolveLaneId` 우선순위 교정
- **`Core/Bms/BmsData.cs` 인덱싱 병목 및 갱신 누락 해결:**
  - `BmsChart.GetNotesForLane`이 유효 레인 노트가 0개일 때 매 호출마다 `RebuildLaneIndex()`를 반복 실행하던 문제를 `_indexedNotesRef`·`_indexedNotesCount` 추적으로 해결하고, `Notes` 리스트 교체·개수 변경 시 자동 재인덱싱되도록 개선.
- **`Core/Bms/BmsLaneMapper.cs` 오버로드 일관성 교정:**
  - `ResolveLaneId(string trackID, string laneTypeName)` 직접 호출 시에도 `trackID` 판정이 `laneTypeName`보다 항상 우선하도록 분리.
- **`tests/DEFLATE.CustomChart.Tests` 회귀 테스트 보강:**
  - `ResolveLaneId(string, string)` 우선순위 및 `BmsChart.GetNotesForLane` 재인덱싱/빈 유효 레인 회귀 테스트 2건 추가(총 **177개**).

### 테스트 & 품질
- C# 단위 테스트 **177개**(`177/177`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.55] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 15연속 심층 감사(v1.1.41~v1.1.55) 최종 마감 및 회귀 테스트 보강
- **`tests/DEFLATE.CustomChart.Tests` 회귀 테스트 추가:**
  - `SteamManifestParser.IsUpdatePending`에서 `currentBuildId`가 빈 문자열/`null`일 때 업데이트 대기로 오탐하지 않는 경계 검증을 추가(총 **176개**).
- **문서·도구·전체 감사 정합성 최종 확인:**
  - `Hooks/` 전 65패치 `Prepare()` 100% 완비, 프로덕션 코드 `System.Linq` 0건, 전체 문서 링크 59개 유효, 버전 마커(`DeflateMod`/`AssemblyInfo`/`CHANGELOG`/`AGENTS.md`/`docs/`) 일치 확인.

### 테스트 & 품질
- C# 단위 테스트 **176개**(`176/176`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.54] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SmokeTest`·`SteamManifestParser` null 가드 및 IL2CPP 속성 조회 캐싱
- **`Core/SmokeTest.cs` 안전성 보강:**
  - `ProbeInGame`에서 `activeChart.Notes != null` 가드를 추가하고, `controller.videoPlayer`를 로컬 변수로 한 번만 조회해 중복 IL2CPP 마샬링을 제거.
- **`Core/SteamManifestParser.cs` 경계 방어:**
  - `IsUpdatePending`에서 `currentBuildId`가 비어 있을 때 오탐이 나지 않도록 `!string.IsNullOrEmpty(currentBuildId)` 가드를 추가.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.53] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `NoteHooks` 핫패스 `Transform` 생존 검사 및 수치 유한성 가드
- **`Hooks/NoteHooks.cs` 핫패스 안전성 보강:**
  - `NoteObject_UpdateNotePosition_Patch.Postfix`에서 `__instance.transform` null 검사와 `float.IsFinite(swayOffset)` 가드를 추가해 풀링/소멸 직전 노트의 `localPosition` 접근으로 인한 NRE/NaN 전파를 차단.
  - 세이브 차단·`HUDHooks`·`KeyIndicatorHooks` 전수 점검 완료.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.52] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `ModConfigParser`·`SongInfoParser` 줄 파싱 배열 할당 제거 및 BOM 트리밍 보강
- **`Core/ModConfigParser.cs` & `Core/SongInfoParser.cs` 최적화:**
  - `ParseLines`/`Parse`에서 매 줄마다 `Split(..., 2)`로 `string[2]` 배열을 할당하던 경로를 `IndexOf('=')` / `IndexOfAny(Separators)` + `Substring`으로 전환해 불필요한 배열 할당을 제거.
  - `ModConfigParser.ParseLines`에서 `\uFEFF` BOM 뒤에 공백이 오는 경우까지 안전하게 제거되도록 `TrimStart('\uFEFF').Trim()` 순서를 교정.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.51] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `Il2CppReflectionHelper`·`ValueConversionHelper` 예외/할당 최적화
- **`Core/Wrapper/Il2CppReflectionHelper.cs` 최적화 및 null 가드:**
  - `HasPatchTarget`에서 정상 경로(매칭 성공)에서는 시그니처 문자열 포맷팅을 지연해 불필요한 문자열 할당을 제거.
  - `IsDirectAccessBroken` 및 `RecordDirectAccessFailure`에 `target == null` 가드 추가.
- **`Core/Wrapper/ValueConversionHelper.cs` 무예외 Enum 파싱:**
  - `TryConvertValue`의 문자열 → Enum 변환을 `Enum.Parse`(예외 유발)에서 `Enum.TryParse`로 전환해 잘못된 문자열 입력 시 예외 오버헤드 제거.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.50] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `HwaAssetManager` 조기 반환 가드 및 BGM/별점 UI 안전성 보강
- **`Core/HwaAssetManager.cs` 가드 강화:**
  - `ApplyCustomCover`에서 `LoadCoverSprite()` 호출 전에 `targetImage == null`을 먼저 검사해 불필요한 PNG 디코딩을 방지.
  - `SafeGenerateStarImages`에 IL2CPP UI 소멸 예외 방어(`try/catch`)를 추가.
  - `LoadCustomBgmForEntryCoroutine`의 `requireStillActive` 경로에서 이미 동일 클립이 재생 중일 때 불필요한 `Stop()`/재시작을 건너뛰도록 가드 추가.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.49] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `CustomSongEntry`·`CustomSongLibrary` 리소스 수명주기 및 스캔 안전성 보강
- **`Core/CustomSongEntry.cs` 비동기 요청 가드:**
  - `LoadBgmCoroutine`에서 `UnityWebRequestMultimedia.GetAudioClip`이 null을 반환할 경우 즉시 예외 처리·상태 복구(`_isBgmLoading = false`, `onFailed` 호출)하도록 명시적 null 가드 추가.
- **`Core/CustomSongLibrary.cs` 스캔 가드:**
  - `Scan`의 이전 엔트리 리소스 정리 루프에 `oldEntry?.ResetLoadedAssets()` null 가드를 추가하고, `LogCatalog` 호출 전 `sw.Stop()`으로 스캔 시간만 정확히 측정.
  - `AddScannedEntry`에 `entry == null` 조기 반환 가드 추가.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.48] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `BmsLaneMapper` 무할당 Span 판정 및 `BmsChart` null 가드
- **`Core/Bms/BmsLaneMapper.cs` 할당 최적화:**
  - `IsKickSnareKeysound`와 `FindKickSnareLaneHint`가 매 노트마다 `Path.GetFileNameWithoutExtension`으로 문자열을 할당하던 경로를 `GetFileNameWithoutExtensionSpan`(`ReadOnlySpan<char>`) 공용 헬퍼로 전환해 힙 할당을 제거.
- **`Core/Bms/BmsData.cs` null 방어:**
  - `BmsChart.GetNotesForLane` 및 `RebuildLaneIndex`에서 `Notes == null` 상태에 대한 조기 반환 가드를 추가.

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.47] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `BmsParser` 샘플레이트·채널 정규화·경로 경계 가드 보강
- **`Core/Bms/BmsParser.cs` 경계 방어:**
  - `Parse(content, targetSampleRate)`에서 `targetSampleRate <= 0`이 들어오면 기본 `44100`으로 안전 보정해 0 샘플/나눗셈 이상을 차단.
  - `ParseFile`에 `string.IsNullOrWhiteSpace(filePath)` 명시적 가드 추가.
  - `ParseLine`의 채널 코드 추출(`line.Substring(4, 2)`)에 `ToUpperInvariantIfNeeded`를 적용해 소문자 16진 채널(`1a`, `5a` 등) 정규화 일관성 확보.
- **`tests/DEFLATE.CustomChart.Tests`:** 0/음수 샘플레이트 폴백 및 빈 파일 경로 예외 검증 테스트 1건 추가(총 **175개**).

### 테스트 & 품질
- C# 단위 테스트 **175개**(`175/175`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.46] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `TextDecoder` UTF-8 디코딩 할당 최적화 및 경계 가드 보강
- **`Core/TextDecoder.cs` 최적화 및 안전 가드:**
  - `TryDecodeStrictUtf8`에서 파일 크기만큼 매번 `char[]`를 힙 할당하던 경로를 `ArrayPool<char>.Shared.Rent/Return`으로 전환해 대용량 BMS 스캔 시 GC 부담을 감소.
  - `LooksLikeMisdecodedKorean`에 `string.IsNullOrEmpty` 조기 반환 가드를 추가.
- **`tests/DEFLATE.CustomChart.Tests`:** `Decode` null/빈 배열 및 `LooksLikeMisdecodedKorean` null/빈 문자열 방어 테스트 1건 추가(총 **174개**).

### 테스트 & 품질
- C# 단위 테스트 **174개**(`174/174`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.45] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `ChartDiagnostics` LINQ 제거 및 레인 덤프 생존 가드
- **`Core/ChartDiagnostics.cs` 최적화 및 Unity Object 가드:**
  - `DumpOnce`의 `Take(6).Select(...)`, `Min()`/`Max()`, `Count(x => NearAny(...))` LINQ 호출을 단일 패스 루프와 재사용 `StringBuilder` 및 `CountNear` 헬퍼로 교체해 `using System.Linq;` 의존성을 완전히 제거(전체 프로덕션 코드 LINQ 0건 달성).
  - `DumpLane`에서 `lane.gameObject`·`lane.transform` null 검사를 추가해 파괴된 레인 오브젝트 접근 방어.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.44] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SafePatcher` LINQ 제거 및 패치 수집 로직 통합
- **`Core/SafePatcher.cs` 최적화 및 중복 제거:**
  - `PatchAll`의 정상 경로 및 `ReflectionTypeLoadException` 폴백 경로에 중복되어 있던 `.Where(...).ToList()` LINQ 체인을 `FilterHarmonyPatchTypes(Type[])` 공용 루프로 통합하고 `using System.Linq;` 의존성을 제거.
  - `types == null` 방어를 추가해 예외/비정상 어셈블리 반환 시의 안전성을 보강.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.43] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 곡 목록·로딩 씬 훅 `Prepare()` 완비 (전 패치 100% 사전 대상 검사 달성)
- **`SongListHooks` & `LoadingSceneHooks` `Prepare()` 보강:**
  - `MainTrackList_Start_Patch`, `TrackListBlockCtrl_SetSelected_Patch`, `MainTrackList_GotoSceneData_Patch`, `LoadingGamePlay_Start_Patch` 4개 패치에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 `Hooks/` 전체 65개 Harmony 패치 모두 사전 대상 검사(`Prepare`)를 완비.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.42] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 인게임 리듬 훅 사전 대상 검사(`Prepare`) 및 중복 제거
- **`InGameRhythmHooks` `Prepare()` 전면 보강 및 `lane` null 가드:**
  - `RhythmGameController_Start_Patch`, `LoadKoreographyEvents_Patch`, `ReplaceLaneEventsFromTrack_Patch`, `ReplaceLaneEventsFromTrackAtSample_Patch`, `LoadLineBarEvents_Patch`, `ReplaceLineBarEventsFromTrack_Patch`, `ReplaceLineBarEventsFromTrackAtSample_Patch` 7개 패치에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 `InGameRhythmHooks` 전 패치의 사전 대상 검사를 완비.
  - 레인/라인바 로드·교체 훅에 `lane == null` 조기 반환 가드를 추가하고, `ReplaceLaneEventsFromTrack`·`ReplaceLineBarEventsFromTrack`의 중복 `timeSamples` 조회를 `ResolveCurrentSample` 공용 헬퍼로 통합.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.41] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 에셋·비디오 훅 사전 대상 검사(`Prepare`) 및 생존 가드 보강
- **`AssetManagerHooks` `Prepare()` 전면 보강 및 null 가드:**
  - `Bank_PV_Ctrl_PlayPVVideo_Patch`, `SimpleRandomVideo_LoadVideoSmart_Patch`, `SimpleRandomVideo_LoadVideo_Patch`, `VideoPlayer_Play_Patch`, `VideoPlayer_Prepare_Patch`, `MainTrackList_Start_Patch` 6개 패치에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 `AssetManagerHooks` 전 패치의 사전 대상 검사를 완비.
  - `EnforceCustomBgaUrl`에서 `player.gameObject` null 가드를 추가해 오브젝트 소멸 직전 로깅 시의 NRE 가능성 차단.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.40] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 에셋·난이도 UI 훅 사전 대상 검사(`Prepare`) 보강
- **`AssetManagerHooks` & `SongListHooks` `Prepare()` 보강:**
  - `TrackAssetManager_LoadAudioClip_Patch`·`TrackAssetManager_LoadVideoURL_Patch` 및 `DiffCtrl_UpdateStarDisplay_Patch`·`DiffCtrl_SelectNextDifficulty_Patch`·`DiffCtrl_SelectPreviousDifficulty_Patch` 5개 패치 클래스에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 게임 업데이트 시 대상 메서드 소실에 대한 사전 진단과 훅 격리를 강화.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.39] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 곡 주입 훅 가드·중복 판정 통합·진단 정렬 최적화
- **`SongInjectorHooks` 가드 및 판정 통합:**
  - `MainTrackList_Start_InjectCopy_Patch`에 `Prepare()`(`HasPatchTarget`)를 추가해 대상 메서드 소실 시 사전 경고를 남기도록 보강.
  - `IsCustomBlock`을 `StringComparison.Ordinal` 기반으로 명확히 하고, `MainTrackList_Start_InjectCopy_Patch`의 중복 검사를 `IsCustomBlock(existing)` 호출로 통합.
- **`ChartDiagnostics` LINQ 정렬 제거:**
  - `DumpOnce`의 `OriginalLaneSamples.OrderBy(...)`를 `List.Sort(string.CompareOrdinal)`로 대체해 진단 시 불필요한 LINQ 할당을 제거.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.38] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 로딩·결과 화면 훅 사전 가드 보강 및 VideoPlayer 적용 로직 통합
- **Harmony `Prepare()` 사전 대상 검사 보강 (`LoadingSceneHooks`, `AssetManagerHooks`):**
  - `LoadingGamePlay_InitializeAndPlayAnimations_Patch`·`LoadingGamePlay_HandleEmptyFields_Patch`·`LoadingManager_LoadScene_Patch`·`Panel_Result_GetPreviewClip_Patch`·`Panel_Result_Awake_Patch`·`Panel_Result_ApplyText_Patch`에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 업데이트 시 대상 메서드 소실에 대한 사전 진단과 훅 격리를 강화.
- **중복 코드 제거 (`AssetManagerHooks`):**
  - `Panel_Result_Awake_Patch`와 `Panel_Result_ApplyText_Patch`에 중복되어 있던 `VideoPlayer` BGA 적용/음소거 루프를 `ApplyBgaOrMuteToPlayers` 공용 헬퍼로 추출.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.37] - 2026-12-10

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 훅 사전 가드 보강 · 샘플 역전 방어 · 커버 텍스처 생존 검사
- **Harmony `Prepare()` 사전 대상 검사 보강 (`InGameRhythmHooks`, `SongListHooks`):**
  - `RhythmGameController_ChangeDrumMode_Patch`·`RhythmGameController_ChangeDrumModeScore_Patch`·`MainTrackList_GoToTrack_Patch`·`TrackListBlockCtrl_OnPointerClick_Patch`에 `Il2CppReflectionHelper.HasPatchTarget(...)`를 추가해 `LogLevel=3`에서도 대상 메서드 소실 시 사전 경고를 남기고 안전하게 건너뛰도록 보강.
  - `CoverArtController_Initialize_Patch`에 `Prepare()` 가드를 추가하고, `TrackListBlockCtrl_OnPointerClick_Patch`의 `UniqueID` 직접 읽기를 `Il2CppReflectionHelper.GetValueResilient`로 통일.
- **BMS 레인 샘플 역전·음수 방어 & 커버 텍스처 생존 검사 (`InGameRhythmHooks`, `CustomSongEntry`):**
  - `BuildBmsLaneEvents`에서 계산된 `startSample < 0` 및 `endSample < startSample` 역전 케이스를 클램프하여 손상된 롱노트/음수 타이밍에서도 게임 이벤트가 깨지지 않도록 방어.
  - `CustomSongEntry.LoadCoverSprite()`에서 캐시된 `CoverSprite`의 `texture` 파괴 여부(`CoverSprite.texture != null`)까지 검사해 씬 전환 후 빈 텍스처가 재사용되는 현상을 방지.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건, `tools/check_docs.py` 링크 유효.

## [1.1.36] - 2026-12-07

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 릴리스 스크립트 사전 점검 · 저장소 위생 검사 확장 · 인수인계 문서 최종 정리
- **`tools/release.ps1` 되돌릴 수 없는 단계 전 사전 점검:**
  - 태그를 푸시한 뒤에야 gh 미설치·로그아웃·같은 이름의 릴리스가 드러나면 "태그만 있고 릴리스는 없는" 반쪽 상태가 남았음. `-Publish`는 이제 태그 생성 전에 `gh` 존재·`gh auth status`·원격 태그(`git ls-remote --tags`)·기존 GitHub 릴리스(`gh release view`)를 확인. 태그 푸시 뒤 `gh release create`만 실패했을 때의 수동 복구 명령을 도움말에 적음.
  - `dist/`의 이전 버전 `release-notes-v*.md`를 자동 정리(매 릴리스마다 손으로 지우던 것).
  - 네이티브 명령 stderr를 `ConvertTo-OutputLine`으로 풀어 출력 — PS 5.1에서 빈 stderr 줄이 `System.Management.Automation.RemoteException`으로 찍히던 문제와, `bump_version.py --check` 결과가 버퍼링 때문에 스크립트 맨 끝에 찍히던 순서 문제 수정.
- **릴리스 스크립트 정적 검사 (`tools/test_release_script.py`, 5개):** CI에서 실행할 수 없는 `release.ps1`의 핵심 순서(사전 점검 → 태그 생성 → 태그 푸시 → 릴리스 생성, 품질 관문 → `-warnaserror` 빌드, DLL만 첨부)를 주석을 뺀 코드 줄 기준으로 고정.
- **저장소 위생 검사 확장 (`tools/test_repo_hygiene.py`, 2 → 6개):** 짝 없는 CR(`\r\r\n` — CRLF 파일에 LF 기준 치환을 하다 v1.1.34 작업 중 실제로 생김, `splitlines` 기반 기존 검사로는 안 잡힘)과 BOM 없는 비 ASCII `.ps1`(Windows PowerShell 5.1이 CP949로 읽어 한글이 깨짐)을 검사.
- **인수인계 문서:** `AGENTS.md`에 텍스트 편집 위생 규칙(셸 heredoc 이스케이프 함정과 검사 도구), `environment-and-build.md` 릴리스 절에 사전 점검·복구 절차 반영.

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`) + Python 툴링 `unittest` **41개**(`41/41`, 32 → 41: 릴리스 스크립트 5·위생 4) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`, 이름 바인딩 5개), `release.ps1` PowerShell 파서 오류 0.

## [1.1.35] - 2026-12-07

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 음원 확장자 규칙 단일화 · 스모크 테스트 결과에 훅 실패 목록
- **음원 확장자 → 형식 표를 한 곳으로 (`SongAssetRules.GetAudioFormat` / `AudioFormat`):**
  - BGM 후보 선별(`IsSupportedAudioExtension`: `.ogg`/`.wav`/`.mp3`)과 로드 시 `AudioType` 결정(`CustomSongEntry.GetAudioType`: 여기에만 `.oga`/`.aif`/`.aiff`)이 따로 놀아, 로더의 세 분기는 도달할 수 없었고 한쪽만 고치면 "선별은 되는데 로드 형식이 UNKNOWN"이 될 수 있었음. 순수 .NET 표 하나로 합치고 로더는 Unity 열거형으로 옮기기만 함(지원 형식은 그대로 `.ogg`/`.wav`/`.mp3`, `.oga`는 Opus/FLAC 코덱일 수 있어 제외).
- **스모크 테스트 결과 줄에 SafePatcher 실패 훅 (`SmokeTest.DescribeHookFailures`):**
  - 게임 업데이트 뒤 `[SmokeTest] PASS`여도 일부 훅(드롭·세이브 차단 등)이 빠졌을 수 있는데, 지금까지는 로그 첫머리의 `[SafePatcher] 훅 적용 요약`을 따로 찾아야 했음. 결과 줄 끝에 `훅 실패 0 (적용 N)` 또는 `훅 실패 K개: 이름…`을 붙임(판정에는 영향 없음).

### 테스트 & 품질
- C# 단위 테스트 **173개**(`173/173`, 164 → 173: 음원 확장자 표 9케이스 — 대소문자·미지원 `.flac`/`.oga`/`.aiff`·빈 값/`null`, 선별·ogg 판정과의 일치) + Python 툴링 `unittest` **32개**(`32/32`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`, 이름 바인딩 5개).

## [1.1.34] - 2026-12-07

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 예외 없는 엄격 UTF-8 판정 · info.txt 문자열 값 따옴표 정제 · 줄 단위 읽기 공유 상태 제거
- **엄격 UTF-8 판정에서 예외 제거 (`TextDecoder.TryDecodeStrictUtf8`):**
  - 예전에는 `UTF8Encoding(throwOnInvalid: true).GetString`의 `DecoderFallbackException`으로 UTF-8 여부를 가려, UTF-8이 아닌 파일(Shift-JIS/CP949 BMS·메모장 ANSI info.txt)마다 예외가 한 번씩 던져졌음(게임 시작 시 `hwa/` 스캔에서 곡 수만큼, 차트 로드 때마다). `System.Text.Unicode.Utf8.ToUtf16`의 상태 코드(`OperationStatus.Done`)로 판정해 예외 비용 없이 같은 결과를 냄(잘린 멀티바이트·서로게이트 인코딩·과잉 길이 인코딩 모두 거부).
- **`ReadAllLines`가 공유 정적 상태를 바꾸지 않음 (`TextDecoder.ReadAllLines(path, pref, out encodingName)`):**
  - config.txt·info.txt 로더가 쓰는 `ReadAllLines`가 내부에서 `LastEncodingName`(하위 호환용 공유 정적 값)을 덮어써, 곡 스캔 중 BMS 로드 로그의 인코딩 이름이 섞일 수 있던 경로를 끊음. 인코딩 이름이 필요하면 새 `out` 오버로드를 씀.
- **info.txt 문자열 값의 양끝 따옴표 정제 (`SongInfoParser.SetText`):**
  - 차트 경로(`chart_easy` 등)만 따옴표를 벗겨, `제목 : "My Song"`이 따옴표째 곡 목록·로딩 화면에 표시되던 문제. 제목·부제·아티스트·앨범·BGA 제작자·매퍼도 같은 규칙(양끝 `"…"`/`'…'` 한 쌍)으로 정제하고, 벗긴 뒤 빈 값(`제목 : ""`)은 앞의 유효 값을 지우지 않음. 짝이 맞지 않는 따옴표는 그대로 둠.

### 테스트 & 품질
- C# 단위 테스트 **164개**(`164/164`, 160 → 164: 엄격 UTF-8 판정 경계값·`ReadAllLines` 공유 상태 불변·문자열 값 따옴표 정제·빈 따옴표/짝 없는 따옴표) + Python 툴링 `unittest` **32개**(`32/32`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`, 이름 바인딩 5개).

## [1.1.33] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 훅 대조기 타입 검사(PARAM_TYPE·ARGS_AMBIGUOUS) · v1.1.27 이름 바인딩 전환 되돌림 · 제어 문자 위생 검사
- **훅 대조기 확장 (`tools/check_hook_targets.py`):**
  - `PARAM_TYPE`: 이름으로 받는 파라미터의 타입이 대상과 다르거나(`bool` ↔ `int`), `__result` 타입이 반환 타입과 다르면 보고(`object`는 호환).
  - `ARGS_AMBIGUOUS`: `object[] __args`에서 `HookArgs.First<T>`/`FirstInt`/`FirstValue`로 고르는 타입이 대상 시그니처에 둘 이상이면 보고(첫 번째가 골라져 순서에 의존).
  - `--verbose`/`--json`에 이름 바인딩 훅 목록(`name_bound`) 추가.
- **v1.1.27 두 훅 되돌림 (`SongListHooks` / `InGameRhythmHooks`):**
  - `TrackListBlockCtrl.SetSelected(bool isSelected, bool animated = true)`는 bool 인자가 둘이라 `__args` 타입 선택이 모호하고, `EnsureAudioSourceBound`는 매 프레임일 수 있어 `__args` 배열 할당을 피해야 함 — 둘 다 `rationale-and-design.md` ⑧에 의도적 이름 바인딩으로 명시돼 있었으나 v1.1.27에서 잘못 전환했던 것을 원래대로 복원. 새 `ARGS_AMBIGUOUS` 검사가 같은 실수를 잡음.
- **저장소 위생 테스트 (`tools/test_repo_hygiene.py`):** 추적 텍스트 파일에 탭·개행 외 제어 문자(U+0008 등)가 있으면 실패 — 셸 이스케이프로 `\b`가 백스페이스로 바뀐 사고가 작업 중 두 번 있었음.

### 테스트 & 품질
- C# 단위 테스트 **160개**(`160/160`) + Python 툴링 `unittest` **32개**(`32/32`, 27 → 32) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`, 이름 바인딩 5개).

## [1.1.32] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 순정 곡 경로 병목 제거 · 문화권 독립 문자열 변환 · 스모크 코루틴 보호
- **커스텀 곡 조회 선형 탐색 제거 (`CustomSongLibrary`):**
  - `FindByTrackID`/`FindByTitle`이 인덱스에 없으면 `Entries` 전체를 선형 탐색했는데, 순정 곡 ID(항상 미스)로 불리는 `GameData.IsTrackUnlockedOrFree` 훅(곡 목록 블록마다)·세이브 차단 판정에서 매번 O(곡 수) 순회가 일어났음. 주입 ID는 `RegisterInjectedTrack`에서만, 제목은 `Scan`에서만 바뀌므로 인덱스만 보도록 정리.
  - 제목 인덱스를 "제목 → 동명 곡 목록"으로 바꿔 `FindByTitleAndAlbum`(곡 목록 재구성 시 기존 사본마다 호출)을 O(곡 수)에서 O(동명 곡 수)로 축소 — 사본 재사용 패스 전체가 O(N²) → O(N).
- **로딩 씬 UI 주입 조기 반환 (`LoadingSceneHooks.ApplyLoadingUiMetadata`):**
  - 로딩 씬마다 3번(`Start`/`InitializeAndPlayAnimations`/`HandleEmptyFields`) 불리는데, 순정 곡에서도 `gameData` IL2CPP 읽기(실패 시 폴백 후보 순회)를 먼저 한 뒤 커스텀 곡 여부를 확인하던 순서를 바로잡음.
- **문화권 독립 문자열 변환 (`ValueConversionHelper.ToInvariantString` / 난이도 별 표시):**
  - 내성 리플렉션의 문자열 변환(`TryConvertValue<string>`, `TryAdaptValueForTargetType(string)`)이 `val.ToString()`이라 소수점 콤마 로캘(독일어 등)에서 게임 float 값이 `"1,5"`가 되던 문제를 `IFormattable.ToString(null, InvariantCulture)`로 수정(열거형은 이름 그대로).
  - 난이도 별 수(`NowTrackLevel`, 로딩 씬·곡 선택 난이도 텍스트)를 `ToString(CultureInfo.InvariantCulture)`로 통일.
- **스모크 테스트 코루틴 보호 (`SmokeTest.SelectAndPlay`):**
  - 이동 완료 판정의 `list.NowIndex`를 `try` 밖에서 읽어, 목록이 파괴된 순간 코루틴이 PASS/FAIL 줄 없이 끝날 수 있던 문제 수정.

### 테스트 & 품질
- C# 단위 테스트 **160개**(`160/160`, 159 → 160: 소수점 콤마 로캘 문자열 변환) + Python 툴링 `unittest` **27개**(`27/27`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`), `check_docs.py` 문서 링크 유효, GitHub Actions `offline-tests` 통과.

## [1.1.31] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 문서 링크·앵커 자동 검사 · CI 문서/버전 게이트
- **Markdown 상대 링크·앵커 검사 도구 (`tools/check_docs.py` / `tools/test_check_docs.py`):**
  - 저장소의 모든 추적 `*.md`에서 `[텍스트](대상)`·`[id]: 대상` 링크를 모아 대상 파일/폴더 존재를 확인하고, `#앵커`는 대상 문서 제목에서 만든 GitHub 앵커(한글 유지·중복 제목 `-1` 접미사)와 대조. 같은 문서 앵커(`#...`), 루트 기준(`/…`), `%20` 디코딩, `Foo.cs:42` 줄 번호 링크 지원, 외부 링크·코드 블록·인라인 코드는 제외.
  - 문서를 `docs/handover/`로 나누고 옮기는 동안 반복된 링크 깨짐(v1.1.25 등 수동 정리)을 자동으로 잡음. 현재 59개 링크 모두 유효.
- **CI·릴리즈 게이트 확장 (`.github/workflows/offline-tests.yml` / `tools/release.ps1`):**
  - CI에 `python tools/check_docs.py` + `python tools/bump_version.py --check` 단계 추가, `release.ps1`도 Python 단위 테스트 직후 문서 링크 검사를 실행.
- **문서 정합:** `docs/README.md`의 `dead-ends.md` 항목 수(21 → 23가지), `AGENTS.md` 명령 목록에 `check_docs.py` 추가.

### 테스트 & 품질
- C# 단위 테스트 **159개**(`159/159`) + Python 툴링 `unittest` **27개**(`27/27`, 20 → 27: 문서 링크 검사 7개) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`), GitHub Actions `offline-tests` 통과.

## [1.1.30] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### config.txt 설정 정의 단일화 · 범위 조정 경고
- **설정 키 정의 표 하나로 통합 (`ModConfigParser.Settings` / `ModConfig`):**
  - 키 목록(`KnownKeys`)·파싱 분기(13개 `else if`)·저장 템플릿(`ModConfig.Save`의 주석 포함 40줄)·빠진 키 덧붙이기(`ModConfig.FormatValue` switch)·기본값(`ModConfig` 프로퍼티 초기화식)이 다섯 곳에 흩어져 있던 것을 키 정의 표(이름·옛 이름·파싱·저장 형식·템플릿 주석) 하나로 통합. 기본값·허용 범위는 `ConfigValues` 한 곳에만 둠.
  - 키 조회를 13단 문자열 비교 체인에서 대소문자 무시 사전 O(1) 조회로 변경, 옛 이름(`AutoMode`)도 같은 사전에서 정식 키로 매핑(`CanonicalKey`) — 빠진 키 덧붙이기의 `AutoMode` 전용 분기 제거.
  - `ModConfig` 프로퍼티 setter를 `private`으로 좁히고 저장 템플릿은 `ModConfigParser.BuildConfigLines`가 생성(출력 내용은 이전과 동일).
- **범위 밖 설정 값 경고 (`ParseResult.AdjustedValues`):**
  - `LogLevel=99`, `NoteSwayAmplitude=-5`, `NoteSpeedChaosMax`<`Min`처럼 형식은 맞지만 허용 범위를 벗어난 값이 조용히 잘리던 것을, 로드 시 `[ModConfig] … 허용 범위를 벗어나 조정했습니다: LogLevel=99 → 2` 경고로 알림.

### 테스트 & 품질
- C# 단위 테스트 **159개**(`159/159`, 155 → 159: 템플릿 전 키 포함·기본값 왕복, 비기본값 왕복, 범위 조정 보고, 옛 이름/대소문자 정규화) + Python 툴링 `unittest` **20개**(`20/20`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`), GitHub Actions `offline-tests` 통과.

## [1.1.29] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 숫자 값 엄격 파싱 (소수점 콤마 BPM 10배 오해석 수정) · Steam 매니페스트 문화권 독립
- **BMS 숫자 헤더/채널 값 파서 교체 (`BmsParser.TryParseBmsDouble`/`TryParseBmsFloat`):**
  - `#BPM`, `#BPMxx`, `#STOP`, `#STOPxx`, `#TOTAL`, `#xxx02`(마디 배율)가 `NumberStyles.Any`로 해석돼 천 단위 구분자·통화 기호·괄호 음수까지 받아들였고, 유럽식 소수점 콤마로 쓴 `#BPM 145,5`가 **1455 BPM**(10배 빠른 차트), `#00002:0,75`가 마디 배율 **64(상한)**로 조용히 해석되던 문제 수정.
  - 이제 부동소수점 형식(앞뒤 공백·부호·소수점·지수)만 받고, 콤마가 정확히 하나이며 마침표가 없을 때만 소수점 콤마로 다시 읽음. 값 양끝 따옴표 허용, `1,000,000`·`1,234.5`·`$150`·`(150)`·`150 BPM`·`Infinity`/`NaN`은 거부(기존 값 유지). float 범위를 넘는 값도 거부.
- **Steam 매니페스트 `StateFlags` 문화권 독립 (`SteamManifestParser`):**
  - `long.TryParse`를 `NumberStyles.Integer` + `InvariantCulture`로 고정해 시스템 로캘과 무관하게 업데이트 대기 플래그를 판정.

### 테스트 & 품질
- C# 단위 테스트 **155개**(`155/155`, 138 → 155: 소수점 콤마 헤더·마디 배율 2개 + 허용/거부 형식 14케이스 + float 범위 1개) + Python 툴링 `unittest` **20개**(`20/20`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`). v1.1.28부터 GitHub Actions CI도 다시 통과.

## [1.1.28] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 리플렉션 조회 예외 누출 차단 · 플랫폼 무관 경로 처리 (CI 복구 후 첫 실패 수정)
- **대소문자 충돌 멤버의 `AmbiguousMatchException` 누출 차단 (`Il2CppReflectionHelper` → 신규 `Core/Wrapper/MemberLookup.cs`):**
  - 예전 `FindPropertyResilient`/`FindFieldResilient`/`FindMethodResilient`는 `GetProperty`/`GetField`/`GetMethod`에 `BindingFlags.IgnoreCase`를 줘서, 한 타입에 대소문자만 다른 멤버(Il2CppInterop이 필드를 같은 이름 프로퍼티로 노출하므로 필드 `score` + 프로퍼티 `Score` 같은 조합)가 생기면 정확 일치가 있어도 예외를 던졌고, 이 예외가 캐시 팩토리(`GetOrAdd`) 밖으로 새어 `GetValueResilient`/`SetValueResilient`/`InvokeMethodResilient`의 폴백 후보 탐색 전체가 실패할 수 있었음.
  - 조회 규칙을 순수 .NET `MemberLookup`으로 분리: ① 상속 체인 전체에서 대소문자 **정확** 일치 우선 → ② 타입별 대소문자 무시 **유일** 일치(모호하면 건너뜀). 인덱서·파라미터 있는 메서드·제네릭 메서드는 제외하고, 로드 불가 타입은 건너뛰며 어떤 경우에도 예외를 던지지 않음.
- **경로 구분자 플랫폼 의존 제거 (`SongAssetRules.GetDirectoryName`):**
  - `Path.GetFileName`에 맡기던 마지막 폴더명 추출을 `\`·`/` 동시 처리로 변경 — v1.1.27에서 CI를 복구하자마자 Linux 러너에서 `C:\hwa\Album\MySong`이 통째로 반환되는 실패가 드러남(v1.1.19~v1.1.26 동안 CI가 꺼져 있어 숨어 있던 문제).

### 테스트 & 품질
- C# 단위 테스트 **138개**(`138/138`, 133 → 138: `MemberLookup` 5개 + 경로 구분자 케이스 보강) + Python 툴링 `unittest` **20개**(`20/20`) 전체 통과.
- Release 빌드(`-warnaserror`) 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.27] - 2026-12-06

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### CI 복구 · 훅 예외 누출 차단 · 파라미터 이름 비의존 확대 · 버전 일괄 갱신 도구
- **GitHub Actions CI 복구 (`.github/workflows/offline-tests.yml` / `tools/test_ci_workflow.py`):**
  - v1.1.19 병합 이후 `uses: setup-dotnet@v4`(소유자 `actions/` 누락)로 워크플로 파일 자체가 무효가 되어 CI가 잡 없이 0초 만에 실패하던 문제를 `actions/setup-dotnet@v4`로 수정.
  - `actions/setup-python@v5`(3.12)를 명시하고 Python 단계를 `py_compile tools/*.py` + `unittest discover -v`로 확장.
  - 워크플로의 모든 `uses:` 값이 `owner/repo@ref`·`./로컬`·`docker://` 형식인지 검사하는 회귀 테스트 `tools/test_ci_workflow.py` 추가(같은 실수를 로컬 `unittest`·CI·`release.ps1`에서 잡음).
- **인게임 레인/라인바 재로드 훅 예외 누출 차단 (`InGameRhythmHooks`):**
  - `ReplaceLaneEventsFromTrackAtSample`/`ReplaceLineBarEventsFromTrackAtSample` Postfix가 `audioCom.timeSamples`를 `try` **바깥**에서 인자 유무와 상관없이 매번 읽어, 씬 전환으로 `audioCom`이 파괴된 순간 IL2CPP 예외가 훅 밖(원본 게임 코드)으로 새 나갈 수 있던 문제 수정.
  - `ResolveCurrentSample` 헬퍼로 `currentSample` 인자를 우선 쓰고, 인자가 없을 때만 `try` 안에서 `audioCom.timeSamples`를 읽도록 변경(정상 경로 IL2CPP 호출 1회 절감).
- **파라미터 이름 비의존(`object[] __args`) 확대 (`InGameRhythmHooks` / `SongListHooks`):**
  - `RhythmGameController.EnsureAudioSourceBound(Koreography kore)` Prefix와 `TrackListBlockCtrl.SetSelected(bool isSelected)` Postfix를 타입 바인딩(`HookArgs.First<Koreography>` / `HookArgs.FirstValue(__args, false)`)으로 전환 — 원본 인자 이름이 바뀌어도 패치 단계 예외로 커스텀 BGM 바인딩·곡 선택 판정 전체가 빠지지 않음.
- **릴리즈 버전 일괄 갱신·정합성 검사 도구 (`tools/bump_version.py` / `tools/test_bump_version.py` / `tools/release.ps1`):**
  - `python tools/bump_version.py x.y.z`가 코드 3곳(`DeflateMod.Version`, `AssemblyVersion`/`AssemblyFileVersion`) + 문서 현행 마커 3곳(`AGENTS.md`, `docs/README.md` 감사 차수, `CUSTOM_CHART_FOUNDATION.md`)을 BOM·CRLF 보존 상태로 갱신하고 `CHANGELOG.md` 최상단에 빈 섹션을 추가.
  - `--check`는 위 위치와 `audit-history.md` 마지막 감사 기록(버전·차수)까지 대조하며, `release.ps1`이 느린 테스트 전에 먼저 실행(같은 검사가 `test_bump_version.py`로 CI에서도 실행).

### 테스트 & 품질
- C# 단위 테스트 **133개**(`133/133`) + Python 툴링 `unittest` **20개**(`20/20`, 7 → 20: CI 워크플로 3 + 버전 도구 10) 전체 통과.
- Release 빌드(`-warnaserror`)·`SignatureDumper` 멀티타깃 빌드 모두 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.26] - 2026-12-05

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 열거형 비의존 완성 · 리플렉션/BMS 정밀화 · 홀드 분류 캐싱 · 툴링/문서 강화
- **잔여 게임 열거형 직접 참조 전면 제거 (`ValueConversionHelper` / `MemberFallbacks` / `HwaAssetManager` / `SongListHooks` / `InGameRhythmHooks` / `SmokeTest`):**
  - `ValueConversionHelper.TryResolveDifficultyIndex`를 신설해 `Easy`/`EZ`, `Normal`/`NM`, `Hard`/`HD` 이름 기반 우선 해석 + 정수 폴백을 제공.
  - `HwaAssetManager.ReadGameDataDifficulty`와 `SongListHooks.ReadDiffCtrlDifficulty`의 `(int)gd.nowDifficulty` / `(int)diffCtrl.myDifficulty` 열거형 직접 접근을 제거해 `GameData.Difficulty` 선언 이동/변경에 면역화.
  - `MemberFallbacks.RhythmController`(`DrumMode`, `DrumModeScore`)를 신설하고 `InGameRhythmHooks`의 `drumMode`/`drumMode_Score` 직접 접근을 내성 리플렉션으로 전환.
  - `TrackListBlockCtrl.OnPointerClick`, `RhythmGameController.PlayVideoWithOffset`, `SmokeTest.ProbeInGame`의 Unity 객체 `?.` 연산자 사용을 명시적 `!= null` 검사로 통일.
- **리플렉션 네거티브 캐싱 정밀화 & `SafePatcher` 점검 확대 (`Il2CppReflectionHelper` / `SafePatcher`):**
  - `Il2CppReflectionHelper`에서 멤버/메서드 후보 자체가 없을 때(`!foundAnyCandidate`)만 `MissingMemberSentinel` / `MissingMethodSentinel` 네거티브 캐시를 기록하도록 수정(일시적 변환 실패·파괴 객체로 인한 영구 차단 방지).
  - `HasPatchTarget(Type, string, params Type[])`가 `Type.EmptyTypes` 전달 시 정확히 0-인자 오버로드만 검증하고 `WarnOnce` 키·경고에 파라미터 시그니처를 포함하도록 보강.
  - `SafePatcher.InspectedCoreHelperNames`에 `CustomSongEntry`, `CustomSongLibrary`, `GameCompat` 추가.
- **파서·디코더·BMS 정밀도 & 키음 홀드 병목 해소 (`SteamManifestParser` / `TextDecoder` / `SongInfoParser` / `BmsParser`):**
  - `SteamManifestParser.ReadAcfValue` 정규식에 줄 경계(`(?:^|[\r\n])[ \t]*`)를 적용해 값 위치 문자열의 다음 줄 오인 매칭 차단.
  - `TextDecoder`에 정적 `Utf32Be` 캐시, `volatile _providerRegistered`, 스레드 안전 `ReadAllText(path, preference, out encodingName)` 오버로드 추가(`BmsParser.ParseFile`도 이를 사용해 정적 상태 비의존화).
  - `SongInfoParser.Apply`에서 빈 따옴표 차트 경로(`""`, `'   '`)가 기존 유효 경로를 덮어쓰지 않도록 가드, `BmsParser` `#TOTAL`에 `float.IsFinite(total) && total > 0f` 가드 적용.
  - `BmsParser.CalculateTimeAtTick`의 동일 틱 부동소수점 보정을 `if`에서 `while` 루프로 변경해 동일 틱 BPM+STOP 공존 시 `PreStopTimeSeconds` 역추적 누락 버그 수정.
  - `BmsParser.PairHoldNotesByKeysound`에서 `#WAV` 테이블 단위로 홀드 시작/끝을 1회 사전 분류(`wavHoldKinds`)해 노트 루프마다 반복되던 14중 `IndexOf` 스캔 병목 제거.
- **훅 대조기 제네릭/0-인자 확장 & 테스트·문서 최신화 (`tools/check_hook_targets.py` / `tests/` / `docs/`):**
  - `check_hook_targets.py`가 `Type.EmptyTypes`, 배열(`[]`, `[,]`), 중첩 제네릭 파라미터 타입 재귀 정규화를 지원하도록 확장.
  - 오프라인 단위 테스트 C# **7개**(126 → **133개**), Python **2개**(5 → **7개**) 추가 및 `README.md`/`AGENTS.md`/`docs/` 전수 현행화.

### 테스트 & 품질
- C# 단위 테스트 **133개**(`133/133`) + Python 툴링 `unittest` **7개**(`7/7`) 전체 통과.
- Release 빌드(`-warnaserror`)·`SignatureDumper` 멀티타깃 빌드 모두 경고 0 / 오류 0, `tools/check_hook_targets.py` & `--json` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.25] - 2026-12-04

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `BmsChart` 레인 집계/인덱싱 회귀 테스트 & 저장소 전역 문서·교차 링크 최종 정렬
- **`BmsChart` 레인 분배·지연 인덱싱 단위 테스트 보강 (`BmsParserTests`):**
  - `DescribeLaneDistribution`의 하이햇/킥·스네어(1~4열)/드롭 집계 포맷 검증 테스트 추가.
  - `GetNotesForLane`의 `null`/빈 문자열/미지 레인, 대소문자 무시 조회(`"HIHAT_1"`), 직접 `Notes.Add(...)` 시 지연 레인 인덱싱 구축 검증 테스트 추가.
- **전역 문서 교차 링크 및 현행 수치 정합화 (`docs/` / `README.md` / `AGENTS.md`):**
  - `docs/handover/dead-ends.md`·`docs/handover/update-playbook.md`의 단독 `§...` 표기를 클릭 가능한 상대 Markdown 링크로 통일.
  - `README.md`, `AGENTS.md`, `docs/README.md`, `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/handover/rationale-and-design.md`, `docs/handover/hook-targets.md`의 훅 수(`65개`, `63 OK / 2 SKIP`), C#(`126개`)·Python(`5개`) 테스트 수, 감사 버전(`v1.1.25`, 24차) 일괄 최신화.

### 테스트 & 품질
- C# 단위 테스트 **126개**(`126/126`) + Python 툴링 `unittest` **5개**(`5/5`) 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.24] - 2026-12-04

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 훅 검증 툴링 JSON·단위 테스트 · CI/릴리즈 Python 게이트 · `SignatureDumper` 스캔 최적화
- **훅 시그니처 검증기 리팩토링 & `--json` 출력 (`tools/check_hook_targets.py`):**
  - `index_dump(dump_dir)`/`parse_hooks(hooks_dir)`를 인자화하고 핵심 로직을 `analyze_hooks(...)`로 분리, `with open(...)` 적용.
  - `--json` 옵션 추가(총계/상태별 `items` JSON 리포트 출력, 종료 코드 규칙 기존과 동일).
- **Python 툴링 회귀 테스트 & CI/릴리즈 게이트 (`tools/test_check_hook_targets.py` / `.github/workflows/offline-tests.yml` / `tools/release.ps1`):**
  - `CheckHookTargetsTests` (`unittest`) **5개** 신설(타입 정규화, 중첩 제네릭 파라미터 분할, 오버로드 필터·`MISSING`/`OVERLOADED`/`PARAM`/`GUARD_MISMATCH`/`SKIP` 종단 검증).
  - CI 및 `tools/release.ps1`에 `python -m unittest discover -s tools -p "test_*.py"` 자동 실행 추가.
- **`SignatureDumper` 멀티플레이 지표 스캔 병목/할당 제거 (`SignatureDumper/Program.cs`):**
  - 파일마다 19개 개별 정규식을 순회하던 `compiledPatterns`를 단일 통합 컴파일 정규식과 재사용 `HashSet<string>` 매칭으로 교체하고 미사용 `using System.Linq;` 제거.

### 테스트 & 품질
- C# 단위 테스트 **124개**(`124/124`) + Python 툴링 `unittest` **5개**(`5/5`) 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` & `--json` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.23] - 2026-12-04

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 파서/인게임 주입 할당·중복 조회 제거 & 프리로드·카탈로그 최적화
- **BMS 파싱 안정성·할당 절감 (`BmsParser`):**
  - `#PLAYLEVEL`/`#PLAYER`/`#LNTYPE` 파싱에 `NumberStyles.Integer` + `CultureInfo.InvariantCulture`를 적용.
  - `BranchState`에 `HasUnclosedFrames`/`UnclosedFrameCount`를 추가해 `#ENDIF` 없이 끝난 `#IF` 블록 시 `chart.Warnings` 경고 기록.
  - `GenerateNotes`에서 `chart.Notes.Capacity` 사전 예약, `PairLongNotesFromLnChannels`/`PairLongNotes`/`PairHoldNotesByKeysound`의 `toRemove` `HashSet` 지연 할당으로 불필요한 메모리 할당 감소.
- **인게임 차트/이벤트 용량 예약 & 중복 조회 제거 (`InGameRhythmHooks`):**
  - `PopulateCustomDropEvents`가 활성 `BmsChart`를 반환해 `InitializeKoreographyTracks`에서 `GetActiveChartForGame` 2회 호출 제거.
  - `BuildBmsLaneEvents`·`BuildBmsLineBarEvents`에서 `Il2CppSystem.Collections.Generic.List<KoreographyEvent>` 초기 용량 사전 예약.
- **로딩 프리로드 가드 & 카탈로그 로깅 (`LoadingSceneHooks` / `CustomSongLibrary`):**
  - `LoadingGamePlay.Start`에서 이미 `BgmClip`이 캐시되었거나 `IsBgmLoading` 중이면 중복 BGM 프리로드 코루틴을 시작하지 않도록 가드.
  - `CustomSongLibrary.LogCatalog`의 `Entries.GroupBy(...)` LINQ 호출을 단일 패스 `Dictionary` 그룹화로 교체해 시작 시 LINQ 할당 및 `using System.Linq;` 제거.

### 테스트 & 품질
- `BmsParserTests` 2개 케이스(미종료 `#IF` 경고, `#PLAYLEVEL`/`#PLAYER`/`#LNTYPE` 정수 파싱) 추가 → 총 **124개** 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.22] - 2026-12-04

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SongAssetRules` 분리 & 복제 트랙 메타데이터·BGA 결함 수정
- **에셋 선별/URI 규칙 순수 .NET 분리 (`Core/SongAssetRules.cs` / `CustomSongEntry`):**
  - `CoverRank`, `BgaRank`, `HasBgmKeyword`, `IsBetterBgmCandidate`, `GetDirectoryName`, `BuildFileUri`를 순수 .NET `SongAssetRules`로 분리하고 테스트 프로젝트에 링크(`CustomSongEntry` 기존 public API는 그대로 위임).
- **복제 트랙 정렬·신곡 배지·PV 키 누락 정리 (`CustomTrackWrapper` / `MemberFallbacks` / `SongInjectorHooks`):**
  - `TrackTitleReading`, `pv_Key`, `isNewSong` 멤버를 `MemberFallbacks.TrackBlock`과 `CustomTrackWrapper`에 추가(`ApplySongMetadata`에서 `TitleReading = meta.Title`, `IsNewSong = false` 설정).
  - BGA 없는 커스텀 곡 사본 생성 시 `VideoKey`와 함께 `PvKey`도 초기화해 숙주 PV 재생 경로 잔류 차단.
- **결과 화면 BGA 없는 곡 스캔 병목 제거 & 오디오 음소거 (`AssetManagerHooks`):**
  - `Panel_Result.Awake`/`ApplyText`에서 커스텀 BGA가 없을 때 `FindObjectsOfType<VideoPlayer>()` 씬 전체 스캔을 생략하고 자식 `VideoPlayer`만 음소거(`MuteVideoPlayer`)하도록 최적화.

### 테스트 & 품질
- `SongAssetRulesTests` 14개 케이스(`Theory` 11 + `Fact` 3) 추가 → 총 **122개** 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.21] - 2026-12-04

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### `SteamManifestParser` 분리 & 열거형/내성 사각지대 완전 제거
- **Steam 매니페스트 파싱 순수 .NET 분리 (`Core/SteamManifestParser.cs` / `GameCompat`):**
  - `.acf` 값 추출·빌드 일치·업데이트 대기(`TargetBuildID`/`StateFlags` bit 2)·자동 업데이트 감지를 `SteamManifestParser`로 분리하고 테스트 프로젝트에 링크.
- **열거형 비의존·로딩/결과/PV UI 내성 통일 (`NoteHooks` / `LoadingSceneHooks` / `AssetManagerHooks` / `MemberFallbacks`):**
  - `NoteHooks.NoteObject_Initialize_Patch`의 `(int)__instance.noteType` 열거형 직접 접근을 제거하고 `Il2CppReflectionHelper.GetValueResilient<object>` + `MemberFallbacks.NoteObject.NoteType` + `ValueConversionHelper.TryConvertValue`로 전환해 열거형 선언 이동에 완전 면역화.
  - `LoadingSceneHooks`의 `gameData`/`diffStarsCtrl`, `Panel_Result.Awake`의 `gameData`, `Bank_PV_Ctrl`의 `videoPlayer` 접근을 `MemberFallbacks.LoadingUi` / `ResultPanel` / `PvCtrl` 내성 리플렉션으로 통일.
- **커스텀 곡 잠금 해제 보장 (`NoteHooks`):**
  - `GameData.IsTrackUnlockedOrFree` Harmony Prefix 훅을 추가해 커스텀 곡 사본 ID에 한해 항상 잠금 해제를 보장(원곡 ID는 원본 로직 그대로 통과).

### 테스트 & 품질
- `SteamManifestParserTests` 4개 추가 → 총 **108개** 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **65개** 훅: `63 OK / 2 SKIP`).

## [1.1.20] - 2026-12-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 최종 전수 정리·스레드 안전 디코딩·문서 교차 참조 일관화
- **`TextDecoder` 캐싱 및 스레드 안전 오버로드 (`Core/TextDecoder.cs`):**
  - `StrictEncodingCache`(`ConcurrentDictionary<int, Encoding>`)를 도입해 코드페이지별 엄격 `Encoding` 인스턴스를 1회 생성 후 재사용.
  - 정적 `LastEncodingName`을 건드리지 않고 결과와 인코딩 이름을 함께 반환하는 `Decode(byte[], Preference, out string encodingName)` 오버로드 추가(기존 시그니처와 100% 하위 호환).
- **차트 경로 따옴표 정제·누락 경고 & 재스캔 초기화 (`SongInfoParser` / `CustomSongEntry` / `CustomSongLibrary`):**
  - `SongInfoParser`에서 `chart_easy`/`chart_normal`/`chart_hard` 값의 양끝 따옴표(`"`, `'`)를 자동 정제하고, `CustomSongEntry.ParseInfoTxt`에서 지정 차트 파일이 실제로 없으면 경고 로그를 출력해 오타를 즉시 진단.
  - `CustomSongLibrary.Scan()` 재스캔 시 `_originalTitleCollisions.Clear()`를 함께 초기화하고 `FindByTitleAndAlbum`에 `entry.Meta` null-safe 방어 추가.
- **코드 주석·문서 교차 참조 전수 현행화:**
  - 소스·테스트·릴리즈 스크립트 내 옛 `AGENTS.md §...` 주석 10건을 분리된 `docs/handover/*.md` 경로로 전수 교정.
  - `docs/README.md`(누락된 `environment-and-build.md`·`hook-targets.md` 추가), `README.md`, `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/handover/rationale-and-design.md`, `AGENTS.md`를 최신 64개 훅·104개 테스트·`v1.1.20` 기준으로 일치화.

### 테스트 & 품질
- 오프라인 단위 테스트 3개 추가(`TextDecoder.Decode(..., out string)`, `SongInfoParser` 차트 경로 따옴표 정제, `MemberFallbacks` 리플렉션 전수 무결성 검증) → 총 **104개** 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **64개** 훅: `62 OK / 2 SKIP`).

## [1.1.19] - 2026-12-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 툴링·CI·릴리즈 게이트 고도화 & `SignatureDumper` 견고화
- **`tools/check_hook_targets.py` 정밀화:**
  - `[HarmonyPatch(typeof(T), ..., new Type[] { ... })]` 오버로드 지정 시 실제로 지정된 파라미터 타입 목록과 일치하는 덤프 선언만 필터링하도록 수정(중첩 타입 `typeof(A.B)`, `Int32`/`String`/`Single` 별칭 정규화 지원).
  - `[HarmonyPrefix]`/`[HarmonyPostfix]`/`[HarmonyFinalizer]` 속성 기반 훅 메서드 및 멀티라인/3인자 `HasPatchTarget` 가드 인식 보강, 상단 docstring 경로 현행화.
- **`SignatureDumper` 정리 및 안전화 (`SignatureDumper/SignatureDumper.cs`):**
  - `WriteIndividualFiles`와 `WriteCSharpSignatures`에 중복되어 있던 타입 선언/멤버 출력 로직을 `WriteTypeDeclaration` 공통 헬퍼로 통합.
  - 분석된 타입이 0개이면 기존 `Decompiled/` 폴더를 삭제하지 않도록 보호.
- **CI · 릴리즈 게이트 확장 & 로컬 정리:**
  - `.github/workflows/offline-tests.yml`에 `SignatureDumper` (`net8.0 -warnaserror`) 빌드 및 `python3 -m py_compile tools/check_hook_targets.py` 단계 추가.
  - `tools/release.ps1`에 `SignatureDumper` 멀티타깃(`net472` + `net8.0`) `-warnaserror` 빌드 게이트 추가, 로컬 `dist/` 과거 `.zip` 잔재 정리.

### 테스트 & 품질
- `ConfigAndWrapperTests`에 `ModConfigParser` 경계 테스트 추가(중복 키 마지막 값 우선, 주석 내 `=`, 음수 `LogLevel` 0 클램프, `NoteSpeedChaosMin` 하한 클램프, `SuggestKey` 먼 오타 null) → 총 **101개** 전체 통과.
- Release 빌드·`SignatureDumper` 빌드 모두 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **64개** 훅: `62 OK / 2 SKIP`).

## [1.1.18] - 2026-12-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 인게임·에셋 파이프라인 병목 해결 & 수명/컨텍스트 가드 강화
- **인게임 BGM 세대·컨텍스트 가드 & IL2CPP 중복 마샬링 제거 (`InGameRhythmHooks`):**
  - `EnsureInGameCustomBgm`에서 `audioCom`·`audioCom.clip`을 지역 변수에 캐싱해 반복 IL2CPP 프로퍼티 조회를 제거하고, 대기 시 `HwaAssetManager.Active`를 캡처(`requestedEntry`)해 완료 시 현재 컨텍스트/곡이 일치할 때만 `koreo.SourceClip`을 갱신하도록 안전화.
  - `TriggerAudioStartIfReady`의 `audioCom`/`clip` 로깅 조회를 `ModLog.IsVerbose` 안으로 이동해 `LogLevel=0` 불필요 마샬링 제거.
  - `ResolveSamplePosition`을 `BmsParser.SecondsToSample` 공용 헬퍼로 통합해 비유한/`int.MaxValue` 방어 정책을 일치.
  - `BuildBmsLineBarEvents`에도 `EnsureActiveTrackFromGameData(controller)`를 추가해 레인/드롭 주입과 활성 곡 판정 일관성 확보.
- **에셋 스캔·UI 커버·스모크 진단 보강 (`CustomSongEntry` / `HwaAssetManager` / `SmokeTest`):**
  - `CustomSongEntry.ScanFiles`의 `FileInfo.Length` 조회를 `SafeFileLength`로 감싸 접근 불가/손상 파일이 있어도 곡 전체 스캔이 중단되지 않도록 방어, `ApplyLoadedBgm`에 `BgmClip == null` 가드 및 지역 변수 캐싱 적용.
  - `HwaAssetManager.ApplyCustomCoverToHierarchy`에서 이미 읽은 `name` 지역 변수를 재사용해 `img.name` 2차 마샬링 제거.
  - `SmokeTest`에 `RecordDropInjection`을 추가해 스모크 상세 로그에 드롭 주입 개수 진단 표기.

### 테스트 & 품질
- `BmsParserTests`에 48kHz/44.1kHz `SecondsToSample` 재샘플링 정합성 회귀 검증 보강 → 총 **100개** 전체 통과.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **64개** 훅: `62 OK / 2 SKIP`).

## [1.1.17] - 2026-12-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### BMS 파서 정합성·경계 보강 & 키음 분류 캐싱 병목 해소
- **키음 분류 O(1) 사전 캐싱 (`BmsLaneMapper` / `BmsParser`):**
  - `BmsLaneMapper.ResolveGameLane(string, bool)` 및 `FindKickSnareLaneHint(string)` 헬퍼를 추가해 중복 판별 로직을 통합.
  - `BmsParser.GenerateNotes` 진입 시 `#WAV` 테이블 단위로 킥·스네어 여부와 레인 힌트를 1회 사전 계산해, 수천 개 노트 루프마다 반복되던 `Path.GetFileNameWithoutExtension` 할당과 키워드 스캔을 제거.
- **파서 엣지 케이스 정밀화 (`BmsParser`):**
  - `DetectNoteValueWidth`에서 `#WAV`뿐만 아니라 무키음 차트의 3자리 `#BPMxxx` / `#STOPxxx` 정의도 3자리 확장 ID 폭으로 인식하도록 개선.
  - `CalculateTimeAtTick` 이진 탐색 직후 부동소수점 오차(`1e-6`) 범위의 다음 동일 틱 이벤트 보정으로 `PreStopTimeSeconds` 역추적 누락 방지.
  - `PairLongNotesFromLnChannels` 동일 틱(`tail.Tick <= head.Tick`) 겹침 시 잘못된 `HoldPairedCount` 증가 방지 및 단타 강등 처리.
  - `PairLongNotes`(`#LNOBJ`)와 `PairHoldNotesByKeysound`에서 이미 확정된 롱노트(`IsLongNote`)를 덮어쓰거나 Tail로 소비하지 않도록 가드.
  - `SecondsToSample`를 `internal static`으로 승격해 경계값 단위 테스트 및 런타임 샘플 변환 공용화 기반 마련.

### 테스트 & 품질
- 오프라인 단위 테스트 4개 추가 및 `BmsLaneMapper` 사전 판정 헬퍼 검증 보강 → 총 **100개** 전체 통과.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **64개** 훅: `62 OK / 2 SKIP`).

## [1.1.16] - 2026-12-02

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 업데이트 내성 강화 & 리플렉션/열거형 안전성 완성
- **리플렉션 폴백 캐시 정밀화 및 네거티브 캐싱 (`Il2CppReflectionHelper` / `ValueConversionHelper`):**
  - `ResolvedReadMemberCache` 키에 반환 타입(`typeof(T)`)을 포함해 동일 멤버의 다른 타입 조회 충돌을 방지하고, `MissingMemberSentinel` / `MissingMethodSentinel` 네거티브 캐싱을 도입해 모든 후보가 실패한 멤버의 반복 탐색을 제거.
  - `HasPatchTarget(Type, string, params Type[])` 파라미터 시그니처 검증 오버로드 추가.
  - `ValueConversionHelper.TryConvertValue<T>`의 `Enum.Parse`/`Convert.ChangeType` 실패를 `try/catch`로 감싸 예외 대신 `false`를 반환하도록 안전화(`TryAdaptValueForTargetType`과 동작 통일).
- **열거형 비의존·리플렉션 내성 통일 (`ChartDiagnostics` / `SongListHooks`):**
  - `ChartDiagnostics.DumpLane`의 `lane.laneType` 직접 참조를 `Il2CppReflectionHelper.GetValueResilient<object>` + `MemberFallbacks.Lane.LaneType`로 교체해 게임 열거형 노출 금지 규칙 준수.
  - `SongListHooks.ApplyCustomDiffDisplay`의 `diffCtrl.starsCtrl`, `diffCtrl.Diff_Text`, `diffCtrl.gameData` 접근을 `MemberFallbacks.DiffCtrl` 내성 리플렉션으로 통일.
- **세이브·클라우드 격리 및 패치 가드 완성 (`NoteHooks`):**
  - `GameDataCloudSync.KeepLocalSave` Harmony Prefix 훅 추가(차단 시 실패 콜백 즉시 호출로 UI 대기 방지).
  - `GameData_SaveGameData_Patch.Prepare()` 및 `NoteObject_Initialize_Patch.Prepare()`에 `HasPatchTarget` 존재 가드 적용.

### 테스트 & 품질
- 오프라인 단위 테스트 1개 추가(잘못된 문자열/Enum/객체 변환 안전성) → 총 **96개** 전체 통과.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (총 **64개** 훅: `62 OK / 2 SKIP`).

## [1.1.15] - 2026-12-01

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 툴링 & 릴리즈 관문 강화
- **`tools/check_hook_targets.py` 고도화:**
  - 오버로드 지정 패치(`[HarmonyPatch(typeof(T), ..., new Type[] { ... })]`) 인식 추가.
  - `Prepare()`의 `HasPatchTarget(...)` 대상이 `[HarmonyPatch]` 대상과 다르면 `GUARD_MISMATCH`로 보고하도록 교차 검증 추가, 총 훅/OK/SKIP 요약 출력.
- **`tools/release.ps1` 자동 훅 대조 게이트:**
  - `Decompiled/` 폴더와 `python`이 존재하면 빌드 전에 `check_hook_targets.py`를 자동 실행해 문제가 있으면 릴리즈를 중단하도록 강화.
- **`SignatureDumper` 견고성 보완:**
  - 실행 실패 시 종료 코드 `1` 반환(`Environment.ExitCode = 1`), JSON 제어문자(`\b`/`\f`/`\uXXXX`) 및 `char` 리터럴 작은따옴표(`\'`) 이스케이프 추가.

### 병목·코드/로그 청소 & 문서 전수 현행화
- `AssetManagerHooks.MainTrackList_Start_Patch`: `LogLevel=0`에서 커스텀 곡마다 `TrackTitle`을 불필요하게 읽던 호출을 `ModLog.IsVerbose` 안으로 이동.
- `GameCompat`, `SafePatcher`, `InGameRhythmHooks`: 경고 메시지의 플레이북 경로를 `docs/handover/update-playbook.md`로 현행화하고 `HwaAssetManager`/`CustomSongEntry` 주석 정정.
- `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/custom_asset_modding_guide.md`, `docs/README.md`, `docs/handover/update-playbook.md`, `docs/handover/audit-history.md`, `AGENTS.md`, `README.md` 전수 현행화.

### 테스트 & 품질
- 오프라인 단위 테스트 **95개** 전체 통과, Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `tools/check_hook_targets.py` 문제 0건 (총 63개 훅: `61 OK / 2 SKIP`).

## [1.1.14] - 2026-12-01

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 업데이트 내성 강화 & 테스트 분리
- **순수 로직 분리 및 단위 테스트 링크 확장:**
  - `ModConfig`에서 파싱·유효성 검사·오타 제안을 순수 .NET `Core/ModConfigParser.cs`로 분리하고, 잘못된 설정 값(`AutoPlay=maybe`, `LogLevel=abc` 등) 입력 시 `[ModConfig] 잘못된 설정 값` 경고를 남기도록 개선(`Save()` 템플릿 `BlockSave` 안내도 현행화).
  - `Il2CppReflectionHelper`의 값 변환 로직(`TryConvertValue`/`TryAdaptValueForTargetType`)을 순수 .NET `Core/Wrapper/ValueConversionHelper.cs`로 분리.
  - `tests/DEFLATE.CustomChart.Tests`에 `ModConfigParser`, `ValueConversionHelper`, `HookArgs` 3개 파일을 추가 링크.
- **리플렉션 폴백 캐싱 & `DiffCtrl` 내성 강화 (`Il2CppReflectionHelper` / `MemberFallbacks` / `SongListHooks`):**
  - `Il2CppReflectionHelper`에 해결된 백업 멤버·메서드 O(1) 캐시(`ResolvedReadMemberCache`/`ResolvedWriteMemberCache`/`ResolvedMethodCache`)를 추가해 매 호출마다 후보 배열을 재탐색하던 비용 제거.
  - `MemberFallbacks.DiffCtrl`을 신설하고 `SongListHooks.ReadDiffCtrlDifficulty`에서 `diffCtrl.myDifficulty`를 내성 리플렉션으로 읽도록 통일.
- **`SafePatcher` Core 헬퍼 사전 JIT 점검 확대 (`SafePatcher`):**
  - `WarnBrokenHelpers` 점검 범위를 `.Hooks`뿐 아니라 게임 타입 의존 Core 핵심 헬퍼(`HwaAssetManager`, `ChartDiagnostics`, `SmokeTest`, `CustomTrackWrapper`)까지 확대.

### 병목 해결
- **곡 목록 사본 주입 IL2CPP 마샬링 대폭 절감 (`CustomTrackWrapper` / `SongInjectorHooks`):**
  - 원곡 제목 충돌 검사와 복제 템플릿 탐색을 단일 패스(`ScanOriginalTracks`)로 통합해 원곡 116+곡 `TrackTitle` 중복 읽기를 제거.
  - 기존 사본 재사용 루프에서 18개 멤버 전체 래핑 대신 5개 필수 멤버만 직접 읽도록 경량화.
  - `CustomTrackWrapper.Clone()`(C# 메모리 복제)을 추가해 `CreateTrackBlock`에서 불필요한 초기 `ApplyTo`·`new CustomTrackWrapper(cloneBlock)` 왕복(곡당 36회 IL2CPP 호출)을 제거.
- **인게임 레인 로드 경량화 (`InGameRhythmHooks`):**
  - `BuildBmsLaneEvents`의 `lane.laneEvents.Count` 읽기를 `ModLog.IsVerbose` 안으로 이동해 `LogLevel=0`에서 9개 레인마다 발생하던 IL2CPP 카운트 조회 제거.

### 테스트 & 품질
- 오프라인 단위 테스트 6개 추가 (총 **95개** 전체 통과): `ModConfigParser`(유연한 bool·`AutoMode` 하위호환·클램프/비유한 방어·오타 제안·잘못된 값 수집), `ValueConversionHelper`(null 보존·Enum·문화권 무관 변환), `HookArgs`(타입 기반 추출·문자열 요약), `MemberFallbacks.DiffCtrl`.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (`61 OK`, `2 SKIP`).

## [1.1.13] - 2026-12-01

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 버그 수정 및 정합성/수명 안전성 강화
- **BMS 파서 정밀도 및 경계 방어 (`BmsParser`):**
  - `DetectNoteValueWidth`/`Parse` 초입에 null·빈 문자열 가드를 추가해 `ArgumentNullException` 방지.
  - `#TITLE`, `#ARTIST`, `#TOTAL` 등 헤더 지시어 판별에 토큰 경계 검사(`MatchesHeaderDirective`)를 적용해 `#TITLEFONT`, `#ARTISTURL`, `#TOTALNOTES` 등 확장 지시어가 실제 메타데이터를 덮어쓰던 문제 수정.
  - 3자리 확장 ID 차트(`noteWidth == 3`)에서 2자리 `#LNOBJ ZZ`를 `"0ZZ"`로 0-패딩 정규화하고, `PairLongNotes`에서 5x/6x LN 채널을 제외해 5x LN 노트가 `#LNOBJ`로 오인 삭제되지 않도록 차단.
  - `AddBarLine`/`GenerateNotes`의 샘플 위치 계산을 `SecondsToSample` (`Math.Round` + `int.MaxValue` 클램프)로 통일해 `InGameRhythmHooks.ResolveSamplePosition`과 반올림 정책 일치.
- **텍스트 인코딩 및 줄바꿈 처리 개선 (`TextDecoder`):**
  - UTF-32 LE(`FF FE 00 00`)/BE(`00 00 FE FF`) BOM을 UTF-16보다 먼저 검사해 UTF-32 LE 파일 오판 방지.
  - `ReadAllLines`를 `StringReader` 루프로 교체해 `\r\n`, `\n`, 단독 `\r`(CR-only) 줄바꿈을 모두 지원하고 `Substring` 할당 제거.
- **곡 스캔·에셋 수명·콜백 안전성 (`SongInfoParser` / `CustomSongEntry`):**
  - `SongInfoParser.Apply`의 차트 경로 키(`chart_*`) 판정에도 단어 경계 검사(`HasDifficultyKeyword`)를 적용해 `chart_unmei`/`chart_freeze` 오분류 차단.
  - `CustomSongEntry.ScanFiles`에서 난이도 키워드 판별을 `DetectChartDifficultyFromFileName`으로 단일화하고, 미지정 기본 BMS(`genericBms`)가 있을 때 알파벳상 `easy`가 기본 차트로 잡히지 않도록 우선순위(`generic ?? Normal ?? Hard ?? Easy`) 정리.
  - `CustomSongEntry.ParseBmsChart`에서 동일 파일 경로 중복 파싱을 로컬 캐시로 제거.
  - `CustomSongEntry.LoadCoverSprite` 예외 발생 시 생성된 `Texture2D`를 정리해 네이티브 누수 방지, `LoadBgmCoroutine` 세대 교체 시 `onFailed` 호출 및 `_isBgmLoading` 세대 가드 추가.
- **세이브·클라우드 동기화 격리 완성 (`NoteHooks`):**
  - `GameData.FlushDeferredSaveIfNeeded`, `GameDataCloudSync.HandleGameDataSaved`, `GameDataCloudSync.UploadLatestSave` Prefix 훅 추가 (`UploadLatestSave` 차단 시 실패 콜백 즉시 호출로 UI 무한 대기 방지).

### 병목 해결 및 문서화
- `BmsParser`: `ToUpperInvariantIfNeeded`로 불필요한 대문자 문자열 할당을 제거하고 `GenerateBarLines` 리스트 초기 용량 예약.
- `AGENTS.md`·`README.md`·`docs/bms_mapping_spec.md`: 중복 구분선 정리, 세이브/클라우드 차단 훅 목록 반영, 5x/6x LN·2P 채널 및 `ResolvedLane` 홀드 매칭 규칙 현행화.

### 테스트 & 품질
- 오프라인 단위 테스트 6개 추가 (총 **89개** 전체 통과): null/빈 입력 가드, 헤더 토큰 경계 검사, 3자리 `#LNOBJ` 패딩 및 5x LN 격리, `chart_unmei`/`chart_freeze` 경계 검사, CR-only 줄바꿈, UTF-32 LE BOM.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (`61 OK`, `2 SKIP`).

## [1.1.12] - 2026-11-30

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 버그 수정 및 차트/에셋 안정성 강화
- **파일명 짧은 난이도 토큰 단어 경계 검사 (`SongInfoParser` / `CustomSongEntry`):**
  - `ez`, `nm`, `hd`에 단어/구분자 경계 검사를 적용해 `Unmei_Hard.bms`(`nm` 포함)나 `Freeze_Hard.bms`(`ez` 포함)가 Normal/Easy로 오분류되던 문제 수정.
- **커스텀 BGM/커버 수명 및 비동기 로드 안전성 (`CustomSongEntry`):**
  - 런타임 생성 `Texture2D`, `CoverSprite`, `BgmClip`에 `HideFlags.DontUnloadUnusedAsset` 적용.
  - `LoadBgmCoroutine`에서 새 요청 보관 전 기존 `_bgmRequest`를 선제 `Dispose()`하고, `ApplyLoadedBgm` 실패 시 `BgmClip`이 해제된 스트림을 가리킨 채 캐시되지 않도록 정리하며 `onLoaded` 성공/진입 후 `onFailed`가 중복 호출되지 않게 수정.
- **드롭 노트 호스트 차트 복원 차단 (`InGameRhythmHooks`):**
  - `RhythmGameController.LoadDropEventTimesFromKore` Harmony Postfix 훅(`PopulateCustomDropEvents` 공용 헬퍼)을 추가해 루프 리셋/재로드 시 숙주 드롭 노트가 되살아나지 않도록 차단·재주입.
- **BMS 파서 정합성 및 방어 강화 (`BmsParser`):**
  - `DetectNoteValueWidth`와 `#WAV` 헤더 파싱에서 `#WAVCMD`, `#WAVVOL*` 등 비슬롯 지시어를 무시하고 2/3자리 영숫자 키만 허용.
  - `BuildBpmTimeline` & `CalculateTimeAtTick`: 동일 틱에서 BPM 변경(`03`/`08`)이 `STOP`(`09`)보다 먼저 적용되도록 정렬하고, 동일 틱에 여러 `STOP`이 겹치면 가장 이른 `PreStopTimeSeconds`를 반환하도록 수정.
  - `#XXX02` 마디 길이 배율 상한(`64f`) 가드로 `GenerateBarLines` 행/OOM 방지.
  - `noteWidth == 3` 확장 ID 차트에서 2자리 `#BPMxx`/`#STOPxx`/`#WAVxx` 키 공백 오염을 막고 0-패딩(`001` 등)하며, 단일 `#STOP <val>` 키도 `"001"`로 패딩.
  - `PairHoldNotesByKeysound`를 `Channel` 대신 `ResolvedLane` 기준으로 그룹화해 같은 채널 내 타 레인 키음 홀드 오페어링 차단.
  - `PairLongNotesFromLnChannels`에서 5x/6x LN 채널 노트가 없으면 `GroupSortedNotesByChannel` 할당을 생략.
- **세이브 격리 강화 & 핫패스/리플렉션 개선:**
  - `NoteHooks`: `GameData.SaveLocalOnlyData`, `SaveCharBlockStates`, `QueueDeferredSave`, `GameDataCloudSync.ScheduleAutoUpload` 훅을 추가하고 `UpdateGamePlayData`의 `trackID` 검사까지 통합(`ShouldBlockSave`)해 순정 세이브를 건드리지 않으면서 커스텀 곡 세이브·클라우드 자동 업로드를 완전 격리. `NoteSway`의 `Time.timeScale <= 0f` 검사를 `_cachedFrame` 블록 안으로 옮기고 `transform`을 로컬 캐시.
  - `SongInjectorHooks`: 기존 사본 재사용 루프에 `existing.gameObject != null` 가드 추가.
  - `Il2CppReflectionHelper`: 백업 리플렉션 읽기(`TryConvertValue`)에서 유효한 `null` 프로퍼티 값을 실패로 오인해 폴백 체인을 계속 타던 문제 수정.
  - `HwaAssetManager`: `IsInSongSelectContext` setter를 `private set;`으로 제한하고 미사용 파사드 프로퍼티 6개 제거.
  - `BmsLaneMapper`: 미사용 `NormalizeChannel`, `ColumnOf` 제거.
  - `tools/release.ps1`: `AssemblyFileVersion` 일치 검증 추가.

### 테스트 & 품질
- 오프라인 단위 테스트 13개 추가/실질화 (총 **83개** 전체 통과): `CalculateTimeAtTick` 음수/빈 BPM 직접 검증, `Unmei_Hard.bms`/`Freeze_Hard.bms` 난이도 판정, `#WAVCMD`/`#WAVVOL` 무시, 동일 틱 BPM+STOP 순서, 다중 STOP 시점, `#XXX02` 상한, 3자리 ID 패딩, 키음 홀드 레인 격리 등.
- Release 빌드 경고 0 / 오류 0 (`-warnaserror`), `tools/check_hook_targets.py` 문제 0건 (`58 OK`, `2 SKIP`).

## [1.1.11] - 2026-11-29

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 버그 수정 및 파서 정합성 강화
- **BMS 홀드 집계 누적 및 `#LNOBJ` 고아 꼬리 제거 (`BmsParser`):**
  - 5x/6x LN 채널과 키음 기반 홀드가 혼재된 차트에서 `PairHoldNotesByKeysound`가 기존 `HoldPairedCount`/`HoldOrphanHeadCount`를 덮어쓰던 버그를 누적(`+=`)으로 수정.
  - `#LNOBJ`가 채널 첫 노트이거나 연속 등장할 때 유령 단타로 남던 고아 Tail을 제거하고 `HoldPairedCount`/`HoldOrphanTailCount`에 정확히 반영.
  - `#BPM`, `#BPMxx`, `#STOP`, `#STOPxx`, `#XXX02` 파싱 시 비유한 숫자(`Infinity`/`NaN`)를 차단해 타임라인 오염을 방지하고, 미사용 죽은 코드(`IsAllZerosOrEmpty`)를 제거.
- **`info.txt` 주석 줄 오파싱 수정 (`SongInfoParser`):**
  - `#` 또는 `//`로 시작하는 주석 줄에 `제목 :` 같은 키워드가 포함되면 실제 메타데이터를 덮어쓰던 문제를 수정하고, 리터럴 BOM 문자를 명시적 `\uFEFF`로 정리.
- **하위 폴더 난이도 차트 전용 곡 폴백 (`CustomSongEntry`):**
  - 곡 폴더 루트에 `.bms`가 없고 `info.txt`에만 난이도별 차트 경로가 지정된 경우에도 기본 `Chart` 폴백(`Normal → Hard → Easy`)과 BMS `#ARTIST` 보완이 동작하도록 수정.

### 업데이트 내성 강화
- **`GameData.nowDifficulty` 및 `targetKorePath` 내성 리플렉션 전면 적용:**
  - `HwaAssetManager.ReadGameDataDifficulty` 공용 헬퍼를 신설해 `InGameRhythmHooks`, `LoadingSceneHooks`, `SongListHooks`, `AssetManagerHooks`, `SmokeTest` 전체가 `MemberFallbacks.GameData.Difficulty` 백업 리플렉션을 공유하도록 단일화.
  - `RhythmGameController.Start`의 `targetKorePath` 읽기에도 `MemberFallbacks.GameData.TargetKorePath` 적용.
- **리플렉션 헬퍼 안정화 (`Il2CppReflectionHelper`):**
  - `SafeCast`/`TryInvokeParameterlessMethod` 실패 시 반복 경고 스팸을 `WarnOnce`로 억제하고, `TryConvertValue`에 Enum 변환 지원을 추가.

### 병목 해결
- **`LogLevel=0` 핫패스·씬 전환 IL2CPP 호출 제거:**
  - `SongListHooks`: 곡 목록 진입 시 `LogLevel=0`에서 커스텀 곡마다 `CustomTrackWrapper`(18개 IL2CPP 프로퍼티 읽기)를 생성하던 병목 제거, 커서 이동(`SetSelected`) 시 `cover.sprite.name` 마샬링을 `ModLog.IsDebug` 안으로 이동.
  - `InGameRhythmHooks` & `LoadingSceneHooks`: `InitializeKoreographyTracks`의 `totalEvents` 전수 순회, `LoadingGamePlay.Start`의 상세 로그용 리플렉션 읽기, `BuildBmsLineBarEvents`의 분포 문자열 조립을 `ModLog.IsVerbose` 안으로 이동.
  - `BuildBmsLineBarEvents`: 원본 라인바 `IPayload` 설명 결과를 `payload.Pointer`별로 캐싱해 곡 시작 시 500+회 반복되던 IL2CPP `TryCast` 호출을 최소화.
- **자료구조 최적화:**
  - `BmsParser.CalculateMeasureStartTicks`: 연속 정수 마디 인덱스를 `Dictionary<int, double>`에서 `double[]` 배열로 전환해 마디·노트·라인바 패스의 해시 조회 제거.
  - `SongInjectorHooks`: 기존 사본 재사용 판별을 `List.Contains`/`Remove` O(M)에서 `HashSet` O(1)로 개선.

### 문서화 & 테스트
- `docs/bms_mapping_spec.md`, `docs/custom_asset_modding_guide.md`, `README.md`의 구버전 설명(5x/6x LN·`#STOPxx`·BGA 확장 포맷·PNG Mipmap/FullRect·`BlockSave` 동작)을 최신 코드 기준으로 현행화.
- 오프라인 단위 테스트 4개 추가 (총 70개 전체 통과): LN+키음 혼재 집계, `#LNOBJ` 고아 Tail 제거, 비유한 BPM/STOP/마디배율 방어, `info.txt` 주석 줄 무시.
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 훅 대상 대조 0건.

## [1.1.10] - 2026-11-28

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 핵심 결함 수정 및 업데이트 내성 강화
- **인게임 라인바(LineBar) 난이도별 차트 완벽 연동:**
  - 기존 `BuildBmsLineBarEvents`에서 인게임 컨트롤러 미전달로 인해 Easy/Hard 플레이 시에도 라인바(마디선/박자선)가 Normal 차트 기준으로 고정 주입되던 버그 수정.
  - `LoadLineBarEvents`, `ReplaceLineBarEventsFromTrack`, `ReplaceLineBarEventsFromTrackAtSample`에 컨트롤러 인스턴스를 전달하여 현재 선택된 난이도(`gameData.nowDifficulty`)의 차트 마디선/박자선과 정확히 동기화.
- **세이브 데이터 차단(BlockSave) 조건부 Prepare 결함 수정:**
  - `GameData_SaveGameData_Patch`, `SaveGamePlayDataToFile_Patch`, `UpdateGamePlayData_Patch`의 `Prepare()`가 `ModConfig.Instance.BlockSave`를 검사하여 `BlockSave=0`일 때 훅 자체가 빠지던 문제 수정.
  - `BlockSave=0`(순정 곡 점수 저장 허용) 상태에서도 커스텀 곡 플레이(`HwaAssetManager.IsTargetTrackActive`) 시에는 100% 원천 차단되도록 패치를 상시 활성화.
- **BMS 정지(#STOP) 이벤트와 동일 틱 노트 타이밍 정밀화:**
  - STOP 이벤트와 동일한 틱(Tick)에 존재하는 노트가 정지 시간(stopSec) 가산 후로 밀리지 않고, 정지 직전의 올바른 시점에 정확히 판정되도록 타임라인 `PreStopTimeSeconds` 역추적 보정.
- **스모크 테스트 난이도별 차트 판정 연동:**
  - `SmokeTest.ProbeInGame`에서 현재 플레이 중인 난이도의 차트 노트 수를 기준으로 일치 여부를 검증하도록 개선.
- **CustomSongEntry 난이도별 차트 참조 일관성 확보:**
  - `EasyBmsFilePath` 등이 기본 차트와 동일할 때 `EasyChart` 속성이 `null`로 남지 않고 `Chart` 인스턴스로 일관되게 바인딩되도록 개선.
- **MemberFallbacks 후보군 보강:**
  - `GameData.nowDifficulty`, `GameData.targetKorePath`에 대한 백업 리플렉션 후보군 추가.

### 테스트 & 품질
- 오프라인 단위 테스트 1개 추가 (총 66개 전체 통과 확인): STOP과 동일 틱 노트 타이밍 검증, GameData 폴백 후보군 검증 등.
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 훅 대상 대조 0건.

## [1.1.9] - 2026-11-28

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 신규 기능 및 세이브 보호 강화
- **BGA 비디오 지원 포맷 확장 및 가중치 랭킹 시스템:**
  - 기존 `.mp4`에 더해 Unity `VideoPlayer`가 지원하는 `.webm`, `.mov`, `.m4v` 동영상 포맷 지원.
  - 영상 파일명 키워드 가중치 판별 시스템(`BgaRank`)을 도입하여, 폴더 내 여러 영상이 존재할 경우 `pv`/`bga`/`video`/`movie`/`영상`이 포함된 영상을 우선 채택.
- **BMS 헤더 따옴표 자동 정제 및 `#PLAYER` 파싱 지원:**
  - `#TITLE`, `#ARTIST`, `#SUBTITLE`, `#GENRE`, `#LNOBJ`, `#STOP`, `#WAVxx`, `#BPMxx` 등 헤더 값에 둘러싸인 큰따옴표(`"`) 및 작은따옴표(`'`)를 자동 정제. 에디터 출력 포맷 차이로 인한 키음 누락 및 문자열 깨짐 방지.
  - `#PLAYER` 헤더 파싱을 지원하여 1P/2P 모드 메타데이터 안전 보존.
- **세이브 데이터 원천 차단(BlockSave) 범위 대폭 강화:**
  - 기존 `GameData.SaveGameData` 차단에 더해, `GameData.SaveGamePlayDataToFile` 및 `GameData.UpdateGamePlayData` 훅을 신설.
  - 커스텀 곡 플레이 시 원본 세이브 파일 및 게임 랭킹 데이터가 영구 세이브에 섞이거나 덮어씌워지는 위험을 100% 원천 차단.
- **결과 화면(Panel_Result) 메타데이터 재동기화:**
  - `Panel_Result.Awake` 시점에 `gameData`의 메타데이터(`Title`, `Author`, `Cover`, 난이도 별점)를 다시 한 번 커스텀 곡 정보로 재동기화하여 연출 일관성 확보.

### 테스트 & 품질
- 오프라인 단위 테스트 4개 추가 (총 65개 전체 통과 확인): BMS 헤더 따옴표/작은따옴표 자동 정제, `#PLAYER` 지시어 파싱 등.
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 훅 대상 대조 0건.

## [1.1.8] - 2026-11-27

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 신규 기능 및 차트 호환성 강화
- **난이도별 차트 지원 (Easy / Normal / Hard):**
  - `info.txt`에서 `chart_easy`, `chart_normal`, `chart_hard` (및 `ez`, `nm`, `hd`, 한글 키워드 `이지 차트`, `노멀 차트`, `하드 차트` 등) 파싱 지원.
  - 곡 폴더 내 BMS 파일명 패턴(`*easy*.bms`, `*normal*.bms`, `*hard*.bms` 등) 자동 감지.
  - 특정 난이도 미지정 시 기본 BMS 차트로 자동 폴백(기존 단일 차트 완벽 호환).
  - 인게임 난이도 선택(`DiffCtrl`, `gameData.nowDifficulty`)과 연동하여 해당 난이도에 맞는 차트 동적 주입.
- **표준 BMS 롱노트 채널 (5x / 6x 채널) 완벽 지원:**
  - BMS 표준 롱노트 채널(51, 52, 53, 54, 56 및 2P 6x)을 단타로 버리거나 무시하지 않고 파싱.
  - Head-Tail 페어링(`PairLongNotesFromLnChannels`)으로 롱노트 변환 및 고아 Head 노트 단타 강등 안전 처리.
- **BMS 정지 명령 (#STOPxx 및 09 채널) 완벽 지원:**
  - `#STOPxx` 확장 정의 테이블 파싱 및 `09` 채널 이벤트 수집.
  - 타임라인 상 정지 시간(초) 누적 연산 및 타임라인 앵커링을 통해 STOP 기믹 이후의 모든 노트 싱크를 음악과 완벽히 일치하도록 보장.
- **인게임 주입 및 로깅 연동:**
  - `InGameRhythmHooks`에서 게임 난이도별 맞춤형 차트 주입 및 플레이 시작 로그에 난이도별 노트 수 상세 표기.

### 테스트 & 품질
- 오프라인 단위 테스트 4개 추가 (총 61개 전체 통과 확인): 난이도별 차트 키워드 파싱, 표준 5x 채널 롱노트 페어링, 고아 Head 단타 강등, #STOPxx 지연 누적, 16진 STOP 등.
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 훅 대상 대조 0건.

## [1.1.7] - 2026-11-26

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 업데이트 내성 및 안정성 강화
- **복제 원곡 템플릿 탐색 3차 폴백 마련:** WindShifter 및 NM 차트 키 보유 블록이 모두 누락된 특이 환경에서도 임의의 유효 원곡 블록(`anyOriginalBlock`)으로 자동 폴백하여 곡 목록 사본 주입 파이프라인의 영속성 보장.
- **로딩 씬 UI 주입 리플렉션 내성 전면 강화:** `LoadingSceneHooks`에서 `NowTrackTitle`, `NowTrackPVAuthor`, `NowTrackDifficulty`, `NowTrackCover` 등 모든 UI 요소를 `Il2CppReflectionHelper` 백업 리플렉션으로 래핑하여 게임 업데이트로 멤버가 개명되어도 JIT 예외 없이 안전 주입.
- **MemberFallbacks 후보군 대폭 확장:** `LoadingUi` 전용 폴백 정의(Title, Author, Label, PvAuthor, Score, Difficulty, Cover, CoverBg) 및 `TrackBlock`/`GameData` 예비 후보군 보강.
- **BMS 다중 변속(BPM) 안정 정렬 및 타임라인 음수 방어:** 동일 틱에 여러 BPM 변경이 정의된 경우 원본 출현 순서(`OrderIndex`)를 보존하는 결정적 안정 정렬 적용 및 틱 음수 시간 예외 방어.
- **BGM 비동기 로딩 생명주기 및 경합 상태 가드:** `CustomSongEntry` BGM 로드 시 세대 카운터(`_loadGeneration`)를 도입하여 씬 전환이나 에셋 재스캔 후 이전 비동기 웹 요청이 뒤늦게 완료되어 생기는 상태 오염 및 누수 원천 차단.
- **일시정지 중 노트 흔들림(NoteSway) 가드:** `Time.timeScale <= 0f` 감지 시 연산을 즉시 건너뛰어 일시정지 메뉴에서의 미세 떨림 현상 방지.
- **SafePatcher 타입 로드 진단 로그 강화:** 패치 수집 시 `ReflectionTypeLoadException` 발생 시 내부 `LoaderExceptions`를 상세 로깅하도록 보강.

### 테스트 & 품질
- 오프라인 단위 테스트 4개 추가 (총 57개 통과 확인): 동일 틱 BPM 정렬 안정성, 역순 홀드 노트 고아 처리 방어, MemberFallbacks 무결성 검증 등.
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 훅 대상 대조 0건.

## [1.1.6] - 2026-11-25

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 수정
- info.txt에 `subtitle:`(부제)이 `title:`보다 뒤에 있으면 **곡 제목이 부제로 바뀌던** 문제
- info.txt의 `album artist:`(앨범 아티스트)가 **곡 아티스트를 덮어쓰던** 문제(이제 무시합니다)

### 개선
- info.txt 키를 더 받습니다: `부제`/`subtitle`, `작곡`/`composer`(아티스트), `채보`(매퍼), 난이도 `ez`·`nm`·`hd`·`이지`·`노멀`·`노말`·`하드`. 난이도 값은 `★12`처럼 기호가 붙어도 읽습니다
- config.txt에 모르는 키(오타)가 있으면 조용히 무시하지 않고, 비슷한 키를 제안하며 경고합니다(예: `'NoteSwy'('NoteSway'?)`)
- 큰 커버(2048×2048 초과)는 메모리 사용량과 함께 경고합니다. 커버 스프라이트를 만들 때 윤곽 메시(Tight) 계산을 생략해 곡 목록 진입이 가벼워졌습니다(불투명한 자켓은 보이는 모양이 같음)
- 로그에 `hwa/` 스캔 시간과 곡 목록 주입 시간(ms)을 남깁니다. 곡이 많아 느려질 때 원인을 바로 볼 수 있습니다
- README에 info.txt 형식 설명을 추가하고 오래된 설명을 고쳤습니다

### 개발
- info.txt 파서를 게임 없이 테스트할 수 있게 분리했습니다(`Core/SongInfoParser.cs`). 단위 테스트 37 → 53개(info.txt, 중첩 `#IF`, 길이 0 마디, 짝 없는 홀드, UTF-16, 줄바꿈 처리)

### 확인 상태
- 빌드 경고 0 / 오류 0(`-warnaserror`), 단위 테스트 53/53, 훅 대상 대조 문제 0건.
- **인게임 확인은 1.1.5와 함께 다음 실기 때 합니다.** 이번 변경은 훅을 바꾸지 않았고, 게임 안에서 달라지는 것은 info.txt 해석·커버 스프라이트 생성 방식·로그입니다.

## [1.1.5] - 2026-11-25

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 업데이트 내성
- 게임 업데이트로 필드·프로퍼티가 사라지면, 모드가 그 멤버를 읽을 때마다 예외를 던진 뒤 백업 경로로 넘어갔습니다. 곡 목록을 만들 때 원곡마다 수십 번씩 반복돼 업데이트 직후 화면이 멈칫할 수 있었습니다. 이제 한 번 사라진 것으로 확인된 멤버는 기억해 두고 바로 백업 경로를 씁니다(경고는 1회)
- 쓰지 않는 원본 파라미터를 훅에서 지웠고, 읽기만 하는 훅 10개는 파라미터 **이름** 대신 **타입**으로 받습니다(PV 메뉴·곡 목록 영상·프리뷰 오디오·인게임 영상 동기화 등). 게임이 파라미터 이름만 바꿔도 이 훅들이 빠지지 않습니다
- 일반 플레이에서도 BMS 노트 주입이 빠지면 경고합니다. 게임 업데이트로 레인 로드 경로가 바뀌면 훅은 정상 적용되는데 호출되지 않아 원곡 차트로 플레이될 수 있었고, 예전에는 스모크 테스트를 돌려야만 알 수 있었습니다. 이제 곡 시작 때 주입 노트 수가 BMS와 다르면 `[커스텀 차트]` 경고가 남습니다

### 성능
- 곡 목록에 커스텀 곡을 넣을 때 복제할 원곡을 찾느라 원곡마다 18개 항목을 읽던 것을 3개로 줄였습니다

### 수정
- 레인을 불러올 때 게임 차트(Koreography)가 아직 준비되지 않았으면 BMS 노트 대신 레인이 통째로 비워질 수 있던 문제

### 확인 상태
- 빌드 경고 0 / 오류 0(`-warnaserror`), 단위 테스트 37/37, 훅 대상 대조 문제 0건.
- 게임 실행 시 훅 적용 `성공 45 / 건너뜀 8 / 실패 0`(LogLevel 1 기준, 바꾼 훅 포함), 빌드 지문 일치까지 확인했습니다. **인게임 스모크 테스트(PASS)는 아직 돌리지 않았습니다.**

## [1.1.4] - 2026-11-24

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 확인 상태
- **1.1.2·1.1.3 변경을 게임에서 확인했습니다.** 스모크 테스트 `PASS`(BMS 노트 552/552·9레인, 라인바 296, 커스텀 BGM 재생, BGA, 인게임 전환). 직접 플레이 경로(로딩 씬)로 145초 곡을 결과 화면까지 끊김 없이 재생(오토 552/552 Perfect), 결과 화면의 BGA·미리듣기 BGM·자켓도 확인. 오류·경고 0건.
- 빌드 경고 0 / 오류 0, 단위 테스트 37/37.

### 수정 (스모크 테스트, `SmokeTest=1` 전용)
- 노트 주입 집계를 곡마다 초기화합니다. 테스트 전에 다른 곡을 한 번 플레이하면 "1104개/18레인 ≠ 552"로 거짓 FAIL하던 문제
- 시작 직후 멈추는 진짜 원인은 게임 창 백그라운드가 아니라 **타이틀의 로그인 메뉴**였습니다(1.1.2의 안내가 틀렸음). 이제 "Offline mode를 골라 주세요"라고 안내하고, 고를 때까지 180초 기다렸다가 이어서 진행합니다

## [1.1.3] - 2026-11-24

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 수정
- **CP949(한국어 ANSI)로 저장한 BMS**의 한글이 반각 가타카나로 깨지던 문제: 한글 완성형의 약 2/3가 Shift-JIS로도 오류 없이 읽혀, 한글이 적은 파일(예: 제목 `화영왕`, 키음 `하이햇.wav`)은 Shift-JIS로 잘못 판별됐습니다. 그러면 `홀드 시작.wav` 같은 키음 이름이 깨져 홀드·킥/스네어 판정이 조용히 빠질 수 있었습니다. 이제 읽은 결과가 반각 가타카나투성이면 CP949로 다시 읽습니다
- 3자리 확장 ID(`#WAV001`) BMS에서 `03` 채널(16진 BPM 변경)을 통째로 버리던 문제: `03` 값은 ID가 아니라 BPM이라 항상 2자리입니다
- **원곡과 제목이 같은 커스텀 곡**(공식 곡의 커스텀 채보 등)이 있으면, 원곡을 골랐을 때 제목 폴백으로 커스텀 BGM·차트·커버가 붙을 수 있던 문제: 원곡과 겹치는 제목은 ID로만 판정하고 시작 시 경고를 남깁니다

### 개선
- 키음 이름 `킥`·`스네어`(한글)도 킥·스네어 레인으로 배치합니다(홀드 키음은 이미 한글 이름을 받았음)

### 개발·업데이트 대응
- 게임 없이 도는 단위 테스트 37개(`tests/`): BMS 시간·BPM 변경·마디 길이·분기·홀드·라인바, 레인 매핑, 인코딩 판별. GitHub Actions가 PR마다 실행하고, `tools/release.ps1`도 빌드 전에 실행합니다
- `tools/check_hook_targets.py`: 게임 업데이트 후 새 시그니처 덤프와 훅을 대조해 대상 삭제(MISSING)·오버로드(OVERLOADED)·파라미터 이름 변경(PARAM)을 게임 실행 전에 알려줍니다(AGENTS.md §6의 bash 스니펫을 대체)

### 확인 상태
- 게임 PC에서 `dotnet build -c Release -warnaserror` 경고 0 / 오류 0, 단위 테스트 37/37 통과.
- 인게임 확인은 1.1.4 항목을 보세요(PASS).

## [1.1.2] - 2026-11-23

기준 게임 빌드는 그대로입니다: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 업데이트 내성
- BMS 노트·라인바 주입 훅 6개와 BGM/BGA 교체 훅(`TrackAssetManager.LoadAudioClip`/`LoadVideoURL`, 인게임 `LoadVideo`)이 게임 메서드의 **파라미터 이름**(`trackID`, `lane`, `key` …) 대신 **타입**으로 인자를 받습니다. 게임 업데이트로 파라미터 이름만 바뀌어도 훅이 빠지지 않습니다(예전에는 패치 단계에서 실패해 조용히 원곡 차트로 플레이됨)
- 시작 로그에 MelonLoader 버전 지문을 추가했습니다. 기준(0.7.3)과 다르면 `[GameCompat] MelonLoader … 불일치!` 경고를 남깁니다

### 성능
- `LogLevel=0`에서 상세/디버그 로그의 문자열을 만들지 않습니다. 예전에는 출력하지 않는 로그도 매번 문자열을 조립했고, 그 안의 `VideoPlayer.url`·`name` 같은 IL2CPP 프로퍼티까지 읽었습니다(영상 재생·레인 재로드·곡 시작마다)
- 인게임에서 커스텀 BGM이 아직 로딩 중일 때 여러 훅이 각자 대기 코루틴을 띄우던 것을 곡당 하나로 줄였습니다

### 수정
- 스트리밍으로 연 커스텀 BGM의 요청을 클립을 받자마자 해제하던 것을, 클립과 함께 해제하도록 바꿨습니다(긴 곡 도중 소리가 끊길 위험 제거)
- 스모크 테스트: 곡 목록 커서가 움직이지 않으면 200회 헛이동 대신 새 목록을 기다렸다가, 끝내 안 오면 "게임 창이 백그라운드/인트로에 머묾" 힌트와 함께 FAIL합니다. BGM이 실제로 흘러가는지(1초 간격 재생 위치)도 판정에 넣었습니다

### 릴리즈 도구
- `tools/release.ps1 -Publish`가 Windows PowerShell 5.1에서 `git fetch`의 정상 stderr 출력을 오류로 처리해 게시 단계에서 멈추던 문제를 고쳤습니다(종료 코드로 판정)

### 확인 상태
- 게임 PC에서 `dotnet build -c Release` 경고 0 / 오류 0. v1.1.1 코드도 이 PC에서 경고 0으로 빌드되는 것을 확인했습니다.
- **인게임 스모크 테스트는 아직 PASS를 확인하지 못했습니다.** 게임 창이 백그라운드인 상태로 실행해 인트로에서 멈췄습니다(모드 오류 아님, 위 스모크 테스트 개선의 계기). 게임 창을 앞에 둔 채 `SmokeTest=1`로 한 번 확인하세요.

## [1.1.1] - 2026-11-23

기준 게임 빌드는 1.1.0과 같습니다: DEFLATE **1.2** (Steam Build `26402105`), MelonLoader **0.7.3**.

### 수정
- BMS `#RANDOM`/`#IF` 분기가 있으면 모든 분기의 노트를 한꺼번에 읽어 노트가 겹쳐 나오던 문제: 1번 분기(`#IF 1`, `#SETRANDOM`이면 그 값)만 읽고 경고를 남깁니다
- 커버로 정렬상 첫 PNG가 잡혀 BMS 배경 이미지 등이 자켓으로 뜨던 문제: 이름에 `cover`/`jacket`/`thumbnail`/`thumb`가 들어간 PNG·JPG를 먼저 고릅니다
- 48 kHz 음악 안내(`[BMS 타이밍]`)가 실행당 한 번만 나와 두 번째 곡부터 빠지던 문제

### 개선
- STOP(`#STOPxx`/09 채널)과 LN 채널(5x/6x)을 만나면 조용히 무시하지 않고 경고를 남깁니다(지원하지 않는 기능)
- info.txt에 아티스트가 없으면 기본값 대신 BMS `#ARTIST`를 씁니다
- 옛 버전이 만든 `config.txt`에 없는 설정 키(`LogLevel`, `SmokeTest` 등)를 기본값으로 파일 끝에 덧붙입니다(기존 값·주석은 그대로). `config.txt`는 임시 파일에 쓴 뒤 바꿔 넣어 반쯤 쓴 파일이 남지 않습니다

### 성능
- `NoteSway`/`NoteSpeedChaos`의 노트마다 불리는 경로에서 Unity `Mathf`(IL2CPP 호출) 대신 관리 코드 `MathF`/`Math`를 씁니다
- 인게임 HUD 로그 훅(`HUDControl.RefreshSongMetaUI`)을 `LogLevel=0`에서는 아예 걸지 않습니다
- 커버 텍스처를 밉맵 없이 만들어 메모리·디코딩 시간을 줄였습니다

### 확인 상태
- 클라우드 환경에 게임 DLL이 없어 **빌드·실기 확인 전**입니다. 게임 PC에서 `dotnet build -c Release`(경고 0) 후 스모크 테스트(`SmokeTest=1`)로 확인하세요.

## [1.1.0] - 2026-11-23

첫 공개 릴리즈입니다. 기준 게임 빌드: DEFLATE **1.2** (Steam Build `26402105`), Unity `2022.3.62f2`, MelonLoader **0.7.3**.

### 추가
- `hwa/` 폴더의 커스텀 곡을 원곡 블록 복제로 곡 목록에 주입 (앨범/단독 곡/루트 배치 자동 판별)
- 커스텀 BMS 차트(노트·홀드·드롭·라인바), BGM, BGA(mp4), 자켓 주입. 곡 목록 프리뷰에도 적용
- 플레이 옵션 `savecustomkey/config.txt`: `AutoPlay`, `BlockSave`, `NoteSway`, `NoteSpeedChaos`, `LogLevel`(0/1/2), `SmokeTest`
- 무인 스모크 테스트(`SmokeTest=1`): 첫 커스텀 곡을 자동 선택·오토플레이하고 `[SmokeTest] PASS/FAIL`을 남김
- 업데이트 내성: `SafePatcher`(훅 클래스 단위 격리 + 사전 JIT 검사), `GameCompat`(빌드 지문), 대상 존재 가드, 내성 리플렉션, 열거형 이름 기반 레인 판정, 핫패스 서킷 브레이커
- `GameCompat`가 Steam 매니페스트의 업데이트 대기(`TargetBuildID`/`StateFlags`)를 경고하고, `LogLevel=1`에서 자동 업데이트 설정을 안내
- BMS·info.txt·config.txt 인코딩 자동 판별(`TextDecoder`): BOM → UTF-8 → Shift-JIS/CP949/GB18030. Shift-JIS BMS의 제목·키음 파일명이 깨지던 문제 해결

### 수정
- 게임 1.2 대응: `LaneType` 중첩 이동, `DiscID` 형식, `DiffStarsCtrl` NRE 스팸
- 숙주 곡 BGM과 커스텀 BGM이 겹쳐 나오던 문제
- 곡 선택/인게임 컨텍스트가 로딩 씬을 건너뛰는 경로에서 꼬이던 문제
- BMS 노트가 두 레인에 복제되던 문제(노트 하나 = 레인 하나), 48 kHz 음악에서 노트가 점점 일찍 나오던 문제

### 알려진 한계
- 결과 화면·롱노트·드롭 레인·킥/스네어 키음 노트는 실기 미확인
- `BlockSave=1`은 키 설정·볼륨 등 게임 설정 저장도 막습니다
