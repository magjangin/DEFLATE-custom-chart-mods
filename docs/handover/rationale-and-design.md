# DEFLATE — 핵심 설계 의도 & Rationale

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 분량 경량화를 위해 원문을 손실 없이 분리한 상세 문서입니다.

---

## 3. 핵심 설계 의도 & Rationale (우회 및 방어 설계 배경)

### ① 에셋 번들 변조 대신 런타임 GameObject 복제 & 메모리 주입 채택
- **이유:** Addressables 에셋 번들(`.bundle`)을 직접 변조하면 Steam 파일 무결성 검사 시 깨지고 게임 패치 시 모드가 파괴됩니다.
- **방식:** 원곡 트랙(1순위 `WindShifter`, 2순위 첫 번째 유효 원곡 블록 자동 폴백, 3순위 임의 원곡 블록 `anyOriginalBlock`)의 `MainTrackListBlock` GameObject를 런타임에 `UnityEngine.Object.Instantiate`로 복제하고 고유 ID를 부여한 뒤(`existing.gameObject != null` 가드 포함), `MainTrackList.tracks` (`Il2CppReferenceArray<MainTrackListBlock>`) 배열을 `N -> N + 커스텀곡수`로 확장 주입합니다. `ScanOriginalTracks` 단일 패스로 제목 충돌 검사와 템플릿 탐색을 동시에 수행하고, 기존 사본 재사용은 5개 멤버만 읽으며, 새 사본은 `CustomTrackWrapper.Clone()`(C# 메모리 복제)으로 `ApplyTo` 1회만 호출해 IL2CPP 마샬링 비용을 크게 줄였습니다. 원본 곡과 커스텀 곡이 완벽히 공존합니다.

### ② 곡 선택 / 인게임 컨텍스트 분리 (`HwaAssetManager.EnterSongSelect` / `EnterGameplay`)
- **이유:** 곡 목록 프리뷰용 훅(`FavControl` 프리뷰, 빠른 스크롤 시 지연 콜백 취소 등)이 인게임의 실제 로드 요청에 끼어들면, 콜백이 취소돼 게임이 오디오를 영원히 기다리거나 원본 로직이 스킵됩니다(구버전에서 로딩 무한 대기/크래시 발생).
- **1.2의 씬 흐름 (2026-11-20 실기 확인):**
  - **사용자 플레이:** 곡 목록 → 로딩 씬(`LoadingGamePlay.Start`) → 인게임. 이 경로는 `MainTrackList.GotoSceneData`를 **호출하지 않습니다**.
  - **`GotoSceneData()` 직접 호출(스모크 테스트):** 로딩 씬을 **건너뛰고** 곧장 인게임으로 갑니다. 예전처럼 `LoadingGamePlay.Start`에서만 플래그를 끄면 인게임 내내 '곡 선택' 상태로 남습니다(실제로 발생, 수정 완료).
- **해결책:** 상태 전환을 두 메서드로만 하고, 진입 지점을 여러 겹으로 둡니다.
  - `EnterSongSelect()` ← `MainTrackList.Start`(두 훅 모두). `IsInSongSelectContext=true`, `IsInGameplayContext=false`.
  - `EnterGameplay(reason)` ← `GotoSceneData` **Postfix**(원본이 예외 없이 끝났을 때만) / `LoadingGamePlay.Start` / `RhythmGameController.Start` **Prefix**(최후 안전망). 가장 먼저 도달한 곳에서 1회만 전환·로그(`[HwaAssetManager] 컨텍스트 전환`).
- **Key 일치 가로채기 정책 (`ShouldOverrideAudioKey` / `ShouldOverrideVideoKey`):** `TrackAssetManager.LoadAudioClip`/`LoadVideoURL`은 "커스텀 곡 활성 + 요청 Key == 사본이 숙주 곡에서 물려받은 Key"일 때만, **곡 선택과 인게임 모두에서** 커스텀 에셋으로 바꿉니다.
  - 1.2 인게임은 숙주 Key(`_track/074/074clip.ogg`, `pv/074…mp4`)로 BGM/BGA를 다시 요청하므로, 여기서 바꾸지 않으면 숙주 곡이 섞입니다(이중 BGM의 근원).
  - 인접 곡 사전 로드 등 다른 Key는 절대 건드리지 않습니다(예전 `LoadVideoURL`은 Key 검사가 없어 곡 선택 중 모든 영상 요청을 커스텀 BGA로 바꿨음).
  - 빠른 스크롤 취소(`requireStillActive`)는 곡 선택에서만 적용하고, 인게임에서는 반드시 성공/실패 콜백 중 하나를 호출합니다.

### ③ 내성 강화 리플렉션 래퍼 및 오타/인덱싱 최적화 (`CustomTrackWrapper` & `Il2CppReflectionHelper`)
- **이유:** Unity Il2Cpp 게임은 버전 패치 시 필드/프로퍼티의 이름이나 대소문자, 접두사(`_`, `m_`), 메서드 시그니처가 변경되거나 상속 계층 구조가 바뀔 수 있습니다. 또한 게임 원본 코드(`GameData`, `LoadingGamePlay`)에 `NowTrackAurthor`, `NowTracLabel` 같은 오타 필드가 존재합니다.
- **해결책:**
  - `Il2CppReflectionHelper` & `MemberFallbacks`: `GetValueResilient`/`SetValueResilient`/`InvokeMethodResilient`로 `BaseType` 상속 체인까지 캐시 기반 리플렉션 탐색을 수행하며(`DeclaredOnly` 계층 순회, 해결된 백업 멤버·메서드의 `(Type, string[, Type])` O(1) 캐싱 및 후보 미존재 시에만 `MissingMemberSentinel`/`MissingMethodSentinel` 네거티브 캐싱, 파라미터 없는 메서드 캐싱, `WarnOnce` 중복 경고 억제, `HasPatchTarget` 0-인자(`Type.EmptyTypes`)/시그니처별 경고 분리, `ValueConversionHelper` 예외 없는 타입 안전 변환·`TryResolveDifficultyIndex`·유효 `null` 값 보존), 모든 백업 리플렉션 후보군을 `Core/Wrapper/MemberFallbacks.cs` 한 곳에 단일화(Single Source of Truth)하여 패치 시 수정 지점을 1곳으로 집약했습니다. `SongListHooks.ApplyCustomDiffDisplay`, `ChartDiagnostics.DumpLane`, `InGameRhythmHooks` 드럼 모드 읽기(`MemberFallbacks.RhythmController`)도 동일한 내성 리플렉션을 사용합니다.
  - **Harmony 패치 등록 가드 (`Il2CppReflectionHelper.HasPatchTarget`)**: 문자열 기반 훅과 보조 UI/로깅/세이브/드롭 훅(`HUDHooks`, `KeyIndicatorHooks`, `NoteHooks`, `LoadDropEventTimesFromKore` 등)에 `Prepare()` 가드를 적용해 대상이 없으면 `[HarmonyGuard]` 경고 1회 후 '건너뜀'으로 처리합니다. 전체 훅의 실패 격리는 ⑤의 `SafePatcher`가 담당합니다.
  - `CustomTrackWrapper`: `SafeCast<MainTrackListBlock>` 실패(`null`) 시에도 `directGetter`/`directSetter`에 `null`을 전달하여 백업 리플렉션 경로가 실제로 동작하도록 보장합니다(`ReadBlockMember`/`WriteBlockMember`). `DiscID`(**`string`** — Il2Cpp 덤프 기준)를 포함한 전체 `MainTrackListBlock` 메타데이터를 래핑합니다.
  - `HwaAssetManager.ApplyMetaToGameData` & `CustomTrackWrapper.ApplySongMetadata`: 곡 메타데이터(제목/아티스트/매퍼 `NowTrackScore`/BGA 제작자/앨범)/커버/난이도 별 표기를 `MainTrackListBlock`과 `GameData`에 일관 주입합니다. `HwaAssetManager.IsInSongSelectContext`는 `private set;`으로 캡슐화되어 `EnterSongSelect`/`EnterGameplay`로만 전환됩니다.
  - **설정 정의 단일 출처 (`ModConfigParser.Settings`, v1.1.30~):** `config.txt` 키 하나는 표의 한 줄(이름·옛 이름·파싱·저장 형식·템플릿 주석)로만 정의하고, 기본값·허용 범위는 `ConfigValues`에만 둡니다. 키 목록·파싱·빠진 키 덧붙이기·저장 템플릿·오타 제안이 모두 표에서 파생되므로 새 설정은 `ConfigValues` 프로퍼티 + `Sanitize` 범위 + 표 한 줄만 추가하면 됩니다(테스트가 템플릿 왕복으로 누락을 잡음). 범위 밖 값은 조용히 자르지 않고 `AdjustedValues`로 경고합니다.
  - **엣지 케이스 & 파서 안전성:** `ModConfig`와 `CustomSongEntry.ParseInfoTxt`에서 UTF-8 BOM(`\uFEFF`)을 자동 제거하며, `InGameRhythmHooks`에서는 `playingKoreo.SampleRate <= 0` 방어 및 곡 시작 시 `NoteObject_UpdateNotePosition_Patch.ResetFrameCache()`로 프레임 캐시를 초기화합니다. `SongListHooks`의 카탈로그 스캔도 `CustomTrackWrapper` + 트랙 단위 예외 격리로 보호됩니다.
  - **성능 & 메모리 최적화:** `CustomSongLibrary`는 `TrackID`/`Title` O(1) 딕셔너리 인덱스를 유지하고 `Scan()` 재스캔 시 기존 `Texture2D`/`Sprite`/`AudioClip`을 `ResetLoadedAssets()`로 즉시 해제합니다. 런타임 생성 `Texture2D`/`CoverSprite`/`BgmClip`에는 `HideFlags.DontUnloadUnusedAsset`을 부여하고 `LoadBgmCoroutine`에서 스트림/콜백 수명을 안전하게 보호합니다. `BmsChart`는 파싱 시 레인별 노트 인덱스(`_notesByLane`)를 미리 구축하고(`GetNotesForLane` O(1)), `BmsLaneMapper.ResolveLaneId(trackID, object laneTypeValue)`로 열거형 **이름**만으로 레인을 판별하며(타입 비의존, ⑤ 표의 ⑥ 참고), `CustomSongEntry.LoadBgmCoroutine`은 `Time.realtimeSinceStartup` 실시간 타임아웃 가드로 고프레임 환경에서의 조기 타임아웃을 방지합니다. `NoteSway`는 `Time.timeScale <= 0f` 검사를 `_cachedFrame` 블록 안으로 옮기고 `transform`을 로컬 캐시합니다.

### ④ BMS 시간 계산 공식
- 사용자 프로필 및 BMS 표준 공식 준수:
  $$\text{time} = \text{prevTime} + \frac{\Delta\text{tick} \times 240}{\text{bpm} \times \text{TicksPerMeasure}}$$
  (`TicksPerMeasure = 3840`, `TicksPerBeat = 960`).
- 마디선 및 4분음표 박자선(`BmsBarLine`)을 계산하여 인게임 라인바(`LineBarController`)에 완벽 주입.

### ⑤ 업데이트 내성 계층 (게임 1.2 업데이트 사고에서 도출)
게임이 업데이트되어도 "무엇이 깨졌는지 로그 첫 화면에서 알고, 깨진 훅만 빠지고 나머지는 계속 동작"하도록 다음 계층을 쌓았습니다.

| 계층 | 위치 | 방어 대상 | 로그 태그 |
| :--- | :--- | :--- | :--- |
| ① 빌드 지문 | `Core/GameCompat.cs` | 게임 버전·Unity·Steam Build ID가 기준과 다름을 시작 즉시 감지 | `[GameCompat]` |
| ② 패치 클래스 단위 격리 | `Core/SafePatcher.cs` + `[assembly: HarmonyDontPatchAll]` | 훅 하나의 실패가 나머지 훅 적용을 전부 중단시키는 Harmony `PatchAll()` 동작 | `[SafePatcher]` |
| ③ 훅 본문 사전 JIT | `SafePatcher.TryPrejitPatchMethods` / `WarnBrokenHelpers` | 훅 본문, 훅 컨테이너와 그 안 중첩 패치 클래스의 보조 메서드(`CreateTrackBlock`·`BuildBmsLineBarEvents` 등, 풀코스 3회차~), Core 핵심 헬퍼(`HwaAssetManager`, `ChartDiagnostics`, `SmokeTest`, `CustomTrackWrapper`, `CustomSongEntry`, `CustomSongLibrary`, `GameCompat`)가 사라진 필드·타입을 직접 참조하는 경우 | `[SafePatcher]` |
| ④ 대상 존재 가드 | 각 패치의 `Prepare()` → `HasPatchTarget` | 문자열 기반 훅의 대상 메서드 삭제·개명 | `[HarmonyGuard]` |
| ⑤ 내성 리플렉션 | `Il2CppReflectionHelper` + `MemberFallbacks` | 필드/프로퍼티 개명·접두사·대소문자 변경 | `[Get/Set/InvokeMethodResilient]` |
| ⑥ 열거형 타입 비의존 | `BmsLaneMapper.ResolveLaneId(string, object)`, `ValueConversionHelper.TryResolveDifficultyIndex`, `InGameRhythmHooks.ReadLaneTypeValue`/`ReadDrumMode*Value` | 게임 열거형(`LaneType`, `NoteType`, `GameData.Difficulty`, `RhythmGameController.DrumMode`) 선언 위치 이동·순서 변경 | — |
| ⑦ 핫패스 서킷 브레이커 | `NoteObject_UpdateNotePosition_Patch` | 매 프레임·노트마다 호출되는 훅이 깨져 예외 비용으로 프레임이 무너지는 상황 | `[NoteSway]` |
| ⑧ 파라미터 이름 비의존 | `Core/Wrapper/HookArgs.cs` (`object[] __args` + 타입으로 인자 선택) | 게임 메서드의 파라미터 개명(`trackID`→`trackId`)·순서 변경으로 이름 바인딩 훅이 패치 단계에서 통째로 빠지는 상황 | `[SafePatcher]` |
| ⑨ 로더 지문 | `GameCompat.CheckMelonLoaderVersion` | 게임은 그대로인데 MelonLoader를 올려 Il2CppAssemblies 생성 결과가 바뀐 상황 | `[GameCompat]` |
| ⑩ 깨진 직접 접근 기억 | `Il2CppReflectionHelper.BrokenDirectAccess` | ⑤의 직접 접근 람다가 업데이트로 사라진 멤버를 참조해 **호출마다** JIT 예외를 다시 던지는 비용(곡 목록 생성 시 원곡 × 멤버 수) | `[Get/Set/InvokeMethodResilient] … 직접 접근을 생략합니다` |
| ⑪ 주입 누락 경고 | `InGameRhythmHooks.WarnIfInjectionIncomplete` | 훅은 적용됐지만(실패 0) 게임이 더는 부르지 않아 **조용히 원곡 차트로 플레이**되는 상황을 스모크 테스트 없이 일반 플레이에서 감지 | `[커스텀 차트] … 호출되지 않았습니다` / `주입된 노트 N개 ≠ BMS` |

- **⑧ 적용 범위와 원칙:** BMS 노트·라인바 주입 6개(`LoadKoreographyEvents`, `ReplaceLane…`, `LoadLineBarEvents`, `ReplaceLineBar…`), `TrackAssetManager.LoadAudioClip`/`LoadVideoURL`, 인게임 `RhythmGameController.LoadVideo`, v1.1.5부터 `PlayVideoWithOffset`·`OnVideoStarted`·`FavControl.SafeLoadAndPlayAudio`·`Bank_PV_Ctrl.PlayPVVideo`/`LoadVideoAndAudio`·`SimpleRandomVideo.LoadVideoSmart`/`LoadVideo`·`MainTrackList.GoToScene`/`GoToTrack`·`LoadingManager.LoadScene`. **원본 인자를 쓰지 않는 훅은 아예 선언하지 않습니다**(선언만 해도 이름이 바뀌면 패치 실패 — v1.1.5에서 `HUDControl.RefreshSongMetaUI`의 `forceUpdate`, `OnPointerClick`의 `eventData` 삭제). 이름 바인딩이 남은 훅(의도적): `TrackListBlockCtrl.SetSelected`(`bool` 인자 2개라 타입 선택이 모호), `EnsureAudioSourceBound`·`UpdateSongDurationScrollbar`(호출 빈도 미상·매 프레임 가능성). 인자를 **읽기만** 하고 곡당 수 회 불리는 훅에만 씁니다. `ref` 인자를 **바꾸는** 훅(`FavControl.PlayAudioWhenReady`의 `ref clip`, `BindAudioClipWhenReady`)과 매 프레임 훅은 이름 바인딩을 유지합니다(`__args`는 호출마다 배열 할당·박싱). 같은 타입 인자가 둘 이상인 메서드에는 쓰지 마세요(첫 번째를 고름).

- **②가 필요한 이유:** Harmony `PatchAll()`은 패치 클래스를 순서대로 처리하다 하나라도 예외(대상 없음, 오버로드 추가로 인한 모호성, 파라미터명 변경)가 나면 그 뒤 훅이 **전부** 미적용됩니다. `nameof(X.Method)`도 컴파일 시 문자열로 박제되므로, 업데이트 후 재빌드 전 DLL에서는 문자열 훅과 똑같이 깨집니다. 그래서 자동 `PatchAll`을 끄고 `OnInitializeMelon`에서 클래스마다 `CreateClassProcessor(type).Patch()`를 try/catch로 돌립니다. `Prepare()=false`는 실패가 아니라 '건너뜀'으로 집계됩니다. **새 훅을 추가해도 별도 등록은 필요 없습니다**(`[HarmonyPatch]` 속성이 붙은 클래스를 자동 수집).
- **③이 필요한 이유:** .NET(CoreCLR)은 메서드를 **처음 호출할 때** JIT하며, 이때 참조 멤버가 없으면 `MissingMethodException`/`MissingFieldException`/`TypeLoadException`이 호출 지점(=Harmony가 만든 대체 메서드)에서 터집니다. 즉 훅 내부의 `try/catch`로는 잡히지 않고, Prefix라면 **원본 메서드까지 실행되지 못합니다.** `RuntimeHelpers.PrepareMethod`로 패치 전에 미리 JIT해 깨진 훅을 적용 단계에서 걸러냅니다(최선 노력 검사 — JIT가 해석을 지연하는 경로는 못 잡을 수 있음). 반대로 `GetValueResilient(..., () => gd.NowTrackID, ...)`처럼 **람다로 분리된 직접 접근**은 별도 메서드라서 그 JIT 실패가 래퍼 내부 try/catch에서 잡히고 백업 리플렉션으로 넘어갑니다 — 업데이트에 취약한 멤버 접근은 이렇게 람다/헬퍼로 분리해 두는 것이 원칙입니다.
- **⑥의 배경 (1.2 실기 확인):** 1.2에서 최상위 `LaneType`이 `LaneController.LaneType`(중첩)으로 옮겨지고, 값 배치가 다른 `CommingNote.LaneType`이 새로 생겼습니다. 9월 빌드는 런타임에 최상위 `LaneType`을 찾지 못해 BMS 레인 주입 헬퍼가 무력화됐을 것입니다(훅 try/catch에 흡수되어 조용히 원본 차트로 플레이 — 1.2 실기 미확인 추정). 열거형 **멤버 이름**(`HiHat_3`, `Kick_Left` …)은 그대로이므로 `laneType` 값을 리플렉션으로 `object`로 읽어 `ToString()` 이름으로만 판정합니다. 레인 로드 시 레인당 1회 호출이라 할당 비용은 무시할 수준입니다.

### ⑥ 무인 스모크 테스트 (`Core/SmokeTest.cs`, config `SmokeTest=1`)
- **목적:** 게임 업데이트 직후 "곡 목록 주입 → 커스텀 곡 선택 → 인게임 노트/BGM/BGA 주입"을 사람 손 없이 1회 돌리고 `[SmokeTest] PASS/FAIL — …` 한 줄로 판정합니다. 오토플레이 강제, `BlockSave` 설정은 그대로 따릅니다.
- **동작(v1.3.3~):** 곡 목록이 준비되면(`MainTrackList.Start` Last 훅) 첫 커스텀 블록을 찾고 → 켜진 곡 목록 UI(`FavControl`)가 자리 잡을 때까지(`canEnterGameplay`, 복원·이동 끝) 기다린 뒤 → `FavControl.items`에서 그 블록 위치를 찾아 **`FavControl.SelectItem(위치)`로 사용자처럼 고르고** → 선택이 3초 유지되면 **플레이 버튼과 같은 `FavControl.GotoGameplayScene()`** → 로딩 씬 → 인게임 12초 후 점검. (v1.3.2까지는 `MainTrackList.Next()`/`Last()` 이동 + `hasKoreHandle` 대기 + `GotoSceneData()` 직접 호출이었다.)
- **판정 기준:** 커스텀 곡 활성, `audioCom.clip`이 커스텀 클립이고 재생 중(음소거 아님), BMS가 있으면 **레인 주입 노트 수 = BMS 노트 수**(중복·누락 없음), BGA가 있으면 VideoPlayer URL 일치, 컨텍스트가 인게임으로 전환됨. 상세 줄에 라인바 수·드롭 주입 수·활성 노트 수·VideoPlayer 오디오 모드도 기록하고, 끝에 `SafePatcher`가 적용하지 못한 훅 목록(`훅 실패 0 (적용 N)` / `훅 실패 K개: …`)을 붙입니다(v1.1.35, 판정에는 영향 없음 — PASS여도 보조 기능이 빠졌는지 한 줄에서 확인).
- **타이틀 로그인 메뉴 (2026-11-24 확인):** 1.2는 실행 시 타이틀에 `Login with dizzylab / Offline mode / Credits / Exit game` 메뉴를 띄우고 **선택을 기다릴 수 있습니다.** 이때 첫 곡 목록(#1, 타이틀 배경용)은 커서가 움직이지 않고 두 번째 목록(#2)도 오지 않습니다. 스모크 테스트는 `Offline mode`를 대신 고른 뒤 새 목록을 180초까지 기다리고, #2에서 이어서 진행합니다(아래 "로그인 메뉴까지 무인").
- **Build `27472588` (2026-12-19):** ① `Next()`/`Last()`가 목록 끝에서 넘어가지 않고, ② 커스텀 곡을 켜는 `TrackListBlockCtrl.SetSelected`를 곡 목록 UI(`FavControl`)만 부르며, ③ 곡 데이터는 `GameData.SetTargetKore`로 로드돼 `MainTrackList.hasKoreHandle`이 True가 되지 않고, ④ `FavControl.DelayedStart`가 지난번 곡을 늦게 다시 고른다. 그래서 위 동작으로 바꿨다(v1.3.3, 게임에서 PASS). 켜진 `FavControl`이 없으면 타이틀 목록(#1)으로 보고 새 목록을 기다리며, 선택이 되돌려지면 최대 3번 다시 고른다([dead-ends.md](dead-ends.md) §5-25).
- **로그인 메뉴까지 무인(2026-12-27부터 본 모드 안):** `SmokeTest.ChooseOfflineMode`가 타이틀 연출이 끝나고 15초 뒤 `Intro_ctrl.GoToOfflineMode()`를 부른다(최대 3번, 곡 플레이를 시작하면 끝). 로그인 방식을 대신 고르면 온라인으로 하려던 사용자를 방해하므로 **`SmokeTest=1`일 때만** 돈다. 2026-12-26에는 같은 이유로 점검용 도우미 모드(`zz_smoke_offline.dll`)로 나눠 두었는데, 점검 로그에 모드가 두 개로 보여 사용자가 하나로 합치기를 원했다. 다시 나누지 말 것.
- **소리 없이 진행(v1.1.85~):** `SmokeTest=1`이면 첫 씬부터 `AudioListener.volume`을 0으로 유지하고, `AudioListener`를 거치지 않는 영상 소리는 `VideoPlayer.Play`/`Prepare` 훅에서 끕니다. 클립은 그대로 재생되므로 BGM 진행 판정은 같습니다. 무인 점검 때 소리가 거슬린다는 사용자 요청(2026-12-12)입니다.
- **집계는 곡 단위:** 레인·라인바 주입 수는 `RhythmGameController.Start` Prefix(`SmokeTest.OnGameplayStarting`)에서 초기화합니다(누적되면 다른 플레이가 끼었을 때 1104/18레인으로 거짓 FAIL).
- **설계 포인트:** 게임은 시작 직후 `MainTrackList`를 **두 번** 만듭니다(인트로 → 곡 목록 재로드). 새 목록이 오면 세대(`_generation`)를 올려 이전 실행을 조용히 폐기하고 새 목록에서 다시 시작합니다. 플레이 확정 후에는 재실행하지 않습니다(결과 화면 후 복귀 시 반복 방지).
- **한계(해소, v1.3.3):** 예전 `GotoSceneData` 직접 호출은 로딩 씬을 건너뛰어 사용자 경로와 달랐다. 지금은 플레이 버튼 경로(`GotoGameplayScene` → `DelayedSceneTransition` → 로딩 씬)라 로딩 씬 훅도 함께 지난다. 남은 한계: 타이틀 로그인 메뉴는 여전히 사람이 골라야 한다.

### ⑦ BMS → 게임 레인 배치와 타이밍 기준 (2026-11-20 실측으로 재설계)
- **노트 하나 = 게임 레인 하나.** 열(1~4)은 채널(16/11/12/13), 하이햇/킥·스네어는 키음 파일명(`kick`/`snare` 포함 여부)으로 정합니다. 열별 킥·스네어 레인은 **실측 배치** `snare_left / kick_left / kick_right / snare_right`(1~4열)입니다(`BmsLaneMapper.KickSnareByColumn`).
- **근거:** `ChartDiagnostics`(LogLevel 2)로 `LaneController.thisPad`(KEY_1~4)·x좌표를 기록했고, 숙주 원곡 차트에서 킥·스네어와 하이햇의 동시 출현이 0건임을 확인했습니다. 예전 "양쪽 복제" 설계는 노트를 두 열에 두 번 만들었습니다(`AllNoteCount` 2배).
- **타이밍 기준 샘플레이트:** 게임 시계는 `audioCom.timeSamples`(재생 중인 클립 단위)이므로 노트/라인바/드롭 샘플은 **커스텀 음악 클립의 주파수**로 계산합니다(`InGameRhythmHooks.TimelineSampleRate`). 숙주 Koreography(44100Hz)로 계산하던 예전 방식은 48000Hz 음악에서 노트가 8.8%씩 일찍 나왔습니다. 판정 범위·진행률 표시는 게임이 Koreography 샘플레이트로 계산하므로, 완전 일치를 원하면 음악을 44100Hz로 변환하도록 `[BMS 타이밍]` 경고로 안내합니다.
- **숙주 에셋 원복:** 커스텀 곡 플레이 중 바꾼 숙주 `Koreography.SourceClip`은 곡 목록 진입 시 `InGameRhythmHooks.RestoreHostKoreography()`로 되돌립니다(공유 Addressables 에셋이라 그대로 두면 같은 세션의 원곡 플레이에 영향). BMS가 없는 커스텀 곡에서 비운 숙주 차트 트랙의 노트도 같은 때 되돌립니다(v1.1.85, `ClearHostTrack`/`RestoreHostTracks`).

### ⑨ 게임 없이 하는 검증: 단위 테스트 & 훅 대상 대조 (v1.1.3~)
- **단위 테스트 (`tests/DEFLATE.CustomChart.Tests`, xUnit, net8.0 & `tools/test_*.py`, Python `unittest`; 현재 개수는 README와 audit-history의 최신 항목 — 훅 대조기·CI 워크플로·버전 도구·문서 링크 검사·저장소 위생·릴리스 스크립트 순서):** 모드 소스 중 게임 타입을 참조하지 않는 파일(`Core/Bms/*.cs`, `Core/TextNormalizer.cs`, `Core/InjectedCloneMatcher.cs`, `Core/TextDecoder.cs`, `Core/SongInfoParser.cs`, `Core/SongAssetRules.cs`, `Core/ModConfigParser.cs`, `Core/SteamManifestParser.cs`, `Core/Wrapper/MemberFallbacks.cs`, `Core/Wrapper/ValueConversionHelper.cs`, `Core/Wrapper/HookArgs.cs`, `Core/Wrapper/MemberLookup.cs`)만 **링크**해서 테스트합니다. 게임 파일 안의 순수 로직은 이렇게 별도 파일로 떼어 내 테스트에 링크하는 것이 원칙입니다(v1.1.6 info.txt 파서·v1.1.12 파일명 난이도 경계 검사·v1.1.14 config/래퍼 변환 파서·v1.1.21 Steam 매니페스트 파서·v1.1.22 에셋 선별 규칙이 그 예). `ModLog`는 MelonLoader에 의존하므로 `TestStubs.cs`의 스텁으로 대체합니다. → 링크된 파일에 게임/Unity/MelonLoader 타입을 쓰면 테스트 프로젝트가 깨집니다(그런 코드는 다른 파일로 분리).
  - 실행: `dotnet test tests/DEFLATE.CustomChart.Tests` 및 `python -m unittest discover -s tools -p "test_*.py"`. GitHub Actions(`.github/workflows/offline-tests.yml`)가 main 푸시·PR마다 C#/Python 단위 테스트·`SignatureDumper` net8.0 빌드·`tools/*.py` 문법 검사·문서 링크 검사(`check_docs.py`)·버전 마커 검사(`bump_version.py --check`)를 실행하며(훅 대조 자체는 `Decompiled/`가 없어 CI에서 못 돎), `tools/release.ps1`도 빌드 전에 C#/Python 단위 테스트·훅 대조·`SignatureDumper` 빌드를 실행합니다(`AssemblyVersion`/`AssemblyFileVersion` 일치 포함).
  - **게임과 같은 조건(v1.1.83~):** MelonLoader의 .NET은 `System.Globalization.Invariant: true`라 `string.Normalize`·문화권 생성이 동작하지 않습니다. 테스트 프로젝트도 같은 모드로 돌리며, 끄면 `test_repo_hygiene.py`가 실패합니다([dead-ends.md](dead-ends.md) §5-24).
  - **무작위 차트 시험(v1.1.80~):** `BmsParserFuzzTests.cs`. 파서를 고친 뒤에는 `$env:DEFLATE_FUZZ_ROUNDS=60000; dotnet test tests/DEFLATE.CustomChart.Tests --filter Fuzz`로 늘려 돌리세요(약 20초). 실패하면 씨앗과 차트 원문이 나옵니다.
  - 주의: BMS 채널 줄은 `#MMMCC` — `#00116`은 **1마디** 16채널입니다(테스트 작성 때 0마디로 착각해 8개가 실패했음).
- **훅 대상 대조 (`tools/check_hook_targets.py`):** 새 `Decompiled/` 덤프와 `Hooks/*.cs`의 `[HarmonyPatch]`(총 66개)를 대조해 `MISSING`(대상 삭제·개명)·`OVERLOADED`(모호성)·`PARAM`(이름 바인딩 파라미터 개명)·`PARAM_TYPE`(이름 바인딩/`__result` 타입 변경)·`ARGS_AMBIGUOUS`(`__args` 타입 선택 대상이 시그니처에 여럿)·`GUARD_MISMATCH`(`Prepare()` 가드 불일치)·`UNPARSED`(대조기가 못 읽는 `[HarmonyPatch …]` 형식 — 예전에는 총 개수에서 조용히 빠졌음)·`STALE_DUMP`(덤프 원본 SHA256 ≠ 지금 어셈블리, `Decompiled/dump-info.json`)를 게임 실행 전에 보고합니다(`--json`으로 구조화 리포트 출력 가능, `Type.EmptyTypes`·배열·중첩 제네릭 재귀 정규화 지원). `object[] __args` 훅은 이름 검사를 건너뜁니다. Build `27472588` 기준 `64 OK`, `2 SKIP`(`VideoPlayer.Play`/`Prepare`), 문제 0건.
- **인게임 스모크 테스트(위의 §3-⑥)를 대체하지 않습니다.** 훅·씬·에셋 주입은 여전히 게임에서만 확인됩니다.

### ⑧ 로그 상세도 (`Core/ModLog.cs`, config `LogLevel`)
- `0` 요약(기본): 시작 요약(`[GameCompat]`, `[SafePatcher]`, `[ModConfig]`), 곡 라이브러리·`[BMS 파싱]` 한 줄, `[곡 목록 주입 완료]`, 플레이마다 `[커스텀 차트]` 한 줄, 경고/오류. `1` 상세: 레인별 주입·에셋 오버라이드·씬별 메타데이터. `2` 디버그: 커서 이동/클릭/난이도/드럼 모드/10초 진행률·`[진단]` 레인 배치와 원곡 차트 분석.
- 로그만 찍는 훅(진행률, 드럼 모드, 커서 이동, 클릭, 씬 전환, 노트 수, 영상 시작)은 `ModLog.Prepare(level)`로 **레벨이 모자라면 패치 자체를 생략**합니다. 기본값에서 `[SafePatcher]` 성공 수가 줄어드는 것은 정상입니다.
- 경고/오류는 레벨과 무관하게 항상 남깁니다. 새 로그를 추가할 때는 `ModLog.Info/Verbose/Debug` 중 하나를 고르고, 이벤트마다 반복되는 로그는 `Debug`로 두세요.
- **지연 보간(v1.1.2~):** `ModLog.Verbose($"…{x}…")`/`Debug($"…")`는 C# 10 보간 문자열 핸들러(`VerboseHandler`/`DebugHandler`)로 컴파일되어, 레벨이 모자라면 `{…}` 안의 식을 **평가하지 않습니다**. 그래서 ① 구멍 안에 부수효과가 있는 식을 쓰면 안 되고, ② 핸들러는 ref struct라 코루틴(iterator) 안에서는 쓸 수 없습니다(컴파일 오류 → `MelonLogger` 직접 호출 또는 일반 메서드로 분리). 예전에는 LogLevel 0에서도 문자열 조립과 구멍 안의 IL2CPP 프로퍼티 읽기(`VideoPlayer.url`/`name` 등)가 매번 실행됐습니다.

---
