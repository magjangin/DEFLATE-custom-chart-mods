# DEFLATE — 시도했다가 실패한 것들 (Dead Ends)

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 분량 경량화를 위해 원문을 손실 없이 분리한 상세 문서입니다.

---

## 5. 시도했다가 실패한 것들 (Dead Ends / Failed Attempts - 중복 삽질 방지)

1. **`InitializeKoreographyTracks` Prefix에서 차트 주입 시도 (실패):**
   - 시점상 Prefix에서는 `playingKoreo`가 아직 null 상태입니다. 이 시점에 이벤트를 주입하려 하면 NullReferenceException이 발생하거나 무시됩니다.
   - **해결:** 차트 로드가 완료된 직후 각 레인별로 불리는 `RhythmGameController.LoadKoreographyEvents(trackID, lane)` Postfix에서 주입해야 합니다.
2. **`LaneController.AddEventToLane`으로 대량 노트 주입 시도 (비효율/실패):**
   - 개별 단건 노트를 1개씩 처리하는 메서드이므로 대량 차트 로드 시 성능 저하 및 동기화 누락이 발생합니다.
   - **해결:** `lane.laneEvents.Add(newEvt)`로 리스트에 직접 주입하는 것이 가장 안정적입니다.
3. **`System.Action` 대입 시도 (타입 불일치 크래시):**
   - `TrackAssetManager.LoadAudioClip` 콜백 파라미터는 `Il2CppSystem.Action<AudioClip>` 및 `Il2CppSystem.Action`입니다. 표준 닷넷 `System.Action`을 직접 넘기면 IL2CPP 런타임에서 마샬링 예외가 터집니다.
   - **콜백을 Prefix의 바깥 `try` 안에서 바로 부르기 (v1.1.73 수정):** 오버라이드를 결정한 뒤 `onSuccess`가 던지면(씬 이탈로 파괴된 UI 등) 바깥 `catch → return true`로 낙하해, 원본 로드가 **숙주 곡** 오디오·PV URL로 콜백을 한 번 더 불렀습니다. 대체를 결정한 뒤의 콜백은 `AssetManagerHooks.InvokeCallbackSafely`로 감싸고 항상 `return false`합니다.
4. **로딩 씬에서 BGM 프리뷰 훅 공유 (크래시):**
   - 곡 선택 씬 프리뷰용으로 오디오를 가로채는 로직이 로딩 씬의 실제 BGM 로드까지 가로채어 원본 로더가 먹통이 됨.
   - **해결:** `IsInSongSelectContext` 플래그로 씬 전환 시점을 철저히 격리.
5. **사본 블록의 ID 재생성 실패 시 단순 Destroy 폐기 (개선 완료):**
   - 게임 패치로 `RegenerateID()`가 오동작할 때 사본이 전부 파괴되던 문제를, `CUSTOM_` 접두사의 `Guid.NewGuid()` 폴백 ID 부여 로직으로 완벽 방어.
6. **게임 열거형 타입을 시그니처/비교식에 직접 사용 (1.2에서 붕괴):**
   - `ResolveLaneId(string, LaneType)`와 `lane.laneType == LaneType.HiHat_3`는 게임 1.2의 `LaneType` 중첩 이동으로 컴파일조차 안 되고, 기존 DLL에서는 런타임 TypeLoadException으로 레인 주입이 조용히 꺼집니다.
   - **해결:** 게임 쪽 열거형은 값을 `object`로 읽어 **이름**으로 판정([rationale-and-design.md](rationale-and-design.md) §3-⑤ 표의 ⑥). 새 코드에서도 게임 열거형 타입을 공용 헬퍼 시그니처에 노출하지 마세요.
7. **빌드 없이 커밋 (컴파일 불가 커밋 발생):**
   - `2c80477`은 `MainTrackListBlock.DiscID`(실제 `string`)를 `int`로 래핑해 **컴파일되지 않는 상태로 커밋·머지**되었습니다(당시 `Il2CppAssemblies` 부재로 빌드 검증 불가). 배포 DLL은 9/24 빌드에 머물러 있었습니다.
   - **해결:** 커밋 전 반드시 `dotnet build -c Release` 경고 0/오류 0 확인. 빌드할 수 없는 환경이면 커밋 메시지와 이 문서에 "미빌드"를 명시.
8. **`DEFLATE.exe` 직접 실행 (Fatal error: "Another instance is already running"):**
   - exe를 직접 실행하면 Steam DRM이 Steam 경유로 재실행시키고 첫 인스턴스는 곧 종료되는데, 그 사이 인스턴스 락에 걸린 두 번째 프로세스가 오류 대화상자를 띄웁니다(어셈블리 생성 자체는 첫 인스턴스에서 완료됨).
   - **해결:** 항상 `Start-Process "steam://rungameid/3921360"`로 실행.
9. **MelonLoader 자동 `PatchAll()`에 의존:**
   - 훅 하나의 예외로 그 뒤 훅이 전부 미적용되는 구조라, `Prepare()` 가드가 없는 `nameof` 훅 38개가 단일 장애점이었습니다.
   - **해결:** `[assembly: HarmonyDontPatchAll]` + `SafePatcher.PatchAll`([rationale-and-design.md](rationale-and-design.md) §3-⑤ 표의 ②).
10. **`DiffStarsCtrl.GenerateStarImages(int, Il2CppSystem.Nullable<Color> = null)`에서 기본 인자 생략 호출 (1.2 NRE 스팸):**
   - Il2CppInterop에서 `Il2CppSystem.Nullable<T>`는 박싱된 IL2CPP 값 타입 래퍼(C# 참조 타입)이므로, 기본 인자 `null`을 그대로 넘기면 `IL2CPP.Il2CppObjectBaseToPtrNotNull(null)`에서 `NullReferenceException`이 터집니다.
   - **해결:** `HwaAssetManager.SafeGenerateStarImages(ctrl, count)`를 통해 `new Il2CppSystem.Nullable<Color>()`(`HasValue == false`)를 명시 전달.
11. **인게임/곡 선택 이중 BGM 재생 (숙주 곡 BGM + 커스텀 곡 BGM 동시 출력):**
   - 인게임에서는 `RhythmGameController.EnsureAudioSourceBound`/`BindAudioClipWhenReady`가 숙주 Koreography의 `SourceClip`으로 `audioCom`을 덮어쓰고, 동시에 `LoadVideo` Prefix가 원본을 스킵하며 음소거 없이 `video.mp4`를 재생해 두 오디오가 겹쳤습니다. 곡 선택 씬에서도 `FavControl.PreloadNearbyTracks`로 `TrackAssetManager.audioCache`에 숙주 OGG가 캐시된 뒤 `FavControl.SafeLoadAndPlayAudio`/`PlayAudioWhenReady`가 숙주 클립을 재생하거나, 빠른 스크롤 시 지연 코루틴 콜백이 겹칠 수 있었습니다.
   - **해결:** 인게임 `EnsureAudioSourceBound`/`BindAudioClipWhenReady`/`StartAudioWhenReady` + `koreo.SourceClip` 교체 및 인게임/결과 `VideoPlayer` 강제 음소거(`MuteVideoPlayer`), 곡 선택 `FavControl.SafeLoadAndPlayAudio`/`PlayAudioWhenReady`/`TrackAssetManager.LoadVideoURL` 인터셉트, 빠른 스크롤 경쟁 상태 가드(`LoadCustomBgmForEntryCoroutine`), BGA 없는 커스텀 곡의 `VideoKey`·`DiscID` 초기화.

12. **`GoToTrack(index)` + `GotoSceneData()`로 곡 자동 선택·시작 (네이티브 NRE):**
   - `GoToTrack`은 인덱스만 옮기고 `ChangeTrack`/`LoadKoreography`를 거치지 않아 `currentKoreHandle`이 비어 있고, `GotoSceneData` 내부에서 `NullReferenceException`이 납니다(2026-11-20 확인). 커스텀 곡 활성화(`SetSelected`)도 일어나지 않습니다.
   - **해결:** 사용자처럼 `Next()`/`Last()`로 이동하고 `hasKoreHandle == true`를 기다린 뒤 호출(`SmokeTest.SelectAndPlay`). **Build `27472588`부터는 이 방법도 통하지 않는다** — 지금은 `FavControl.SelectItem` + `FavControl.GotoGameplayScene`(§25).
13. **곡 목록 첫 인스턴스에 코루틴 고정:**
   - 게임 시작 직후 `MainTrackList.Start`가 두 번 불리고 첫 인스턴스는 곧 파괴됩니다. 첫 인스턴스를 붙잡고 기다리는 로직은 중간에 대상이 사라집니다.
   - **해결:** 목록이 새로 생길 때마다 세대 토큰으로 재시작(`SmokeTest._generation`). 곡 목록 관련 지연 작업을 새로 만들 때도 같은 패턴을 쓰세요.
14. **'프리뷰 전용' 가로채기를 씬 플래그 하나로만 막기:**
   - 로딩 씬 훅에서만 플래그를 끄는 구조는 로딩 씬을 건너뛰는 경로에서 인게임 내내 '곡 선택'으로 남고, 반대로 인게임에서 꼭 필요한 숙주 Key 대체(BGM/BGA)는 막아버립니다. 1.2에서 `EnforceCustomBgaUrl`의 인게임 VideoPlayer 음소거도 이 플래그에 의존합니다.
   - **해결:** [rationale-and-design.md](rationale-and-design.md) §3-②의 `EnterSongSelect`/`EnterGameplay` 다중 진입점 + Key 일치 정책.

15. **BMS 노트를 하이햇·킥/스네어 레인 양쪽에 복제 (노트 이중 생성·열 어긋남):**
   - "4개 레인을 두 드럼 모드가 공유한다"는 가정은 틀렸습니다. 킥/스네어 열 배치가 다르고(kick_left=2열), 원곡에서 두 세트는 동시에 나오지 않는 별개 노트입니다. 복제하면 노트가 두 열에 두 번 나오고 `AllNoteCount`가 2배가 됩니다.
   - **해결:** 노트 하나 = 레인 하나(채널=열, 키음=세트). 레인 배치를 다시 의심할 땐 `LogLevel=2` + 스모크 테스트로 `[진단]` 레인 배치·원곡 동시 출현 통계를 다시 뽑으세요.
16. **노트 샘플 위치를 숙주 Koreography 샘플레이트로 계산 (타이밍 드리프트):**
   - 게임 시계는 재생 중인 클립의 `timeSamples`라서, 커스텀 음악이 48000Hz면 44100Hz로 계산한 노트가 곡 진행에 비례해 8.8%씩 일찍 나옵니다(로그상 게임 시간 10초가 실제 9.2초).
   - **해결:** `TimelineSampleRate` = 커스텀 클립 주파수.
17. **로그를 기본값에서 이벤트마다 남기기 (로그 스팸):**
   - 커서 이동·클릭마다, 레인마다, 10초마다 여러 줄씩 기본으로 찍혀 콘솔·로그가 묻혔습니다. **해결:** [rationale-and-design.md](rationale-and-design.md) §3-⑧ `LogLevel`.
18. **스모크 FAIL 원인을 '게임 창 백그라운드'로 오진 (실제는 타이틀 로그인 메뉴):**
   - 2026-11-23 22:46 실행: 사용자가 다른 창을 쓰는 중이라 DEFLATE가 백그라운드였고, 인트로용 첫 곡 목록(#1)에서 두 번째 목록(#2)으로 넘어가지 않아 커서가 움직이지 않았습니다 → `200회 이동 후에도 … 도달하지 못했습니다` FAIL. 19:54 실행도 #2 없이 끊겼고 그 세션이 `SmokeTest=1`을 config.txt에 남겨 두었습니다.
   - 2026-11-24에 게임 창을 앞에 두고 다시 돌려도 같았고, 화면을 캡처하니 타이틀에 **로그인 메뉴**가 선택을 기다리고 있었습니다. v1.1.2에 넣은 '백그라운드' 안내와 위 해석은 틀렸습니다.
   - **해결:** 타이틀 메뉴에서 `Offline mode`를 고르면 #2 목록이 생기고 테스트가 이어집니다([rationale-and-design.md](rationale-and-design.md) §3-⑥). v1.1.4부터 테스트가 이 상황을 안내하고 180초 기다렸고, 2026-12-27부터는 테스트가 `Offline mode`를 직접 고릅니다. 끝나면 `SmokeTest=0` 원복.
   - 키 입력으로 메뉴를 고를 때 Enter가 곡 목록에서 한 번 더 먹히면 테스트가 플레이를 확정하기 전에 **사용자 경로(로딩 씬)**로 곡이 시작되고, 테스트는 판정을 남기지 않습니다(그 플레이는 수동 검증으로 쓸 수 있음). 이 경우 결과 화면에서 Back → 곡 목록으로 돌아오면 테스트가 다시 시작됩니다.
19. **'로그 레벨로 막았으니 비용도 없다'고 가정:**
   - `if (Level >= Detail)` 게이트는 출력만 막고, 호출 전에 보간 문자열(구멍 안 IL2CPP 호출 포함)은 이미 만들어집니다. **해결:** [rationale-and-design.md](rationale-and-design.md) §3-⑧ 지연 보간 핸들러.
20. **인코딩 판별을 '예외 없이 디코딩되면 정답'으로 가정 (CP949 BMS가 Shift-JIS로 오판):**
   - 한글 완성형 2350자 중 1575자(약 2/3)가 Shift-JIS에서 반각 가타카나 두 글자로 **유효하게** 읽힙니다(예: `화영왕` → `ﾈｭｿｵｿﾕ`). 한글이 적은 CP949 BMS는 BMS 우선순위(932 먼저)에서 그대로 Shift-JIS로 판별돼 키음 이름이 깨졌습니다.
   - 반대 방향도 같습니다. Shift-JIS 일본어 info.txt는 CP949로 **유효하게** 읽혀(`さくら` → `궠궘귞`) CP949를 먼저 보던 v1.1.80까지 무작위 일본어 제목의 1~12%만 제대로 읽혔습니다.
   - **해결(v1.1.81):** 우선순위로 먼저 되는 쪽을 고르지 않고, 둘 다 읽히면 어색한 글자 비율을 비교합니다 — Shift-JIS로 읽었을 때 반각 가타카나(`OddRatioAsShiftJis`), CP949로 읽었을 때 확장 완성형(`OddRatioAsCp949`). 비율이 같을 때만 파일 종류별 우선순위를 씁니다. 옛 `LooksLikeMisdecodedKorean`(비ASCII 4글자 이상일 때만 동작)은 없앴습니다.
   - **남은 한계:** CP949 두 바이트가 올바른 UTF-8이 되는 한 글자(`카` = `ī`)만 있는 파일은 바이트만으로 가를 수 없습니다. BMS는 CP949로 읽었을 때 `#WAV`에 `킥`·`스네어`·`홀드`가 나오면 CP949로 보지만, info.txt는 UTF-8로 남깁니다.
21. **사용자 입력 파일의 키를 `Contains` 한 줄로 판정 (info.txt 덮어쓰기):**
   - `key.Contains("title")`은 `subtitle`을, `key.Contains("artist")`는 `album artist`를 함께 잡아, 뒤에 나온 줄이 제목·아티스트를 조용히 덮어썼습니다(v1.1.5까지).
   - **해결:** 더 구체적인 키(부제, 앨범 아티스트, BGA 제작자)를 먼저 판정하는 `SongInfoParser`(v1.1.6) + 단위 테스트. 키를 추가할 때는 기존 키와 부분 문자열이 겹치는지 테스트로 확인하세요.
22. **리플렉션 조회에 `BindingFlags.IgnoreCase`를 그대로 사용 (`AmbiguousMatchException`):**
   - `GetProperty(name, … | IgnoreCase)`는 대소문자만 다른 멤버가 둘 이상이면 정확 일치가 있어도 예외를 던집니다. Il2CppInterop은 필드를 같은 이름 프로퍼티로 노출하므로 `score`/`Score` 공존이 실제로 생길 수 있고, 예외가 `GetOrAdd` 팩토리 밖으로 새어 내성 리플렉션 전체가 실패했습니다(v1.1.27까지).
   - **해결:** `MemberLookup`(v1.1.28) — 정확 일치 우선, 대소문자 무시는 유일할 때만, 예외 없음. 새 리플렉션 조회는 `Type.GetProperty`/`GetMethod`를 직접 부르지 말고 `MemberLookup`을 쓰세요.
23. **순수 .NET 헬퍼가 `System.IO.Path`의 플랫폼 구분자에 의존 (CI만 실패):**
   - `Path.GetFileName(@"C:\hwa\Album\MySong")`은 Windows에서 `MySong`, Linux에서 문자열 전체를 돌려줍니다. CI가 v1.1.19~v1.1.26 동안 꺼져 있어(워크플로 `uses:` 오타) 이 차이를 못 봤습니다.
   - **해결:** 경로 문자열 가공은 `\`·`/`를 모두 구분자로 직접 처리(v1.1.28 `SongAssetRules.GetDirectoryName`). CI가 실제로 도는지(`gh run list`의 소요 시간이 0초가 아닌지)도 릴리즈 때 확인하세요.
24. **`string.Normalize()`로 전각·자모 분리를 처리 (테스트는 통과, 게임에서는 무효):**
   - `MelonLoader/net6/MelonLoader.runtimeconfig.json`이 `System.Globalization.Invariant: true`입니다. 이 모드의 .NET 6은 `Normalize`가 **예외 없이 원문을 그대로 돌려줍니다.** 보통 모드로 돌던 단위 테스트는 모두 통과했지만 v1.1.75(전각 설정 읽기)와 v1.1.82(맥에서 만든 곡의 자모 합치기)는 게임 안에서 아무 일도 하지 않았습니다.
   - `new CultureInfo("de-DE")` 같은 문화권 생성도 예외가 납니다(`PredefinedCulturesOnly`).
   - **해결(v1.1.83):** 표로 직접 합치는 `Core/TextNormalizer.cs`. 테스트 프로젝트에 `<InvariantGlobalization>true</InvariantGlobalization>`을 켜 게임과 같은 조건으로 돌리고, `tools/test_repo_hygiene.py`가 모드 소스의 `.Normalize(` 호출과 이 설정이 꺼지는 것을 막습니다.
25. **스모크 테스트가 곡 목록이 순환한다고 가정 (Build `27472588`, 2026-12-19):**
   - 커스텀 곡은 목록 끝(117곡 중 116번)에 있고, 테스트는 '가까운 쪽'으로 가려고 0번에서 `Last()`를 불렀습니다. 새 빌드의 `Last()`는 `NowIndex >= 1`일 때만, `Next()`는 `NowIndex + 1 < tracks.Length`일 때만 움직여(ISIL) 커서가 0에 멈췄고, 테스트는 이를 '타이틀 로그인 메뉴 대기'로 안내했습니다. 사용자가 `Offline mode`를 눌러도 새 목록에서 똑같이 멈춰 FAIL이 반복됐습니다 — **'커서가 안 움직임 = 로그인 메뉴'(18번)로 단정하지 마세요.**
   - 이동을 고치자 타이틀 목록(#1)에서도 커서가 커스텀 곡까지 가고, Koreography 핸들 없이 `GotoSceneData()`를 불러 네이티브 `NullReferenceException`이 났습니다.
   - 실제 곡 목록(#2)에서도 `커스텀 곡 활성 False`·핸들 `False`였습니다. 새 빌드에서 `TrackListBlockCtrl.SetSelected`를 부르는 곳은 `FavControl.SelectItem`/`RefreshSelectionVisuals`/`OnDifficultyChanged`, `FavControl.OldList.SelectItemAtIndex`/`changeTrack` 등 곡 목록 UI뿐이고 `MainTrackList.Next()`/`ChangeTrack()`은 부르지 않습니다(ISIL). 모드의 커스텀 곡 활성은 `SetSelected` Postfix에서 켜지므로 `Next()`로 옮겨서는 켜지지 않습니다. 사람이 목록에서 고르면 정상입니다(같은 날 직접 플레이로 552노트 주입 확인).
   - **1차 해결(v1.3.2):** 목표 쪽 직진 + 핸들·커스텀 곡 활성이 없으면 플레이를 확정하지 않고 새 목록 대기. 그래도 실제 곡 목록에서 커스텀 곡이 켜지지 않아 FAIL했다.
   - `FavControl.SelectItem`으로 바꾸자 커스텀 곡은 켜졌지만 10초 뒤 꺼졌다: 곡 목록 진입 직후 `FavControl.DelayedStart`가 정렬 복원 → `InitializeList` → **지난번 곡을 늦게 다시 고른다.** 그 뒤에는 선택이 유지됐지만 `MainTrackList.hasKoreHandle`은 30초 내내 False였다(새 빌드는 곡 데이터를 `GameData.SetTargetKore`로 로드) — **`hasKoreHandle`을 준비 신호로 쓰지 마세요.**
   - **해결(v1.3.3, 게임에서 PASS):** 켜진 `FavControl`이 `canEnterGameplay`·복원·이동을 끝낼 때까지 기다린 뒤 `FavControl.SelectItem(위치)`(위치는 블록 `UniqueID`, 없으면 `IndexInTrackList`), 커스텀 곡 활성 + `NowIndex`가 3초 유지되는지 확인(최대 3번 재시도), 플레이는 `FavControl.GotoGameplayScene()`(플레이 버튼 경로).

---
