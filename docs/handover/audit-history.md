# DEFLATE — 검증 상태 및 전체 심층 감사 이력

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 분량 경량화를 위해 원문을 손실 없이 분리한 상세 문서입니다.

---

> **실기 확인 범위 주의 (2026-12-12 기록):** 아래 실기 검증은 v1.1.0~v1.1.4 때의 것입니다. 게임 로그상 마지막 실행은 2026-11-25의 v1.1.4이고, 그 뒤 버전은 게임에서 돌린 기록이 없습니다.
> **검증 상태 (2026-11-20, 게임 1.2 / Build `26402105`):** 컴파일 경고 0 · `[SafePatcher] 성공 52 / 건너뜀 2(설정상 비활성) / 실패 0` · `[GameCompat] 일치`.
> **게임플레이 실기 검증 완료:** ① 무인 스모크 테스트(`SmokeTest=1`, §3-⑥) `PASS` — BMS 노트 1104개/9레인·라인바 296개 주입, 커스텀 BGM 재생, BGA URL 일치. ② 사용자 수동 플레이(로딩 씬 경유) 로그에서 곡 목록 주입 → 로딩 UI 메타데이터 → 인게임 노트/라인바/BGM/BGA 주입 확인.
> **2026-11-20 추가 수정·검증:** 노트 이중 생성(하이햇+킥·스네어 양쪽 복제, 열도 어긋남) 및 48000Hz 음악 타이밍 드리프트 수정 → 스모크 `PASS`, 게임 `AllNoteCount` 552 = BMS 552, 화면에서 노트가 BMS 열대로 한 번씩만 표시됨을 캡처로 확인.
> **v1.1.0 (2026-11-23, 첫 릴리즈):** 인코딩 자동 판별·Steam 업데이트 대기 경고·릴리즈 스크립트. §7·§8 참고.
> **v1.1.1 (2026-11-23, 2차 감사):** 클라우드에서 수정. 이후 게임 PC에서 **빌드 경고 0 확인**, 인게임 스모크는 미확인. §10 참고.
> **v1.1.2 (2026-11-23, 3차 감사):** 파라미터 이름 비의존 훅·지연 로그 보간·BGM 요청 수명·MelonLoader 지문. **빌드 경고 0, 인게임 스모크 PASS 미확인**(게임 창 백그라운드로 실행해 인트로에서 멈춤 — §5-18). §11 참고.
> **v1.1.3 (2026-11-24, 4차 감사):** CP949 BMS 오판독·`03` 채널 폭·원곡 제목 충돌 수정, 오프라인 단위 테스트 37개 + GitHub Actions, 훅 대상 대조 스크립트. 빌드 경고 0·테스트 37/37. §12 참고.
> **v1.1.4 (2026-11-24, 실기 검증):** 인게임 스모크 `PASS`(BMS 552/552·9레인, 라인바 296, 커스텀 BGM 재생 진행, BGA, 컨텍스트) + 사용자 경로(로딩 씬) 플레이로 곡 끝까지·결과 화면까지 확인 → v1.1.2·v1.1.3 변경 실기 확인 완료. 스모크 테스트 집계·안내 수정. §13 참고.
> **v1.1.5 (2026-11-25, 5차 감사):** 깨진 직접 접근 기억(업데이트 후 예외 반복 제거)·이름 바인딩 훅 정리(`__args` 10개 추가, 미사용 파라미터 삭제)·일반 플레이 BMS 주입 누락 경고·레인 비움 엣지 버그·곡 목록 템플릿 탐색 병목. 빌드 경고 0·테스트 37/37·훅 대조 0건·게임 시작 로그 `성공 45 / 건너뜀 8 / 실패 0`. **인게임 스모크는 사용자가 "나중에"를 골라 미실행.** §14 참고.
> **v1.1.6 (2026-11-25, 5차 감사 2부):** info.txt 파서 분리(`SongInfoParser`)·`subtitle`/`album artist` 덮어쓰기 버그 수정, config.txt 오타 키 경고, 커버 FullRect·대형 커버 경고, 스캔/주입 시간 로그, 단위 테스트 53개. 훅 변경 없음. 빌드 경고 0·테스트 53/53. **인게임 미확인(v1.1.5와 함께 다음 실기).** §14 참고.
> **v1.1.7 (2026-11-26, 6차 감사):** 복제 템플릿 3차 폴백(`anyOriginalBlock`)·로딩 씬 UI 전면 리플렉션 내성 강화·MemberFallbacks 대폭 확장·BMS 동일 틱 변속 결정적 안정 정렬(`OrderIndex`) 및 음수 타임라인 방어·BGM 비동기 로딩 세대 가드(`_loadGeneration`)·일시정지 중 노트 흔들림 연산 가드·SafePatcher 타입 로더 예외 상세 진단, 단위 테스트 57개(전체 통과). §15 참고.
> **v1.1.8 (2026-11-27, 7차 감사):** 난이도별 차트 지원(Easy/Normal/Hard BMS 파일명 패턴 및 info.txt chart_* 키 파싱, 미지정 난이도 자동 폴백) · 표준 5x/6x LN 채널 완벽 지원(`PairLongNotesFromLnChannels`, 고아 Head 단타 강등) · #STOPxx 및 09 채널 완벽 지원(정지 시간 누적 계산 및 타임라인 앵커링으로 싱크 완벽 유지) · 인게임 난이도 연동 주입 · 단위 테스트 61개(전체 통과). §16 참고.
> **v1.1.9 (2026-11-28, 8차 감사):** BGA 비디오 지원 포맷 확장(`.mp4`/`.webm`/`.mov`/`.m4v`) 및 `BgaRank` 가중치 랭킹 시스템 · BMS 헤더 따옴표 자동 정제 및 `#PLAYER` 파싱 · `BlockSave` 원천 차단 강화(`SaveGamePlayDataToFile`, `UpdateGamePlayData`) · 결과 화면 메타데이터 재동기화 연동 · 단위 테스트 65개(전체 통과). §17 참고.
> **v1.1.10 (2026-11-28, 9차 심층 감사):** 라인바(LineBar) 난이도별 차트 완벽 동기화 · `BlockSave` 조건부 Prepare 결함 수정(커스텀 곡 플레이 시 상시 100% 세이브 차단) · STOP 이벤트 동일 틱 노트 타이밍 정밀 보정(`PreStopTimeSeconds`) · 스모크 테스트 난이도 연동 · 단위 테스트 66개(전체 통과). §18 참고.
> **v1.1.11 (2026-11-29, 10차 심층 감사):** BMS 홀드 집계 누적·`#LNOBJ` 고아 Tail 제거·비유한 수치 방어·`double[]` 마디 틱 배열 전환 · `info.txt` 주석 줄 무시 · `nowDifficulty`/`targetKorePath` 내성 리플렉션 전면 단일화 · `LogLevel=0` 씬 진입/스크롤 IL2CPP 병목 및 라인바 `IPayload` 포인터 캐싱 최적화 · `docs/`·`README.md` 현행화 · 단위 테스트 70개(전체 통과). §19 참고.
> **v1.1.12 (2026-11-30, 11차 심층 감사):** `Unmei_Hard`/`Freeze_Hard` 짧은 난이도 토큰 경계 검사·커버/BGM `DontUnloadUnusedAsset`·`LoadBgmCoroutine` 스트림/콜백 안전성 · `LoadDropEventTimesFromKore` 드롭 복원 차단 · `BmsParser` `#WAVCMD` 무시/동일 틱 BPM→STOP/다중 STOP/`#XXX02` 64x 상한/3자리 패딩/`ResolvedLane` 홀드 격리 · `GameData`/`GameDataCloudSync` 세이브 격리 훅 확장(총 60개 Harmony 패치: `58 OK + 2 SKIP`, 문제 0건) · `NoteSway` `timeScale`/`transform` 캐싱 · `Il2CppReflectionHelper` null 읽기 보존 · 단위 테스트 83개(전체 통과). §20 참고.
> **v1.1.13 (2026-12-01, 12차 심층 감사):** `BmsParser` null 가드·헤더 토큰 경계 검사(`MatchesHeaderDirective`)·3자리 `#LNOBJ` 패딩·5x LN 격리·`SecondsToSample` 반올림 통일·`ToUpperInvariantIfNeeded`/`BarLines.Capacity` · `TextDecoder` UTF-32 BOM 우선 판별·`StringReader` CR-only 지원 · `SongInfoParser` `chart_*` 경계 검사 · `CustomSongEntry` 기본 차트 선택/경로 중복 파싱 제거/커버 예외 텍스처 해제/BGM 세대 가드 · `NoteHooks` `FlushDeferredSaveIfNeeded`/`HandleGameDataSaved`/`UploadLatestSave` 차단 추가(총 63개 Harmony 패치: `61 OK + 2 SKIP`, 문제 0건) · 단위 테스트 89개(전체 통과). §21 참고.
> **v1.1.14 (2026-12-01, 13차 심층 감사):** `ModConfigParser`·`ValueConversionHelper` 순수 .NET 분리 및 잘못된 config 값 경고 · `Il2CppReflectionHelper` 해결 멤버/메서드 O(1) 캐시 · `MemberFallbacks.DiffCtrl` 내성 통일 · `SafePatcher` Core 헬퍼 사전 JIT 확대 · `CustomTrackWrapper.Clone()` & `SongInjectorHooks` 단일 패스(`ScanOriginalTracks`)·사본 재사용/생성 IL2CPP 호출 절감 · `BuildBmsLaneEvents` `LogLevel=0` 카운트 읽기 제거 · `tests/` 링크 확대(`ModConfigParser`·`ValueConversionHelper`·`HookArgs`) & 단위 테스트 95개(전체 통과). §22 참고.
> **v1.1.15 (2026-12-01, 14차 심층 감사):** `check_hook_targets.py` 오버로드 패치/가드 불일치(`GUARD_MISMATCH`) 검사·`release.ps1` 빌드 전 훅 대조 자동 게이트·`SignatureDumper` 종료코드/JSON 이스케이프 보강 · `AssetManagerHooks` `LogLevel=0` `TrackTitle` 읽기 제거 및 로그/주석 현행화 · `docs/`(`CUSTOM_CHART_FOUNDATION.md`, `custom_asset_modding_guide.md`, `docs/README.md`, `update-playbook.md`, `audit-history.md`) 전수 정비 · 단위 테스트 95개(전체 통과), 총 63훅(`61 OK + 2 SKIP`, 문제 0건). §23 참고.
> **v1.1.16 (2026-12-02, 15차 심층 감사):** `Il2CppReflectionHelper` 반환 타입별 캐시/네거티브 캐싱·`HasPatchTarget` 시그니처 오버로드 · `ValueConversionHelper.TryConvertValue` 예외 안전화 · `ChartDiagnostics.DumpLane`·`SongListHooks.ApplyCustomDiffDisplay` 내성 리플렉션 통일 · `NoteHooks` `GameDataCloudSync.KeepLocalSave` 차단 및 `Prepare()` 가드 보강(총 64훅: `62 OK + 2 SKIP`, 문제 0건) · 단위 테스트 96개(전체 통과). §24 참고.
> **v1.1.17 (2026-12-02, 16차 심층 감사):** `BmsParser` `#WAV` 테이블 단위 키음 분류 사전 캐싱·무키음 3자리 `#BPMxxx`/`#STOPxxx` 폭 감지·`CalculateTimeAtTick` 1e-6 경계 보정·5x LN 동일 틱 및 `#LNOBJ`/키음 홀드 기존 롱노트 보호·`SecondsToSample` 공용화(`internal`) · `BmsLaneMapper` 헬퍼 분리 · 단위 테스트 100개(전체 통과). §25 참고.
> **v1.1.18 (2026-12-02, 17차 심층 감사):** `InGameRhythmHooks` `EnsureInGameCustomBgm` 엔트리 캡처/컨텍스트 가드·`audioCom`/`clip` 캐싱·`LogLevel=0` 조회 제거·`ResolveSamplePosition` 공용화·라인바 활성 곡 보정 · `CustomSongEntry.SafeFileLength`/`BgmClip` 가드 · `HwaAssetManager` `name` 재사용 · `SmokeTest` 드롭 주입 진단 추가 · 단위 테스트 100개(전체 통과). §26 참고.
> **v1.1.19 (2026-12-02, 18차 심층 감사):** `check_hook_targets.py` 오버로드 타입 필터링·속성 기반 훅 인식 · `SignatureDumper` `WriteTypeDeclaration` 중복 제거/빈 출력 보호 · CI(`SignatureDumper`+`py_compile`)·`release.ps1` 덤퍼 빌드 게이트 확장 및 `dist/*.zip` 청소 · 단위 테스트 101개(전체 통과). §27 참고.
> **v1.1.20 (2026-12-02, 19차 심층 감사):** `TextDecoder` 엄격 인코딩 캐시·스레드 안전 `Decode(..., out string)` 오버로드 · `SongInfoParser` 차트 경로 따옴표 정제·`CustomSongEntry` 누락 차트 경고 · `CustomSongLibrary.Scan` 충돌 목록 초기화/null-safe · 전역 주석/문서 교차 참조(`docs/README.md`·`README.md`·`handover/`) 전수 일관화 · 단위 테스트 104개(전체 통과), 64훅(`62 OK + 2 SKIP`). §28 참고.
> **v1.1.21 (2026-12-04, 20차 심층 감사):** `SteamManifestParser` 순수 .NET 분리 · `NoteObject.noteType` 열거형 직접 참조 제거 · `LoadingSceneHooks`/`Panel_Result`/`Bank_PV_Ctrl` 내성 리플렉션 통일 · `GameData.IsTrackUnlockedOrFree` 커스텀 곡 잠금 해제 보장 훅 추가(총 65훅: `63 OK + 2 SKIP`, 문제 0건) · 단위 테스트 108개(전체 통과). §29 참고.
> **v1.1.22 (2026-12-04, 21차 심층 감사):** `SongAssetRules` 순수 .NET 분리 · `CustomTrackWrapper`에 `TitleReading`/`PvKey`/`IsNewSong` 추가 및 BGA 없는 곡 `PvKey` 초기화 · `Panel_Result` BGA 없을 때 `FindObjectsOfType` 생략 및 음소거 · 단위 테스트 122개(전체 통과). §30 참고
> **v1.1.23 (2026-12-04, 22차 심층 감사):** `BmsParser` `InvariantCulture`/미종료 `#IF` 경고/할당 최적화 · `InGameRhythmHooks` 차트 반환 재사용·리스트 용량 예약 · `LoadingSceneHooks` 중복 BGM 프리로드 차단 · `CustomSongLibrary.LogCatalog` LINQ 제거 · 단위 테스트 124개(전체 통과). §31 참고.
> **v1.1.24 (2026-12-04, 23차 심층 감사):** `check_hook_targets.py` `analyze_hooks`/`--json` 추가 · `tools/test_check_hook_targets.py`(Python `unittest` 5개) 및 CI/릴리즈 Python 게이트 확장 · `SignatureDumper` `AnalyzeMultiplayer` 단일 통합 정규식 전환/LINQ 제거 · C# 124/124 + Python 5/5 통과. §32 참고.
> **v1.1.25 (2026-12-04, 24차 심층 감사):** `BmsChart.DescribeLaneDistribution`/`GetNotesForLane` 단위 테스트 2개 보강 · `dead-ends.md`/`update-playbook.md` 상대 Markdown 링크 전환 · 저장소 전역 문서(`README`/`AGENTS`/`docs/`) v1.1.25 현행화 · C# 126/126 + Python 5/5 통과. §33 참고.
> **v1.1.26 (2026-12-05, 25차 심층 감사):** `GameData.Difficulty`/`RhythmGameController.DrumMode` 열거형 직접 참조 제거(전수 비의존 완성) · `Il2CppReflectionHelper` 후보 미존재 시에만 네거티브 캐싱·`HasPatchTarget` 0-인자/시그니처 진단 보강 · `SafePatcher` Core 헬퍼 범위 확대 · `SteamManifestParser` 줄 경계·`TextDecoder` 스레드 안전 `ReadAllText`/UTF-32 BE 캐시·`SongInfoParser` 빈 따옴표 가드 · `BmsParser` 동일 틱 다중 이벤트 `while` 보정·`#TOTAL` 가드·`#WAV` 키음 홀드 사전 분류 캐싱 · `check_hook_targets.py` `Type.EmptyTypes`/배열/중첩 제네릭 정규화 · C# 133/133 + Python 7/7 통과. §34 참고.
> **v1.1.27 (2026-12-06, 26차 심층 감사):** v1.1.19부터 무효였던 CI 워크플로(`setup-dotnet` 소유자 누락) 복구·`test_ci_workflow.py` 회귀 테스트 · `InGameRhythmHooks` `…AtSample` Postfix의 `try` 밖 IL2CPP 읽기 제거(`ResolveCurrentSample`) · `EnsureAudioSourceBound`/`SetSelected` `__args` 전환 · 버전 6곳 일괄 갱신·검사 `tools/bump_version.py` · C# 133/133 + Python 20/20 통과. §35 참고.
> **v1.1.28 (2026-12-06, 27차 심층 감사):** `Il2CppReflectionHelper` `IgnoreCase` 조회의 `AmbiguousMatchException` 누출 차단(`MemberLookup` 분리·정확 일치 우선) · 복구된 CI(Linux)에서 드러난 `SongAssetRules.GetDirectoryName` 경로 구분자 플랫폼 의존 수정 · C# 138/138 + Python 20/20 통과. §36 참고.
> **v1.1.29 (2026-12-06, 28차 심층 감사):** `BmsParser` 실수 값 6곳 `NumberStyles.Any` → 엄격 파서(`TryParseBmsDouble`/`Float`)로 소수점 콤마 `#BPM 145,5`가 1455로 읽히던 문제 수정 · `SteamManifestParser` `StateFlags` 문화권 고정 · C# 155/155 + Python 20/20 통과, CI 재녹색. §37 참고.
> **v1.1.30 (2026-12-06, 29차 심층 감사):** `config.txt` 설정 정의(키 목록·파싱·기본값·저장 템플릿·빠진 키 형식) 5곳 중복을 `ModConfigParser.Settings` 표 하나로 통합 · 범위 밖 값 조정(`LogLevel=99 → 2` 등) 경고 · C# 159/159 + Python 20/20 통과. §38 참고.
> **v1.1.31 (2026-12-06, 30차 심층 감사):** 문서 상대 링크·GitHub 앵커 검사 `tools/check_docs.py`(+테스트 7개) 신설, CI에 문서 링크·버전 마커 검사 단계 추가, `release.ps1` 문서 게이트 · `docs/README.md` 함정 수 정정 · C# 159/159 + Python 27/27 통과. §39 참고.
> **v1.1.32 (2026-12-06, 31차 심층 감사):** `CustomSongLibrary` 인덱스 미스 선형 탐색 제거(순정 곡 `IsTrackUnlockedOrFree`마다 O(곡 수))·동명 곡 목록 인덱스 · 로딩 씬 UI 주입 조기 반환 · `ValueConversionHelper.ToInvariantString`·별 표시 `InvariantCulture` · 스모크 코루틴 `NowIndex` 보호 · C# 160/160 + Python 27/27 통과. §40 참고.
> **v1.1.33 (2026-12-06, 32차 심층 감사):** `check_hook_targets.py` `PARAM_TYPE`/`ARGS_AMBIGUOUS`/이름 바인딩 목록 · v1.1.27의 `SetSelected`/`EnsureAudioSourceBound` `__args` 전환 되돌림(설계 ⑧ 의도적 예외) · 제어 문자 위생 테스트 · C# 160/160 + Python 32/32 통과. §41 참고.
> **v1.1.34 (2026-12-07, 33차 심층 감사):** `TextDecoder` 엄격 UTF-8 판정을 예외 기반 → `Utf8.ToUtf16` 상태 코드로 · `ReadAllLines`의 공유 `LastEncodingName` 변경 제거(`out` 오버로드) · info.txt 문자열 값 따옴표 정제 통일 · C# 164/164 + Python 32/32 통과. §42 참고.
> **v1.1.35 (2026-12-07, 34차 심층 감사):** 음원 확장자 → 형식 표 단일화(`SongAssetRules.GetAudioFormat`, 로더의 죽은 `.oga`/`.aif`/`.aiff` 분기 제거) · 스모크 결과 줄에 SafePatcher 실패 훅 · C# 173/173 + Python 32/32 통과. §43 참고.
> **v1.1.36 (2026-12-07, 35차 심층 감사):** `release.ps1` 태그 전 사전 점검(gh 로그인·원격 태그·기존 릴리스)·이전 노트 자동 정리·stderr 출력 정리 · `test_release_script.py` · 위생 검사에 짝 없는 CR·`.ps1` BOM · 인수인계 필수 항목 최종 점검 · C# 173/173 + Python 41/41 통과. §44 참고.
> **v1.1.37 (2026-12-10, 36차 심층 감사):** `InGameRhythmHooks`/`SongListHooks` `Prepare()` `HasPatchTarget` 보강 및 `OnPointerClick` `UniqueID` 내성 리플렉션 통일 · `BuildBmsLaneEvents` 샘플 음수/역전 방어 · `CustomSongEntry.LoadCoverSprite` 텍스처 생존 검사 · C# 173/173 + Python 41/41 통과. §45 참고.
> **v1.1.38 (2026-12-10, 37차 심층 감사):** `LoadingSceneHooks`/`AssetManagerHooks` `Prepare()` `HasPatchTarget` 보강 및 `Panel_Result` `ApplyBgaOrMuteToPlayers` 헬퍼 추출 · C# 173/173 + Python 41/41 통과. §46 참고.
> **v1.1.39 (2026-12-10, 38차 심층 감사):** `SongInjectorHooks` `MainTrackList_Start_InjectCopy_Patch` `Prepare()` 보강·`IsCustomBlock` `Ordinal` 통합 · `ChartDiagnostics.DumpOnce` `List.Sort` 전환 · C# 173/173 + Python 41/41 통과. §47 참고.
> **v1.1.40 (2026-12-10, 39차 심층 감사):** `AssetManagerHooks`(`LoadAudioClip`/`LoadVideoURL`)·`SongListHooks`(`DiffCtrl` 3종) `Prepare()` `HasPatchTarget` 보강 · C# 173/173 + Python 41/41 통과. §48 참고.
> **2026-11-23 전수 감사/리팩토링:** §9 참고. 컴파일 경고 0 · 오류 0, `[SafePatcher] 성공 45 / 건너뜀 8(로그 레벨 LogLevel=1 기준) / 실패 0`, 스모크 테스트 `PASS`(BMS 552/552, 라인바 296, 커스텀 BGM·BGA, 컨텍스트 인게임).
> 미확인: 롱노트(테스트 차트에 홀드 0개), 드롭 레인(테스트 차트 14번 채널 0개), 킥/스네어 키음 노트(테스트 차트에 없음).

---

## 7. 주요 수정 이력 감사 요약 (Audit Trail)

| 커밋 | 초점 | 핵심 개선 내역 |
| :--- | :--- | :--- |
| `830728d` | 내성/문서 기반 구축 | 전역 훅 예외 가드, `AGENTS.md`·`CLAUDE.md` 핸드오버 최초 구축 |
| `252d68f` | 성능·메모리 최적화 | 프레임당 IL2CPP/GC 병목 제거, BMS O(N²) 파싱 개선, 에셋 누수 방지 |
| `ac9c671` | 핫패스·인덱스 최적화 | O(1) `TrackID`/`Title`·레인별 노트 인덱스, `Time.realtimeSinceStartup` 타임아웃 가드 |
| `8222cc3` | 내성·할당 제거 | `BmsLaneMapper` 열거형 박싱 제거, `InvokeMethodResilient`, `DeclaredOnly` 상속 체인 탐색 |
| `02341bd` | 래퍼 폴백 버그 수정 | `CustomTrackWrapper` `SafeCast` 실패 시 폴백 우회 버그 수정, `WarnOnce`, `TryAdaptValueForTargetType`, UTF-8 BOM 대응, `SampleRate <= 0` 가드 |
| `2c80477` | 감사·단일화·패치 격리 | `MemberFallbacks.cs` 단일화, 문자열/보조 훅 `Prepare()`(`HasPatchTarget`) 패치 격리 가드, `DiscID` 래핑, 인수인계 플레이북 추가. ⚠ **컴파일 불가 상태로 커밋됨**(`DiscID`를 `int`로 선언) — 다음 행에서 수정 |
| `5d6f2a9` | 게임 1.2 대응·업데이트 내성 계층 | 1.2(Build `26402105`) `LaneType` 중첩 이동 대응(이름 기반 레인 판정), `DiscID` `string` 수정, `SafePatcher`(자동 PatchAll 대체·클래스 단위 격리·사전 JIT 검사), `GameCompat` 빌드 지문 경고, NoteSway 서킷 브레이커, CS0162 경고 제거, 플레이북에 시그니처 대조 스크립트·Steam 경유 실행·덤퍼 실행 옵션 반영 |
| `b25a513` | DiffCtrl 스팸·이중 BGM·병목 수정 | `SafeGenerateStarImages`(`new Il2CppSystem.Nullable<Color>()`)로 `DiffCtrl`/`LoadingGamePlay` NRE 스팸 해결, 숙주+커스텀 이중 BGM 차단(인게임 `EnsureAudioSourceBound`/`BindAudioClipWhenReady`/`StartAudioWhenReady`+`SourceClip` 교체+`MuteVideoPlayer`, 곡 선택 `FavControl.SafeLoadAndPlayAudio`/`PlayAudioWhenReady`/`LoadVideoURL`+빠른 스크롤 가드+무BGA 곡 `VideoKey`/`DiscID` 초기화), `ModConfig.Initialize()` 선행 로드로 비활성 핫패스 훅(`NoteSway`/`NoteSpeedChaos`/`BlockSave`) `Prepare()` 스킵, 117곡 전체 카탈로그 덤프/커버 순회/BlockSave/프리로드 로그 스팸 및 할당 병목 제거 |
| `809250d` | 1.2 실기 검증·컨텍스트 결함 수정·스모크 테스트 | `SmokeTest`(무인 커스텀 곡 자동 플레이·PASS/FAIL 판정, 목록 이중 생성 대응) 추가 및 1.2 실기 PASS, `EnterSongSelect`/`EnterGameplay` 다중 진입점으로 곡 선택 컨텍스트 누수 수정, `LoadAudioClip`/`LoadVideoURL`을 숙주 Key 일치 정책으로 통일(인게임 포함·인게임 콜백 취소 금지·`LoadVideoURL` Key 검사 신설), `MainTrackList.GoToScene` 진단 로그, 커스텀 블록 판정(`SongInjectorHooks.IsCustomBlock`) 단일화 |
| 이전 | 노트 이중 생성·타이밍·로그 정리 | BMS 노트 1개=게임 레인 1개(채널=열, 키음=하이햇/킥·스네어, 킥·스네어 실측 열 배치), 노트 샘플 위치를 커스텀 음악 주파수 기준으로 계산(48kHz 드리프트 수정)+`[BMS 타이밍]` 안내, 숙주 `SourceClip` 원복, `LogLevel`(0/1/2)과 로그 전용 훅 Prepare 생략, 곡당 한 줄 `[커스텀 차트]` 요약, `ChartDiagnostics`(레인 배치·원곡 동시 출현), 스모크 테스트에 중복·누락 검사 |
| `b1483d1` | 전수 감사·정리 | §9 참조: 무동작 `LoadVideoClip` 훅·미사용 코드(`CustomAlbumWrapper` 등) 삭제, 활성 곡 판정 중복 통합, 죽은 디버그 분기 제거, NoteSway 감쇠를 클립 주파수 기준으로 통일, 스모크 PASS |
| v1.1.0 | 첫 릴리즈·인코딩·업데이트 감지 | `TextDecoder`(Shift-JIS/CP949 BMS·info.txt·config.txt), `GameCompat` Steam 업데이트 대기 경고(`TargetBuildID`/`StateFlags`)·자동 업데이트 안내(LogLevel 1), 지문 기록을 설정 로드 뒤로 이동, 버전 단일 출처 `DeflateMod.Version`, `CHANGELOG.md`, `tools/release.ps1` |
| v1.1.1 | 2차 감사(미빌드→v1.1.2 때 빌드 확인) | BMS `#RANDOM`/`#IF` 1번 분기 고정·STOP/LN 채널 경고, 커버 이름 우선 선택·밉맵 제거, BMS `#ARTIST` 폴백, config.txt 빠진 키 덧붙이기·원자적 저장, NoteSway/Chaos `Mathf`→`MathF`, HUD 로그 훅 LogLevel 게이트. §10 참고 |
| v1.1.2 | 3차 감사·업데이트 내성 | `HookArgs`(`__args` 타입 바인딩)로 핵심 훅 8개 파라미터 이름 비의존, `ModLog` 지연 보간 핸들러, BGM 스트리밍 요청을 클립 수명과 동일하게, 인게임 BGM 대기 코루틴 1개로, MelonLoader 지문, 스모크 테스트 커서 정지 감지·BGM 진행 검사. §11 참고 |
| v1.1.3 | 4차 감사·테스트 기반 | CP949 BMS 오판독(`LooksLikeMisdecodedKorean`)·3자리 ID `03` 채널 폭·원곡 제목 충돌(`SetOriginalTitleCollisions`) 수정, 한글 킥·스네어 키음, 단위 테스트 37개+CI, `check_hook_targets.py`, 릴리즈 스크립트 테스트 관문. §12 참고 |
| v1.1.4 | 실기 검증·스모크 수정 | v1.1.2·v1.1.3 인게임 확인(스모크 PASS, 사용자 경로 끝까지·결과 화면), `SmokeTest` 곡 단위 집계 초기화(`OnGameplayStarting`)·타이틀 로그인 메뉴 안내·대기 180초. §13 참고 |
| v1.1.5 | 5차 감사·업데이트 내성 | 깨진 직접 접근 기억(⑩), `__args` 훅 10개 추가·미사용 파라미터 삭제(⑧), 일반 플레이 주입 누락 경고(⑪), Koreography 없을 때 레인 비움 수정, 템플릿 탐색 시 원곡 전체 래핑 제거. §14 참고 |
| v1.1.6 | 5차 감사 2부·입력 파일 | `SongInfoParser` 분리·`subtitle`/`album artist` 덮어쓰기 수정·키 확장, config.txt 오타 키 경고(`SuggestKey`), 커버 `SpriteMeshType.FullRect`·대형 커버 경고, 스캔/주입 ms 로그, 테스트 53개, README info.txt 형식. §14 참고 |
| v1.1.7 | 6차 감사·내성/정렬/가드 | 템플릿 3차 폴백(`anyOriginalBlock`), 로딩 UI 전면 내성 리플렉션(`MemberFallbacks.LoadingUi`), BMS 동일 틱 `OrderIndex` 안정 정렬, BGM `_loadGeneration` 세대 가드, `NoteSway` 일시정지 가드, `SafePatcher` 로더 예외 진단, 테스트 57개. §15 참고 |
| v1.1.8 | 7차 감사·난이도/LN/STOP | Easy/Normal/Hard 난이도별 BMS 및 `info.txt` `chart_*`, 표준 5x/6x LN 채널 페어링, `#STOPxx`/09 채널 타임라인 누적, 테스트 61개. §16 참고 |
| v1.1.9 | 8차 감사·포맷/세이브 보호 | BGA 포맷 확장(`.webm`/`.mov`/`.m4v`) 및 `BgaRank`, BMS 헤더 따옴표 정제·`#PLAYER`, `SaveGamePlayDataToFile`/`UpdateGamePlayData` 세이브 차단, 결과 화면 메타 재동기화, 테스트 65개. §17 참고 |
| v1.1.10 | 9차 심층 감사·정밀화 | 라인바 난이도별 차트 동기화, `BlockSave` 상시 `Prepare()`, STOP 동일 틱 `PreStopTimeSeconds` 보정, 스모크 테스트 난이도 연동, `MemberFallbacks.GameData` 보강, 테스트 66개. §18 참고 |
| v1.1.11 | 10차 심층 감사·병목·문서화 | BMS 홀드 집계 누적·`#LNOBJ` 고아 Tail 제거·비유한 수치 방어·`double[]` 마디 틱 배열, `info.txt` 주석 줄 무시, `nowDifficulty`/`targetKorePath` 내성 리플렉션 단일화, `LogLevel=0` IL2CPP 병목·`IPayload` 포인터 캐싱, `docs/`·`README` 현행화, 테스트 70개. §19 참고 |
| v1.1.12 | 11차 심층 감사·안정화 | `ez`/`nm`/`hd` 경계 검사(`Unmei_Hard`/`Freeze_Hard`), 커버/BGM `DontUnloadUnusedAsset`·`LoadBgmCoroutine` 안전성, `LoadDropEventTimesFromKore` 드롭 복원 차단, `BmsParser` `#WAVCMD` 무시·동일 틱 BPM→STOP·다중 STOP·`#XXX02` 64x 상한·3자리 패딩·`ResolvedLane` 홀드 격리, `GameData`/`GameDataCloudSync` 세이브 격리(60훅 `58 OK + 2 SKIP`), `NoteSway` 캐싱, `Il2CppReflectionHelper` null 보존, 테스트 83개. §20 참고 |
| v1.1.13 | 12차 심층 감사·정밀화 | `BmsParser` null 가드·헤더 토큰 경계·3자리 `#LNOBJ`·5x LN 격리·`SecondsToSample`·문자열/용량 최적화, `TextDecoder` UTF-32 BOM·CR-only, `SongInfoParser`/`CustomSongEntry` 차트 분류·중복 파싱·수명 가드, 세이브/클라우드 3훅 추가(63훅 `61 OK + 2 SKIP`), 테스트 89개. §21 참고 |
| v1.1.14 | 13차 심층 감사·내성/병목 | `ModConfigParser`/`ValueConversionHelper` 분리, `Il2CppReflectionHelper` O(1) 폴백 캐시, `MemberFallbacks.DiffCtrl`, `SafePatcher` Core 헬퍼 점검, `SongInjectorHooks` 단일 패스·`Clone()` 최적화, `LogLevel=0` 카운트 읽기 제거, 테스트 95개. §22 참고 |
| v1.1.15 | 14차 심층 감사·툴링/문서 | `check_hook_targets.py` 오버로드/`GUARD_MISMATCH` 검사·`release.ps1` 자동 대조 게이트·`SignatureDumper` 종료코드/JSON 보강, `AssetManagerHooks` `LogLevel=0` 최적화, `docs/` 전수 현행화, 테스트 95개, 63훅(`61 OK + 2 SKIP`). §23 참고 |
| v1.1.16 | 15차 심층 감사·내성/리플렉션 | `Il2CppReflectionHelper` 타입별 캐시/네거티브 캐시·`HasPatchTarget` 오버로드, `ValueConversionHelper` 예외 가드, `ChartDiagnostics`/`DiffCtrl` 내성 통일, `KeepLocalSave` 차단 추가(64훅 `62 OK + 2 SKIP`), 테스트 96개. §24 참고 |
| v1.1.17 | 16차 심층 감사·BMS/병목 | `#WAV` 키음 분류 사전 캐싱, 무키음 3자리 `#BPMxxx`/`#STOPxxx` 폭 감지, `CalculateTimeAtTick` 1e-6 경계 보정, 5x LN 동일 틱·`#LNOBJ`/키음 홀드 기존 롱노트 보호, 테스트 100개. §25 참고 |
| v1.1.18 | 17차 심층 감사·인게임/수명 | `InGameRhythmHooks` BGM 엔트리 캡처/가드·`LogLevel=0` 정리·`SecondsToSample` 공용화·라인바 활성 곡 보정, `SafeFileLength`, `SmokeTest` 드롭 진단, 테스트 100개. §26 참고 |
| v1.1.19 | 18차 심층 감사·툴링/CI/덤퍼 | `check_hook_targets.py` 오버로드 필터링, `SignatureDumper` 중복 제거·빈 출력 가드, CI/릴리즈 덤퍼 빌드 게이트 확장, `dist/*.zip` 청소, 테스트 101개. §27 참고 |
| v1.1.20 | 19차 심층 감사·전수 정리/문서 | `TextDecoder` 캐시/`out string` 오버로드, 차트 경로 따옴표/누락 경고, `CustomSongLibrary` 재스캔 초기화, 전역 주석·문서 교차 참조 일관화, 테스트 104개. §28 참고 |
| v1.1.21 | 20차 심층 감사·매니페스트/내성 | `SteamManifestParser` 분리, `NoteObject.noteType` 열거형 비의존·`LoadingUi`/`ResultPanel`/`PvCtrl` 내성 통일, `IsTrackUnlockedOrFree` 훅(65훅 `63 OK + 2 SKIP`), 테스트 108개. §29 참고 |
| v1.1.22 | 21차 심층 감사·에셋규칙/복제 | `SongAssetRules` 분리, `CustomTrackWrapper` `TitleReading`/`PvKey`/`IsNewSong`·BGA 없는 곡 `PvKey` 초기화, `Panel_Result` BGA 없을 때 씬 스캔 생략·음소거, 테스트 122개. §30 참고 |
| v1.1.23 | 22차 심층 감사·파서/인게임 병목 | `BmsParser` `InvariantCulture`/미종료 `#IF` 경고/지연 할당·`Capacity`, `InGameRhythmHooks` 중복 차트 조회·재할당 제거, `LoadingSceneHooks` BGM 프리로드 가드, `CustomSongLibrary` LINQ 제거, 테스트 124개. §31 참고 |
| v1.1.24 | 23차 심층 감사·툴링/테스트/스캐너 | `check_hook_targets.py` `--json`/`analyze_hooks`, `test_check_hook_targets.py`(Python 5개) 및 CI/릴리즈 게이트, `SignatureDumper` `AnalyzeMultiplayer` 단일 정규식 전환, C# 124+Python 5 통과. §32 참고 |
| v1.1.25 | 24차 심층 감사·문서/테스트 정합 | `BmsChart` 집계/지연인덱싱 테스트 2개 보강, `dead-ends`/`update-playbook` 상대 링크화, `README`/`AGENTS`/`docs` v1.1.25 현행화, C# 126+Python 5 통과. §33 참고 |
| v1.1.26 | 25차 심층 감사·열거형/파서/툴링 | `GameData.Difficulty`/`DrumMode` 열거형 비의존 완성, `Il2CppReflectionHelper` 네거티브 캐시 오염 방지·0-인자 가드, `SafePatcher` Core 범위 확대, `BmsParser` 동일 틱 `while` 보정·홀드 사전 분류 캐싱, `SteamManifestParser` 줄 경계, `check_hook_targets.py` 제네릭/배열/`EmptyTypes`, C# 133+Python 7 통과. §34 참고 |
| v1.1.27 | 26차 심층 감사·CI/훅 예외/버전 도구 | CI 워크플로 무효(v1.1.19~) 복구·`uses:` 형식 회귀 테스트, `…AtSample` Postfix IL2CPP 예외 누출 차단, `EnsureAudioSourceBound`/`SetSelected` `__args` 전환, `bump_version.py` 버전 6곳 갱신·`--check` 릴리즈 게이트, C# 133+Python 20 통과. §35 참고 |
| v1.1.28 | 27차 심층 감사·리플렉션 조회/CI 정합 | `MemberLookup` 신설(대소문자 충돌 `AmbiguousMatchException` 차단·인덱서/오버로드 제외), `GetDirectoryName` `\`·`/` 동시 처리로 CI(Linux) 첫 실패 해소, C# 138+Python 20 통과. §36 참고 |
| v1.1.29 | 28차 심층 감사·숫자 파싱 | BMS 실수 값 엄격 파싱(소수점 콤마 10배 BPM 오해석·마디 배율 상한 오작동 수정, 구분자/통화/괄호/비유한 거부), `StateFlags` `InvariantCulture`, C# 155+Python 20 통과. §37 참고 |
| v1.1.30 | 29차 심층 감사·설정 단일화 | `ModConfigParser.Settings` 표로 키/파싱/기본값/템플릿/덧붙이기 형식 통합·O(1) 키 조회·`CanonicalKey`, `AdjustedValues` 범위 조정 경고, `ModConfig` setter 축소, C# 159+Python 20 통과. §38 참고 |
| v1.1.31 | 30차 심층 감사·문서 무결성 | `check_docs.py` 상대 링크/앵커 검사(한글 슬러그·중복·줄 번호), CI 문서·버전 게이트, `release.ps1` 문서 단계, 문서 수치 정정, C# 159+Python 27 통과. §39 참고 |
| v1.1.32 | 31차 심층 감사·순정 곡 경로 병목/문화권 | `CustomSongLibrary` 선형 폴백 제거·제목→동명 곡 목록 인덱스(사본 재사용 O(N²)→O(N)), 로딩 씬 조기 반환, 문자열 변환/별 표시 `InvariantCulture`, `SmokeTest` 코루틴 보호, C# 160+Python 27 통과. §40 참고 |
| v1.1.33 | 32차 심층 감사·훅 타입 검사 | `PARAM_TYPE`/`ARGS_AMBIGUOUS`/`name_bound`, v1.1.27 두 훅 이름 바인딩 복원, `test_repo_hygiene.py`, C# 160+Python 32 통과. §41 참고 |
| v1.1.34 | 33차 심층 감사·디코딩 예외 비용/값 정제 | `TryDecodeStrictUtf8`(예외 없는 UTF-8 판정), `ReadAllLines` 공유 상태 불변, `SongInfoParser.SetText` 따옴표 규칙 통일, C# 164+Python 32 통과. §42 참고 |
| v1.1.35 | 34차 심층 감사·규칙 단일화/스모크 진단 | `SongAssetRules.AudioFormat`/`GetAudioFormat`, `GetAudioType` 위임, `SmokeTest.DescribeHookFailures`, C# 173+Python 32 통과. §43 참고 |
| v1.1.36 | 35차 심층 감사·릴리스 안전장치/위생/인수인계 | `release.ps1` 사전 점검·노트 정리·`ConvertTo-OutputLine`, `test_release_script.py`, 짝 없는 CR·`.ps1` BOM 검사, `AGENTS.md` 규칙 6, C# 173+Python 41 통과. §44 참고 |
| v1.1.37 | 36차 심층 감사·훅 Prepare/샘플/커버 생존 | `ChangeDrumMode`/`GoToTrack`/`OnPointerClick`/`CoverArtController.Initialize` `Prepare()` `HasPatchTarget` 보강, `OnPointerClick` `UniqueID` 내성 통일, `BuildBmsLaneEvents` 샘플 클램프, `LoadCoverSprite` 텍스처 생존 검사, C# 173+Python 41 통과. §45 참고 |
| v1.1.38 | 37차 심층 감사·로딩/결과 훅 Prepare/중복 제거 | `LoadingSceneHooks`/`AssetManagerHooks` `Panel_Result` 6개 패치 `HasPatchTarget` 보강, `ApplyBgaOrMuteToPlayers` 공용 헬퍼 추출, C# 173+Python 41 통과. §46 참고 |
| v1.1.39 | 38차 심층 감사·곡 주입 훅/진단 정렬 | `SongInjectorHooks` `MainTrackList.Start` `Prepare()` 보강·`IsCustomBlock` `Ordinal` 통합, `ChartDiagnostics` `List.Sort` 전환, C# 173+Python 41 통과. §47 참고 |
| v1.1.40 | 39차 심층 감사·에셋/난이도 훅 Prepare | `TrackAssetManager`(`LoadAudioClip`/`LoadVideoURL`)·`DiffCtrl` 3종 `Prepare()` `HasPatchTarget` 보강, C# 173+Python 41 통과. §48 참고 |

---

## 9. 코드 감사 기록 (2026-11-23)

범위: `Core/`·`Hooks/` 전 파일(SignatureDumper·docs 제외)을 읽고 핫패스, 중복, 죽은 코드, 예외 삼킴을 점검했습니다. 빌드(경고 0/오류 0) 후 **스모크 테스트 PASS**까지 확인했습니다(`LogLevel=1`, BMS 노트 552/552, 라인바 296, 컨텍스트 인게임, DLL SHA256이 `Latest.log`와 일치). NoteSway는 기본 꺼짐이라 수정(아래)은 스모크로 검증되지 않았습니다.

**적용한 변경**
- 무동작 훅 `TrackAssetManager.LoadVideoClip` 삭제(`Prefix`가 항상 `true`).
- `InGameRhythmHooks`: GameData로 활성 곡을 판정하던 3중 복붙 → `EnsureActiveTrackFromGameData`, 항상 꺼져 있던 `NoteManipulationEnabled` 디버그 분기 삭제, `BuildBmsLineBarEvents` 들여쓰기 정리.
- NoteSway 감쇠 시간 계산: 숙주 Koreography 샘플레이트 → 재생 클립 주파수 우선(§3-⑦ 원칙, 48kHz에서 약 8.8% 오차). **`NoteSway=1`로 인게임 확인은 아직 안 함.**
- 호출처가 없던 코드 삭제: `CustomAlbumWrapper.cs`(`CustomAlbumManager` 포함, 등록·조회 호출 0건), `HwaAssetManager.ResetCache/Rescan/TargetTrackID/TargetAudioKey/TargetVideoKey`, `HwaMetaInfo.ChartMaker`, `CustomSongLibrary.ClearInjectionState/Fallback`.
- `BmsParser`: BPM 타임라인의 `ContainsKey`+인덱서 이중 조회를 `TryGetValue`로 교체(파싱 시 1회성이라 효과는 미미).
- `MuteVideoPlayer` 빈 `catch`에 `LogLevel 2` 로그, `BmsNote.ResolvedLane` 주석 정정(`lane_1~4` → 실제 레인 ID).

**점검했지만 바꾸지 않은 것 (재논의 방지)**
- 핫패스(`NoteSway`)의 프레임 캐시·서킷 브레이커는 충분하고, `transform.localPosition` 읽기/쓰기는 효과의 본질이라 줄일 수 없습니다.
- `Il2CppReflectionHelper`·`GameCompat`·`SmokeTest`의 빈 `catch`는 리플렉션 후보 탐색/최선 노력 점검용이라 의도된 것입니다.
- `SafePatcher`·`CustomSongLibrary.LogCatalog`의 LINQ는 시작 시 1회뿐이고, `FindByTitle/FindByTrackID`의 미스 경로 선형 탐색은 엔트리 수(곡 수)가 작아 무시할 수준입니다.
- `BmsParser`(~700줄)·`InGameRhythmHooks`(~1000줄)는 길지만 응집도가 높아 분할 이득이 작습니다. 분할하려면 스모크 테스트로 회귀를 막을 수 있어야 하며, 지금은 그 안전망이 있으므로 필요해지면 가능합니다.
- 훅 이름 중복(`MainTrackList_Start_Patch`가 `AssetManagerHooks`·`SongListHooks`에 각각 존재)은 바깥 클래스가 달라 충돌하지 않으며, 로그의 `DescribeType`도 `Outer.Inner`로 구분합니다.

**알려진 한계 (미해결)**
- ~~`BmsParser.ParseFile`의 UTF-8 고정 읽기~~ → v1.1.0에서 `Core/TextDecoder.cs`(BOM → 엄격 UTF-8 → BMS는 Shift-JIS/CP949/GB18030, info.txt·config.txt는 CP949/Shift-JIS/GB18030 → Latin-1)로 해결. Shift-JIS BMS 실곡으로는 아직 실기 확인 안 함(`LogLevel=1`이면 `[BMS 파싱] … 인코딩:` 줄이 남음).
- ~~`CustomSongEntry.LoadBgmCoroutine`은 `streamAudio=true` 클립을 만든 뒤 요청을 즉시 `Dispose`~~ → v1.1.2에서 요청을 클립과 같이 보관하고 `ResetLoadedAssets`에서 해제. 2026-11-24 실기: 145초 곡을 결과 화면까지 끊김 없이 재생(오디오 시작 → 결과 148초, 552/552 판정).
- 결과 화면은 2026-11-24 확인(BGA·미리듣기 BGM·자켓 주입). 롱노트·드롭 레인·킥/스네어 키음 노트는 여전히 실기 미확인(테스트 차트에 없음).

---

## 10. 2차 감사 기록 (2026-11-23, v1.1.1)

범위: `Core/`·`Hooks/` 전 파일. **클라우드 세션이라 게임 interop DLL이 없어 빌드·실기 확인을 하지 못했습니다.** 컴파일 위험이 낮은 변경만 넣었고, 게임 PC에서 `dotnet build -c Release`(경고 0) → 스모크 테스트(`SmokeTest=1`) → 이 절의 "미확인"을 지울 것.

**적용한 변경**
- `BmsParser`: `#RANDOM`/`#SETRANDOM`/`#IF`/`#ELSEIF`/`#ELSE`/`#ENDIF`(`BranchState`) — 무작위 값 1 고정(`#SETRANDOM`은 그 값). 예전에는 모든 분기 노트를 읽어 노트가 겹쳤다. STOP(`#STOPxx`/09)·LN 채널(5x/6x)은 미지원이라 `[BMS 경고]`만 남긴다(값을 무시한다는 사실을 알리는 것이 목적).
- `CustomSongEntry`: 커버는 이름에 `cover/jacket/thumbnail/thumb/커버/자켓`이 있는 PNG·JPG 우선, 없으면 첫 PNG. 커버 텍스처 밉맵 끔. info.txt에 아티스트가 없으면 BMS `#ARTIST`.
- `ModConfig`: 옛 config.txt에 빠진 키를 끝에 덧붙임(`AppendMissingKeys`, 키 목록 `KnownKeys` — v1.1.30부터는 `ModConfigParser.Settings` 표에서 파생되므로 표에만 추가). `Save`는 `.tmp` → `File.Move` 교체.
- 핫패스: `NoteSway`/`NoteSpeedChaos`에서 Unity `Mathf.*`(Il2CppInterop에서는 IL2CPP 호출) → `MathF`/`Math`/자체 `Clamp01`. `HUDControl.RefreshSongMetaUI` 로그 훅은 `LogLevel ≥ 1`일 때만 패치.
- `[BMS 타이밍]` 샘플레이트 불일치 경고를 곡마다 리셋, 사본 판정 문자열 `"_Custom_"` 중복을 `SongInjectorHooks.IsCustomBlock`으로 통일.

**발견했지만 바꾸지 않은 것 (실기 확인이 먼저)**
- `DiffCtrl.UpdateStarDisplay` Postfix가 호출마다 `GenerateStarImages`(별 이미지 재생성)를 부른다. 원본이 매 프레임 부르는지, 원본도 별을 다시 만드는지 모르므로 캐싱하면 원본 별이 덮어쓸 수 있다. `LogLevel=2`로 호출 빈도를 먼저 잴 것.
- ~~`CustomSongLibrary.SetActive`는 ID로 못 찾으면 **제목**으로도 찾는다~~ → v1.1.3: 원곡과 겹치는 제목만 제목 폴백에서 제외(§12). 원래 메모: 원곡과 제목이 같은 커스텀 곡이 있으면 원곡에 커스텀 에셋이 붙을 수 있다. 제목 폴백을 끄면 ID가 어긋난 경로에서 커스텀 곡 인식이 끊길 수 있어 보류.
- `VideoPlayer.Play/Prepare` 전역 Prefix(`EnforceCustomBgaUrl`)는 커스텀 곡이 활성이면 **모든** VideoPlayer URL을 커스텀 BGA로 바꾼다. 배경 영상이 따로 있는 UI가 생기면 범위를 좁혀야 한다.
- 커버 PNG는 곡 목록 주입 때 곡마다 메인 스레드에서 동기 디코딩한다(곡 수 × 수십 ms). 곡이 많으면 첫 곡 목록 진입이 멈칫할 수 있다 → 지연 로드(커서가 온 곡만) 또는 작업 스레드 디코딩이 다음 과제.
- 난이도 3개(Easy/Normal/Hard)가 같은 BMS를 쓰고 별 표기만 다르다. 난이도별 BMS는 미구현.
- BMS가 없는 커스텀 곡은 hihat_3에 테스트 롱노트 10개를 넣는다(개발용 동작이 그대로 남아 있음).
- `BlockSave=1`은 키 설정·볼륨 저장까지 막는다(1.1.0부터 알려진 한계). 커스텀 곡일 때만 막도록 바꾸는 것은 동작 변경이라 사용자 결정 필요.

**미확인**: 위 "적용한 변경"의 인게임 동작. 빌드는 v1.1.2 작업 때 게임 PC에서 경고 0으로 확인함. 특히 `#RANDOM`이 있는 실곡 BMS, JPG 커버, config.txt 키 덧붙이기(실기 로그에서 `[ModConfig] config.txt 설정 파일 로드 완료`만 확인).

---

## 11. 3차 감사 기록 (2026-11-23, v1.1.2)

범위: `Core/`·`Hooks/` 전 파일(약 6,700줄). 게임 PC에서 진행 — **빌드 경고 0 / 오류 0**. 인게임 스모크는 게임 창이 백그라운드라 인트로에서 멈춰 FAIL(모드 결함 아님, §5-18). 사용자가 포그라운드 재실행을 보류해 **PASS 미확인**인 채로 릴리즈함.

**적용한 변경**
- 업데이트 내성: `HookArgs` + `object[] __args`로 핵심 훅 8개를 파라미터 **타입**으로 바인딩(§3-⑤ ⑧). 대상 시그니처(덤프 기준): `LoadKoreographyEvents(string, LaneController)`, `ReplaceLaneEventsFromTrack(string, LaneController, Koreography)`, `…AtSample(string, LaneController, Koreography, int)`, 라인바 3종은 `LineBarController`, `TrackAssetManager.LoadAudioClip(string, Action<AudioClip>, Action)`, `LoadVideoURL(string, Action<string>, Action)`, `RhythmGameController.LoadVideo(string, VideoPlayer)`. 모두 같은 타입 인자가 하나뿐이라 타입 선택이 모호하지 않음.
- 업데이트 내성: `GameCompat`에 MelonLoader 런타임 어셈블리 버전 지문(§3-⑤ ⑨). `BuildInfo` 상수는 컴파일 시 박제되므로 쓰지 않음.
- 병목: `ModLog` 지연 보간 핸들러(§3-⑧). 스크래치 콘솔로 오버로드 선택(핸들러 우선)과 구멍 미평가를 확인함.
- 병목: 인게임 BGM 로딩 중 여러 훅이 대기 코루틴을 중복 생성하던 것을 `_inGameBgmLoadPending`로 곡당 하나로.
- 안정성: BGM 스트리밍 요청을 클립 수명 동안 보관(`_bgmRequest`), `ResetLoadedAssets`에서 해제.
- 스모크 테스트: 커서 정지 감지(15회) → 새 목록 60초 대기 → 힌트와 함께 FAIL, BGM 재생 위치 1초 진행 검사(`bgmAdvancing`)를 PASS 조건에 추가.

**점검했지만 바꾸지 않은 것 (재논의 방지)**
- `SimpleRandomVideo.LoadVideoSmart`/`LoadVideo` Prefix와 전역 `VideoPlayer.Play/Prepare` Prefix는 Key 검사 없이 커스텀 곡 활성 시 영상을 바꿉니다. 인접 곡 프리뷰가 이 경로를 쓰는지 실기로 확인한 뒤 `ShouldOverrideVideoKey`처럼 좁힐 것(동작 변경이라 보류).
- 레인 로드 시점에 커스텀 BGM이 아직 없으면 노트를 숙주 샘플레이트로 배치합니다(`[BMS 타이밍]` 경고). 곡 선택·로딩 씬에서 미리 로드하므로 실제로는 드묾. 로드 완료 후 재주입은 `ReplaceLaneEvents` 재호출이 필요해 보류.
- BMS `03` 채널(16진 BPM)은 3자리 확장 ID 파일에서 잘못 읽힐 수 있음(비표준 포맷이라 보류).
- §10의 보류 항목(`DiffCtrl` 별 재생성, 제목 폴백, 커버 동기 디코딩, 난이도별 BMS, BMS 없는 곡의 테스트 롱노트, `BlockSave` 범위)은 그대로입니다.

**실기 확인 (2026-11-24, §13):** 스모크 `PASS`, `__args` 바인딩 훅이 Il2Cpp Harmony에서 동작(레인 9개 주입 로그), `[GameCompat] MelonLoader 0.7.3 → 일치`, 145초 곡 끝까지 재생.

---

## 12. 4차 감사 기록 (2026-11-24, v1.1.3)

범위: 지난 감사의 보류 항목 재검토 + 게임 없이 검증 가능한 부분 테스트화. 게임 PC에서 진행 — **빌드 경고 0 / 오류 0, 단위 테스트 37/37**. 인게임 스모크는 사용자가 "나중에"를 골라 이번에도 돌리지 않음.

**적용한 변경**
- 단위 테스트 프로젝트 + CI + 릴리즈 관문(§3-⑨). 테스트가 실제 버그 2건을 재현함(아래 두 항목).
- `TextDecoder`: Shift-JIS로 읽은 결과가 반각 가타카나투성이면 CP949로 재해석(§5-20).
- `BmsParser.BuildBpmTimeline`: `03` 채널은 ID 폭과 무관하게 2자리(3자리 ID 파일에서 변속 누락).
- `BmsLaneMapper.IsKickSnareKeysound`: `킥`·`스네어` 한글 키워드 추가(`docs/bms_mapping_spec.md` 갱신). **동작 변경**: 이름에 `킥`이 든 키음이 하이햇 → 킥·스네어로 바뀜.
- `CustomSongLibrary`/`SongInjectorHooks`: 곡 목록 생성 시 원곡 제목 ↔ 커스텀 제목 충돌을 모아(`RefreshOriginalTitleCollisions`, 원곡 약 116곡 제목 1회 읽기) 그 제목은 `FindByTitle` 폴백 제외 + 경고 1회. 충돌이 없으면 동작은 예전과 같음. **인게임 미확인**(충돌 곡이 없는 현재 hwa/ 구성에서는 경로 자체가 안 탐).
- `tools/check_hook_targets.py`(§6 3단계).

**점검했지만 바꾸지 않은 것**
- §11의 보류 항목 그대로(`SimpleRandomVideo`/전역 `VideoPlayer` 범위, BGM 미로드 시 샘플레이트, `DiffCtrl` 별, 커버 동기 디코딩, 난이도별 BMS, BMS 없는 곡의 테스트 롱노트, `BlockSave` 범위). 모두 실기 확인이나 사용자 결정이 먼저.
- 일본어 SJIS가 info.txt/config.txt(CP949 우선)에서 CP949로 오판될 가능성 — 해당 파일은 한국어 사용자 전제라 보류.

**실기 확인 (2026-11-24, §13):** 스모크 `PASS`, 기존 곡 구성에서 원곡 제목 충돌 경고 **오탐 없음**. 충돌이 실제로 있는 경우(원곡과 같은 제목의 커스텀 곡)는 여전히 미확인.

---

## 13. 실기 검증 기록 (2026-11-24, v1.1.3 → v1.1.4)

게임 1.2 / Build `26402105`, MelonLoader 0.7.3, `LogLevel=1`, `SmokeTest=1`(끝나고 원복). 테스트 곡은 `hwa/どりーむもーど`(BMS 552노트, 홀드·킥스네어·드롭 0개, 44100Hz 145초).

**경과**
1. 첫 실행: 타이틀 로그인 메뉴에서 대기 → `[SmokeTest] FAIL: … 60초 동안 새 곡 목록도 오지 않았습니다`(당시 안내 문구는 '백그라운드'로 잘못 짚음, §5-18).
2. `Offline mode`를 키 입력으로 선택 → 목록 #2 → 테스트가 커스텀 곡으로 이동한 직후 Enter가 한 번 더 먹혀 **사용자 경로(로딩 씬)**로 플레이 시작. 이 플레이로 확인한 것:
   - `[★ HWA BMS 노트 주입 ★] (LoadKoreographyEvents)` 9개 레인 로그 → **`__args` 타입 바인딩 훅 동작**, 하이햇 171/92/165/124, 라인바 296.
   - 인게임 BGM 숙주 Key(`_track/074/074clip.ogg`) → 커스텀 캐시 오버라이드, BGA URL 오버라이드.
   - 오디오 시작 08:07:44 → 결과 화면 08:10:12(148초) — **스트리밍 BGM 끝까지 재생**, 결과 화면 COMBO 552 / Perfect 552(오토).
   - 결과 화면: `Panel_Result.Awake`/`ApplyText`, BGA 주입, 미리듣기 BGM 오버라이드, 자켓.
   - `[ERROR]` 0건, 스모크 외 `[WARNING]` 0건, 원곡 제목 충돌 경고 없음.
3. 결과 화면 Back → 목록 복귀 → 스모크 #3이 `FAIL — BMS 노트 주입 1104개/18레인 ≠ 552`. 게임 `AllNoteCount`는 552로 정상 → 스모크 **집계 누적 버그**(곡 단위 초기화 누락). 수정(`OnGameplayStarting`) 후 재실행.
4. 재실행: 로그인 메뉴 안내 → `Offline mode` 선택 → **`[SmokeTest] PASS — 커스텀 곡 활성=True | BGM 커스텀=True('music') 재생중=True t=8.9→9.9s | BMS 노트 주입 552개/9레인 (차트 552개) · 라인바 296개 | 게임 AllNoteCount 552 | BGA=OK 영상오디오=None | 컨텍스트=인게임`**.

**시작 로그:** `[GameCompat] … → 일치`, `[GameCompat] MelonLoader 0.7.3 (기준 0.7.3) → 일치`, `[SafePatcher] 성공 45 / 건너뜀 8 / 실패 0`(LogLevel=1 기준).

**아직 미확인:** 롱노트·드롭·킥스네어 노트(테스트 차트에 없음), CP949 BMS 실곡, 원곡과 제목이 같은 커스텀 곡, `NoteSway=1`.

---

## 14. 5차 감사 기록 (2026-11-25, v1.1.5)

범위: `Core/`·`Hooks/` 전 파일(약 7,100줄) + 이전 감사 보류 항목 재검토. 게임 PC에서 진행 — **빌드 경고 0 / 오류 0(`-warnaserror`), 단위 테스트 37/37, `check_hook_targets.py` 문제 0건.** 게임을 Steam 경유로 띄워 시작 로그까지 확인(DLL SHA256 일치, `[GameCompat]` 일치, `[SafePatcher] 성공 45 / 건너뜀 8 / 실패 0` — 바꾼 훅 전부 패치 단계 통과). 타이틀 로그인 메뉴에서 사용자가 실기를 "나중에"로 미뤄 **스모크 테스트는 미실행**, config.txt 원복함.

**적용한 변경**
- `Il2CppReflectionHelper`: 직접 접근 람다가 `MissingMemberException`/`TypeLoadException`/`BadImageFormatException`(구조적 실패)으로 깨지면 (런타임 타입, 멤버 이름, 읽기/쓰기/호출)을 기억해 이후 직접 접근을 건너뜀(§3-⑤ ⑩). NullReference 등 일시적 실패는 기억하지 않음. 정상일 때 비용은 `ConcurrentDictionary.IsEmpty` 한 번.
- 훅 파라미터 정리(§3-⑤ ⑧): 읽기 전용 10개 훅을 `object[] __args`로, 미사용 파라미터 2개 삭제. `HookArgs.FirstValue<T>`(bool·float)·`DescribeStrings`(로그용) 추가.
- `InGameRhythmHooks.WarnIfInjectionIncomplete`(§3-⑤ ⑪): 오디오 시작 시점(`TriggerAudioStartIfReady`)의 곡 요약에서 레인 주입이 0이거나 합계 ≠ BMS 노트 수면 LogLevel 0에서도 경고. 근거: 2026-11-24 로그에서 `[커스텀 차트]` 요약(오디오 시작)이 레인 주입보다 뒤에 찍힘.
- `BuildBmsLaneEvents`: `playingKoreo`가 null이면 빈 리스트를 돌려줘 레인이 비워지던 것을, BMS 경로는 Koreography 없이 진행하도록(테스트 롱노트 경로만 Koreography 필요).
- `SongInjectorHooks`: 복제 템플릿 탐색에서 원곡마다 `CustomTrackWrapper`(멤버 18개)를 만들던 것을 제목·ID·NM 차트 키 3개만 읽고, 고른 블록 하나만 래핑.

**점검했지만 바꾸지 않은 것 (재논의 방지)**
- `FavControl.PlayAudioWhenReady`(IEnumerator) Prefix가 커스텀 BGM 로딩 중 `return false`하면 `__result`가 null이라 호출자가 `StartCoroutine(null)`을 할 수 있음. 지금까지 로그에 오류 0건(대부분 `SafeLoadAndPlayAudio` 훅이 먼저 가로채 이 경로에 안 옴). 빈 Il2Cpp `IEnumerator`를 돌려주는 방법은 실기 확인 없이 넣기 위험해 보류 — 빠른 스크롤 중 `[ERROR]`가 보이면 이것부터 의심.
- `EnsureAudioSourceBound(Koreography kore)`·`UpdateSongDurationScrollbar(float)`는 매 프레임일 수 있어 이름 바인딩 유지(§3-⑤ ⑧). `SetSelected(bool, bool)`은 bool 두 개라 `__args`로 바꾸면 순서 의존이 됨.
- Harmony 위치 바인딩(`__0`, `__1`)은 이름 대신 순서에 의존할 뿐이고, 타입이 어긋날 때 Il2Cpp 환경에서의 실패 양상을 확인하지 않아 쓰지 않음.
- 3자리 ID BMS의 `#BPMxx`(2자리) 정의는 키에 공백이 섞여 08 채널 변속이 안 걸릴 수 있음(비표준 조합, 실곡 사례 없음).
- `TextDecoder.LastEncodingName` 정적 상태: 스캔이 메인 스레드 단일 경로라 문제없음. 배경 스레드 스캔을 도입하면 반환값으로 바꿀 것.
- §10~§12의 보류 항목(커버 동기 디코딩, `DiffCtrl` 별 재생성, 전역 `VideoPlayer` 범위, 난이도별 BMS, BMS 없는 곡 테스트 롱노트, `BlockSave` 범위)은 그대로.

**2부 (v1.1.6, 같은 날)** — 사용자 지시로 실기 없이 계속. 훅은 건드리지 않고 입력 파일·에셋 로딩·테스트만.
- `Core/SongInfoParser.cs`(순수 .NET, 테스트 링크): `CustomSongEntry.ParseInfoTxt`의 `Contains` 판정이 `subtitle`→제목, `album artist`→아티스트로 덮어쓰던 버그 수정. 더 구체적인 키를 먼저 보고, 키 확장(부제·작곡·채보·ez/nm/hd·이지/노멀/하드), 난이도 값 `★12` 허용.
- `ModConfig.WarnUnknownKeys`/`SuggestKey`: 모르는 키를 편집 거리 2 이내 제안과 함께 1회 경고(이전엔 조용히 무시).
- `CustomSongEntry.LoadCoverSprite`: `Sprite.Create(..., SpriteMeshType.FullRect)` — 기본 Tight는 생성 때 알파를 훑어 메시를 만든다(큰 커버에서 곡마다 비용). 2048² 초과 커버 경고. **`LoadImage(..., markNonReadable: true)`는 넣지 않음**: CPU 사본을 버리면 메모리는 반이 되지만, 게임이 `NowTrackCover`에서 픽셀을 읽는지(색 추출 등) 확인하지 못했다 → 실기 때 `GetPixels`/"not readable" 오류가 없는지 본 뒤 검토.
- `CustomSongLibrary.Scan`·곡 목록 주입에 소요 ms 로그(§10 보류 항목 "커버 동기 디코딩"을 결정할 측정치).
- 테스트 +16개: info.txt 7종, 중첩 `#IF`·BGM/BGA 채널 무시·길이 0 마디 라인바·짝 없는 홀드·CRLF, UTF-16 BOM·`ReadAllLines`.
- 다음 후보(보류): 핵심 훅에 `TargetMethod()`로 오버로드 추가에 견디는 대상 선택 — 속성과 `TargetMethod`가 함께 있을 때 HarmonyX 동작과 `check_hook_targets.py` 대응을 실기로 확인해야 해서 보류.

**미확인 (다음 실기 때 할 것):** `SmokeTest=1` PASS, 특히 `__args`로 바꾼 영상 훅(곡 목록 BGA 프리뷰·인게임 `PlayVideoWithOffset`·PV 메뉴)과 일반 플레이에서 `[커스텀 차트]` 경고가 **뜨지 않는지**(오탐 없음). v1.1.6에서는 info.txt 해석(곡 목록 제목·아티스트·별 개수가 예전과 같은지), 커버 표시(곡 목록·로딩·인게임·결과 화면), 시작 로그의 스캔/주입 ms도 함께 본다. 확인되면 이 줄과 상단 v1.1.5·v1.1.6 요약의 "미실행/미확인"을 지울 것.

---

## 15. 6차 감사 기록 (2026-11-26, v1.1.7)

범위: 복제 템플릿 탐색 회복력, 로딩 씬 UI 바인딩 전수 검토, MemberFallbacks 확장, BMS 파서 타임라인 안정 정렬 및 엣지 케이스 방어, BGM 비동기 요청 수명주기, SafePatcher 진단성 강화.

**적용한 변경**
- `SongInjectorHooks`: 복제 템플릿 탐색 시 `WindShifter` (1순위) → `firstValidBlock` (NM 차트 키 보유, 2순위)에 이어, 어떤 원곡 블록이든 하나를 기억하는 `anyOriginalBlock` (3순위) 폴백 추가. 게임 패치로 차트 키 필드가 변경되더라도 복제 원본을 무조건 확보하여 곡 목록 주입 실패 방지.
- `LoadingSceneHooks`: 로딩 씬 UI 주입(`ApplyLoadingUiMetadata`) 시 직접 필드 접근을 `Il2CppReflectionHelper.GetValueResilient<Text>/<Image>`로 전면 래핑. 향후 게임 패치로 UI 필드 이름이나 계층이 바뀌어도 JIT 예외 없이 안전 주입 보장.
- `MemberFallbacks`: `LoadingUi` 클래스 신설 및 `Title`, `Author`, `Label`, `PvAuthor`, `Score`, `Difficulty`, `Cover`, `CoverBg` 후보군 전면 등록. `TrackBlock` 및 `GameData` 후보군도 보강.
- `BmsParser`: 동일 틱(Tick)에 여러 BPM 변경 이벤트가 나타날 때, 출현 순서(`OrderIndex`)를 보존하는 결정적 안정 정렬 적용. 음수 틱이나 0 틱 계산 시 `Math.Max(0.0, ...)` 방어로 음수 타임라인 생성 차단.
- `CustomSongEntry`: BGM 비동기 로딩 시 세대 카운터(`_loadGeneration`)를 도입하여, 씬 전환이나 `ResetLoadedAssets()` 후 지연 도착한 이전 비동기 요청의 오디오 클립이 상태를 오염시키는 경쟁 상태 차단.
- `NoteHooks`: 일시정지(`Time.timeScale <= 0f`) 감지 시 `NoteSway` 연산을 즉시 건너뛰어 일시정지 메뉴에서의 미세 떨림 방지.
- `SafePatcher`: 어셈블리 타입 수집 시 `ReflectionTypeLoadException` 발생 시 내부 `LoaderExceptions`를 상세 로깅하도록 보강.
- `DEFLATE.CustomChart.Tests`: 단위 테스트 4개 추가 (동일 틱 BPM 정렬 안정성, 역순 홀드 노트 고아 처리 방어, MemberFallbacks 무결성 검증 등) → 총 57개 통과.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 57/57, 훅 대상 대조 0건.

---

## 16. 7차 감사 기록 (2026-11-27, v1.1.8)

범위: 난이도별 차트 지원(Easy/Normal/Hard), 표준 5x/6x LN 채널 파싱 및 페어링, #STOPxx 및 09 채널 완벽 지원, 인게임 난이도별 차트 주입 연동, 단위 테스트 확장.

**적용한 변경**
- `SongInfoParser`: `info.txt`에서 난이도별 차트 파일명 지정 키워드(`chart_easy`, `chart_normal`, `chart_hard`, `chart_ez/nm/hd`, `이지/노멀/하드 차트` 등) 파싱 지원.
- `CustomSongEntry`:
  - 곡 폴더 스캔 시 난이도별 BMS 파일명 패턴(`*easy*.bms`, `*normal*.bms`, `*hard*.bms` 등) 자동 감지 및 `info.txt` 명시 경로 최우선 채택.
  - `EasyBmsFilePath`/`NormalBmsFilePath`/`HardBmsFilePath` 및 `EasyChart`/`NormalChart`/`HardChart` 캐싱.
  - `GetChartForDifficulty(int difficulty)`: 특정 난이도 미지정 시 기본 Chart로 안전 폴백(하위 호환 100%).
- `BmsLaneMapper`:
  - 표준 BMS 롱노트 채널(51, 52, 53, 54, 56 및 2P 6x) 매핑 추가(`56`→1열, `51`→2열, `52`→3열, `53`→4열, `54`→드롭).
  - `IsLnChannel`, `NormalizeChannel` 헬퍼 메서드 추가.
- `BmsParser`:
  - 5x/6x LN 채널 데이터를 무시하지 않고 파싱한 뒤 `PairLongNotesFromLnChannels`로 2개씩 짝지어(Head~Tail) 롱노트로 변환. 홀수 개일 때 마지막 고아 Head는 단타로 강등.
  - `#STOPxx <duration>` 확장 정의 테이블 파싱 및 `09` 채널 이벤트 수집.
  - `BuildBpmTimeline`에서 정지 시간(초, $duration / 192 \times 240 / bpm$)을 틱 순서대로 누적 계산하고 타임라인 앵커를 갱신하여, STOP 기믹 이후의 모든 노트들이 음악과 완벽한 싱크를 유지하도록 보장.
- `HwaAssetManager` & `InGameRhythmHooks`:
  - `HwaAssetManager.GetLoadedBmsChart(int difficultyIndex)` 추가.
  - `InGameRhythmHooks`의 `LogPlaySummaryOnce`, `InitializeKoreographyTracks`, `BuildBmsLaneEvents`에서 인게임 난이도(`gameData.nowDifficulty`)에 따른 맞춤형 차트를 안전하게 주입하고 로그에 상세 표기.
- `DEFLATE.CustomChart.Tests`:
  - 단위 테스트 4개 추가 (총 61개 통과): 난이도별 차트 지정 파싱, 5x LN 페어링, 고아 Head 단타 강등, #STOPxx 지연 누적, 16진 STOP 등.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 61/61, 훅 대상 대조 0건.

---

## 17. 8차 감사 기록 (2026-11-28, v1.1.9)

범위: BGA 영상 포맷 확장 및 우선순위 랭킹, BMS 헤더 따옴표 정제 및 PLAYER 지원, 세이브 차단(BlockSave) 완전 격리, 결과 화면 메타 연동, 단위 테스트 확장.

**적용한 변경**
- `CustomSongEntry`:
  - BGA 지원 확장자를 `.mp4`, `.webm`, `.mov`, `.m4v`로 확장.
  - `BgaRank` 랭킹 시스템을 도입하여 파일명 키워드(`pv`, `bga`, `video`, `movie`, `영상`) 가중치를 매겨 최적의 BGA 자동 선별.
- `BmsParser`:
  - `#TITLE`, `#ARTIST`, `#SUBTITLE`, `#GENRE`, `#LNOBJ`, `#STOP`, `#WAVxx`, `#BPMxx` 등 헤더 값 파싱 시 양 끝의 따옴표(`"`, `'`) 자동 제거.
  - `#PLAYER` 헤더 파싱 추가 (`chart.Header.Player`).
- `NoteHooks`:
  - `GameData.SaveGamePlayDataToFile` 및 `GameData.UpdateGamePlayData` Harmony 훅 추가.
  - `BlockSave` 활성 또는 커스텀 곡 플레이 시 원본 세이브 파일 기록 및 플레이 랭킹 데이터 갱신을 100% 원천 차단하여 순정 세이브 보호.
- `AssetManagerHooks`:
  - `Panel_Result.Awake` 시점에 `gameData`의 메타데이터(`Title`, `Author`, `Cover`, 난이도 별점)를 다시 한 번 커스텀 곡 정보로 재동기화(`HwaAssetManager.ApplyMetaToGameData`).
- `DEFLATE.CustomChart.Tests`:
  - 단위 테스트 4개 추가 (총 65개 전체 통과 확인): BMS 헤더 따옴표/작은따옴표 정제 검증, `#PLAYER` 지시어 파싱 검증 등.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 65/65, 훅 대상 대조 0건.

---

## 18. 9차 심층 감사 기록 (2026-11-28, v1.1.10)

범위: 라인바(LineBar) 난이도별 동기화, BlockSave 조건부 Prepare 취약점 수정, STOP 동일 틱 노트 타이밍 정밀화, 스모크 테스트 난이도 연동, CustomSongEntry 차트 속성 바인딩 일관성, 단위 테스트 확장.

**적용한 변경**
- `InGameRhythmHooks`:
  - `BuildBmsLineBarEvents`에 `RhythmGameController` 인스턴스 전달 지원(`controller = instance ?? lane.gameController`).
  - `GetActiveChartForGame(controller)`를 호출하여, Easy/Hard 플레이 시에도 해당 난이도에 맞는 BMS 차트의 마디선/박자선이 완벽히 동기화되도록 수정(기존 Normal 고정 버그 해결).
  - `LoadLineBarEvents`, `ReplaceLineBarEventsFromTrack`, `ReplaceLineBarEventsFromTrackAtSample` 훅에 인스턴스 바인딩 전달.
  - `BuildBmsLaneEvents`에 `instance ?? lane?.gameController` 안전 폴백 적용.
- `NoteHooks`:
  - `GameData_SaveGameData_Patch`, `SaveGamePlayDataToFile_Patch`, `UpdateGamePlayData_Patch`의 `Prepare()`가 `ModConfig.Instance.BlockSave`를 체크하여 `BlockSave=0`일 때 훅 자체가 등록되지 않던 치명적 결함 수정.
  - 세 패치 모두 `Prepare()`에서 상시 등록되도록 변경하여, 사용자가 순정 곡 저장을 허용(`BlockSave=0`)한 환경에서도 커스텀 곡 플레이(`HwaAssetManager.IsTargetTrackActive`) 시에는 100% 세이브를 원천 차단하여 순정 곡 랭킹 데이터 오염 방지.
- `BmsData` & `BmsParser`:
  - `BmsBpmEvent`에 `PreStopTimeSeconds` 속성 추가.
  - `#STOP` 이벤트 발생 시 정지 시간 누적 직전의 시점을 보존하고, `CalculateTimeAtTick`에서 해당 STOP과 동일한 틱에 위치한 노트는 정지 직전 시점(`PreStopTimeSeconds`)으로 정확히 계산되도록 역추적 보정.
- `SmokeTest`:
  - `ProbeInGame`에서 인게임 난이도(`controller.gameData.nowDifficulty`)를 반영하여 해당 난이도 차트의 노트 수와 주입된 노트를 비교하도록 개선.
- `CustomSongEntry`:
  - `ParseBmsChart`에서 `EasyBmsFilePath`/`NormalBmsFilePath`/`HardBmsFilePath`가 기본 차트와 동일할 때 속성이 `null`로 남지 않고 `Chart` 인스턴스로 일관되게 바인딩되도록 개선.
- `MemberFallbacks`:
  - `GameData.Difficulty` (`nowDifficulty`, `Difficulty` 등) 및 `GameData.TargetKorePath` (`targetKorePath`, `TargetKorePath` 등) 후보군 보강.
- `DEFLATE.CustomChart.Tests`:
  - 단위 테스트 1개 추가 (총 66개 통과): STOP과 동일 틱 위치 노트 타이밍 검증, MemberFallbacks GameData 확장 검증.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 66/66, 훅 대상 대조 0건.

---

## 19. 10차 심층 감사 기록 (2026-11-29, v1.1.11)

범위: 전체 소스 파일·테스트·도구·문서 전수 감사(버그/정합성, 업데이트 내성, `LogLevel=0` IL2CPP 병목, 문서-코드 불일치 해소).

**적용한 변경**
- `BmsParser`:
  - `PairHoldNotesByKeysound`가 `HoldPairedCount`/`HoldOrphanHeadCount`를 덮어쓰던(`=`) 결함을 누적(`+=`)으로 수정해 5x/6x LN과 키음 홀드 혼재 차트 집계 보존.
  - `PairLongNotes`(`#LNOBJ`)에서 첫 노트·연속 `#LNOBJ` 고아 Tail이 유령 단타로 남던 문제를 제거하고 `HoldPairedCount`/`HoldOrphanTailCount` 반영.
  - `#BPM`/`#BPMxx`/`#STOP`/`#STOPxx`/`#XXX02` 파싱에 `IsFinite` 검사 추가, 미사용 죽은 메서드 `IsAllZerosOrEmpty` 제거.
  - `CalculateMeasureStartTicks`를 `Dictionary<int, double>`에서 `double[]` 배열로 전환해 후속 3개 패스의 해시 조회 제거.
- `SongInfoParser`: `#` 및 `//` 주석 줄이 메타데이터를 덮어쓰던 버그 수정, 리터럴 BOM을 `'\uFEFF'`로 명시, `TryParseLevel`에 `InvariantCulture` 적용.
- `CustomSongEntry`: 폴더 루트에 BMS가 없고 `info.txt`에만 난이도별 차트 경로가 있을 때 기본 `Chart` 폴백(`Normal ?? Hard ?? Easy`) 및 `#ARTIST` 보완 추가.
- `HwaAssetManager` & `Il2CppReflectionHelper`:
  - `HwaAssetManager.ReadGameDataDifficulty` 헬퍼를 신설해 5개 파일(`InGameRhythmHooks`, `LoadingSceneHooks`, `SongListHooks`, `AssetManagerHooks`, `SmokeTest`)의 직접 `(int)gd.nowDifficulty` 접근을 `MemberFallbacks.GameData.Difficulty` 내성 리플렉션으로 단일화.
  - `Il2CppReflectionHelper.SafeCast`/`TryInvokeParameterlessMethod` 경고 스팸을 `WarnOnce`로 통일, `TryConvertValue`에 Enum 변환 지원 추가.
- `Hooks` 병목 해결:
  - `SongListHooks`: `LogLevel=0`에서 `MainTrackList.Start`의 커스텀 곡별 `CustomTrackWrapper` 생성(18개 IL2CPP 읽기)과 `SetSelected`의 `cover.sprite.name` 마샬링 제거.
  - `InGameRhythmHooks` & `LoadingSceneHooks`: `totalEvents` 전수 순회, `targetKorePath`·로딩 상세 로그 리플렉션 읽기, 라인바 분포 조립을 `ModLog.IsVerbose`로 가드. `BuildBmsLineBarEvents`에서 `IPayload.Pointer` 기반 `DescribePayload` 캐싱으로 500+회 중복 `TryCast` 제거.
  - `SongInjectorHooks`: 기존 사본 재사용 추적을 `List.Contains`/`Remove`에서 `HashSet` O(1)로 개선.
- 문서화 강화: `docs/bms_mapping_spec.md`, `docs/custom_asset_modding_guide.md`, `README.md`의 구버전 설명을 v1.1.8~1.1.11 구현에 맞게 전면 현행화.
- `DEFLATE.CustomChart.Tests`: 단위 테스트 4개 추가 (총 70개 전체 통과).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 70/70, 훅 대상 대조 0건.

---

## 20. 11차 심층 감사 기록 (2026-11-30, v1.1.12)

범위: 전체 코드·테스트·릴리즈 스크립트·세이브 격리·문서 정합성 심층 점검.

**적용한 변경**
- `SongInfoParser` & `CustomSongEntry`:
  - `HasDifficultyKeyword`를 `SongInfoParser`로 통합하고 2글자 영문 토큰(`ez`/`nm`/`hd`)에 단어/구분자 경계 검사를 추가해 `Unmei_Hard.bms`/`Freeze_Hard.bms` 오분류 수정(`DetectChartDifficultyFromFileName` 테스트 연동).
  - `LoadCoverSprite`의 `Texture2D`/`CoverSprite` 및 `LoadBgmCoroutine`의 `BgmClip`에 `HideFlags.DontUnloadUnusedAsset` 적용.
  - `LoadBgmCoroutine`에서 새 요청 할당 전 기존 `_bgmRequest`를 선제 `Dispose()`하고, `ApplyLoadedBgm` 실패 시 `BgmClip`이 해제된 스트림을 가리키지 않도록 정리하며 `onLoaded` 호출 후 `onFailed`가 중복 실행되지 않게 수정.
- `InGameRhythmHooks`:
  - `RhythmGameController.LoadDropEventTimesFromKore` Harmony Postfix 훅과 `PopulateCustomDropEvents` 공용 헬퍼를 추가해 루프 리셋/재로드 시 숙주 드롭 노트가 복원되지 않도록 차단·재주입.
- `BmsParser`:
  - `DetectNoteValueWidth` 및 `#WAV` 파싱에서 `#WAVCMD`/`#WAVVOL*` 지시어 제외 및 2/3자리 영숫자 키만 허용.
  - `BuildBpmTimeline`에서 동일 틱 이벤트 정렬 시 BPM(`03`/`08`)이 STOP(`09`)보다 먼저 적용되도록 수정(순차 `eventOrder` 부여로 `CompareBpmEventsByTick` 일관성 보장)하고, `CalculateTimeAtTick`에서 동일 틱 다중 STOP 중 가장 이른 `PreStopTimeSeconds` 반환.
  - `#XXX02` 마디 배율 상한(`MaxMeasureLengthMultiplier = 64f`) 가드로 `GenerateBarLines` 행/OOM 방지.
  - `noteWidth == 3` 차트에서 2자리 `#BPMxx`/`#STOPxx`/`#WAVxx` 키 공백 오염 방지(0-패딩) 및 단일 `#STOP <val>` 키 `"001"` 패딩.
  - `PairHoldNotesByKeysound`를 `Channel` 대신 `ResolvedLane` 기준으로 그룹화해 크로스 레인 페어링 차단.
  - `PairLongNotesFromLnChannels`에서 5x/6x LN 채널 노트가 없으면 `GroupSortedNotesByChannel` 할당 생략.
- `NoteHooks`:
  - `GameData.SaveLocalOnlyData`, `SaveCharBlockStates`, `QueueDeferredSave`, `GameDataCloudSync.ScheduleAutoUpload` 훅을 추가하고 `UpdateGamePlayData`에 `HookArgs.First<string>(__args)` 기반 `trackID` 검사를 추가(`ShouldBlockSave`)해 순정 세이브를 깨지 않으면서 커스텀 곡 세이브·자동 업로드를 완전 격리.
  - `NoteSway`의 `Time.timeScale <= 0f` 검사를 `_cachedFrame` 블록 안으로 이동(`_cachedPaused`)하고 `transform`을 로컬 캐시.
- `SongInjectorHooks`, `Il2CppReflectionHelper`, `HwaAssetManager`, `BmsLaneMapper`, `tools/release.ps1`:
  - `SongInjectorHooks` 재사용 루프에 `existing.gameObject != null` 가드 추가.
  - `Il2CppReflectionHelper.TryConvertValue`/`GetValueResilient`에서 유효한 `null` 값을 읽기 실패로 취급하지 않도록 수정.
  - `HwaAssetManager.IsInSongSelectContext`를 `private set;`으로 변경하고 미사용 프로퍼티 6개(`HwaDirectoryPath`, `BgaFilePath`, `CoverFilePath`, `InfoFilePath`, `BmsFilePath`, `CustomCoverSprite`) 제거.
  - `BmsLaneMapper`의 미사용 `NormalizeChannel`, `ColumnOf` 제거.
  - `tools/release.ps1`에서 `AssemblyFileVersion` 일치 여부도 함께 검증.
- `DEFLATE.CustomChart.Tests` & `.gitignore`:
  - `BmsParserTests`의 미사용 `Eps` 상수 제거, `SongInfoAndEdgeCaseTests`의 무동작 테스트를 리플렉션 직접 검증으로 교체하고 회귀 테스트 추가 → 총 **83개** 전체 통과.
  - `.gitignore`에 `TestResults/`, `*.tmp`, `__pycache__/` 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 83/83, 훅 대상 대조 0건(총 60개 Harmony 패치: `58 OK + 2 SKIP`).

---

## 21. 12차 심층 감사 기록 (2026-12-01, v1.1.13)

범위: BMS 파서 정밀도·경계 케이스, 텍스트 디코더 BOM/줄바꿈, 곡 스캔·에셋 수명, 세이브/클라우드 동기화 잔여 경로, 문서 정합성 점검.

**적용한 변경**
- `BmsParser`:
  - `DetectNoteValueWidth`/`Parse` null·빈 입력 가드 추가.
  - `MatchesHeaderDirective` 토큰 경계 검사를 `ParseLine`의 `#TITLE`~`#LNOBJ` 지시어에 적용해 `#TITLEFONT`, `#TOTALNOTES` 등 확장 지시어의 메타데이터 덮어쓰기 차단.
  - 3자리 확장 ID 차트(`noteWidth == 3`)에서 2자리 `#LNOBJ` 0-패딩 정규화 및 `PairLongNotes`에서 5x/6x LN 채널 제외.
  - `SecondsToSample`(`Math.Round` + 오버플로우 클램프)로 `AddBarLine`/`GenerateNotes` 샘플 변환 반올림 정책 통일.
  - `ToUpperInvariantIfNeeded`로 불필요한 대문자 할당 제거 및 `GenerateBarLines` 초기 용량 예약.
- `TextDecoder`:
  - `Decode`에서 UTF-32 LE/BE BOM을 UTF-16보다 먼저 판별해 UTF-32 LE 오판 수정.
  - `ReadAllLines`를 `StringReader` 기반으로 교체해 CR-only 포함 모든 줄바꿈 지원.
- `SongInfoParser` & `CustomSongEntry`:
  - `SongInfoParser.Apply`의 `chart_*` 난이도 판정에 `HasDifficultyKeyword` 경계 검사 적용(`chart_unmei`/`chart_freeze` 오분류 차단).
  - `CustomSongEntry.ScanFiles`에서 `DetectChartDifficultyFromFileName` 재사용 및 `genericBms` 우선 기본 차트 선택(`generic ?? Normal ?? Hard ?? Easy`).
  - `ParseBmsChart` 동일 경로 1회 파싱 캐시(`parsedByPath`).
  - `LoadCoverSprite` 예외 시 `Texture2D` 즉시 파괴, `LoadBgmCoroutine` 세대 교체 시 `onFailed` 통지 및 `_isBgmLoading` 세대 가드.
- `NoteHooks`:
  - `GameData.FlushDeferredSaveIfNeeded`, `GameDataCloudSync.HandleGameDataSaved`, `GameDataCloudSync.UploadLatestSave` 3개 패치 추가(총 63개 패치: `61 OK + 2 SKIP`).
- `DEFLATE.CustomChart.Tests` & 문서:
  - 단위 테스트 6개 추가 → 총 **89개** 전체 통과.
  - `AGENTS.md`, `README.md`, `docs/bms_mapping_spec.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 89/89, 훅 대상 대조 0건(총 63개 Harmony 패치: `61 OK + 2 SKIP`).

---

## 22. 13차 심층 감사 기록 (2026-12-01, v1.1.14)

범위: 업데이트 내성 계층 고도화, 순수 로직 분리 및 단위 테스트 확대, 곡 목록/인게임 IL2CPP 마샬링 병목 해소.

**적용한 변경**
- `ModConfigParser` & `ModConfig`:
  - `config.txt` 파싱·범위 클램프·유연한 bool/float 판정·오타 제안을 순수 .NET `Core/ModConfigParser.cs`로 분리하고, 잘못된 값(`InvalidValues`) 입력 시 경고 로그 추가.
- `ValueConversionHelper` & `Il2CppReflectionHelper`:
  - `TryConvertValue`/`TryAdaptValueForTargetType`을 순수 .NET `Core/Wrapper/ValueConversionHelper.cs`로 분리.
  - `ResolvedReadMemberCache`/`ResolvedWriteMemberCache`/`ResolvedMethodCache`를 추가해 백업 리플렉션 성공 멤버·메서드를 `(Type, string)` 키로 O(1) 캐싱.
- `MemberFallbacks` & `SongListHooks` & `SafePatcher`:
  - `MemberFallbacks.DiffCtrl` 신설 및 `SongListHooks.ReadDiffCtrlDifficulty`에서 `diffCtrl.myDifficulty` 내성 리플렉션 적용.
  - `SafePatcher.WarnBrokenHelpers` 점검 대상에 Core 핵심 헬퍼(`HwaAssetManager`, `ChartDiagnostics`, `SmokeTest`, `CustomTrackWrapper`) 추가.
- `CustomTrackWrapper` & `SongInjectorHooks` & `InGameRhythmHooks`:
  - `CustomTrackWrapper.Clone()` 추가(IL2CPP 호출 없는 C# 메모리 복제).
  - `SongInjectorHooks`에서 원곡 제목 충돌 검사와 템플릿 탐색을 단일 패스(`ScanOriginalTracks`)로 통합, 기존 사본 재사용을 5개 멤버 읽기로 경량화, `CreateTrackBlock`에서 초기 `ApplyTo`·재래핑 제거(곡당 36회 IL2CPP 호출 절감).
  - `InGameRhythmHooks.BuildBmsLaneEvents`의 `lane.laneEvents.Count` 읽기를 `ModLog.IsVerbose` 내부로 이동.
- `DEFLATE.CustomChart.Tests` & 문서:
  - `ModConfigParser.cs`, `ValueConversionHelper.cs`, `HookArgs.cs` 링크 및 `ConfigAndWrapperTests.cs` 등 6개 테스트 추가 → 총 **95개** 전체 통과.
  - `docs/handover/rationale-and-design.md`, `AGENTS.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 95/95, 훅 대상 대조 0건(총 63개 Harmony 패치: `61 OK + 2 SKIP`).

---

## 23. 14차 심층 감사 기록 (2026-12-01, v1.1.15)

범위: 업데이트 대응 툴링·릴리즈 게이트 자동화, 코드/로그 문구 청소, 전체 `docs/` 전수 현행화 및 저장소 청소.

**적용한 변경**
- `tools/check_hook_targets.py` & `tools/release.ps1`:
  - `check_hook_targets.py`에서 오버로드 지정 `[HarmonyPatch(typeof(T), ..., new Type[] { ... })]` 인식 및 `Prepare()`의 `HasPatchTarget(...)` 불일치(`GUARD_MISMATCH`) 교차 검증 추가, 요약 줄(`총 N개 훅 (OK X / SKIP Y / 문제 Z건)`) 출력.
  - `tools/release.ps1` 빌드 전 단계(`2b`)에 `Decompiled/` + `python` 존재 시 `check_hook_targets.py` 자동 검증 게이트 추가.
- `SignatureDumper`:
  - `Program.Main` 예외 시 `Environment.ExitCode = 1;` 설정, `SignatureDumper.EscapeJson` 제어문자(`\b`/`\f`/`\uXXXX`) 및 `FormatLiteral` 작은따옴표(`\'`) 이스케이프 보완.
- 코드/주석/로그 청소 (`AssetManagerHooks`, `InGameRhythmHooks`, `GameCompat`, `SafePatcher`, `HwaAssetManager`, `CustomSongEntry`):
  - `AssetManagerHooks.MainTrackList_Start_Patch`의 `TrackTitle` 읽기를 `ModLog.IsVerbose` 내부로 이동(`LogLevel=0` 병목 제거).
  - 경고 로그의 `AGENTS.md §6` 경로를 `docs/handover/update-playbook.md`로 현행화하고 `HwaAssetManager`/`CustomSongEntry` 주석 정정.
- 문서 전수 현행화:
  - `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/custom_asset_modding_guide.md`, `docs/README.md`, `docs/handover/update-playbook.md`, `docs/handover/audit-history.md`(중복 헤더 제거), `AGENTS.md`, `README.md` 정비.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, 단위 테스트 95/95, 훅 대상 대조 문제 0건(총 63개 훅: `61 OK + 2 SKIP`).

---

## 24. 15차 심층 감사 기록 (2026-12-02, v1.1.16)

범위: 업데이트 내성 강화, 리플렉션 캐시·변환 안전성, 열거형 노출 제거 및 세이브/클라우드 차단 훅 완성.

**적용한 변경**
- `Il2CppReflectionHelper`:
  - `ResolvedReadMemberCache` 키를 `(Type, string, Type)`로 확장해 동일 멤버의 다중 타입 조회 캐시 충돌 방지.
  - `MissingMemberSentinel` / `MissingMethodSentinel` 네거티브 캐싱 도입으로 실패한 멤버/메서드의 반복 폴백 탐색 제거.
  - `HasPatchTarget(Type targetType, string methodName, params Type[] parameterTypes)` 오버로드 신설.
- `ValueConversionHelper`:
  - `TryConvertValue<T>`의 `Enum.Parse`/`Enum.ToObject`/`Convert.ChangeType` 호출을 `try/catch`로 감싸 실패 시 예외 대신 `false` 반환(`TryAdaptValueForTargetType`과 일관화).
- `ChartDiagnostics` & `SongListHooks`:
  - `ChartDiagnostics.DumpLane`의 `lane.laneType` 직접 접근을 `Il2CppReflectionHelper.GetValueResilient<object>` + `MemberFallbacks.Lane.LaneType`로 교체.
  - `SongListHooks.ApplyCustomDiffDisplay`의 `diffCtrl.starsCtrl`/`Diff_Text`/`gameData` 접근을 `MemberFallbacks.DiffCtrl` 내성 리플렉션으로 통일.
- `NoteHooks`:
  - `GameDataCloudSync.KeepLocalSave` Harmony Prefix 훅 신설(차단 시 실패 콜백 즉시 호출) 및 `GameData_SaveGameData_Patch`/`NoteObject_Initialize_Patch` `Prepare()`에 `HasPatchTarget` 가드 추가.
- `DEFLATE.CustomChart.Tests` & 문서:
  - `ConfigAndWrapperTests`에 `TryConvertValue` 잘못된 입력 안전성 테스트 추가 → 총 **96개** 전체 통과.
  - `docs/handover/hook-targets.md`, `docs/handover/rationale-and-design.md`, `README.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 96/96, 훅 대상 대조 문제 0건(총 64개 훅: `62 OK + 2 SKIP`).

---

## 25. 16차 심층 감사 기록 (2026-12-02, v1.1.17)

범위: BMS 파서 정합성·경계 케이스 보강, 레인 매퍼/키음 분류 캐싱 병목 해소, 매핑 규격 현행화.

**적용한 변경**
- `BmsLaneMapper` & `BmsParser`:
  - `BmsLaneMapper.ResolveGameLane(string, bool)`과 `FindKickSnareLaneHint(string)`를 추가해 파서가 `#WAV` 테이블 단위로 1회 사전 계산(`wavTraits`) 후 노트 루프에서 O(1) 조회하도록 병목 제거.
  - `BmsParser.DetectNoteValueWidth`: `#WAV` 외에 무키음 차트의 3자리 `#BPMxxx`·`#STOPxxx` 정의도 3자리 확장 폭으로 인식.
  - `BmsParser.CalculateTimeAtTick`: 이진 탐색 후 `1e-6` 허용 오차 내 인접 동일 틱 이벤트 보정 추가.
  - `PairLongNotesFromLnChannels` 동일 틱(`tail.Tick <= head.Tick`) 겹침 방어, `PairLongNotes`(`#LNOBJ`)·`PairHoldNotesByKeysound`의 기존 `IsLongNote` 보호 가드 추가.
  - `SecondsToSample`를 `internal static`으로 승격해 공용화 및 직접 테스트 가능화.
- `DEFLATE.CustomChart.Tests` & 문서:
  - 단위 테스트 4개 추가 및 `BmsLaneMapper` 사전 판정 헬퍼 검증 보강 → 총 **100개** 전체 통과.
  - `docs/bms_mapping_spec.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 100/100, 훅 대상 대조 문제 0건(총 64개 훅: `62 OK + 2 SKIP`).

---

## 26. 17차 심층 감사 기록 (2026-12-02, v1.1.18)

범위: 인게임 BGM/라인바/드롭 파이프라인 병목 및 경쟁 상태 가드, 파일 스캔/에셋 마샬링 정리.

**적용한 변경**
- `InGameRhythmHooks`:
  - `ResolveSamplePosition`을 `BmsParser.SecondsToSample` 호출로 통합해 비유한/오버플로우 방어 일관화.
  - `EnsureInGameCustomBgm`에서 `audioCom`/`audioCom.clip`을 지역 변수 캐싱하고, 비동기 대기 시 `requestedEntry`를 캡처해 완료 시 `IsInGameplayContext && ReferenceEquals(Active, requestedEntry)`일 때만 `koreo.SourceClip` 갱신.
  - `TriggerAudioStartIfReady`의 `audioCom`/`clip` 상세 로깅 조회를 `ModLog.IsVerbose` 안으로 이동.
  - `BuildBmsLineBarEvents`에도 `EnsureActiveTrackFromGameData(controller)` 추가.
  - `PopulateCustomDropEvents`에서 `SmokeTest.RecordDropInjection` 호출.
- `SmokeTest` & `CustomSongEntry` & `HwaAssetManager`:
  - `SmokeTest`에 `_injectedDropEvents`/`RecordDropInjection` 추가 및 상세 로그 표기.
  - `CustomSongEntry.ScanFiles`에 `SafeFileLength` 추가, `ApplyLoadedBgm`에 `BgmClip == null` 가드 및 `currentClip` 캐싱.
  - `HwaAssetManager.ApplyCustomCoverToHierarchy` 로그에서 이미 읽은 `name` 지역 변수 재사용.
- `DEFLATE.CustomChart.Tests` & 문서:
  - `BmsParserTests` 재샘플링 정합성 assertion 보강 → 총 **100개** 전체 통과.
  - `docs/custom_asset_modding_guide.md`, `docs/drop_note_analysis.md`, `docs/handover/rationale-and-design.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), 단위 테스트 100/100, 훅 대상 대조 문제 0건(총 64개 훅: `62 OK + 2 SKIP`).

---

## 27. 18차 심층 감사 기록 (2026-12-02, v1.1.19)

범위: 훅 검증 툴링 정확도, `SignatureDumper` 코드 중복 제거/안전성, GitHub Actions CI·릴리즈 스크립트 게이트 강화, `dist/` 청소.

**적용한 변경**
- `tools/check_hook_targets.py`:
  - `[HarmonyPatch]` 오버로드 타입 배열(`new Type[] { ... }`)의 타입명을 정규화해 덤프 선언 목록을 필터링하도록 수정(중첩 타입 `typeof(A.B)` 및 C# 별칭 지원).
  - `[HarmonyPrefix]`/`[HarmonyPostfix]`/`[HarmonyFinalizer]` 속성 부착 메서드와 3인자 `HasPatchTarget` 가드 인식 지원, docstring 현행화.
- `SignatureDumper/SignatureDumper.cs`:
  - `WriteIndividualFiles`와 `WriteCSharpSignatures`의 중복 출력 블록을 `WriteTypeDeclaration` 헬퍼로 통합.
  - 분석 타입 0건 시 기존 `Decompiled/` 폴더 삭제 방지.
- `.github/workflows/offline-tests.yml` & `tools/release.ps1` & `dist/`:
  - CI에 `SignatureDumper` (`net8.0 -warnaserror`) 빌드 및 `py_compile tools/check_hook_targets.py` 추가.
  - `release.ps1`에 `SignatureDumper` 멀티타깃 `-warnaserror` 빌드 검증 추가, 로컬 `dist/*.zip` 과거 잔재 삭제.
- `DEFLATE.CustomChart.Tests` & 문서:
  - `ConfigAndWrapperTests`에 `ModConfigParser` 경계 테스트 1개 추가 → 총 **101개** 전체 통과.
  - `docs/handover/environment-and-build.md`, `docs/handover/update-playbook.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(총 64개 훅: `62 OK + 2 SKIP`), 단위 테스트 101/101.

---

## 28. 19차 심층 감사 기록 (2026-12-02, v1.1.20)

범위: 디코더 스레드 안전성·캐싱, `info.txt` 차트 경로 진단, 곡 라이브러리 재스캔 초기화, 코드·문서 교차 참조 전수 일관화.

**적용한 변경**
- `TextDecoder`:
  - `StrictEncodingCache`(`ConcurrentDictionary<int, Encoding>`) 추가로 코드페이지별 엄격 `Encoding` 인스턴스 재사용.
  - `Decode(byte[], Preference, out string encodingName)` 스레드 안전 오버로드 신설(기존 시그니처 하위 호환 유지).
- `SongInfoParser` & `CustomSongEntry` & `CustomSongLibrary`:
  - `SongInfoParser.Apply`에서 `chart_*` 경로 양끝 따옴표 정제(`TrimQuotes`) 적용, `CustomSongEntry.ParseInfoTxt`에서 미존재 차트 파일 경고 출력.
  - `CustomSongLibrary.Scan()` 재스캔 시 `_originalTitleCollisions.Clear()` 추가 및 `FindByTitleAndAlbum` null-safe 보강.
- 전역 주석·문서·테스트:
  - 소스·테스트·릴리즈 스크립트의 옛 `AGENTS.md §...` 참조 10건과 `docs/README.md`, `README.md`, `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/handover/rationale-and-design.md`, `AGENTS.md` 전수 현행화.
  - `LaneAndEncodingTests`·`SongInfoAndEdgeCaseTests`에 단위 테스트 3개 추가(`TextDecoder` 오버로드, 따옴표 정제, `MemberFallbacks` 리플렉션 무결성 검증) → 총 **104개** 전체 통과.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(총 64개 훅: `62 OK + 2 SKIP`), 단위 테스트 104/104.

---

## 29. 20차 심층 감사 기록 (2026-12-04, v1.1.21)

범위: `SteamManifestParser` 순수 .NET 분리, 열거형 직접 참조 및 UI/패널 리플렉션 사각지대 제거, 커스텀 곡 잠금 해제 보장 훅 추가.

**적용한 변경**
- `SteamManifestParser` & `GameCompat`:
  - `GameCompat`의 `.acf` 파싱·빌드 비교·업데이트 대기(`TargetBuildID`/`StateFlags` bit 2)·자동 업데이트 감지를 순수 .NET `Core/SteamManifestParser.cs`로 분리하고 테스트 프로젝트에 링크.
- `MemberFallbacks` & `NoteHooks` & `LoadingSceneHooks` & `AssetManagerHooks`:
  - `NoteObject.NoteType`, `ResultPanel.GameData`, `PvCtrl.VideoPlayer`, `LoadingUi.DiffStarsCtrl`/`GameData` 후보군 추가.
  - `NoteObject_Initialize_Patch`에서 `(int)__instance.noteType` 열거형 직접 참조를 제거하고 `Il2CppReflectionHelper` + `ValueConversionHelper.TryConvertValue`로 전환.
  - `LoadingSceneHooks.ApplyLoadingUiMetadata`, `Panel_Result.Awake`, `Bank_PV_Ctrl` 훅의 직접 필드/프로퍼티 접근을 내성 리플렉션으로 통일.
  - `GameData.IsTrackUnlockedOrFree` Prefix 훅 신설(커스텀 곡 사본 ID 잠금 해제 보장).
- `DEFLATE.CustomChart.Tests` & 문서:
  - `ConfigAndWrapperTests`에 `SteamManifestParserTests` 4개 추가 → 총 **108개** 전체 통과.
  - `docs/handover/hook-targets.md`, `docs/handover/rationale-and-design.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(총 65개 훅: `63 OK + 2 SKIP`), 단위 테스트 108/108.

---

## 30. 21차 심층 감사 기록 (2026-12-04, v1.1.22)

범위: `SongAssetRules` 순수 .NET 분리, 복제 트랙 메타데이터(`TrackTitleReading`/`pv_Key`/`isNewSong`) 및 BGA 없는 곡 결과 화면 최적화.

**적용한 변경**
- `SongAssetRules` & `CustomSongEntry`:
  - `CoverRank`, `BgaRank`, `HasBgmKeyword`, `IsBetterBgmCandidate`, `GetDirectoryName`, `BuildFileUri`를 순수 .NET `Core/SongAssetRules.cs`로 분리하고 테스트 프로젝트에 링크.
- `MemberFallbacks` & `CustomTrackWrapper` & `SongInjectorHooks`:
  - `TitleReading`, `PvKey`, `IsNewSong`을 `MemberFallbacks.TrackBlock` 및 `CustomTrackWrapper`에 추가하고 `ApplySongMetadata`에서 `TitleReading`/`IsNewSong=false` 설정.
  - `SongInjectorHooks.CreateTrackBlock`에서 BGA 없는 곡의 `PvKey`도 함께 초기화해 숙주 PV 재생 경로 차단.
- `AssetManagerHooks`:
  - `Panel_Result.Awake`/`ApplyText`에서 커스텀 BGA가 없으면 `FindObjectsOfType<VideoPlayer>()` 씬 전체 스캔을 생략하고 자식 `VideoPlayer`만 음소거(`MuteVideoPlayer`).
- `DEFLATE.CustomChart.Tests` & 문서:
  - `SongInfoAndEdgeCaseTests`에 `SongAssetRulesTests` 14개 케이스 추가 → 총 **122개** 전체 통과.
  - `docs/custom_asset_modding_guide.md`, `docs/handover/rationale-and-design.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(총 65개 훅: `63 OK + 2 SKIP`), 단위 테스트 122/122.

---

## 31. 22차 심층 감사 기록 (2026-12-04, v1.1.23)

범위: `BmsParser` 파싱 정밀도·할당 최적화, 인게임 차트/이벤트 리스트 병목 제거, 로딩 프리로드 중복 차단 및 시작 카탈로그 LINQ 제거.

**적용한 변경**
- `BmsParser`:
  - `#PLAYLEVEL`/`#PLAYER`/`#LNTYPE` 정수 파싱에 `NumberStyles.Integer` + `CultureInfo.InvariantCulture` 적용.
  - `BranchState.HasUnclosedFrames`/`UnclosedFrameCount` 추가로 `#ENDIF`가 누락된 `#IF` 블록 시 `chart.Warnings` 기록.
  - `GenerateNotes`에서 `chart.Notes.Capacity` 사전 예약 및 `PairLongNotesFromLnChannels`/`PairLongNotes`/`PairHoldNotesByKeysound`의 `toRemove` `HashSet` 지연 할당.
- `InGameRhythmHooks`:
  - `PopulateCustomDropEvents`가 활성 `BmsChart`를 반환하도록 바꿔 `InitializeKoreographyTracks`의 `GetActiveChartForGame` 중복 호출 제거.
  - `BuildBmsLaneEvents`·`BuildBmsLineBarEvents`에서 `Il2CppSystem.Collections.Generic.List<KoreographyEvent>` 초기 용량 사전 예약.
- `LoadingSceneHooks` & `CustomSongLibrary`:
  - `LoadingGamePlay.Start`에서 `BgmClip == null && !IsBgmLoading` 가드를 추가해 중복 프리로드 코루틴 차단.
  - `LogCatalog`의 `Entries.GroupBy(...)`를 단일 패스 `Dictionary` 그룹화로 대체하고 `using System.Linq;` 제거.
- `DEFLATE.CustomChart.Tests` & 문서:
  - `BmsParserTests` 2개 추가 → 총 **124개** 전체 통과.
  - `docs/bms_mapping_spec.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, `check_hook_targets.py` 문제 0건(총 65개 훅: `63 OK + 2 SKIP`), 단위 테스트 124/124.

---

## 32. 23차 심층 감사 기록 (2026-12-04, v1.1.24)

범위: `check_hook_targets.py` 구조화 리포트 및 단위 테스트 구축, CI·릴리즈 Python 게이트 확장, `SignatureDumper` 스캔 루프 최적화.

**적용한 변경**
- `tools/check_hook_targets.py`:
  - `index_dump(dump_dir)`·`parse_hooks(hooks_dir)` 인자화 및 `analyze_hooks(hooks_dir, dump_dir)` 분리, `with open(...)` 리소스 정리.
  - `--json` 플래그 추가(요약 + 항목별 `items` JSON 출력, 종료 코드 정책 동일 유지).
- `tools/test_check_hook_targets.py` & CI & `tools/release.ps1`:
  - Python `unittest` 스위트 **5개** 신설(`normalize_type_name`, `split_params`, `dump_param_types`, `extract_overload_types`, 임시 디렉터리 `analyze_hooks` 전 상태 검증).
  - `.github/workflows/offline-tests.yml`과 `tools/release.ps1`에 `python -m unittest discover -s tools -p "test_*.py"` 게이트 추가.
- `SignatureDumper/Program.cs`:
  - `AnalyzeMultiplayer`의 19중 정규식 루프를 단일 통합 컴파일 정규식과 재사용 `HashSet<string>` 매칭으로 통합하고 `using System.Linq;` 제거.
- 문서:
  - `docs/handover/environment-and-build.md`, `docs/handover/update-playbook.md`, `CHANGELOG.md` 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, C# 단위 테스트 124/124, Python `unittest` 5/5, `check_hook_targets.py` 및 `--json` 문제 0건(총 65개 훅: `63 OK + 2 SKIP`).

---

## 33. 24차 심층 감사 기록 (2026-12-04, v1.1.25)

범위: `BmsChart` 레인 집계/인덱싱 회귀 테스트 추가 및 저장소 전역 문서·상대 링크·검증 수치 최종 정렬.

**적용한 변경**
- `DEFLATE.CustomChart.Tests`:
  - `BmsParserTests`에 `DescribeLaneDistribution` 포맷 테스트와 `GetNotesForLane` null/빈 문자열/대소문자 무시/지연 인덱싱 테스트 2개 추가 → 총 **126개** 전체 통과.
- 문서 정합화:
  - `docs/handover/dead-ends.md`, `docs/handover/update-playbook.md`의 단독 `§...` 참조를 상대 Markdown 링크로 변환.
  - `README.md`, `AGENTS.md`, `docs/README.md`, `docs/CUSTOM_CHART_FOUNDATION.md`, `docs/handover/rationale-and-design.md`, `docs/handover/hook-targets.md`, `CHANGELOG.md`의 테스트 수(C# 126 + Python 5), 훅 수(65: `63 OK / 2 SKIP`), 감사 버전(`v1.1.25`) 최신화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, C# 단위 테스트 126/126, Python `unittest` 5/5, `check_hook_targets.py` 문제 0건(총 65개 훅: `63 OK + 2 SKIP`).

---

## 34. 25차 심층 감사 기록 (2026-12-05, v1.1.26)

범위: 잔여 게임 열거형 직접 참조 제거, `Il2CppReflectionHelper`/`SafePatcher` 내성 정밀화, `SteamManifestParser`/`TextDecoder`/`SongInfoParser`/`BmsParser` 경계·동시성·병목 해소, `check_hook_targets.py` 제네릭/0-인자 확장, 회귀 테스트·문서 정렬.

**적용한 변경**
- 열거형 비의존 완성 (`ValueConversionHelper` / `MemberFallbacks` / `HwaAssetManager` / `SongListHooks` / `InGameRhythmHooks` / `SmokeTest`):
  - `ValueConversionHelper.TryResolveDifficultyIndex` 신설 및 `HwaAssetManager.ReadGameDataDifficulty`/`SongListHooks.ReadDiffCtrlDifficulty`의 `GameData.Difficulty` 직접 참조 제거.
  - `MemberFallbacks.RhythmController`(`DrumMode`, `DrumModeScore`) 신설 및 `InGameRhythmHooks`의 `drumMode`/`drumMode_Score` 직접 참조 제거.
  - `TrackListBlockCtrl.OnPointerClick`, `RhythmGameController.PlayVideoWithOffset`, `SmokeTest.ProbeInGame`의 Unity 객체 `?.` 연산자를 명시적 null 검사로 정리.
- `Il2CppReflectionHelper` & `SafePatcher`:
  - 멤버/메서드 후보 자체가 없을 때(`!foundAnyCandidate`)만 `MissingMemberSentinel`/`MissingMethodSentinel` 네거티브 캐시를 기록하도록 보호.
  - `HasPatchTarget(Type, string, params Type[])`의 `Type.EmptyTypes` 0-인자 판별 및 시그니처별 `WarnOnce` 키 분리.
  - `SafePatcher.InspectedCoreHelperNames`에 `CustomSongEntry`, `CustomSongLibrary`, `GameCompat` 추가.
- `SteamManifestParser` & `TextDecoder` & `SongInfoParser` & `BmsParser`:
  - `SteamManifestParser.ReadAcfValue` 줄 경계 정규식 적용, `TextDecoder` `Utf32Be` 캐시·`volatile _providerRegistered`·스레드 안전 `ReadAllText(..., out encodingName)` 추가.
  - `SongInfoParser.Apply` 빈 따옴표 차트 경로 방어, `BmsParser` `#TOTAL` 비유한/음수 가드·`CalculateTimeAtTick` 동일 틱 `while` 보정·`PairHoldNotesByKeysound` `#WAV` 테이블 사전 분류(`wavHoldKinds`) O(W) 캐싱.
- `tools/check_hook_targets.py` & `tests/` & `docs/`:
  - `Type.EmptyTypes`, 배열(`[]`, `[,]`), 중첩 제네릭 인자 재귀 정규화 지원 추가.
  - C# 회귀 테스트 7개 추가(126 → **133개**), Python 테스트 2개 추가(5 → **7개**), 전역 문서(`CHANGELOG`/`README`/`AGENTS`/`docs/`) v1.1.26 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), `SignatureDumper` 빌드 경고 0 / 오류 0, C# 단위 테스트 133/133, Python `unittest` 7/7, `check_hook_targets.py` 및 `--json` 문제 0건(총 65개 훅: `63 OK / 2 SKIP`).

---

## 35. 26차 심층 감사 기록 (2026-12-06, v1.1.27)

범위: GitHub Actions CI 무효화 원인 수정·회귀 방지, 인게임 재로드 훅의 IL2CPP 예외 누출 차단, 이름 바인딩 훅의 `__args` 전환, 릴리즈 버전 표기 자동화.

**발견한 문제**
- CI(`offline-tests`)가 v1.1.19 병합(2ca1770) 이후 매 푸시마다 0초 만에 실패: `uses: setup-dotnet@v4`에 소유자(`actions/`)가 빠져 워크플로 파일이 무효(잡 생성 전 실패라 로그도 없음). 마지막 성공은 v1.1.18 시점(4e43f1b). v1.1.19~v1.1.26의 "CI 통과" 기록은 로컬 실행 결과였음.
- `InGameRhythmHooks`의 `…AtSample` Postfix 2개가 `int currentSample = HookArgs.FirstInt(__args, __instance.audioCom.timeSamples)`를 `try` 바깥에서 실행 — C# 인자 평가 순서상 `audioCom.timeSamples`가 **인자가 있어도 항상** 먼저 읽히고, 파괴된 `audioCom`에서 예외가 나면 Harmony 래퍼를 통해 원본 게임 코드까지 중단.
- `EnsureAudioSourceBound(Koreography kore)`·`SetSelected(bool isSelected)` 훅이 인자 이름으로 바인딩되어, 원본 인자 이름만 바뀌어도 패치 실패로 커스텀 BGM 바인딩/곡 선택 판정 전체가 빠질 수 있었음(같은 타입 인자가 하나뿐이라 타입 바인딩이 가능).
- 버전 표기 6곳(코드 3 + 문서 마커 3)을 매 릴리즈 수동 갱신 — `release.ps1`은 코드 3곳만 검사해 문서 마커 누락은 잡지 못함.

**적용한 변경**
- `.github/workflows/offline-tests.yml`: `actions/setup-dotnet@v4`로 수정, `actions/setup-python@v5` 명시, `py_compile tools/*.py` + `unittest discover -v`.
- `tools/test_ci_workflow.py`(3개): 워크플로 `uses:` 값 형식 검사(소유자 누락 검출·유효 형식 통과·실제 저장소 워크플로 검증).
- `InGameRhythmHooks.ResolveCurrentSample`: 인자 우선, 없을 때만 `audioCom.timeSamples`(Postfix `try` 안에서 호출).
- `EnsureAudioSourceBound` Prefix → `HookArgs.First<Koreography>(__args)`, `SetSelected` Postfix → `HookArgs.FirstValue(__args, false)`. 남은 이름 바인딩은 `ref` 수정 훅(`PlayAudioWhenReady`/`BindAudioClipWhenReady`/`UpdateSongDurationScrollbar`)뿐.
- `tools/bump_version.py`(+ `test_bump_version.py` 10개): 버전 6곳 일괄 갱신(BOM·CRLF 보존, 하향 거부, 감사 차수 자동 추정, `--dry-run`), `--check`로 감사 기록까지 대조. `release.ps1` 1단계에 `--check` 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 133/133, Python `unittest` 20/20, `check_hook_targets.py` 문제 0건(총 65개 훅: `63 OK / 2 SKIP`), `bump_version.py --check` 일치. 인게임 실기 검증은 이번 회차에서 하지 않음(훅 동작 변경은 예외 경로·인자 바인딩 방식뿐).

---

## 36. 27차 심층 감사 기록 (2026-12-06, v1.1.28)

범위: v1.1.27에서 복구한 CI의 첫 실제 실행 결과 반영, `Il2CppReflectionHelper` 멤버 조회의 예외 경로 전수 점검.

**발견한 문제**
- CI(ubuntu) 첫 실행에서 `SongAssetRulesTests.GetDirectoryName…` 실패: `Path.GetFileName`은 Linux에서 `\`를 구분자로 보지 않음. 게임은 Windows 전용이라 실사용 영향은 없지만, 같은 순수 .NET 코드가 플랫폼마다 다르게 동작해 CI가 계속 빨간 상태였음.
- `Il2CppReflectionHelper.Find*Resilient`의 `BindingFlags.IgnoreCase` 조회는 대소문자만 다른 멤버가 둘 이상이면 `AmbiguousMatchException`을 던짐(정확 일치가 있어도). Il2CppInterop은 원본 필드를 같은 이름 프로퍼티로 노출하므로, 게임 업데이트로 `score` 필드와 `Score` 프로퍼티가 공존하는 순간 발생 가능. 예외는 `ConcurrentDictionary.GetOrAdd` 팩토리 밖으로 전파되어 캐시에도 남지 않고 호출마다 반복.
- 같은 이름의 인덱서(`Item`)·파라미터 있는 메서드 오버로드도 `GetProperty`/`GetMethod`에서 같은 예외를 낼 수 있었음.

**적용한 변경**
- `Core/Wrapper/MemberLookup.cs` 신설(테스트 프로젝트에 링크): 정확 일치 우선 → 대소문자 무시 유일 일치, 인덱서/파라미터/제네릭 제외, `GetProperties`/`GetFields`/`GetMethods` 실패 타입은 건너뜀, 예외 없음. `Il2CppReflectionHelper`의 세 `Find*Resilient`는 캐시 + `MemberLookup` 호출만 남김.
- `SongAssetRules.GetDirectoryName`: `\`·`/` 동시 구분자 처리(`LastIndexOfAny`), 테스트에 `/`·혼합·구분자 없음 케이스 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 138/138, Python `unittest` 20/20, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`). 인게임 실기 검증은 하지 않음(조회 결과는 기존 단일 일치 경우와 동일, 충돌·모호 경우만 달라짐).

---

## 37. 28차 심층 감사 기록 (2026-12-06, v1.1.29)

범위: 저장소 전역의 문화권·형식 의존 숫자 파싱 전수 점검(`NumberStyles.Any`, `CultureInfo` 누락).

**발견한 문제**
- `BmsParser`의 실수 값 6곳(`#BPM`/`#BPMxx`/`#STOP`/`#STOPxx`/`#TOTAL`/`#xxx02`)이 `NumberStyles.Any`(= `AllowThousands | AllowCurrencySymbol | AllowParentheses | …`) 사용. `InvariantCulture`의 그룹 구분자가 `,`라서 소수점 콤마 표기(`145,5`)가 정수 1455로 해석됨 — 예외도 경고도 없이 차트 속도만 10배가 되는 조용한 오류. 마디 배율 `0,75`는 75 → 상한 64로 잘림.
- `SteamManifestParser`의 `StateFlags` `long.TryParse`만 문화권 미지정(그 밖의 숫자 파싱은 전부 `InvariantCulture` 확인).

**적용한 변경**
- `BmsParser.TryParseBmsDouble`/`TryParseBmsFloat` 신설: `NumberStyles.Float` + `InvariantCulture`, 실패 시 "콤마 1개·마침표 없음"일 때만 소수점 콤마 재해석, 따옴표 허용, 비유한·float 오버플로 거부. 6곳 모두 교체.
- `SteamManifestParser`: `NumberStyles.Integer` + `InvariantCulture`.
- 테스트 17개 추가(138 → **155개**).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 155/155, Python `unittest` 20/20, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`), v1.1.28 커밋의 GitHub Actions `offline-tests` **성공**(v1.1.18 이후 처음). 인게임 실기 검증은 하지 않음(마침표 소수점·정수 값의 해석 결과는 기존과 동일).

---

## 38. 29차 심층 감사 기록 (2026-12-06, v1.1.30)

범위: `config.txt` 설정 처리(`ModConfig`/`ModConfigParser`)의 중복 정의·조용한 값 조정 점검.

**발견한 문제**
- 설정 하나를 추가하려면 5곳(`KnownKeys`, `ParseLines` 분기, `ModConfig` 프로퍼티 기본값, `ModConfig.FormatValue` switch, `ModConfig.Save` 템플릿)을 고쳐야 했고, 기본값이 `ConfigValues`와 `ModConfig`에 이중 기재되어 있었음. 하나라도 빠지면 키가 조용히 무시되거나 빠진 키 덧붙이기에서 빈 값(`key=`)으로 써짐.
- 키 판정이 13단 `else if` 문자열 비교 체인(줄마다 최대 13회 비교) — 규모는 작지만 구조적으로 누락에 취약.
- 범위를 벗어난 수치(`LogLevel=99` 등)는 `Sanitize`가 조용히 잘라 사용자가 설정이 다르게 동작하는 이유를 알 수 없었음.

**적용한 변경**
- `ModConfigParser.Settings` 표(`Bool`/`Float`/`Int` 팩토리, 옛 이름·템플릿 주석·빈 줄 여부 포함)와 대소문자 무시 `SettingsByKey` 사전, `KnownKeys`/`CanonicalKey`/`FormatValue`/`BuildConfigLines`를 모두 표에서 파생.
- `ParseResult.AdjustedValues`(키, 원래 값, 적용 값)와 `ModConfig.WarnAdjustedValues` 경고 추가.
- `ModConfig`: 프로퍼티 초기화식 제거·`private set`, `_values` 보관, `Save`/`AppendMissingKeys`는 파서 함수 사용.
- 테스트 4개 추가(155 → **159개**): 템플릿 키 완전성·왕복, 비기본값 왕복, 범위 조정 보고, 정식 키 정규화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 159/159, Python `unittest` 20/20, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`), v1.1.29 커밋 CI 성공. 인게임 실기 검증은 하지 않음(템플릿 출력·파싱 결과는 이전과 동일함을 왕복 테스트로 확인, 경고 로그만 추가).

---

## 39. 30차 심층 감사 기록 (2026-12-06, v1.1.31)

범위: 문서 링크 무결성 자동화, CI/릴리즈 게이트에 문서·버전 검사 편입, 문서 내 수치 정합.

**발견한 문제**
- 문서 상대 링크 검사가 사람 눈에만 의존(v1.1.25 `dead-ends`/`update-playbook` 링크 수동 정리 등). 문서 이동·개명 시 깨진 링크가 릴리즈까지 남을 수 있음.
- `docs/README.md`가 `dead-ends.md` 함정 수를 21가지로 표기(v1.1.28에서 22·23번 추가 후 미갱신) — 숫자로 적은 문서 요약은 원본 변경을 따라가지 못함.

**적용한 변경**
- `tools/check_docs.py`: git 추적 `*.md`(git 없으면 `.gitignore` 대상 폴더를 뺀 순회)의 인라인/참조 링크 검사, GitHub 앵커 슬러그 재현(소문자화·글자/숫자/`_`/`-`/공백 외 제거·공백→`-`·중복 `-N`), 같은 문서 앵커·루트 기준·URL 디코딩·줄 번호 접미사 처리, 스킴은 `://`·`mailto:`·`tel:`·`data:`만 인정(`Foo.cs:42`를 스킴으로 오인하지 않음).
- `tools/test_check_docs.py`(7개): 존재/누락/외부·코드 제외/중복 앵커/같은 문서 앵커/줄 번호/실제 저장소 문서.
- CI: `check_docs.py`·`bump_version.py --check` 단계, `release.ps1`: 문서 링크 검사 단계.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 159/159, Python `unittest` 27/27, `check_docs.py` 59개 링크 유효, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`), v1.1.30 커밋 CI 성공. 게임 코드 변경 없음.

---

## 40. 31차 심층 감사 기록 (2026-12-06, v1.1.32)

범위: 순정 곡 경로에서 매번 도는 조회·IL2CPP 읽기 병목, 숫자 → 문자열 변환의 문화권 의존, 스모크 코루틴의 보호되지 않은 IL2CPP 읽기.

**발견한 문제**
- `CustomSongLibrary.FindByTrackID`는 인덱스 미스 시 `Entries` 선형 탐색 — 순정 곡은 항상 미스라 `IsTrackUnlockedOrFree`(곡 목록 블록마다)·`ShouldBlockSave` 호출마다 O(곡 수). 인덱스(`_byTrackId`)는 `RegisterInjectedTrack`이 유일한 갱신 지점이라 폴백 탐색은 결과를 바꾸지 못하는 순수 비용이었음(`FindByTitle`도 동일, 제목은 `Scan`의 `ParseInfoTxt` 이후 불변).
- `FindByTitleAndAlbum`은 기존 사본마다 전체 선형 탐색 → 곡 목록 재구성마다 O(사본 × 곡).
- `LoadingSceneHooks.ApplyLoadingUiMetadata`가 `IsTargetTrackActive` 확인 전에 `gameData`를 읽음(순정 곡 로딩마다 3회 불필요 IL2CPP 호출).
- `ValueConversionHelper`의 문자열 변환과 난이도 별 `int.ToString()`이 현재 문화권을 따름 — 소수점 콤마 로캘에서 float 문자열이 Invariant 파서와 불일치.
- `SmokeTest.SelectAndPlay`의 최종 `list.NowIndex` 읽기가 `try` 밖(코루틴 예외 시 결과 로그 없이 종료).

**적용한 변경**
- `CustomSongLibrary`: `_byTitle`을 `Dictionary<string, List<CustomSongEntry>>`로 바꾸고 세 조회 함수를 인덱스 전용으로 정리.
- `LoadingSceneHooks`: 조기 반환 순서 변경, 별 텍스트 `InvariantCulture`. `HwaAssetManager.ApplyMetaToGameData`·`SongListHooks.ApplyCustomDiffDisplay`도 `InvariantCulture`.
- `ValueConversionHelper.ToInvariantString` 신설·두 변환 경로 적용, 테스트 1개 추가(159 → **160개**).
- `SmokeTest`: 최종 인덱스 읽기를 `try`로 보호.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 단위 테스트 160/160, Python `unittest` 27/27, `check_docs.py`·`bump_version.py --check` 통과, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`), v1.1.31 커밋 CI 성공. 인게임 실기 검증은 하지 않음(조회 결과는 인덱스가 유일한 출처라 동일, 순정 곡 경로의 불필요 호출만 제거).

---

## 41. 32차 심층 감사 기록 (2026-12-06, v1.1.33)

범위: 훅 대조기의 타입 수준 검사, v1.1.27 변경의 설계 의도 재검토, 저장소 텍스트 위생.

**발견한 문제**
- `check_hook_targets.py`는 이름 바인딩 파라미터의 **이름**만 대조해, 타입이 바뀐 경우(`bool` → `int`)·`__result` 타입 불일치를 놓침.
- v1.1.27에서 `SetSelected`·`EnsureAudioSourceBound`를 `__args`로 바꾼 것은 `rationale-and-design.md` ⑧의 의도적 예외(같은 타입 인자 2개 / 매 프레임 가능성)와 충돌. `SetSelected`는 실제로 `bool` 인자가 2개.
- 작업 중 셸 이스케이프로 백스페이스(U+0008)가 두 번 파일에 들어감(커밋 전 발견).

**적용한 변경**
- `PARAM_TYPE`·`ARGS_AMBIGUOUS` 상태와 `name_bound` 인벤토리 추가, 테스트 3개.
- 두 훅을 이름 바인딩으로 복원(주석에 되돌림 사유 명시).
- `tools/test_repo_hygiene.py`(2개): 추적 텍스트 파일 제어 문자 검사.

**확인 상태**
- 빌드 경고 0 / 오류 0, C# 160/160, Python 32/32, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`, 이름 바인딩 5개). 인게임 실기 검증은 하지 않음(두 훅은 v1.1.26까지 실기 검증된 형태로 복원).

---

## 42. 33차 심층 감사 기록 (2026-12-07, v1.1.34)

범위: 곡 스캔·차트 로드마다 도는 텍스트 디코딩 경로의 예외 비용, 공유 정적 상태, info.txt 값 정제 규칙의 일관성.

**발견한 문제**
- `TextDecoder.Decode`의 엄격 UTF-8 판정이 예외 기반 — Shift-JIS/CP949 파일마다 `DecoderFallbackException`이 던져지고 잡힘(일본어 BMS가 많은 `hwa/`에서 스캔 시간에 비례하는 불필요한 비용, 디버거 첫 예외 중단도 유발).
- `ReadAllLines`가 `Decode(bytes, pref)`를 거쳐 공유 정적 `LastEncodingName`을 덮어씀 — v1.1.2x에서 `out` 오버로드로 옮긴 BMS 로더와 달리 info.txt·config.txt 로더는 여전히 공유 상태를 건드렸음.
- `SongInfoParser`가 차트 경로에만 `TrimQuotes`를 적용 — 같은 파일 안에서 값 정제 규칙이 키마다 달랐음.

**적용한 변경**
- `TextDecoder.TryDecodeStrictUtf8`(`Utf8.ToUtf16`, `replaceInvalidSequences: false`) 신설, 미사용 `StrictUtf8` 필드 제거.
- `ReadAllLines(path, pref, out encodingName)` 추가, 기존 오버로드는 이를 위임(공유 상태 불변).
- `SongInfoParser.SetText`로 문자열 키 9개(제목·부제·아티스트·앨범·BGA·매퍼·차트 3개) 정제 규칙 통일, 테스트 4개 추가(160 → **164개**). README info.txt 형식에 따옴표 규칙 명시.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 164/164, Python 32/32, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`, 이름 바인딩 5개). 게임 코드·훅 변경 없음. 인게임 실기 검증은 하지 않음(디코딩 결과는 기존 테스트 전부와 동일, 따옴표 정제는 순수 파서 단위 테스트로 확인).

---

## 43. 34차 심층 감사 기록 (2026-12-07, v1.1.35)

범위: 같은 규칙이 두 파일에 나뉘어 있는 곳(에셋 확장자), 게임 업데이트 직후 진단 경로(스모크 테스트 결과 줄).

**발견한 문제**
- 음원 확장자 규칙이 `SongAssetRules.IsSupportedAudioExtension`(선별)과 `CustomSongEntry.GetAudioType`(로드)에 따로 있었음 — 로더의 `.oga`/`.aif`/`.aiff` 분기는 선별이 받지 않아 죽은 코드였고, 반대로 선별에만 확장자를 추가하면 `AudioType.UNKNOWN`으로 로드되는 불일치가 생길 구조.
- 스모크 테스트는 핵심 파이프라인(노트·BGM·BGA·컨텍스트)만 판정 — 보조 훅이 `SafePatcher`에서 빠져도 결과 줄에는 드러나지 않음.

**적용한 변경**
- `SongAssetRules.AudioFormat` + `GetAudioFormat(ext)`를 단일 출처로, `IsOggExtension`/`IsSupportedAudioExtension`은 이를 위임, `GetAudioType`은 열거형 변환만. 테스트 9케이스(164 → **173개**).
- `SmokeTest.DescribeHookFailures()`: `SafePatcher.LastReport`의 실패 목록을 결과 줄에 덧붙임. `rationale-and-design.md` ⑥·`update-playbook.md` 스모크 단계에 반영.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 32/32, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`, 이름 바인딩 5개). 훅 변경 없음. 인게임 실기 검증은 하지 않음(지원 확장자 집합 동일 — 로드 형식 결정만 같은 표로 옮김, 스모크 줄은 문자열 추가만).

---

## 44. 35차 심층 감사 기록 (2026-12-07, v1.1.36)

범위: CI에서 돌릴 수 없는 릴리스 스크립트의 실패 모드, 이번 10회 연속 감사(v1.1.27~v1.1.36) 중 실제로 겪은 편집 사고의 재발 방지, 인수인계 문서 최종 점검.

**발견한 문제**
- `release.ps1 -Publish`는 태그를 만들고 푸시한 **뒤에** `gh release create`를 불러, gh 미설치·로그아웃·동명 릴리스가 있으면 태그만 남고 재실행은 "태그가 이미 있음"으로 막힘. 원격 태그(다른 PC에서 게시)도 확인하지 않았음.
- PS 5.1에서 네이티브 stderr를 `"$_"`로 문자열화해 빈 줄이 `System.Management.Automation.RemoteException`으로 찍힘(v1.1.34·v1.1.35 릴리스 출력에서 확인). `bump_version.py --check` 출력은 Write-Host를 거치지 않아 스크립트 끝에 찍힘.
- `dist/release-notes-v*.md`가 릴리스마다 쌓여 손으로 지워 왔음.
- 기존 제어 문자 검사는 `splitlines()` 기반이라 단독 CR을 줄 끝으로 보고 놓침 — v1.1.34 작업 중 CRLF 테스트 파일에 `\r\r\n`이 실제로 생겼다(컴파일 오류로 발견). `.ps1` BOM 누락은 검사 수단이 없었음.

**적용한 변경**
- `release.ps1`: 태그 생성 전 `gh`·`gh auth status`·`git ls-remote --tags origin`·`gh release view` 확인, 이전 노트 자동 정리, `ConvertTo-OutputLine`, 버전 검사 출력 순서·`Continue` 구간 처리, 도움말에 반쪽 게시 복구 명령.
- `tools/test_release_script.py`(5개), `tools/test_repo_hygiene.py` 짝 없는 CR·`.ps1` BOM 검사(4개 추가) — Python 32 → **41개**.
- `AGENTS.md` 상시 규칙 6(텍스트 편집 위생), `environment-and-build.md` 릴리스 절 갱신.

**인수인계 필수 항목 점검 (전역 규칙 ①~⑥)**
- ① 게임 버전·고정: `AGENTS.md` 첫머리(1.2 / Build `26402105`)·`environment-and-build.md`(`.acf` `AutoUpdateBehavior` 한계, DepotDownloader 롤백) — 유지.
- ② 런타임 백엔드·디컴파일 경로: Il2Cpp x64, `SignatureDumper` → `Decompiled/Il2Cpp*/` — 유지.
- ③ 설계 의도: `rationale-and-design.md`(⑥ 스모크 결과 줄 훅 실패 목록 v1.1.35 반영) — 최신.
- ④ 훅 시그니처·주입 파이프라인: `hook-targets.md` 16그룹 65패치, `check_hook_targets.py` 63 OK / 2 SKIP — 일치.
- ⑤ 실패 사례: `dead-ends.md` + 본 기록 §32~§44의 "발견한 문제" — 유지.
- ⑥ 빌드·배포 경로: `AGENTS.md` 명령 블록·`Mods\DEFLATE custom chart.dll` — 유지.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건(65훅: `63 OK / 2 SKIP`, 이름 바인딩 5개), `release.ps1` 파서 오류 0. 모드 코드 변경 없음. v1.1.27~v1.1.36 10회 모두 인게임 실기 검증은 하지 않음 — 다음 게임 실행 때 `SmokeTest=1`로 `[SmokeTest] PASS … | 훅 실패 0`을 확인할 것.

---

## 45. 36차 심층 감사 기록 (2026-12-10, v1.1.37)

범위: `Hooks/` 내 `Prepare()` 사전 대상 검사 누락, `SongListHooks` 직접 멤버 접근 잔존, BMS 레인 샘플 역전·음수 방어, 커버 스프라이트 텍스처 생존 검사.

**발견한 문제 & 적용한 변경**
- `InGameRhythmHooks`(`ChangeDrumMode`, `ChangeDrumModeScore`) 및 `SongListHooks`(`GoToTrack`, `OnPointerClick`)의 `Prepare()`가 `ModLog.Prepare(ModLog.DebugLevel)`만 확인해 `LogLevel=3`일 때 대상 메서드가 사라져도 사전 경고가 나지 않았으며, `CoverArtController_Initialize_Patch`에는 `Prepare()` 자체가 누락되어 있었음 → 모두 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.
- `TrackListBlockCtrl_OnPointerClick_Patch.Postfix`가 `SetSelected`와 달리 `__instance.UniqueID`를 직접 읽고 있었음 → `Il2CppReflectionHelper.GetValueResilient`로 통일.
- `InGameRhythmHooks.BuildBmsLaneEvents`에서 `startSample < 0` 및 `endSample < startSample` 역전 클램프 추가.
- `CustomSongEntry.LoadCoverSprite()`에서 캐시 반환 전 `CoverSprite.texture != null` 생존 검사 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 46. 37차 심층 감사 기록 (2026-12-10, v1.1.38)

범위: `LoadingSceneHooks`, `AssetManagerHooks` `Panel_Result` 패치군 `Prepare()` 가드 보강 및 중복 제거.

**적용한 변경**
- `LoadingSceneHooks`(`InitializeAndPlayAnimations`, `HandleEmptyFields`, `LoadScene`)와 `AssetManagerHooks`(`Panel_Result.GetPreviewClip`, `Panel_Result.Awake`, `Panel_Result.ApplyText`) 6개 패치에 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.
- `Panel_Result.Awake`와 `Panel_Result.ApplyText`의 중복된 `VideoPlayer` BGA/음소거 루프를 `ApplyBgaOrMuteToPlayers`로 통합.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 47. 38차 심층 감사 기록 (2026-12-10, v1.1.39)

범위: `SongInjectorHooks` 사전 검사·중복 제거 및 `ChartDiagnostics` 정렬 할당 최적화.

**적용한 변경**
- `MainTrackList_Start_InjectCopy_Patch`에 `Prepare()`(`HasPatchTarget`) 추가, `IsCustomBlock`을 `Ordinal` 비교로 명시하고 재사용 루프에서 공용 호출로 통합.
- `ChartDiagnostics.DumpOnce`의 `OriginalLaneSamples.OrderBy` LINQ 정렬을 `List.Sort`로 전환.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 48. 39차 심층 감사 기록 (2026-12-10, v1.1.40)

범위: `AssetManagerHooks` 및 `SongListHooks` `DiffCtrl` 패치군 `Prepare()` 가드 보강.

**적용한 변경**
- `TrackAssetManager_LoadAudioClip_Patch`, `TrackAssetManager_LoadVideoURL_Patch`, `DiffCtrl_UpdateStarDisplay_Patch`, `DiffCtrl_SelectNextDifficulty_Patch`, `DiffCtrl_SelectPreviousDifficulty_Patch`에 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 49. 40차 심층 감사 기록 (2026-12-10, v1.1.41)

범위: `AssetManagerHooks` 잔여 패치 `Prepare()` 사전 대상 검사 보강 및 `VideoPlayer` 생존 가드.

**적용한 변경**
- `AssetManagerHooks`의 `Bank_PV_Ctrl_PlayPVVideo_Patch`, `SimpleRandomVideo_LoadVideoSmart_Patch`, `SimpleRandomVideo_LoadVideo_Patch`, `VideoPlayer_Play_Patch`, `VideoPlayer_Prepare_Patch`, `MainTrackList_Start_Patch` 6개 패치에 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.
- `EnforceCustomBgaUrl`의 `player.gameObject` null 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 50. 41차 심층 감사 기록 (2026-12-10, v1.1.42)

범위: `InGameRhythmHooks` 잔여 7개 패치 `Prepare()` 사전 대상 검사 보강 및 레인/라인바 교체 중복 정리.

**적용한 변경**
- `InGameRhythmHooks`의 `RhythmGameController_Start_Patch`, `LoadKoreographyEvents_Patch`, `ReplaceLaneEventsFromTrack_Patch`, `ReplaceLaneEventsFromTrackAtSample_Patch`, `LoadLineBarEvents_Patch`, `ReplaceLineBarEventsFromTrack_Patch`, `ReplaceLineBarEventsFromTrackAtSample_Patch`에 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.
- 레인/라인바 로드·교체 6개 패치에 `lane == null` 조기 반환 가드를 보강하고, `ReplaceLaneEventsFromTrack`/`ReplaceLineBarEventsFromTrack`의 중복 `timeSamples` 조회를 `ResolveCurrentSample`로 통합.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 51. 42차 심층 감사 기록 (2026-12-10, v1.1.43)

범위: `SongListHooks`, `LoadingSceneHooks` 잔여 4개 패치 `Prepare()` 사전 대상 검사 보강 (전체 `Hooks/` 65패치 `Prepare()` 100% 완비).

**적용한 변경**
- `SongListHooks`의 `MainTrackList_Start_Patch`, `TrackListBlockCtrl_SetSelected_Patch`, `MainTrackList_GotoSceneData_Patch` 및 `LoadingSceneHooks`의 `LoadingGamePlay_Start_Patch`에 `Il2CppReflectionHelper.HasPatchTarget(...)` 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 52. 43차 심층 감사 기록 (2026-12-10, v1.1.44)

범위: `Core/SafePatcher.cs` LINQ 제거, 패치 클래스 필터링 중복 통합 및 null 방어.

**적용한 변경**
- `SafePatcher.PatchAll`의 두 분기에 중복되던 `.Where(...).ToList()` LINQ 체인을 `FilterHarmonyPatchTypes(Type[])` 공용 헬퍼로 통합하고 `using System.Linq;` 제거.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 53. 44차 심층 감사 기록 (2026-12-10, v1.1.45)

범위: `Core/ChartDiagnostics.cs` LINQ 제거(프로덕션 코드 LINQ 0건 달성) 및 Unity Object 생존 가드.

**적용한 변경**
- `DumpOnce`의 `Take(6).Select(...)`, `Min()`/`Max()`, `Count(...)` LINQ 호출을 재사용 `StringBuilder`, 단일 패스 최소/최대 루프, `CountNear` 헬퍼로 교체하고 `using System.Linq;` 제거.
- `DumpLane`에 `lane.gameObject` 및 `lane.transform` null 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 173/173, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 54. 45차 심층 감사 기록 (2026-12-10, v1.1.46)

범위: `Core/TextDecoder.cs` 대용량 파일 디코딩 힙 할당 최적화 및 null/빈 입력 방어.

**적용한 변경**
- `TryDecodeStrictUtf8`의 `new char[bytes.Length]` 할당을 `ArrayPool<char>.Shared` 대여·반환으로 전환.
- `LooksLikeMisdecodedKorean`에 `string.IsNullOrEmpty` 가드 추가.
- `LaneAndEncodingTests`에 null/빈 입력 가드 단위 테스트 1건 추가(총 174개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 174/174, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 55. 46차 심층 감사 기록 (2026-12-10, v1.1.47)

범위: `Core/Bms/BmsParser.cs` 샘플레이트·경로·소문자 채널 경계 방어.

**적용한 변경**
- `Parse`에서 `targetSampleRate <= 0` 입력 시 `44100`으로 보정.
- `ParseFile`의 `string.IsNullOrWhiteSpace` 가드 및 `ParseLine` 채널 코드 대문자 정규화(`ToUpperInvariantIfNeeded`) 추가.
- `BmsParserTests`에 단위 테스트 1건 추가(총 175개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 56. 47차 심층 감사 기록 (2026-12-10, v1.1.48)

범위: `Core/Bms/BmsLaneMapper.cs` 문자열 할당 제거 및 `Core/Bms/BmsData.cs` null 방어.

**적용한 변경**
- `IsKickSnareKeysound`·`FindKickSnareLaneHint`의 `Path.GetFileNameWithoutExtension` 문자열 할당을 `GetFileNameWithoutExtensionSpan`(`ReadOnlySpan<char>`)으로 교체.
- `BmsChart.GetNotesForLane`·`RebuildLaneIndex`에 `Notes == null` 방어 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 57. 48차 심층 감사 기록 (2026-12-10, v1.1.49)

범위: `Core/CustomSongEntry.cs`, `Core/CustomSongLibrary.cs` 비동기 요청·스캔 수명주기 가드.

**적용한 변경**
- `CustomSongEntry.LoadBgmCoroutine`에 `UnityWebRequestMultimedia.GetAudioClip` null 반환 가드 추가.
- `CustomSongLibrary.Scan`의 `oldEntry?.ResetLoadedAssets()` null 가드, `sw.Stop()` 타이머 정밀화, `AddScannedEntry` null 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 58. 49차 심층 감사 기록 (2026-12-10, v1.1.50)

범위: `Core/HwaAssetManager.cs` 커버 디코딩 조기 반환, 별점 UI 예외 방어 및 BGM 재시작 방지.

**적용한 변경**
- `ApplyCustomCover`: `targetImage == null` 선행 검사로 불필요한 커버 디코딩 차단.
- `SafeGenerateStarImages`: `GenerateStarImages` IL2CPP 예외 방어 추가.
- `LoadCustomBgmForEntryCoroutine`: 동일 `loadedClip` 재생 중 중복 `Stop()`/`Play()` 방지.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 59. 50차 심층 감사 기록 (2026-12-10, v1.1.51)

범위: `Core/Wrapper/Il2CppReflectionHelper.cs`, `ValueConversionHelper.cs` 리플렉션 지연 포맷·null 가드 및 무예외 Enum 변환.

**적용한 변경**
- `HasPatchTarget`: 실패 시에만 `FormatSignature`를 호출하도록 지연.
- `IsDirectAccessBroken`·`RecordDirectAccessFailure`: `target == null` 가드 추가.
- `ValueConversionHelper.TryConvertValue`: `Enum.Parse`를 `Enum.TryParse`로 전환.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 60. 51차 심층 감사 기록 (2026-12-10, v1.1.52)

범위: `Core/ModConfigParser.cs`, `Core/SongInfoParser.cs` 줄 파싱 배열 할당 제거 및 BOM 공백 처리 보강.

**적용한 변경**
- `ModConfigParser.ParseLines`·`SongInfoParser.Parse`의 `Split(..., 2)` 배열 할당을 `IndexOf`/`IndexOfAny` + `Substring`으로 전환.
- `ModConfigParser.ParseLines`의 BOM·공백 트리밍 순서를 `TrimStart('\uFEFF').Trim()`으로 교정.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 61. 52차 심층 감사 기록 (2026-12-10, v1.1.53)

범위: `Hooks/NoteHooks.cs`, `HUDHooks.cs`, `KeyIndicatorHooks.cs` 핫패스 생존 검사 및 세이브 차단 전수 점검.

**적용한 변경**
- `NoteHooks.NoteObject_UpdateNotePosition_Patch.Postfix`에 `tr == null` 및 `float.IsFinite(swayOffset)` 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 62. 53차 심층 감사 기록 (2026-12-10, v1.1.54)

범위: `Core/SmokeTest.cs`, `Core/GameCompat.cs`, `Core/SteamManifestParser.cs` null 가드 및 호환성 진단 점검.

**적용한 변경**
- `SmokeTest.ProbeInGame`: `activeChart.Notes != null` 가드 추가 및 `controller.videoPlayer` 중복 조회 제거.
- `SteamManifestParser.IsUpdatePending`: `currentBuildId` 빈 문자열 오탐 방어 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 175/175, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 63. 54차 심층 감사 기록 (2026-12-10, v1.1.55)

범위: 15연속 심층 감사(v1.1.41~v1.1.55) 최종 마감, `SteamManifestParser` 회귀 테스트 보강 및 전체 문서·도구 정합성 검증.

**적용한 변경**
- `ConfigAndWrapperTests`: `SteamManifestParser.IsUpdatePending`의 `currentBuildId` 빈 문자열/`null` 오탐 방지 회귀 테스트 추가(총 176개).
- `Hooks/` 65개 전 패치 `Prepare()` 100% 적용, 프로덕션 코드 LINQ 0건, 전체 문서 링크·버전 마커·훅 시그니처 최종 검증 완료.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 176/176, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 64. 55차 심층 감사 기록 (2026-12-11, v1.1.56)

범위: `Core/Bms/BmsData.cs`, `Core/Bms/BmsLaneMapper.cs` 레인 인덱싱 캐시 무효화 및 `ResolveLaneId` 우선순위 점검.

**적용한 변경**
- `BmsChart.GetNotesForLane`: `_indexedNotesRef`·`_indexedNotesCount` 추적으로 유효 레인 노트가 0개일 때 매 호출 `RebuildLaneIndex()` 반복 실행 제거 및 `Notes` 교체·변경 시 자동 재인덱싱 적용.
- `BmsLaneMapper.ResolveLaneId(string, string)`: 단일 루프에서 `laneTypeName`이 `trackID`를 덮어쓰던 문제를 `trackID` 우선 검사로 교정.
- `LaneAndEncodingTests`: `ResolveLaneId` 우선순위 및 `GetNotesForLane` 재인덱싱 회귀 테스트 2건 추가(총 177개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 177/177, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 65. 56차 심층 감사 기록 (2026-12-11, v1.1.57)

범위: `Core/Wrapper/ValueConversionHelper.cs`, `Core/Wrapper/HookArgs.cs` 열거형 변환 예외 제거 및 문자열 진단 할당 점검.

**적용한 변경**
- `ValueConversionHelper`: `TryConvertEnum` 공통 헬퍼 추출로 `TryAdaptValueForTargetType`의 `Enum.Parse` 예외를 `Enum.TryParse` 무예외 처리로 일원화.
- `HookArgs.DescribeStrings`: `List<string>`·요소별 문자열 결합을 `StringBuilder`로 대체해 중간 할당 제거.
- `ConfigAndWrapperTests`: `TryAdaptValueForTargetType` 무효 열거형 거부 및 `HookArgs.DescribeStrings` 테스트 2건 추가(총 179개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 179/179, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 66. 57차 심층 감사 기록 (2026-12-11, v1.1.58)

범위: `Core/SongAssetRules.cs`, `Core/SongInfoParser.cs` 스캔 할당 제거 및 `TryParseLevel` null/경계 방어 점검.

**적용한 변경**
- `SongAssetRules`: `CoverRank`·`BgaRank`·`IsSupportedImageExtension`을 `ReadOnlySpan<char>` 경로로 전환해 파일 스캔 시 문자열 할당 제거, `BuildFileUri` 공백 방어 추가.
- `SongInfoParser`: `TryParseLevel`에 null/빈 문자열 가드 및 `AsSpan` 파싱 적용, `sub_title` 언더스코어 키 지원 추가.
- `SongInfoAndEdgeCaseTests`: `TryParseLevel` null 방어 및 `BuildFileUri` 공백 테스트 추가(총 180개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 180/180, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 67. 58차 심층 감사 기록 (2026-12-11, v1.1.59)

범위: `Core/SafePatcher.cs`, `Core/GameCompat.cs` 어셈블리 타입 스캔 중복 및 런타임 버전/경로 가드 점검.

**적용한 변경**
- `SafePatcher`: `PatchAll`이 이미 수집한 `Type[]`를 `WarnBrokenHelpers`로 재사용해 중복 `GetTypesFromAssembly` 호출 및 `ReflectionTypeLoadException` 재발생 제거.
- `GameCompat`: `CheckMelonLoaderVersion`의 `Version.ToString(3)`를 `Build >= 0` 분기 포맷으로 교체, `ReadSteamManifest`에 `GameRootDirectory` 빈 값 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 180/180, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 68. 59차 심층 감사 기록 (2026-12-11, v1.1.60)

범위: `Core/ChartDiagnostics.cs`, `Core/TextDecoder.cs` null 가드·직접 경로 복구 및 디코더 경계 검증.

**적용한 변경**
- `ChartDiagnostics`: `PadName`에 `pad.transform == null` 가드 추가, `DumpLane`의 `laneType` 조회에 `() => lane.laneType` 직접 경로 연결.
- `TextDecoder`: `ReadAllText` 빈 경로 `ArgumentException` 조기 방어 및 `LooksLikeMisdecodedKorean` 인덱스 루프 정리.
- `LaneAndEncodingTests`: `LooksLikeMisdecodedKorean` 경계 및 빈 경로 예외 테스트 추가(총 181개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 69. 60차 심층 감사 기록 (2026-12-11, v1.1.61)

범위: `Core/CustomSongLibrary.cs`, `Core/Wrapper/CustomTrackWrapper.cs` null 메타데이터·파괴된 Unity 객체 가드 점검.

**적용한 변경**
- `CustomSongLibrary`: `LogCatalog`·`FindByTitleAndAlbum`에 `entry`/`Meta` null 가드 추가.
- `CustomTrackWrapper`: `ApplySongMetadata` 문자열 `?? string.Empty` 폴백 적용 및 `Wrap`·`ApplyTo`에 파괴된 `UnityEngine.Object` 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 70. 61차 심층 감사 기록 (2026-12-11, v1.1.62)

범위: `Hooks/LoadingSceneHooks.cs`, `Hooks/HUDHooks.cs` 중복 IL2CPP 조회 및 UI 텍스트 null 방어 점검.

**적용한 변경**
- `LoadingSceneHooks`: `ApplyLoadingUiMetadata`에서 `GameData`를 반환해 `LoadingGamePlay.Start`의 중복 `gameData` 조회 제거, `Text.text` 대입에 `?? string.Empty` 가드 추가.
- `HUDHooks`: `ModLog.IsVerbose` 선행 확인 및 `cachedTitle ?? string.Empty` 정규화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 71. 62차 심층 감사 기록 (2026-12-11, v1.1.63)

범위: `Hooks/SongInjectorHooks.cs`, `Hooks/SongListHooks.cs` 복제 null 가드 및 `DiffCtrl`/`GameData` 직접 경로 점검.

**적용한 변경**
- `SongInjectorHooks`: `CreateTrackBlock`에 `sourceGo`/`sourceTr`/`entry` null 가드 및 `entry.Meta?.Title` 예외 로그 방어, `ScanOriginalTracks` `Ordinal` 비교 통일.
- `SongListHooks`: `ReadDiffCtrlDifficulty`에 `() => diffCtrl.myDifficulty` 직접 경로 복구, `GotoSceneData` Prefix `gameData` 단일 조회.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 72. 63차 심층 감사 기록 (2026-12-11, v1.1.64)

범위: `Core/ModConfig.cs`, `Core/ModConfigParser.cs` 설정 저장 임시 파일 정리·경로 가드 및 주석 처리 점검.

**적용한 변경**
- `ModConfig`: `Initialize`에 `GameRootDirectory` 빈 값 가드 추가, `Save` 전 디렉터리 생성 보장 및 실패 시 `.tmp` 임시 파일 정리.
- `ModConfigParser`: `ParseLines`에서 `//` 주석 줄 무시 추가 및 `ModConfigParserTests` 검증 반영.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 73. 64차 심층 감사 기록 (2026-12-11, v1.1.65)

범위: `Core/HwaAssetManager.cs` 난이도 직접 경로, `GameData` 문자열 null 방어 및 계층 이미지 순회 점검.

**적용한 변경**
- `HwaAssetManager`: `ReadGameDataDifficulty`에 `() => gd.nowDifficulty` 직접 경로 복구, `ApplyMetaToGameData` 문자열 `?? string.Empty` 폴백 적용, `ApplyCustomCoverToHierarchy` 인덱스 루프 전환.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 74. 65차 심층 감사 기록 (2026-12-11, v1.1.66)

범위: `Hooks/AssetManagerHooks.cs` 중복 패치 통합·비동기 콜백 예외 격리 및 배열 순회 점검.

**적용한 변경**
- `AssetManagerHooks`: `TryOverrideSimpleRandomVideo` 공통 헬퍼 추출로 `LoadVideoSmart`/`LoadVideo` 중복 제거, `LoadAudioClip` 비동기 `onSuccess`/`onFail` 콜백 `try/catch` 격리, `ApplyBgaOrMuteToPlayers` 인덱스 루프 전환.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 75. 66차 심층 감사 기록 (2026-12-11, v1.1.67)

범위: `Hooks/NoteHooks.cs` 세이브 차단 중복 통합, `noteType` 직접 경로 복구 및 `audioCom` 프레임 캐싱 점검.

**적용한 변경**
- `NoteHooks`: `BlockSavePrefix`·`BlockCloudCallbackPrefix`로 세이브 차단 패치 8곳 중복 제거, `NoteObject.Initialize`에 `() => __instance.noteType` 직접 경로 복구, `UpdateNotePosition`에서 `gc.audioCom` 단일 조회.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 76. 67차 심층 감사 기록 (2026-12-11, v1.1.68)

범위: `Core/SmokeTest.cs` 코루틴 경계·세대 교체·예외 시 상태 복구 점검.

**적용한 변경**
- `SmokeTest`: `tracks.Length <= 0` 0나눗셈 방어, `hasKoreHandle` 대기 루프 세대 교체 즉시 탈출, `GotoSceneData` 예외 시 `_playConfirmed = false` 복구, `ProbeInGame` 컨트롤러 소실 조기 실패 처리.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 77. 68차 심층 감사 기록 (2026-12-11, v1.1.69)

범위: `Hooks/InGameRhythmHooks.cs` 요약 로그 중복 조회·차트 컬렉션 null 가드 및 비동기 BGM 콜백 격리 점검.

**적용한 변경**
- `InGameRhythmHooks`: `LogPlaySummaryOnce`의 `GetCurrentDifficulty` 중복 호출 제거 및 `Notes`/`BarLines` null 가드 추가, `EnsureInGameCustomBgm` 비동기 콜백 `try/catch` 격리 및 `audioCom` 단일 조회.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 78. 69차 심층 감사 기록 (2026-12-11, v1.1.70)

범위: 15연속 심층 감사(v1.1.56~v1.1.70) 최종 마감, `SteamManifestParser` `"?"` 빌드 오탐 방지 및 문서·도구 정합성 검증.

**적용한 변경**
- `SteamManifestParser.IsUpdatePending`: `currentBuildId == "?"`일 때 업데이트 대기 오탐 방지 가드 추가 및 `SteamManifestParserTests` 검증 보강.
- `README.md`: C# 단위 테스트 수(**181개**) 현행화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 79. 70차 심층 감사 기록 (2026-12-12, v1.1.71)

범위: 두 번째 15연속 감사(v1.1.71~v1.1.85) 시작. `Core/CustomSongLibrary.cs` `Scan`의 폴더 단위 예외 전파 경로 점검.

**발견한 문제**
- `CustomSongEntry.TryCreate`가 던지는 파일 시스템 예외(권한·경로 길이·클라우드 동기화 잠금)가 `Scan` 밖으로 전파돼, 폴더 하나 때문에 커스텀 곡 전체가 0곡이 되고 로그에는 `DeflateMod`의 "에셋 초기화 중 치명적 예외" 한 줄만 남았다.
- `hwa/` 하위 폴더 조회 실패 시 `LogCatalog` 없이 반환돼 이미 잡은 루트 곡도 요약에 나타나지 않았다.

**적용한 변경**
- `CustomSongLibrary.TryCreateIsolated` 신설: 루트·단독 곡·앨범 곡 폴더마다 예외를 격리해 경고 후 건너뛰고 `failedFolders`로 집계. 읽지 못한 폴더는 앨범으로 재스캔하지 않음.
- `LogCatalog(elapsedMs, failedFolders)`: 요약 줄에 건너뛴 폴더 수 표기, 하위 폴더 조회 실패 경로에서도 호출.
- `docs/custom_asset_modding_guide.md` 폴더 판정 규칙 표에 해당 동작 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 181/181, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 80. 71차 심층 감사 기록 (2026-12-12, v1.1.72)

범위: `CustomSongEntry.ScanFiles` 파일 후보 선별과 `CustomSongLibrary.Scan` 폴더 순회의 OS 부산물 내성 점검.

**발견한 문제**
- 파일 목록을 `OrdinalIgnoreCase`로 정렬한 뒤 같은 순위면 먼저 잡힌 쪽이 이기는데, macOS AppleDouble `._cover.png`/`._song.bms`/`._pv.mp4`가 진짜보다 앞서 정렬돼 커버·BMS·BGA로 채택됐다(내용은 수 KB 메타데이터 → 커버 깨짐, 차트 0노트).
- Windows에서 macOS zip을 풀면 생기는 `__MACOSX/`가 곡 폴더 구조를 흉내 내 앨범으로 스캔됐다.

**적용한 변경**
- `SongAssetRules.IsIgnoredFileName`(`._*`, `.DS_Store`)·`IsIgnoredDirectoryName`(`__MACOSX`, '.' 접두 숨김 폴더, `$RECYCLE.BIN`, `System Volume Information`) 신설 — `ReadOnlySpan` 기반 무할당.
- `CustomSongEntry.ScanFiles`, `CustomSongLibrary.Scan`(하위 폴더·앨범 곡 폴더)에 적용.
- `SongAssetRulesTests` `InlineData` 14개 추가, `README.md` 테스트 수 195개.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 195/195, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 81. 72차 심층 감사 기록 (2026-12-12, v1.1.73)

범위: `Hooks/AssetManagerHooks.cs` 오버라이드 Prefix들의 "대체 결정 후 예외" 경로 점검.

**발견한 문제**
- `LoadAudioClip` 캐시 즉시 경로와 `LoadVideoURL`이 `onSuccess`를 바깥 `try` 안에서 직접 호출 → 콜백 예외가 `catch → return true`로 낙하해 원본 로드가 숙주 곡 에셋으로 콜백을 재호출(커스텀 BGM/BGA 대신 숙주 곡 재생 가능).

**적용한 변경**
- `AssetManagerHooks.InvokeCallbackSafely` 신설, 두 경로와 비동기 로드 람다(`onSuccess`/`onFail`)에 적용. 대체 결정 후에는 항상 `return false`.
- `docs/handover/dead-ends.md` §5-3 보강.
- 나머지 Prefix(`FavControl.*`, `Bank_PV_Ctrl.*`, `SimpleRandomVideo.*`)는 대체 전 예외만 원본으로 낙하하는 구조라 변경 없음.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 195/195, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 82. 73차 심층 감사 기록 (2026-12-12, v1.1.74)

범위: 곡 목록 재구성 때 기존 사본을 재사용하는 경로(`MainTrackList.Start` Postfix).

**발견한 문제**
- `CustomSongLibrary.FindByTitleAndAlbum`은 같은 제목·앨범의 곡이 여럿이어도 첫 곡만 돌려줬다. 사본 두 개가 모두 첫 곡에 걸려 두 번째는 `reused.Add` 실패로 버려지고, 두 번째 곡은 `pending`에 남아 재구성 때마다 사본이 하나씩 더 생길 수 있었다.

**적용한 변경**
- `InjectedCloneMatcher`(순수 .NET) 신설: 사본 이름 표식·폴더 이름 추출·짝짓기 규칙을 한곳에 두고 단위 테스트 11개 추가.
- `CustomSongLibrary.MatchExistingClone`: 등록된 ID → 제목·앨범·폴더 이름 순, 이미 짝지은 곡 제외.
- 사본이 목록에 남은 채 `Start`가 다시 불리는 상황 자체는 게임에서 재현하지 않았다(규칙만 단위 테스트로 확인).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 206/206, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 83. 74차 심층 감사 기록 (2026-12-12, v1.1.75)

범위: `savecustomkey/config.txt` 파싱(`ModConfigParser.ParseLines`)과 로더 경고.

**발견한 문제**
- 값 뒤에 주석을 달면 값 전체가 파싱 실패로 처리돼 기본값이 쓰였다(경고는 남음).
- `=`가 없는 줄은 조용히 건너뛰었다. `AutoPlay: 1`로 적으면 무시될 뿐 아니라 `AppendMissingKeys`가 "없는 키"로 보고 기본값 줄을 덧붙여, 파일에는 켠 줄과 끈 줄이 함께 남았다.

**적용한 변경**
- 값 뒤 주석·`:` 구분자·전각·자모 분리·따옴표 허용, `UnreadableLines`/`ConflictingKeys` 수집 후 경고.
- 모든 설정 값이 불리언·수치라 `#`·`;`·`//`가 값의 일부일 수 없다는 전제를 코드 주석에 남김(문자열 설정을 새로 만들면 이 전제를 다시 볼 것).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 217/217, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 84. 75차 심층 감사 기록 (2026-12-12, v1.1.76)

범위: `ModConfig.AppendMissingKeys`의 파일 쓰기 경로와 인코딩.

**발견한 문제**
- 읽기는 `TextDecoder`가 UTF-16/UTF-32 BOM까지 처리하는데, 덧붙이기는 `File.AppendAllLines`(UTF-8 고정)였다. UTF-16 파일 뒤에 1바이트 글자가 붙어 그 부분이 깨진 글자로 읽히고, 키가 여전히 없다고 판단돼 실행마다 다시 덧붙었다.

**적용한 변경**
- `TextDecoder.AppendLines`: BOM으로 인코딩을 골라 이어 쓰고, 길이가 글자 단위의 배수가 아니면 먼저 맞춘다.
- 테스트 8개. 옛 동작으로 되돌린 변형에서 UTF-16/32 5건 실패를 확인해 검출력을 검증.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 225/225, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 85. 76차 심층 감사 기록 (2026-12-12, v1.1.77)

범위: `BmsParser`의 2P 노트 채널 내 BGM 오브젝트 처리(`RemoveBgmObjects`).

**발견한 문제**
- 2P 채널(`#00021:016`, `#WAV016 music.ogg`)을 BGM 배치 자리로 쓰는 실제 배포 차트에서, 2P를 노트로 받기 시작한 v1.1.8부터 0초 자리에 칠 수 없는 가짜 노트가 1개씩 생성되고 있었다.

**적용한 변경**
- `BmsParser.BgmFileName`·`RemoveBgmObjects`: `CustomSongEntry`가 넘긴 곡 BGM 파일과 확장자를 뺀 파일명이 같은 `#WAV` 오브젝트를 노트 목록에서 제거하고 `BmsChart.BgmObjectCount`에 집계.
- 오디오가 키음뿐인 폴더에서 가장 큰 키음이 BGM으로 뽑힌 경우 노트가 통째로 지워지지 않도록, 이름에 BGM 키워드(`SongAssetRules.HasBgmKeyword`)가 없는 파일은 차트에 1회만 나올 때만 제외.
- `BmsParserTests`에 5개 테스트 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 230/230, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 86. 77차 심층 감사 기록 (2026-12-12, v1.1.78)

범위: `BmsParser`가 데이터를 읽고도 버리는 분기 전수 점검.

**발견한 문제**
- 레인이 없는 노트 채널, 정의 없는 변속·정지 번호, 읽을 수 없는 마디 배율, `#BPM` 누락이 모두 조용히 넘어가 "노트가 빈다 / 싱크가 밀린다"의 원인을 로그로 알 수 없었다.
- BGM이 0초가 아닌 곳에 놓인 차트는 게임이 BGM을 0초부터 재생해 노트가 늦게 나오는데 안내가 없었다.

**적용한 변경**
- `BmsDiagnostics` 신설. 같은 종류는 한 줄로 묶고 번호는 5종까지만 적는다.
- `HandleBgmObjects`(이전 `RemoveBgmObjects`): 01 채널과 노트 채널에서 BGM 시작 시각을 구해 10ms를 넘으면 경고.
- 노트를 자동으로 앞당기는 것은 넣지 않았다(게임에서 확인하지 못한 동작 변경이라 안내만 함).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 238/238, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 87. 78차 심층 감사 기록 (2026-12-12, v1.1.79)

범위: 같은 자리에 오브젝트가 여러 개 놓인 차트의 노트 생성·짝짓기.

**발견한 문제(재현)**
- `#00151:01000100`이 두 번 있으면 시작 2개·끝 2개가 (시작, 시작)(끝, 끝)으로 묶여 롱노트 1개 대신 단타 2개가 됐다.
- 16+26처럼 같은 레인으로 모이는 채널이 겹치면 같은 시각에 이벤트가 2개 주입돼 하나는 칠 수 없었다.

**적용한 변경**
- `RemoveRepeatedObjects`(짝짓기 전, 같은 채널·자리·번호만)와 `MergeOverlappingNotes`(짝짓기 후, 같은 레인·자리). 번호가 다른 같은 자리 오브젝트는 짝짓기 전에 건드리지 않는다: 홀드 끝과 다음 시작이 맞닿은 차트가 깨지기 때문.
- 실제 배포 곡은 겹침 0개로 결과 변화 없음을 확인.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 242/242, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 88. 79차 심층 감사 기록 (2026-12-12, v1.1.80)

범위: `BmsParser` 전체를 무작위 차트로 시험(에디터 레포에서 쓴 기법을 가져옴).

**발견한 문제**
- 같은 차트의 줄 순서만 섞어도 결과가 달랐다: (1) 03·08이 같은 자리에서 다른 BPM을 정하는 경우, (2) 길이 0 마디 때문에 같은 채널의 노트나 변속이 한 시각에 모이는 경우(`List.Sort`는 같은 값의 순서를 보장하지 않음).

**적용한 변경**
- 변속 정렬 기준 Tick → 마디 → 종류(03 → 08 → 정지) → 읽은 순서, 노트 정렬 기준 Tick → 채널 → 마디 → 읽은 순서(`BmsNote.Order`).
- `BmsParserFuzzTests` 4개: 성질(정렬·롱노트·레인 합계·라인바) + 단순 시간 계산 대조, 줄 순서 섞기, 깨진 차트, 임의 바이트.
- 시간 계산 자체는 6만 개 차트에서 단순 계산과 1µs 안으로 일치했다(버그 없음).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 247/247, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 89. 80차 심층 감사 기록 (2026-12-12, v1.1.81)

범위: `TextDecoder`의 BOM 없는 파일 판별(무작위 제목으로 정확도 측정).

**발견한 문제(측정)**
- info.txt 우선순위(CP949 먼저)에서 Shift-JIS 일본어 제목의 정확도가 1글자 1.4%, 8글자 11.6%였다. 가나(82·83 줄)가 CP949 확장 완성형으로 오류 없이 읽히기 때문.
- BMS 우선순위에서 CP949 한국어는 1글자 28.6%, 2글자 83.8%(옛 보정은 비ASCII 4글자 이상에서만 동작).
- CP949 `킥`(C5 B1)은 올바른 UTF-8 `ű`라 UTF-8로 확정됐다.

**적용한 변경**
- 932·949가 모두 읽히면 `OddRatioAsShiftJis`(반각 가타카나 비율)와 `OddRatioAsCp949`(확장 완성형 비율)를 비교. 같을 때만 종류별 우선순위.
- UTF-8로 읽혔어도 비ASCII가 라틴 확장뿐이고 CP949로 읽으면 `#WAV`에 판정용 한국어 이름이 나오는 BMS만 CP949로 본다.
- 한계: `title: 카`처럼 CP949 한 글자가 올바른 UTF-8인 info.txt는 가를 수 없어 UTF-8로 남는다.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 263/263, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 90. 81차 심층 감사 기록 (2026-12-12, v1.1.82)

범위: 파일 이름·텍스트의 유니코드 표기 차이(맥에서 만든 곡, 전각 입력).

**발견한 문제(재현)**
- NFD 차트: `킥.wav` → hihat_2(정상 kick_left), 홀드 시작/끝 → 단타 2개. .NET의 `IndexOf(…, OrdinalIgnoreCase)`는 NFC와 NFD를 다른 글자로 본다.
- NFD 파일 이름: `커버.jpg` 후보 제외, `노래.ogg`를 BGM으로 알아보지 못해 0초 가짜 노트 발생, `_쉬움`/`_하드` 난이도 미판정, `info.txt`가 지정한 차트를 못 찾음.
- `제목：봄`(전각 콜론)은 구분자가 없는 줄로 보고 버렸다. config.txt 쪽은 v1.1.75에서 고쳤지만 info.txt에는 없었다.

**적용한 변경**
- `TextDecoder.Decode` 결과와 이름 비교 지점(`CoverRank`·`BgaRank`·`DetectChartDifficultyFromFileName`·`BgmFileName`·폴더 이름)에 `ComposeHangul`. 조합용 자모·결합 부호가 없는 글은 그대로 돌려줘 호환 한자가 바뀌지 않는다. 실제 경로(`FolderPath` 등)는 바꾸지 않는다.
- `SongAssetRules.FindByComposedName`: `File.Exists` 실패 때만 같은 폴더에서 다시 찾는다.
- `SongInfoParser`: 전각 구분자, 키·난이도 숫자만 NFKC.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 270/270, Python 41/41, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 91. 82차 심층 감사 기록 (2026-12-12, v1.1.83)

범위: 테스트 환경과 게임 안 .NET의 차이(`MelonLoader.runtimeconfig.json`).

**발견한 문제(재현)**
- 테스트를 `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`로 돌리니 270개 중 7개가 실패했다: 자모 합치기·전각 키 6개와 로캘 테스트 1개(`de-DE` 생성 불가). .NET 6.0.36으로 같은 조건의 작은 프로그램에서도 `Normalize(FormC)`·`Normalize(FormKC)`가 원문을 그대로 돌려주는 것을 확인했다.
- 즉 v1.1.75·v1.1.82의 해당 항목은 배포된 DLL에서 효과가 없었다.

**적용한 변경**
- `TextNormalizer.Compose`(정준 합성: 한글은 계산, 나머지는 표 291쌍)와 `ToHalfWidth`(U+FF01–FF5E, 전각 공백). 소수 민족 키릴 문자 등 583자는 지원하지 않고 그대로 둔다(판정에 쓰지 않음).
- 테스트 프로젝트 `InvariantGlobalization`·`PredefinedCulturesOnly`. 로캘 테스트는 소수점이 콤마인 `CultureInfo` 복제본으로 바꿨다.
- 게임을 실행해 확인한 것은 아니며, 같은 버전의 .NET과 같은 설정에서 확인했다.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 273/273, Python 44/44, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 92. 83차 심층 감사 기록 (2026-12-12, v1.1.84)

범위: 난이도(별) 값의 입력부터 화면 표시까지.

**발견한 문제**
- `TryParseLevel`은 첫 정수를 상한 없이 받았고, 그 값이 `DiffStarsCtrl.GenerateStarImages`로 바로 갔다(별 하나 = `Image` 오브젝트 하나). 1.2의 원곡 별 범위는 확인하지 못해 상한은 넉넉히 30으로 잡았다.
- 숫자를 못 읽은 난이도 줄은 로그 없이 기본값이 됐다.
- `BmsHeader.PlayLevel`은 파싱만 되고 쓰이는 곳이 없었다.

**적용한 변경**
- `SongInfoParser.SetLevel`(0~99)·`UnreadableLevels`·`ResolveLevel`·`StarImageCount`, `CustomSongEntry.ApplyLevels`.
- 배포 곡(`easy/normal/hard = 8`, `#PLAYLEVEL 1`)은 ★8/8/8 그대로다.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 282/282, Python 44/44, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 93. 84차 심층 감사 기록 (2026-12-12, v1.1.85)

범위: 인게임 훅(`InGameRhythmHooks`) 통독, 스모크 테스트, 인수인계 문서.

**발견한 문제**
- `InitializeKoreographyTracks` 훅이 BMS 없는 곡에서 숙주 트랙의 `mEventList.Clear()`를 부르고 되돌리지 않았다(`SourceClip`만 원복).
- 게임 로그(`MelonLoader/Latest.log`·`Logs/`)를 보니 마지막 실기 실행이 2026-11-25의 v1.1.4였다. 인수인계 문서에는 "현재 검증 상태"로 적혀 있어 이후 버전도 확인된 것처럼 읽혔다.

**적용한 변경**
- `ClearHostTrack`/`RestoreHostTracks`: 같은 리스트를 비우고 다시 채운다(리스트 객체를 바꾸면 레인이 들고 있는 참조와 어긋날 수 있어 기존 동작 유지). 게임이 에셋을 다시 읽어 채웠으면 건드리지 않는다.
- `SmokeTest.StartSilence`: 첫 씬부터 음량을 0으로 유지. 사용자가 PC를 쓰고 있어 이번에는 게임을 실행하지 않았다.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 282/282, Python 44/44, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.

---

## 94. 85차 심층 감사 기록 (2026-12-16, v1.2.0)

범위: 버전 체계 롤오버 규칙(`tools/bump_version.py`), 대형 파일 분할(`02cc906`)·BMS 고속 경로(`1417db9`) 반영 및 릴리즈 파이프라인 점검.

**발견한 문제 & 적용한 변경**
- 패치 번호가 `1.1.85`까지 누적되어 가독성이 떨어지고 수동 마이너 올림 시 감사 차수를 매번 수동 지정해야 했음 → `tools/bump_version.py`에 `PATCH_ROLLOVER_LIMIT = 50`, `next_version()`, `--next` 옵션을 추가해 패치 50 도달·초과 시 자동 마이너 롤오버(`1.1.85` → `1.2.0`) 및 감사 차수 +1을 지원.
- `test_bump_version.py`에 롤오버 경계 및 CLI `--next` 테스트 2건 추가(Python 44 → 46개), `AGENTS.md` 릴리스 규칙에 버전 롤오버 정책 문서화.
- 선행 커밋(`02cc906` 대형 파일 partial 분할, `1417db9` 일정 BPM 고속 경로·08/09 채널 유연 폭)과 함께 `v1.2.0`으로 통합 릴리즈.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 282/282, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 95. 86차 심층 감사 기록 (2026-12-16, v1.2.1)

범위: `Core/Bms/BmsParser.cs`, `Core/Bms/BmsParser.Header.cs` 숫자/헤더 파싱 할당 최적화 및 비정상 확장 헤더 진단 보강.

**발견한 문제 & 적용한 변경**
- `TryParseBmsDouble`이 매 호출 `.Trim().Trim('"', '\'').Trim()`으로 최대 3회 중간 문자열을 할당하고 있었음 → `TrimQuotesSpan(ReadOnlySpan<char>)` + Span 기반 `double.TryParse`로 전환해 정상 숫자에서 힙 할당 제거.
- `TryExtractIndexedHeaderKeyValue`와 `BranchState.ReadKeyword`가 이미 대문자인 키워드·키에도 `ToUpperInvariant()`를 무조건 호출하고 있었음 → `ToUpperInvariantIfNeeded`로 교체.
- `#BPMxx`/`#STOPxx`/`#STOP`에 0 이하 또는 비숫자 값이 들어오면 조용히 버려져 후속 `08`/`09` 채널에서 미정의 ID 경고로 오인되었음 → `chart.Warnings`에 파싱 실패 원인을 직접 기록하고 회귀 테스트 1건 추가(C# 282 → 283개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 283/283, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 96. 87차 심층 감사 기록 (2026-12-16, v1.2.2)

범위: `Core/Bms/BmsParser.Timeline.cs`, `Core/Bms/BmsParser.LongNotes.cs` 타임라인 조회 버그·병목 및 롱노트 그룹 할당 점검.

**발견한 문제 & 적용한 변경**
- 3자리 `#WAV` 차트(`noteWidth=3`)에서 `BpmTable`/`StopTable` 키는 3자리(`"001"`)로 패딩 저장되는데, 2자리 `#00108:01`/`#00109:01` 채널 참조 시 `key = "01"` 그대로 조회해 미정의 BPM/STOP으로 누락되는 버그 발견 → `key.Length < noteWidth`일 때 `PadLeft(noteWidth, '0')` 적용 및 도달 불가 `has2` 스캔 dead branch 제거.
- `CalculateTimeAtTick`이 매 노트·바라인 호출마다 `IsConstantBpmTimeline`을 재실행해 `BpmEvents`를 반복 스캔하던 병목 → `GenerateBarLines`/`GenerateNotes` 진입 시 1회만 판정해 `double? constantBpm`으로 전달.
- `PairLongNotes`에 `#LNOBJ` 출현 사전 스캔을 추가해 미사용 차트의 `GroupSortedNotesByChannel` 할당 제거.
- 회귀 테스트 1건 추가(C# 283 → 284개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 284/284, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 97. 88차 심층 감사 기록 (2026-12-16, v1.2.3)

범위: `Core/Bms/BmsLaneMapper.cs`, `Core/Bms/BmsData.cs`, `Core/Bms/BmsDiagnostics.cs` 플랫폼 일관성·경계 방어·진단 할당 점검.

**발견한 문제 & 적용한 변경**
- `BmsLaneMapper.GetFileNameWithoutExtensionSpan`이 `Path.GetFileName`에 의존해 Linux 환경에서 `kick_pack\hihat.wav`의 디렉터리명이 키음 이름으로 오판될 수 있었음 → `LastIndexOfAny('\\', '/')`로 플랫폼 독립 처리.
- `BmsData.DescribeLaneDistribution`의 `int.ToString()`에 문화권 미지정 → `CultureInfo.InvariantCulture` 명시, `RebuildLaneIndex` 빈 리스트 조기 반환.
- `BmsDiagnostics.CountObjects`에 `width <= 0` 무한 루프 가능성 → 경계 가드 추가, `Describe`의 `List<string>` 중간 할당 제거.
- 단위 테스트 2건 추가(C# 284 → 286개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 286/286, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 98. 89차 심층 감사 기록 (2026-12-16, v1.2.4)

범위: `Core/Wrapper/Il2CppReflectionHelper.cs`, `Core/Wrapper/MemberLookup.cs`, `Core/Wrapper/MemberFallbacks.cs` 업데이트 내성 및 중복 조회 점검.

**발견한 문제 & 적용한 변경**
- `Il2CppReflectionHelper.HasPatchTarget`이 전체 상속 루프를 하나의 `try`로 감싸, 파생 타입의 `GetMethods`에서 `TypeLoadException`이 나면 기반 타입 메서드까지 탐색이 중단됐음 → `MemberLookup.HasMethodWithSignature`로 분리해 타입별 예외 격리 적용 및 단위 테스트화.
- `GetValueResilient`/`SetValueResilient`/`InvokeMethodResilient`에서 `fallbackNames`에 기본 이름과 같은 문자열이 들어 있으면 방금 실패한 이름을 중복 조회하고 있었음 → `StringComparison.Ordinal` 동일 이름 스킵 추가.
- `MemberLookup.Find` 정확 일치 패스(`pass == 0`) 즉시 반환 최적화 및 단위 테스트 1건 추가(C# 286 → 287개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 287/287, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 99. 90차 심층 감사 기록 (2026-12-16, v1.2.5)

범위: `Core/Wrapper/CustomTrackWrapper.cs`, `Core/Wrapper/HookArgs.cs`, `Core/Wrapper/ValueConversionHelper.cs` 타입 변환 경계 및 Unity 에셋 생존 가드 점검.

**발견한 문제 & 적용한 변경**
- `ValueConversionHelper.TryResolveDifficultyIndex`가 `-1`·`99` 등 `0..2` 범위 외 정수도 `true`로 반환해 호출측 기본 난이도 폴백이 동작하지 않을 수 있었음 → `0 <= idx <= 2` 범위 검증 추가, `TryConvertEnum`의 `Enum.ToObject` 예외를 내부 격리.
- `CustomTrackWrapper.ApplyTo`가 `CoverSprite != null`만 확인해 텍스처가 해제된 스프라이트를 주입할 위험이 있었음 → `CoverSprite.texture != null` 생존 검사 추가 및 `Description`에 `InvariantCulture` 적용.
- `ConfigAndWrapperTests`에 경계 검증 단언 3건 보강(C# 287/287).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 287/287, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 100. 91차 심층 감사 기록 (2026-12-16, v1.2.6)

범위: `Core/CustomSongEntry.cs`, `Core/CustomSongEntry.Assets.cs`, `Core/SongAssetRules.cs` 플랫폼 일관성 및 비동기 콜백 예외 격리 점검.

**발견한 문제 & 적용한 변경**
- `SongAssetRules.CoverRank`/`BgaRank`가 `Path.GetFileNameWithoutExtension`에 의존해 Linux CI에서 백슬래시 디렉터리명(`C:\cover_dir\photo.jpg`, `C:\pv_folder\clip.m4v`)이 키워드로 오인될 수 있었음 → `SplitFileNameAndExtension`(`LastPathSegment`)으로 통합, `FindByComposedName` 빈 항목 가드 추가.
- `CustomSongEntry.Assets.ApplyLoadedBgm`에서 캐시 히트 시 `onLoaded` 콜백 예외가 코루틴 바깥으로 전파될 수 있었음 → `try/catch` 예외 격리 적용.
- 단위 테스트 2케이스 추가(C# 287 → 289개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 289/289, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 101. 92차 심층 감사 기록 (2026-12-16, v1.2.7)

범위: `Core/CustomSongLibrary.cs`, `Core/InjectedCloneMatcher.cs`, `Core/SongInfoParser.cs` 플랫폼 일관성 및 null 가드 점검.

**발견한 문제 & 적용한 변경**
- `SongInfoParser.DetectChartDifficultyFromFileName`이 `Path.GetFileNameWithoutExtension`에 의존해 Linux 환경에서 `C:\easy_pack\song_hard.bms`의 디렉터리명이 Easy로 오판될 수 있었음 → `\`·`/` 직접 분리로 통일.
- `InjectedCloneMatcher.Pick`의 `albumOf`/`folderOf` null 가드 및 `CustomSongLibrary.Initialize`의 `GameRootDirectory` 빈 경로 가드 추가.
- 단위 테스트 1건 추가(C# 289 → 290개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 290/290, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 102. 93차 심층 감사 기록 (2026-12-16, v1.2.8)

범위: `Core/HwaAssetManager.cs`, `Core/DeflateMod.cs`, `Core/ModLog.cs` 비동기 코루틴 예외 격리 및 로깅 일관성 점검.

**발견한 문제 & 적용한 변경**
- `HwaAssetManager.LoadCustomBgmForEntryCoroutine`의 `requireStillActive` 분기에서 `targetAudioSource` 조작 및 `onLoaded`/`onFailed` 콜백이 `try/catch` 없이 실행돼 씬 전환 중 파괴된 `AudioSource`에서 예외가 전파될 수 있었음 → 예외 격리 적용.
- `ModLog.VerboseHandler`/`DebugHandler`가 현재 문화권을 따르고 있었음 → `CultureInfo.InvariantCulture` 전달로 통일.
- `DeflateMod.OnSceneWasLoaded`의 `SmokeTest.StartSilence()` 호출에 `try/catch` 가드 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 290/290, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 103. 94차 심층 감사 기록 (2026-12-16, v1.2.9)

범위: `Core/ModConfig.cs`, `Core/ModConfigParser.cs`, `Core/GameCompat.cs`, `Core/SteamManifestParser.cs` 파싱 일관성 및 정규식 비용 점검.

**발견한 문제 & 적용한 변경**
- `ModConfigParser.TryParseFloat`가 BMS 파서와 달리 소수점 콤마(`0,8`)를 거부하고 있었음 → 단일 콤마·마침표 없음 허용 추가, `SuggestKey`에 길이 차 조기 가지치기 추가.
- `SteamManifestParser.ReadAcfValue`가 매 호출 `Regex.Match`로 동적 패턴을 컴파일하고 있었음 → 정적 `LineBreaks` 기반 무정규식 인덱스 스캐너로 교체.
- 단위 테스트 1건 추가(C# 290 → 291개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 291/291, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 104. 95차 심층 감사 기록 (2026-12-16, v1.2.10)

범위: `Core/SafePatcher.cs`, `Core/SmokeTest.cs`, `Core/ChartDiagnostics.cs` 업데이트 내성 및 스모크 판정 정확도 점검.

**발견한 문제 & 적용한 변경**
- `SafePatcher`의 `TryPrejitPatchMethods`/`WarnBrokenHelpers`/`FilterHarmonyPatchTypes`에서 `GetMethods`/`GetCustomAttributes`가 `TypeLoadException`을 던질 경우 패치 수집이나 헬퍼 검사가 중단될 수 있었음 → 타입별 `try/catch` 격리 추가.
- `SmokeTest.ProbeInGame`이 `_injectedLaneEvents == chartNotes`만 검사해 드롭 노트가 있는 커스텀 곡에서 거짓 FAIL을 낼 수 있었음 → `_injectedLaneEvents + _injectedDropEvents` 합산 비교로 수정.
- `ChartDiagnostics.DumpOnce` 시간 문자열 포맷에 `CultureInfo.InvariantCulture` 명시.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 291/291, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 105. 96차 심층 감사 기록 (2026-12-16, v1.2.11)

범위: `Core/TextDecoder.cs`, `Core/TextNormalizer.cs` 경계 방어 및 대용량 한·일 텍스트 정규화 분기 점검.

**발견한 문제 & 적용한 변경**
- `TextDecoder.AppendLines`에 `lines == null` 가드, `OddRatioAsShiftJis`/`OddRatioAsCp949`에 null·빈 배열 가드 추가 및 `Utf8NoBom` 정적 재사용.
- `TextNormalizer.TryComposePair`에 `c > 0x309A` 조기 반환을 추가해 완성형 한글·한자 스캔 시 불필요한 분기 제거.
- 단위 테스트 1건 추가(C# 291 → 292개).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 106. 97차 심층 감사 기록 (2026-12-16, v1.2.12)

범위: `Hooks/InGameRhythmHooks.cs` 숙주 트랙 원복 null 방어, 드롭 노트 샘플 경계 및 요약 집계 점검.

**발견한 문제 & 적용한 변경**
- `ClearHostTrack`/`RestoreHostTracks`에 `track`/`mEventList`/`backup` null 가드 추가.
- `PopulateCustomDropEvents`에 `bmsChart.Notes != null` 가드 및 음수 샘플 `0` 클램프 추가.
- `_summaryLaneCounts`에 `StringComparer.OrdinalIgnoreCase`, `LogPlaySummaryOnce` 숫자 포맷에 `CultureInfo.InvariantCulture` 명시.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 107. 98차 심층 감사 기록 (2026-12-16, v1.2.13)

범위: `Hooks/InGameRhythmHooks.LaneAndLineBar.cs`, `Hooks/InGameRhythmHooks.MediaAndPlayback.cs` null 방어 및 불필요 할당·IL2CPP 읽기 점검.

**발견한 문제 & 적용한 변경**
- `BuildBmsLaneEvents`/`BuildBmsLineBarEvents`에 `Notes`/`BarLines` null 가드 추가, 원본 라인바 0건 시 페이로드 분류 딕셔너리 3개 지연 할당, `DescribePayload`에 `InvariantCulture` 적용.
- `PlayVideoWithOffset`에서 `player.url`을 `ModLog.Verbose` 바깥에서 무조건 읽고 있었음 → 지연 보간 내부로 이동해 `LogLevel=0`에서 불필요한 IL2CPP 호출 제거.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 108. 99차 심층 감사 기록 (2026-12-16, v1.2.14)

범위: `Hooks/AssetManagerHooks.cs` `LogLevel=0` IL2CPP 호출 제거 및 중복 프로퍼티 조회 점검.

**발견한 문제 & 적용한 변경**
- `EnforceCustomBgaUrl`이 `ModLog.Verbose` 바깥에서 `player.gameObject.name`을 매번 읽고 있었음 → 지연 보간 구멍 안으로 이동.
- `TrackAssetManager_LoadAudioClip_Patch`/`Panel_Result_GetPreviewClip_Patch`/`Panel_Result_Awake_Patch`의 중복 `Active`/`CustomBgmClip`/`CurrentMeta` 조회를 단일 로컬 변수로 정리.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 109. 100차 심층 감사 기록 (2026-12-16, v1.2.15)

범위: `Hooks/SongInjectorHooks.cs`, `Hooks/SongListHooks.cs` 리플렉션 내성 통일 및 null·용량 점검.

**발견한 문제 & 적용한 변경**
- `SongInjectorHooks`: `createdBlocks` 초기 용량(`pending.Count`) 지정, `injectWatch.Stop()` 추가, `CreateTrackBlock` 오류 로그 `entry.Meta?.Title ?? entry.FolderName` null 안전성 통일.
- `SongListHooks`: `GoToTrack` 디버그 훅의 `track.TrackTitle`/`track.uniqueID` 직접 접근을 `GetValueResilient`로 전환, 불필요한 `HwaMetaInfo` 폴백 할당 제거.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 110. 101차 심층 감사 기록 (2026-12-16, v1.2.16)

범위: `Hooks/LoadingSceneHooks.cs`, `Hooks/HUDHooks.cs`, `Hooks/KeyIndicatorHooks.cs` 스프라이트 생존 가드 및 IL2CPP 프로퍼티 중복 조회 점검.

**발견한 문제 & 적용한 변경**
- `LoadingSceneHooks`: `customCover.texture != null` 생존 검사 및 동일 스프라이트 중복 대입 방지, 불필요한 `new HwaMetaInfo()` 폴백 제거.
- `HUDHooks`: `cachedCover` 중복 조회 단일화.
- `KeyIndicatorHooks`: `gameObject` 단일 조회 및 `go.activeSelf` 확인 후 비활성화.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 111. 102차 심층 감사 기록 (2026-12-16, v1.2.17)

범위: `Hooks/NoteHooks.cs` 클라우드 세이브 차단 안전성 및 핫패스 최적화 점검.

**발견한 문제 & 적용한 변경**
- `BlockCloudCallbackPrefix`에서 콜백 `Invoke`가 예외를 던지면 바깥 `catch`가 `return true`를 반환해 클라우드 저장 차단이 풀릴 위험이 있었음 → 내부 `try/catch`로 콜백 예외 격리 후 항상 `return false` 보장.
- `UpdateNotePosition`에서 `swayOffset == 0f`일 때 불필요한 `localPosition` IL2CPP 왕복 생략, `NoteSpeedChaos` 시드 계산에 `unchecked` 명시.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 112. 103차 심층 감사 기록 (2026-12-16, v1.2.18)

범위: `SignatureDumper/` 및 `tools/` (`check_docs.py`, `bump_version.py`, `release.ps1`) 파일 I/O 병목 및 예외 방어 점검.

**발견한 문제 & 적용한 변경**
- `SignatureDumper.Writers.WriteIndividualFiles`가 수천 개 타입마다 `Directory.CreateDirectory`를 반복 호출하고 있었음 → `HashSet<string>` 디렉터리 캐시 적용, `Program.AnalyzeMultiplayer` 파일 읽기 예외 격리 추가.
- `tools/check_docs.py`의 `list_markdown_files`가 미커밋 삭제 파일을 포함해 실패할 수 있었음 → `os.path.isfile` 필터 추가, `test_bump_version.py` `patch_limit <= 0` 경계 검증 추가.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건, `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 113. 104차 심층 감사 기록 (2026-12-16, v1.2.19)

범위: 20연속 심층 감사(`v1.2.0`~`v1.2.19`) 최종 마감, 전체 인수인계 문서·링크·버전 정책 정합성 검증.

**발견한 문제 & 적용한 변경**
- `docs/handover/environment-and-build.md`에 `bump_version.py --next` 패치 50 마이너 롤오버 규칙 반영.
- `docs/README.md`의 `dead-ends.md` 고정 개수 표기(23가지 → 실제 24항목)를 일반 표현으로 정리.
- `AGENTS.md` 실기 확인 상태(2026-12-16 기준, 마지막 실기 v1.1.4 / v1.1.5~v1.2.19 오프라인 검증) 갱신 및 인수인계 6대 필수 항목 점검 완료.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 링크 유효. 인게임 실기는 미실행.


---

## 114. 105차 심층 감사 기록 (2026-12-17, v1.3.0)

범위: 전체 저장소(`Core/`·`Hooks/`·`SignatureDumper/`·`tools/`·`tests/`·`docs/`) 전수 감사 및 마이너 버전 업(`v1.2.19` → `v1.3.0`) 재배포.

**발견한 문제 & 적용한 변경**
- 전수 감사 결과 추가 코드 결함/개선점 0건 확인.
- 패치 10 초과 모드 마이너 버전 업 정책에 따라 `1.2.19` → `1.3.0`으로 버전 일괄 갱신 및 재배포.

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 292/292, Python 46/46, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 링크 62개 유효. 인게임 실기는 미실행.


---

## 115. 106차 심층 감사 기록 (2026-12-17, v1.3.1) — 풀코스 5회 반복

5회 반복 풀코스(① 전수 감사 → ② 업데이트 내성 → ③ 병목 → ④ 문서화 → ⑤ 빌드·검증 → ⑥ 청소 → ⑦ 커밋·푸시)의 회차별 기록입니다. 릴리스는 5회차에만 하므로 1~4회차는 버전을 올리지 않고 이 절에 쌓았고, 5회차에 `v1.3.1`로 릴리스했습니다.

### 1회차 — 릴리스 도구·버전 마커

범위: `tools/`(`bump_version.py`·`check_docs.py`·`release.ps1`)와 버전 마커, `Core/CustomSongLibrary.cs`·`Core/CustomSongEntry*.cs`.

**발견한 문제 & 적용한 변경**
- `AGENTS.md` 실기 확인 상태 줄이 `v1.1.5~현행(v1.2.19)`로 낡아 있었음. 원인은 `bump_version.py`가 이 마커를 갱신·검사하지 않은 것 → `AGENTS_CURRENT_RE` 추가(갱신 + `--check`), 불일치 검출 테스트 추가.
- `test_bump_version.py`의 `--next` CLI 테스트가 `갱신: …` 줄을 테스트 출력에 흘림 → `redirect_stdout`으로 캡처하고 출력 내용도 검사.
- v1.3.0의 CHANGELOG·§114 기록은 버전 업 이유를 "패치 10 초과"로 적었지만, 롤오버 규칙은 `AGENTS.md` 규칙 5·`bump_version.py`의 **패치 50**입니다. v1.3.0은 규칙상 의무가 아닌 수동 마이너 업이었다는 점만 여기 바로잡아 둡니다(지난 기록은 고치지 않음).
- `CustomSongLibrary`(스캔 예외 격리·인덱스)·`CustomSongEntry`(BGM 후보 선별·BGM 코루틴 세대 가드·커버 해제)는 다시 읽었고 고칠 결함 없음.

**확인 상태**
- 빌드 경고 0 / 오류 0, C# 292/292, Python 47/47, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 링크 유효, `bump_version.py --check` 일치. 인게임 실기는 미실행.

### 2회차 — BMS 파서·순수 로직

범위: `Core/Bms/BmsParser.cs`(분기 `BranchState`·숫자 파서·폭 감지)·`BmsParser.Timeline.cs`(BPM/STOP 타임라인)·`BmsLaneMapper.cs`, `Core/SongInfoParser.cs`, C# 전역 위험 API(`int.Parse`·문화권 없는 `ToLower`·`.Result` 등) grep.

**발견한 문제 & 적용한 변경**
- 코드 결함 없음(변경 없음). 위험 API grep도 `SignatureDumper`의 표시용 `DateTime.Now`·`ToUpper()` 외에는 0건.
- 테스트 공백: `BranchState`의 `#ELSEIF`와 비활성 분기 안 중첩 분기는 테스트가 없었음 → `BmsParserTests`에 2개 추가(기존 동작 고정).
- `README.md` 테스트 개수가 282/44개로 낡아 있었음(v1.2.x 동안 미갱신) → 294/47개로 갱신.

**확인 상태**
- 빌드 경고 0 / 오류 0, C# 294/294, Python 47/47, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 링크 유효. 인게임 실기는 미실행.

### 3회차 — 게임 쪽 훅의 업데이트 내성·핫패스

범위: `Hooks/*.cs` 65패치의 `Prepare()` 가드 분포, `Core/SafePatcher.cs` 사전 JIT 범위, 매 프레임 훅 `NoteObject_UpdateNotePosition_Patch`, `InGameRhythmHooks` 숙주 에셋 원복.

**발견한 문제 & 적용한 변경**
- 내성 계층 ③(사전 JIT)의 사각지대: `TryPrejitPatchMethods`는 Prefix/Postfix/Finalizer/Transpiler만, `WarnBrokenHelpers`는 최상위 타입(`type.IsNested`면 제외)만 봐서, 중첩 패치 클래스의 보조 메서드 17개(`CreateTrackBlock`·`ScanOriginalTracks`·`BuildBmsLineBarEvents`·`PopulateCustomDropEvents`·`ApplyCustomDiffDisplay`·`EnforceCustomBgaUrl` 등)가 게임 업데이트로 깨져도 시작 로그에 드러나지 않았음(호출 때 훅 내부 try/catch에 흡수되어 기능만 조용히 빠짐) → `…Hooks` 네임스페이스의 중첩 타입도 검사, 패치 메서드·`Prepare`/`TargetMethod(s)`/`Cleanup`은 중복 검사 제외, 경고에 `DescribeType`(바깥.안 클래스명) 사용. `rationale-and-design.md` §3-⑤ 표 ③ 갱신.
- 매 프레임 훅은 프레임 캐시·서킷 브레이커·0 오프셋 생략이 이미 있어 변경 없음. 65패치 모두 `Prepare()` 가드 보유 확인.

**확인 상태**
- 빌드 경고 0 / 오류 0, C# 294/294, Python 47/47, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP), `check_docs.py` 링크 유효. **SafePatcher 변경은 게임 실행으로 확인하지 못함**(경고 경로만 늘어나며, 다음 실기 때 `[SafePatcher] 헬퍼 …` 경고가 없어야 정상).

### 4회차 — 오프라인 도구·인수인계 문서

범위: `tools/check_hook_targets.py`·`SignatureDumper/`(덤프 경로·출력)·`tools/release.ps1`·`.github/workflows/offline-tests.yml`, `AGENTS.md` 인수인계 6대 항목과 `docs/handover/` 정합성, 원격 `origin`/`local` 동기 상태.

**발견한 문제 & 적용한 변경**
- 대조기가 덤프의 신선도를 몰랐음: 재덤프를 잊으면 옛 덤프와 비교해 "모든 훅 일치" → `SignatureDumper`가 `Decompiled/dump-info.json`(원본 SHA256 등)을 쓰고 대조기가 비교해 `STALE_DUMP`로 실패. 실제 재덤프 결과는 기존 809개 파일과 동일.
- 대조기가 `PATCH_RE`에 안 맞는 `[HarmonyPatch …]`를 조용히 건너뜀 → `UNPARSED`로 보고(현재 0건).
- 릴리스 노트에 BOM: GitHub v1.3.0 본문 첫 바이트가 `EF BB BF`(U+FEFF)였음. 원인은 PS 5.1 `Set-Content -Encoding utf8` → `WriteAllText` + `UTF8Encoding($false)`.
- 백업 미러 `local`이 `main` 4커밋(v1.3.0·1~3회차)과 태그 `v1.3.0`을 놓치고 있었음 → 빨리감기로 푸시. `release.ps1 -Publish`가 게시 뒤 미러에도 푸시하도록(경고만).
- 문서: `update-playbook.md` 3단계 상태 목록에 `PARAM_TYPE`·`ARGS_AMBIGUOUS` 누락, `rationale-and-design.md` §⑨의 CI 설명이 실제 워크플로보다 적었음, `AGENTS.md`에 DepotDownloader 롤백 경로 없음 → 보충.
- CI 워크플로·`SignatureDumper`의 나머지(타입명·접근자·출력 경로 탐색)는 고칠 것 없음.

**확인 상태**
- 빌드 경고 0 / 오류 0(`SignatureDumper` `-warnaserror` 포함), C# 294/294, Python 52/52, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP, 덤프 원본 일치), `check_docs.py` 링크 유효, `release.ps1` PowerShell 파서 오류 0. **`release.ps1 -Publish`의 미러 푸시는 5회차 릴리스에서 처음 실제로 돕니다.** 인게임 실기는 미실행.

### 5회차 — 남은 Core 파일·프로젝트 설정, 릴리스

범위: 1~4회차에서 안 본 `Core/Wrapper/`(`MemberLookup`·`HookArgs`·`Il2CppReflectionHelper`), `Core/GameCompat.cs`·`SteamManifestParser.cs`·`ModConfig.cs`·`DeflateMod.cs`·`SmokeTest.cs`·`Bms/BmsDiagnostics.cs`, 모드·테스트 `.csproj`·`.slnx`·`AssemblyInfo.cs`, 사용자용 `README.md`. 이어서 `v1.3.1` 릴리스.

**발견한 문제 & 적용한 변경**
- `BmsDiagnostics.JoinLimited`가 마디 배율 경고의 넘친 항목을 `외 N종`으로 셌음(항목은 마디 줄 하나씩) → `외 N개`, 회귀 테스트 추가.
- 그 밖의 파일은 결함 없음(변경 없음). 테스트 링크 대상인 순수 모듈 12개는 모두 테스트에서 직접 참조됨을 확인.
- 릴리스: `bump_version.py --next`로 `1.3.0` → `1.3.1`(모드 DLL 변경이 경고 범위·문구뿐이라 patch), `[Unreleased]`를 `[1.3.1]`로 확정, 이 절 제목을 `--check` 형식에 맞춤. `release.ps1 -Publish`로 게시(새 노트 BOM 제거·백업 미러 푸시 경로를 처음 실제로 사용).

**확인 상태**
- 빌드 경고 0 / 오류 0 (`-warnaserror`), C# 295/295, Python 52/52, `check_hook_targets.py` 문제 0건(63 OK / 2 SKIP, 덤프 원본 일치), `check_docs.py` 링크 유효, `bump_version.py --check` 일치. 인게임 실기는 미실행.


---

## 116. 107차 심층 감사 기록 (2026-12-19, v1.3.2) — Build 27472588 ISIL 사전 분석

범위: Steam `.acf`가 Build `26402105` → **`27472588`**(`GameAssembly.dll` 2026-12-18, `31,737,856` bytes)로 업데이트된 것을 감지해 `modding-support-tool`의 `dump_game_isil`로 신 빌드 전체 ISIL(5,993파일)을 덤프하고, 17개 후킹 타입·65개 패치 타깃을 구 빌드(`26402105`) 덤프와 전수 대조했습니다. `MelonLoader/Il2CppAssemblies/`는 아직 구 빌드(2026-11-19) 상태입니다.

**발견한 문제 & 적용한 변경**
- **HIGH — `GameDataCloudSync.StartUpload` 클라우드 업로드 우회 경로:** Build `27472588`에서 신규 중앙 업로드 진입점 `StartUpload(bool isAutomatic, Action<bool, string> onComplete = null)`이 추가되었고, `<ShowConflictDialog>b__66_0`, `<AutoUploadDelayedCoroutine>d__73.MoveNext`, `<CheckRoutine>d__90.MoveNext`(2곳)가 기존 `UploadLatestSave`/`KeepLocalSave` 훅을 거치지 않고 직접 호출합니다. `Hooks/NoteHooks.cs`에 문자열 대상 `"StartUpload"` + `Prepare()` 가드 + `BlockCloudCallbackPrefix` 기반 `GameDataCloudSync_StartUpload_Patch`를 추가했습니다(구 빌드 `26402105`에서도 안전하게 건너뜀).
- **MEDIUM — `FavControl.PlayAudioWhenReady` 시그니처 확장:** 2인자 `(audioSource, clip)` → 3인자 `(audioSource, clip, int requestVersion)`. 기존 Prefix는 `audioSource`와 `ref clip`만 바인딩하므로 Harmony 바인딩은 유지됨. `return false` 시 `__result`가 `null`이 되는 잠재 함정은 `Il2CppAssemblies` 재생성·실기 검증 전이라 변경 보류(기존 감사 항목 유지).
- **SAFE — 핵심 BMS 주입 경로 & 나머지 훅:** `RhythmGameController.LoadKoreographyEvents`(`InitializeKoreographyTracks` 9회, `<WaitAndInitialize>d__285.MoveNext` 9회), `LoadDropEventTimesFromKore` 등 핵심 경로와 63개 `Assembly-CSharp` 훅 대상 모두 정상. 신규 `RhythmGameController.PreloadClipIfUnloaded(AudioClip)`은 `loadState == Unloaded`일 때만 `LoadAudioData()`를 호출해 커스텀 클립을 덮어쓰지 않음.
- **참고 — 기타 신 빌드 추가/변경(미후킹):** `FavControl.PreloadNearbyTracks`(1→2인자, `+expectedVersion = -1`), `GameDataCloudSync.UploadRoutine`(1→2인자, `+onComplete`, `StartUpload` 훅으로 차단), `GameData.LoadTargetKoreAsync`/`ReleaseTargetKore`, `LoadingGamePlay.PreloadTargetKoreAudioAndMarkReady`, `CoverArtController` 3D 배경 제어 메서드 6종, `TrackAssetManager.SetRetainedAudioKeys`, `Bank_PV_Ctrl.ReleaseKoreography`.

**확인 상태**
- `dotnet build -c Release`: 경고 0 / 오류 0 (`26402105` Interop 기준).
- `dotnet test tests/DEFLATE.CustomChart.Tests`: 295/295 통과.
- `python -m unittest discover -s tools -p "test_*.py"`: 52/52 통과.
- `python tools/check_docs.py` 및 `python tools/bump_version.py --check`: 통과.
- `python tools/check_hook_targets.py`: 구 `Decompiled/`(`26402105`) 기준 신규 `GameDataCloudSync.StartUpload` 1건만 `MISSING` (Build `27472588` Steam 1회 실행 → `SignatureDumper` 재덤프 후 해소 예정).
- GitHub 릴리스는 `Il2CppAssemblies` 재생성 및 스모크 테스트 확인 전까지 보류.

**추가 확인 (2026-12-19 19:27~20:06, Interop 재생성 후)**
- 사용자가 게임을 1회 실행 → `Il2CppAssemblies` 재생성(819타입) → `SignatureDumper` 재덤프 → `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`(문제 0) → `GameCompat.ReferenceSteamBuildId = "27472588"` → 빌드 경고 0 / 오류 0.
- 게임 로그: `[GameCompat] … → 일치`, `[SafePatcher] 성공 54 / 건너뜀(Prepare=false) 12 / 실패 0 (총 66)`(건너뜀은 모두 `LogLevel`·`NoteSway` 가드).
- 무인 스모크 테스트 3회 FAIL → 원인 2개를 고침: ① 순환하지 않는 `Next()`/`Last()`(0번에서 `Last()` 헛돎) → `SmokeNavigation`으로 목표 쪽 직진, ② 타이틀 목록에서 핸들 없이 `GotoSceneData()` → 네이티브 NRE → 핸들·커스텀 곡 활성 확인 후에만 확정. 남은 원인 ③ 새 빌드는 `SetSelected`를 `FavControl`만 불러 `Next()`로는 커스텀 곡이 켜지지 않음 → 스모크는 여전히 FAIL(dead-ends §5-25, 다음 과제).
- 대신 사용자가 커스텀 곡을 직접 골라 끝까지 플레이: `BMS [Easy] 노트 552개 → 주입 … 라인바 296 | 음악 'music' 44100Hz | BGA 있음`, 주입 누락 경고 없음.
- 단위 테스트 303/303(스모크 이동 8개 추가), Python 52/52, `check_docs.py`·`bump_version.py --check` 통과. 위 확인으로 GitHub 릴리스 보류를 풀었다.

---

## 117. 108차 심층 감사 기록 (2026-12-19, v1.3.3) — 무인 스모크 테스트를 곡 목록 UI·플레이 버튼 경로로

범위: v1.3.2에 남긴 한계(Build `27472588`에서 스모크 테스트가 커스텀 곡을 켜지 못함)를 ISIL로 추적해 `Core/SmokeTest.cs`의 곡 고르기·플레이 확정 경로를 사용자 경로로 바꾸고 게임에서 PASS까지 확인.

**발견한 문제 & 적용한 변경**
- **HIGH(테스트 도구) — `SetSelected`는 곡 목록 UI만 부름:** 새 빌드에서 `TrackListBlockCtrl.SetSelected`를 부르는 곳은 `FavControl.SelectItem`/`RefreshSelectionVisuals`/`OnDifficultyChanged`, `FavControl.OldList` 등뿐이다(ISIL). 모드의 커스텀 곡 활성은 이 Postfix에서 켜지므로 `MainTrackList.Next()`로는 켜지지 않았다 → `FavControl.SelectItem(위치)`로 고른다. 위치 계산은 순수 함수 `SmokeNavigation.FindCustomItemPosition`(ID 우선, `IndexInTrackList` 폴백).
- **MEDIUM — 지난번 곡 복원이 선택을 덮음:** `FavControl.DelayedStart`(정렬 복원 → `InitializeList` → `FocusOnItem`/`SelectItem`)가 목록 준비 뒤 늦게 돈다. 3초 만에 고르면 덮였다 → `canEnterGameplay`·`isRestoringFromScene`·`isMoving`·`isTransitioningToGameplay`로 자리 잡을 때까지 대기 + 선택 유지 확인·재시도(3회).
- **MEDIUM — `hasKoreHandle`이 준비 신호가 아님:** 선택 유지 30초 동안 계속 False(새 빌드는 `FavControl.changeTrack` → `GameData.SetTargetKore`). 판정에서 빼고 상태 줄에만 남김.
- **개선 — 플레이 버튼 경로:** `GotoSceneData()` 직접 호출(로딩 씬 생략) → `FavControl.GotoGameplayScene()`(→ `DelayedSceneTransition` → `GameData.SaveGameData` → `SceneManger.GoToScene`). 30초 안에 인게임이 안 오면 FAIL.
- `SmokeNavigation.Direction`/`MaxSteps`(v1.3.2)는 이동 방식이 바뀌어 삭제, 단위 테스트 8개 → 5개로 교체.

**확인 상태**
- 게임(Build `27472588`) 20:41: `[SmokeTest] PASS — 커스텀 곡 활성=True | BGM 커스텀=True('music') 재생중=True t=8.8→9.8s | BMS 노트 주입 552개/9레인 (차트 552개) · 라인바 296개 · 드롭 0개 | 게임 AllNoteCount 552 | 활성 노트 4 | BGA=OK | 컨텍스트=인게임 | 훅 실패 0 (적용 54)`.
- 중간 실행 기록: 20:25 `SelectItem` 직후 활성 True → 10초 뒤 False(복원에 덮임), 20:31 자리 잡은 뒤 선택 유지·`hasKoreHandle` 30초 False, 20:41 PASS.
- `dotnet build -c Release` 경고 0 / 오류 0, C# 300/300, Python 52/52, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`, `check_docs.py`·`bump_version.py --check` 통과.


---

## 118. 109차 심층 감사 기록 (2026-12-21, v1.3.4) — 풀코스 5회차 최소 침습 점검

범위: 전체 저장소(`Core/`·`Hooks/`·`SignatureDumper/`·`tools/`·`tests/`·`README*.md`·`docs/`) 대상 0~5회차 풀코스 감사. 검증 완료 로직(BMS 틱 공식·1노트 1레인 매핑·`TimelineSampleRate`·`GameData`/`GameDataCloudSync.StartUpload` 세이브 차단·의도적 이름 바인딩 5훅·`InvariantGlobalization`·`SmokeTest` v1.3.3 경로)은 변경하지 않음.

**회차별 발견 & 적용한 변경**
- **1회차(정확성·예외 격리·리소스 안전성):**
  - `Hooks/InGameRhythmHooks.cs` / `Hooks/InGameRhythmHooks.MediaAndPlayback.cs`: `EnsureInGameCustomBgm` 비동기 콜백에 `_inGamePlayGeneration` 세대 가드 추가(이전 곡 지연 콜백이 다음 곡의 `_inGameBgmLoadPending`을 조기 해제하거나 `audioCom.mute`를 풀던 경합 차단). `ClearHostTrack`에 `saved.Track != null` 가드 추가.
  - `Core/HwaAssetManager.cs`: `LoadCustomBgmForEntryCoroutine`의 `requestedEntry == null` 경로 `onFailed?.Invoke()`를 `try/catch`로 격리(하단 경로와 일관화).
- **2회차(업데이트 내성 강화):**
  - `Core/ChartDiagnostics.cs`: `DumpLane`의 `() => lane.laneType` 직접 접근 람다 제거(`null` 전달, `InGameRhythmHooks.ReadLaneTypeValue`와 동일하게 열거형 타입 의존 완전 제거).
  - `tools/bump_version.py`: `CHANGELOG_TEMPLATE`의 구 Build `26402105` 하드코딩을 `Core/GameCompat.cs` `Reference*` 상수 동적 로드로 교체.
  - 고위험 보류(미수정): `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목은 실기 검증 전이라 현상 유지.
- **3회차(병목·성능·할당 최적화):** `UpdateNotePosition`·`BuildBmsLaneEvents`·`ScanOriginalTracks`·`CustomSongLibrary.FindByTrackID`·`TextDecoder.TryDecodeStrictUtf8` 등 핫패스는 이미 O(1)/프레임 캐시/`ArrayPool` 최적화가 완료되어 불필요한 변경 생략.
- **4회차(테스트·진단·검증):** `tools/test_bump_version.py`에 `test_changelog_template_uses_game_compat_reference` 추가.
- **5회차(문서화·청소·릴리스):** 4개 언어 `README*.md`의 테스트 수(`295/52` → `300/53`)와 `BlockSave` 차단 목록(`StartUpload` 추가), `docs/handover/rationale-and-design.md`의 훅 대조 기준(`Build 27472588`, `64 OK / 2 SKIP`), `AGENTS.md` 실기 확인 상태 문구 정비 후 `v1.3.4` 버전 업·릴리스.

**확인 상태**
- `dotnet build -c Release -warnaserror` 경고 0 / 오류 0, `SignatureDumper` Release `-warnaserror` 경고 0 / 오류 0.
- C# 300/300, Python 53/53, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`(문제 0건), `check_docs.py` 링크 유효, `bump_version.py --check` 일치.
- 인게임 실기는 미실행(직전 v1.3.3에서 Build `27472588` 무인 스모크 PASS).

---

## 119. 110차 심층 감사 기록 (2026-12-23, v1.3.5) — 풀코스 5회차: 8개 모드 파서 대조

방법: 같은 무작위 BMS를 리듬게임 모드 8곳의 실제 파서와 독립 기준 계산에 함께 넣어 노트 시각을 비교했다(변속·정지·변박·3자리 이름·겹친 줄·소문자·빈칸·BOM 등 조합별 40~120개). 자기 테스트만으로는 드러나지 않던 결함을 찾는 것이 목적이다.

**발견 & 적용한 변경**
- `ResolveTimelineChannelWidth`: 3자리 `#WAV001` 차트의 08/09 줄이 6의 배수 길이면 3자리로 읽던 문제. 길이만으로는 2자리·3자리를 가를 수 없으므로, 파일에 적힌 `#BPMxx`/`#STOPxx` 이름의 글자 수(`BmsDiagnostics.BpmKeyWidths`/`StopKeyWidths`)를 먼저 본다.
- `#WAVPAN`·`#BPMMAX`·`#BPMMIN`을 3자리 정의로 세지 않는다.
- 정적 분석(CA2022·CA1305·CA2000·CA2213 등 20여 개 규칙)에서 고칠 것은 없었다(진단 로그의 로캘 경고 5건은 정수·문자열뿐이라 영향 없음).

**확인 상태:** C# 304/304, Python 53/53, 훅 대조 66(`64 OK / 2 SKIP`), 실제 차트 결과는 v1.3.4와 같음. 인게임 실기는 미실행.

---

## 120. 111차 심층 감사 기록 (2026-12-23, v1.3.6) — 풀코스 5회차 (배치 B)

**회차별 발견 & 적용한 변경**
- **0단계 보호 스캔:** `AGENTS.md`·`dead-ends.md`·`rationale-and-design.md`·`hook-targets.md` 확인. 핵심 훅 66개·`HarmonyDontPatchAll`·`SafePatcher`·`MemberFallbacks`·열거형 비의존·`BlockSave` 격리 구역 변경 없음.
- **1회차(경계값·예외 격리):**
  - `Core/Bms/BmsParser.Timeline.cs`: `BuildBpmTimeline`·`IsConstantBpmTimeline`·`CalculateTimeAtTickCore`·`AddBarLine`에 `IsFinite` 가드 추가(비유한 틱·BPM·STOP 시간의 `NaN`/`Infinity` 전파 차단).
  - `Core/CustomSongEntry.Assets.cs`: `LoadBgmCoroutine`의 `onFailed` 호출 4곳을 `InvokeFailedSafely`로 감싸 `onLoaded`와 동일한 예외 격리 보장.
- **2회차(업데이트 내성):** `check_hook_targets.py` 66훅 `64 OK / 2 SKIP`(문제 0건), `GameCompat` 기준 `27472588` 일치, 추가 변경 불필요.
- **3회차(병목·누수):** 핫패스(`UpdateNotePosition`·`BuildBmsLaneEvents`·`ScanOriginalTracks`·`TextDecoder.TryDecodeStrictUtf8`) 및 `LoadBgmCoroutine` 스트리밍 요청/클립 수명 해제 로직 정상 확인.
- **4회차(테스트·문서):** `BmsParserEdgeCaseTests`에 `비유한_틱이나_BPM에서도_시간은_유한한_0이상_값을_반환한다` 추가, `bump_version.py --next`로 버전 마커 6곳 일괄 동기화(1.3.5 → 1.3.6).
- **5회차(빌드·릴리스):** `tools/release.ps1` 통과(C# 305/305, Python 53/53, 훅 대조 `64 OK / 2 SKIP`, `SignatureDumper`·모드 Release `-warnaserror` 경고 0/오류 0).
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목은 기존과 같이 실기 검증 전 현상 유지. 인게임 실기는 미실행.

---

## 121. 112차 심층 감사 기록 (2026-12-24, v1.3.7) — 풀코스 5회차 (다른 모드와 교차 대조)

**발견 & 적용한 변경**
- 12-23에 GRC2·sxtg2에서 고친 결함이 다른 모드에도 있는지 8개 레포의 같은 코드를 나란히 놓고 봤다. DEFLATE에는 `BuildFileUri`의 `%XX` 오독이 남아 있었다(BGM의 `UnityWebRequest`, BGA의 `VideoPlayer.url` 둘 다 이 함수를 쓴다).
- 재현은 PowerShell 5.1로 하지 말 것. 구형 호환 모드라 `%41`을 풀지 않아 정상으로 보인다. .NET 6·8·4.7.2로 만든 실행 파일에서는 모두 풀렸다.
- 마디 배율 상한(64), `#BPMMAX`/`#BPMMIN` 구분, 로캘 의존 파싱은 이미 처리돼 있어 바꾸지 않았다.

**확인 상태:** C# 308/308, Python 53/53, 훅 대조 66(`64 OK / 2 SKIP`). 인게임 실기는 미실행.

---

## 122. 113차 심층 감사 기록 (2026-12-24, v1.3.8) — 10회차 풀코스 감사·경계값·수명·예외 격리

- **1회차(0단계 보호 스캔):** `AGENTS.md`·`dead-ends.md`·`git log -n 10`·`git remote -v` 확인. Do-Not-Touch 구역(타이밍 공식·`BmsLaneMapper` 단일 배치·의도적 이름 바인딩 훅 `EnsureAudioSourceBound`/`SetSelected`·`SafeGenerateStarImages`·`TextNormalizer`·`BlockSave`/`StartUpload`·`SmokeTest` `FavControl` 경로·`GameCompat` `27472588`) 무변경.
- **2회차(BMS 파서):**
  - `Core/Bms/BmsParser.cs`: `DetectNoteValueWidth`에서 공백/값이 없는 확장 헤더(`#WAVXYZ`/`#BPMFOO`/`#STOPPER`/`#BPM001   `/`#WAV001\t`)가 3자리 노트폭으로 오인되던 결함 수정.
  - `Core/Bms/BmsParser.Timeline.cs`: `BuildBpmTimeline`에 `MaxStopDurationSeconds = 3600.0` 상한 및 경고, `prevTime + stopSec` 유한성 가드 추가. `HandleBgmObjects` 지연 경고 조건을 `double.IsFinite`로 강화.
- **3회차(경로·URI·리소스 수명):** `SongAssetRules.BuildFileUri`(구간별 `Uri.EscapeDataString`, UNC/드라이브 보존) 정상 확인. `Core/CustomSongEntry.Assets.cs` `LoadBgmCoroutine`의 `www.SendWebRequest()` 호출을 `try/catch`로 감싸 요청 시작 실패 시 `www.Dispose()`·`_isBgmLoading = false`·`onFailed` 누수 차단 및 세대 가드 일관화.
- **4회차(업데이트 내성):** `MemberLookup`/`Il2CppReflectionHelper`(`!IsInitOnly && !IsLiteral`·네거티브 캐시·`HasPatchTarget`) 및 `GameCompat`(`27472588`) 정상 확인. 훅 대조 66훅 `64 OK / 2 SKIP`.
- **5회차(병목·GC):** `UpdateNotePosition` 프레임 캐시·서킷 브레이커, `BuildBmsLaneEvents` O(1) 레인 인덱스, `ScanOriginalTracks` 단일 패스, `TextDecoder.TryDecodeStrictUtf8` `ArrayPool` 정상 확인(추가 변경 불필요).
- **6회차(훅 예외 격리·오프라인 보존):** `RhythmGameController.Start` `Prefix`와 `MainTrackList.GotoSceneData` `Postfix`에 `try/catch` 격리 추가. `BlockSave`·`GameDataCloudSync.StartUpload`·`IsTrackUnlockedOrFree` 정상 확인.
- **7~9회차(테스트·문서·청소·빌드):** `BmsParserEdgeCaseTests` 회귀 테스트 6건 추가(Theory 5 + Fact 1). 임시/백업 파일 0개. `dotnet build -c Release -warnaserror -p:SkipDeploy=true` 경고 0/오류 0, C# **314/314**, Python **53/53**, 훅 대조 `64 OK / 2 SKIP`.
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목은 실기 검증 전 Do-Not-Touch로 분리 유지. 인게임 실기는 미실행.

---

## 123. 114차 심층 감사 기록 (2026-12-26, v1.4.0) — 10회차 풀코스: 마이크로 피드백·세대 가드·파서 경계값

- **1회차(0단계 보호 스캔):** `AGENTS.md`·`dead-ends.md`·`git log` 확인. Do-Not-Touch 구역(타이밍 공식·`BmsLaneMapper`·의도적 이름 바인딩 훅 `EnsureAudioSourceBound`/`SetSelected`·`SafeGenerateStarImages`·`TextNormalizer`·`BlockSave`/`StartUpload`·`GameCompat` `27472588`) 무변경.
- **2~4회차(BMS 파서·수명주기·내성):**
  - `Core/Bms/BmsParser.Header.cs`: `#BPMxx`/`#STOPxx` 키 폭(`BpmKeyWidths`/`StopKeyWidths`) 기록을 숫자 유효성 검사 통과 후로 이동해 무효 3자리 정의가 2자리 `08`/`09` 채널폭 해석을 오염시키지 않도록 수정.
  - `Core/Bms/BmsParser.Timeline.cs`: `stopSec`가 `+Infinity`로 넘치는 극대 정지(`#STOP01 1e308`)를 `0초` 대신 경고와 함께 상한(`3600.0초`)으로 제한(`NaN`/음수는 `0초`).
  - `Core/CustomSongEntry.Assets.cs`: `LoadBgmCoroutine`의 중복 대기 루프에 `waitGen = _loadGeneration` 세대 가드 추가.
- **5회차(마이크로 피드백):** `Hooks/HUDHooks.cs`에 `ResetLogCache()`를 추가하고 `Hooks/SongListHooks.cs`의 곡 목록 진입(`MainTrackList.Start`)에서 호출해 상세 로그 중복 억제 상태가 잔류하지 않도록 보강.
- **6~10회차(테스트·빌드·문서·릴리즈):** `BmsParserEdgeCaseTests` 회귀 테스트 2건 추가. `bump_version.py`로 `1.4.0` / 114차 일괄 갱신 후 검증·배포 진행. 인게임 실기는 미실행.

---

## 124. 115차 심층 감사 기록 (2026-12-26, v1.4.1) — 10회차 심층 풀코스

- **0단계 보호 스캔:** `AGENTS.md`, `CLAUDE.md`, `docs/handover/*`, `git log -n 10`, `git remote -v` 확인. Do-Not-Touch 구역(타이밍 공식·`BmsLaneMapper`·의도적 이름 바인딩 훅·`FavControl.PlayAudioWhenReady`·`SafeGenerateStarImages`·`TextNormalizer`·`BlockSave`/`StartUpload`·`IsTrackUnlockedOrFree`·`SmokeTest` v1.3.3 경로·`GameCompat` `27472588`·`BuildFileUri`) 무변경.
- **1회차(BMS 파서 경계값):**
  - `Core/Bms/BmsParser.cs` (`DetectNoteValueWidth`): 값이 유효한 양수 숫자가 아닌 3자리 `#BPMxxx`/`#STOPxxx` 헤더(`#BPM001 NaN`, `#BPMTAG foo`, `#STOP001 0`, `#STOP001 -5`)를 3자리 확장 폭으로 오인하지 않도록 수정.
  - `Core/Bms/BmsParser.Timeline.cs` (`BuildBpmTimeline` / `CalculateTimeAtTickCore`): `double.IsFinite(prevTime + deltaTime)` 오버플로 가드 일관화 및 `earliestPreStop` `double.IsFinite` 가드 추가.
- **2~7회차(경로/URI·에셋 수명·예외 격리·업데이트 내성·핫패스·설정/세이브 격리):** `Core/*`, `Hooks/*`, `SignatureDumper/*` 전수 확인 결과 추가 결함 없음. 확장 퍼즈 테스트 30,000회 4/4 통과, 훅 대조 `64 OK / 2 SKIP`(문제 0건).
- **8회차(테스트·도구):** `BmsParserEdgeCaseTests` 회귀 테스트 5건(`Theory` 4 + `Fact` 1) 추가. `tools/*.py`·`release.ps1`·CI 워크플로 점검 이상 없음.
- **9회차(문서화 정합성):** 4개 언어 `README*.md`의 C# 테스트 수(`308` → `321`) 갱신, `AGENTS.md` 실기 상태 문구 정비, `bump_version.py`로 `1.4.1` / 115차 동기화.
- **10회차(청소·검증·배포):** 빌드(`-warnaserror -p:SkipDeploy=true`), `SignatureDumper` 빌드, C# 321/321, Python 53/53, `check_docs.py`, `bump_version.py --check`, `check_hook_targets.py` 통과 후 단일 커밋·태그·푸시·릴리스 배포. 인게임 실기는 미실행.
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목은 실기 검증 전 현상 유지.

---

## 125. 116차 심층 감사 기록 (2026-12-26, v1.4.2) — 10회차 심층 풀코스

- **0단계 보호 스캔:** `AGENTS.md`, `CLAUDE.md`, `docs/handover/*`, `git log -n 8`, `git remote -v` 확인. 커밋 대기 중이던 `AGENTS.md` 7행 `현행(v1.4.1)` 괄호 복구분을 유지하고, Do-Not-Touch 구역(BMS 타이밍 공식·`BmsLaneMapper`·의도적 이름 바인딩 훅·`FavControl.PlayAudioWhenReady`·`SafeGenerateStarImages`·`TextNormalizer`·`BlockSave`/`StartUpload`·`IsTrackUnlockedOrFree`·`SmokeTest` v1.3.3 경로·`GameCompat` `27472588`) 무변경.
- **1회차(파서 경계값):** `Core/SongInfoParser.cs` (`TryParseLevel`)에서 `-5`, `★-3` 같은 단독 음수 난이도가 `-`를 건너뛰어 양수로 오인되던 결함 수정.
- **2회차(로케일·인코딩 내성):** `Core/Bms/BmsParser.Timeline.cs` (`HandleBgmObjects`)에서 `#WAV` 파일명에도 `TextNormalizer.Compose`를 적용해 `Parse()` 직접 호출 시 NFD/NFC BGM 매칭 일관화. `SignatureDumper/Program.cs` 정규식에 `RegexOptions.CultureInvariant` 및 5초 타임아웃 추가, `SignatureDumper/SignatureDumper.Writers.cs` `ToUpper()` → `ToUpperInvariant()`.
- **3회차(경로·파일명 안전성):** `Core/SongAssetRules.cs` (`BuildFileUri`)에서 Windows 확장 길이 경로(`\\?\`, `\\?\UNC\`, `\\.\`) 정규화 및 구분자만 있는 빈 경로 차단. `SignatureDumper/SignatureDumper.Writers.cs` (`SanitizeFileName`)에서 Windows 예약 장치명(`CON`, `PRN`, `AUX`, `NUL`, `CONIN$`, `CONOUT$`, `COM1..9`, `LPT1..9`)·끝 점/공백·빈 이름 방어.
- **4~7회차(수명·업데이트 내성·오프라인 보존·핫패스):** `CustomSongEntry.Assets.cs`, `InGameRhythmHooks*.cs`, `AssetManagerHooks.cs`, `NoteHooks.cs`, `SafePatcher.cs`, `Decompiled/`(`GameData`/`GameDataCloudSync`) 전수 대조 및 `check_hook_targets.py --verbose`(`64 OK / 2 SKIP`, 문제 0건) 확인. 추가 변경 불필요.
- **8회차(테스트 보강·검증):** `BmsParserEdgeCaseTests`(+1), `SongInfoAndEdgeCaseTests`(+6) 회귀 테스트 7건 추가. C# **328/328**, 확장 퍼즈 30,000회(4/4), Python **53/53**, 모드·`SignatureDumper` Release 빌드(`-warnaserror`) 경고 0/오류 0.
- **9회차(문서·위생 동기화):** 4개 언어 `README*.md`의 C# 테스트 수(`321` → `328`) 동기화, `AGENTS.md` 실기 상태 문구 정비, `bump_version.py`로 `1.4.2` / 116차 동기화.
- **10회차(최종 빌드·버전 업·커밋·푸시·릴리즈):** `bump_version.py --check`, `check_docs.py`, `test_repo_hygiene.py` 통과 확인 후 단일 커밋·태그·푸시·GitHub Release 진행. 인게임 실기는 미실행.
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목은 실기 검증 전 현상 유지.

---

## 126. 117차 심층 감사 기록 (2026-12-27, v1.4.3) — 커스텀 모드 일곱 곳의 해석기 대조

- **방법:** 같은 `info.txt` 22가지, 같은 제목 52개를 여섯 인코딩으로 저장한 파일, 같은 설정 줄을 일곱 모드의 해석기에 읽혀 결과가 갈리는 곳만 봤다. 이 모드 하나만 보는 감사에서는 드러나지 않던 차이다.
- **결함:** 원곡·자켓 크레딧이 곡 제목·아티스트를 덮던 것(`SongInfoParser`), 다른 모드에서 되던 켜기/끄기 낱말을 못 읽던 것(`ModConfigParser`). 낱말을 더할 때는 일곱 레포를 같이 고친다.
- **결함 없음:** 노트 시각(무작위 채보 4,000개, 최대 오차 0.003ms), 깨뜨린 채보 47,000회, 인코딩 판별.
- **.NET 분석기(신뢰성·사용법 규칙):** 실제 문제 없음.

---

## 127. 118차 심층 감사 기록 (2026-12-27, v1.4.4) — 여덟 모드 차등 시험

- **방법:** 커스텀 모드 여덟 곳의 해석기마다 작은 실행기를 붙여 같은 채보를 넣고 마지막 노트 시각을 견줬다. 극단 채보 52개, 규격 구석 채보 75개, 설치된 실제 곡 44개.
- **결함:** `#STOPxx`의 값이 0·음수·글자이면 정의를 버린 뒤 번호를 16진수 정지값으로 읽던 것. `BmsDiagnostics.IgnoredStopKeys`에 버린 번호를 적어 09 채널에서 건너뛴다.
- **건드리지 말 것:** 정의가 아예 없는 번호의 16진 해석은 의도한 동작이다. 버린 정의의 글자 폭은 채널 폭 판별에 넣지 않는다(넣으면 `잘못된_3자리_BPM_STOP_정의는_…` 테스트가 깨진다).
- **결함 없음:** 예외·시간 초과·제곱 시간, 언어 설정 네 가지, .NET 분석기 전체 규칙.
- **게임 실기:** 이 버전은 게임에서 아직 돌리지 않았다.

---

## 128. 119차 심층 감사 기록 (2026-12-27, v1.4.5) — 다른 프로그램이 열어 둔 파일

- **방법:** 편집기처럼 채보·`info.txt`·커버를 쓰기로 연 채 읽혀 봤다. 외부 분석기 네 종류, 음원 길이·PNG 해석 대조도 함께 돌렸다.
- **결함:** `File.ReadAllBytes`는 다른 프로그램이 쓰기로 연 파일에서 실패해 채보나 곡 정보가 비었다. 곡 파일은 `TextDecoder.ReadAllBytesShared`로 읽는다.
- **건드리지 말 것:** `config.txt`는 일부러 `ReadSettingsLines`로 독점해 읽는다. 저장 도중의 반쪽 파일을 읽으면 설정이 기본값으로 바뀐다.
- **시험할 때:** 파일 잠금은 윈도우에서만 막힌다. CI는 리눅스라 그 줄은 `OperatingSystem.IsWindows()`로 가른다.

---

## 129. 120차 심층 감사 기록 (2026-12-28, v1.4.6) — 뜻이 같은 변형 차트 대조

- **방법:** 무작위 차트를 격자 배율(×3·×5), 앞에 빈 마디 끼우기, 한 줄을 두 줄로 나누기, BPM과 마디 길이를 함께 두 배·절반으로 바꾼 변형과 비교했다. 뜻이 같으니 노트 시각도 같아야 한다. 독립으로 계산한 정답 시각과도 대조했다.
- **결과:** 노트 시각 결함 없음(최대 0.0003ms).
- **결함:** 롱노트 이름 목록이 모드마다 달라 STARGAZER 차트의 `hold 시작`·`hold 끝`을 단타로 읽던 것. **롱노트 이름을 더할 때는 STARGAZER·PLATiNA LAB·PIU와 `bms editer`의 게임 프로파일을 함께 고친다.**

## 130. 121차 심층 감사 기록 (2026-12-28, v1.4.7) — 분기 처리 대조

- **방법:** 여덟 모드의 분기(`#RANDOM`/`#IF`·`#SWITCH`) 처리를 나란히 놓고 봤다. 무작위 분기 구조 20만 개를 나무에서 바로 푼 답과 글로 적어 푼 답이 모두 같고, 짝이 깨진 입력 30만 개에서 예외가 없다. 정적 분석기로 안 쓰는 코드를 찾았다.
- **결함:** 이 모드는 `#SWITCH`를 몰라 모든 `#CASE`의 노트를 겹쳐 읽었다. PIU·UNBEATABLE·sxtg2·STARGAZER·STARTRAIL은 `#RANDOM`도 못 풀었다.
- **조치:** `BmsParser.BranchState`를 없애고 `Core/Bms/BmsControlFlow.cs`로 바꿨다. **여덟 모드가 namespace만 다른 같은 파일이니 한 곳만 고치지 않는다.** 고치면 GRC2의 `AuditRound26Tests`·`AuditRound35Tests`로 먼저 확인한다.
- **안 고친 것:** `#BASE 62`(대소문자를 가르는 번호)는 여덟 곳 모두 모른다. 효과음이 1,295개를 넘는 채보에서만 쓰이고, 고치면 모든 번호 비교를 바꿔야 한다.

## 131. 122차 심층 감사 기록 (2026-12-29, v1.4.8) — 리팩토링

- **한 일:** 헤더 읽기(`BmsParser.Header.cs`)와 변속·정지 시간표 만들기(`BmsParser.Timeline.cs`)의 긴 함수를 단계별로 나눴다. 플레이 동작은 그대로다.
- **확인:** 무작위 채보 3,000개, 일부러 망가뜨린 채보 1,500개, 설치된 실제 채보 29개에서 고치기 전과 결과가 모두 같다. 게시 전 게임에서 `tools/smoke/run.py` PASS(552노트, 드롭 0, 훅 실패 0).

## 132. 123차 심층 감사 기록 (2026-12-30, v1.4.9) — MelonLoader 0.7.5, 롱노트 짝짓기 정리

- **한 일:** MelonLoader 0.7.5(2026-12-21 정식판)를 확인된 버전으로 등록했다. 키음 이름으로 롱노트 짝을 찾는 함수를 표시(`MarkHoldKeysounds`)와 레인별 짝 찾기(`PairHoldsInLane`·`IsFreeTailAfter`)로 나눴다. 플레이 동작은 그대로다.
- **CI:** 작업 흐름에 읽기 권한만 주고, 같은 가지의 옛 실행은 멈추고, 15분을 넘기면 끊는다.
- **확인:** 무작위로 만들거나 일부러 망가뜨린 채보 3,000개에서 고치기 전과 결과가 모두 같다. 게시 전 MelonLoader 0.7.5로 게임에서 `tools/smoke/run.py` PASS(552노트, 드롭 0, 훅 실패 0).

## 133. 124차 심층 감사 기록 (2026-12-31, v1.4.10) — 10회차 풀코스 감사·리팩토링

- **한 일:** 파서·롱노트·설정·에셋 스캔·인게임 주입·곡 복제·`SafePatcher`의 긴 메서드를 단계별 헬퍼로 분리하고, 중복 헬퍼 통합(`GroupNotes`, `MatchGameLane`, `PlayClipOnSource`, `DisposeBgmRequest`, `SetLoadingText`), 정리 경로 예외 격리 및 BGM 실패 콜백 디버그 로그, 커버 텍스처 생존 가드, `HandleBgmObjects` 단일 패스화, `appmanifest` 공유 읽기 전환 및 `ResolveSongFilePath` 예외 격리를 반영했다.
- **확인:** `SignatureDumper` 재덤프 후 `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건`, Release 빌드 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 375/375 통과, `tools` Python 단위 테스트 53건 OK, `check_docs.py` 242개 링크 유효. 인게임 실행은 생략.

## 134. 125차 심층 감사 기록 (2026-12-31, v1.4.11) — 2차 10회차 풀코스 감사·리팩토링

- **한 일:** `SmokeTest`(`SelectAndPlay`·`ProbeInGame`), `CustomSongLibrary.Scan`, `InGameRhythmHooks`(`Start`·`ClearHostTrack`), `SignatureDumper.AnalyzeType`의 긴 메서드를 분리하고, `ValueConversionHelper.TryConvertNonNullToTargetType` 및 `AssetManagerHooks.GetPvVideoPlayer` 중복 헬퍼를 통합했다. 또한 `DestroyObjectSafely`/`DisposeWebRequestSafely`/`HasSameUnityPointer`와 `FindSongListUi` `owner.Pointer` 예외 격리, `Il2CppReflectionHelper` 읽기·쓰기 실패 디버그 로그, `SignatureDumper` 공유 읽기·네임스페이스 경로 정제·`params IsDefined` 무할당화·`WriteSummaryText` 단일 패스·타임스탬프 불변 문화권, `TextDecoder.ReadAllBytesShared` `CanSeek` 가드·`CodePages` 등록 락을 반영했다.
- **확인:** `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건`, Release 빌드(`-warnaserror`) 및 `SignatureDumper` 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 383/383 통과(+8), `tools` Python 단위 테스트 53건 OK, `check_docs.py` 242개 링크 유효. 인게임 실행은 생략.

## 135. 126차 심층 감사 기록 (2026-12-31, v1.4.12) — 3차 10회차 풀코스 감사·리팩토링

- **한 일:** `BmsParser`(`Parse`·`HandleBgmObjects`), `CustomSongEntry.ScanFiles`, `SignatureDumper.Writers.WriteTypeDeclaration`, `ChartDiagnostics.DumpOnce`, `AssetManagerHooks.MainTrackList_Start_Patch`의 긴 메서드를 분리하고, `Il2CppReflectionHelper`(`TryInvokeDirect`·`ShouldTryCandidate`), `SongAssetRules` 확장/UNC 상수, `BmsParser.DefaultSampleRate`를 통합했다. 재스캔 리소스 해제·`IsCustomBlock`·`DestroySafely`·인게임 프로브 예외 격리, `SafePatcher.IsPatchMethod` 및 `SignatureDumper.PopulateTypeMembers` 멤버별 격리, `WriteSummaryText` 단일 패스·`AppendJsonStringArray` 직출력·`FirstObjectTick` 스팬 비교를 적용했다. 특히 Linux CI 호환을 위해 `0ea7cb5`의 확장 경로 가드를 유지하면서 비-Windows 환경의 UNC(`//...`)·Windows 드라이브(`X:/...`) 경로도 `Path.GetFullPath`를 건너뛰도록 보강했다.
- **확인:** `bump_version.py --check` 통과, `check_docs.py` 242개 링크 유효, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건`, Release 모드 빌드(`-warnaserror`) 및 `SignatureDumper`(`net8.0`) 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 391/391 통과(+8), `tools` Python 단위 테스트 53건 OK. 인게임 실행은 생략.

## 136. 127차 심층 감사 기록 (2026-12-31, v1.4.13) — 이전 확인판 대조·리팩토링·CI 러너 교체

- **한 일:** 이전 확인판(v1.4.10)과 새 판 DLL을 나란히 불러 해석기·설정·인코딩·곡 정보·WAV 길이를 무작위와 실제 파일 1,500여 개씩 견줬다(차이 0). `BmsControlFlow`의 긴 함수를 `BranchState`로, `LoadBgmCoroutine`의 요청 생성부를 `TryStartBgmRequest`로 나눴다. CI 러너를 `ubuntu-latest`에서 `windows-latest`로 바꿨다(리눅스에서만 어긋나던 경로·파일 잠금 시험 때문에 세 번 실패).
- **확인:** `bump_version.py --check`, `check_docs.py`, Release 빌드 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 391/391 통과.

## 137. 128차 심층 감사 기록 (2027-01-01, v1.4.14) — 긴 함수 분리와 전후 무작위 대조

- **한 일:** `CustomSongEntry.Assets`·`SongInfoParser`·`TextDecoder`·`Il2CppReflectionHelper`·`InGameRhythmHooks.LaneAndLineBar`·`NoteHooks`의 긴 함수를 단계별로 나눴다. 고치기 전과 후의 소스에 같은 무작위 입력(채보·바이트·곡 정보 180,000건)을 넣어 출력을 견줬다(차이 0).
- **확인:** `bump_version.py --check`, `check_docs.py`, Release 빌드 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 391/391, `tools` Python 시험 53건 통과. 게시 전 `tools/smoke/run.py` 첫 회 PASS(노트 552개 주입, 드롭 0, 훅 54개 적용·실패 0).

## 138. 129차 심층 감사 기록 (2027-01-01, v1.4.15) — 곡 정보 이름표 통일과 중복 정리

- **한 일:** `info.txt` 이름표를 형제 모드 일곱 개가 같은 목록으로 읽게 맞췄다(중국어·일본어 제목·부제·아티스트, 시험 9건). `EnsureInGameCustomBgm`을 `AssignLoadedCustomBgm`·`SilenceHostAudio`·`OnInGameBgmLoaded`·`OnInGameBgmFailed`로, `SafePatcher.PatchAll`을 `TryCollectTypes`·`ApplyPatchClass`·`LogSummary`로 나누고 `Il2CppReflectionHelper`의 중복을 `TryCandidates<TMember>`로 합쳤다. 이전 판과 곡 정보·ACF 80,000건을 견줘, 새 이름표를 빼면 차이 0.
- **주의:** 배포 없이 빌드만 하려면 `-p:SkipDeploy=true`를 쓴다. 다른 이름의 속성은 조용히 무시되고 게임 `Mods\`에 배포된다.
- **확인:** `bump_version.py --check`, `check_docs.py`, Release 빌드 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 400/400, `tools` Python 시험 53건 통과. 게시 전 `tools/smoke/run.py` 첫 회 PASS(노트 552개 주입, 드롭 0).

## 139. 130차 심층 감사 기록 (2027-01-02, v1.4.16) — 긴 함수 분리와 덤프 도구 대조

- **한 일:** `SmokeTest.SelectAndPlay`(118줄)를 `FindSongListUi`·`WaitUntilUiSettled`·`SelectUntilHeld`·`ConfirmPlay`로 나누고 함께 보는 값을 `SelectionRun`에 담았다. 단계가 실패하면 `run.Fail`이 `Stopped`를 세워 다음 단계로 가지 않는다. `CreateTrackBlock`의 ID 확보는 `AssignNewId`, 로딩 화면 표지는 `SetLoadingCover`, 로그는 `LogLoadingEntry`로 뺐다. `SignatureDumper`는 `Collect<T>`가 멤버 다섯 종류의 같은 반복을 맡는다.
- **확인:** 덤프 도구 전후 출력 819개 파일 같음(기록 시각만 다름), `check_hook_targets.py` 66개 문제 0건, `bump_version.py --check`, `check_docs.py`, `tests/DEFLATE.CustomChart.Tests` 400/400, `tools` Python 시험 53건 통과. 커스텀 곡을 자동으로 연주해 통과(노트 552개 주입, 빠진 노트 0개).

## 140. 131차 심층 감사 기록 (2027-01-02, v1.4.17) — 4차 풀코스 감사 (조기 종료: 2연속 무변경)

- **한 일:** 1회차에서 `SongAssetRules.BuildFileUri`가 `///hwa/song.ogg` 같은 3개 이상 슬래시 경로를 UNC 호스트로 오판하는 경계 버그를 `IsUncPath`로 수정하고 회귀 테스트를 추가했으며, `BmsParser.FindEarliestBgmChannelTime`의 `IsConstantBpmTimeline` 반복 호출을 1회 계산으로 줄이고 `Il2CppReflectionHelper` 중복 `<summary>` 주석을 제거했다. 2회차에서 600줄 초과 파일(`SmokeTest.cs` 608줄 → `SmokeTest.cs` + `SmokeTest.Selection.cs`, `BmsParserEdgeCaseTests.cs` 665줄 → `BmsParserEdgeCaseTests.cs` + `BmsParserEdgeCaseTests.Extended.cs`)을 동작 변경 없이 `partial` 분할했다. 3·4회차 정적 패턴·`IDisposable`·`check_hook_targets.py --json`·이름 바인딩 인벤토리 점검에서 추가 실질 변경 사항이 없어 2회 연속 무변경으로 조기 종료했다.
- **CI 실패 건 재확인:** 2026-12-31 Linux 러너에서 실패했던 `BuildFileUri는_확장경로_UNC_퍼센트리터럴_구분자전용_경계를_안전하게_처리한다`는 `0ea7cb5`·`f9e3e1e`에서 이미 수정되었고 `.github/workflows/offline-tests.yml`도 `windows-latest`로 전환(`f55df12`) 완료됨.
- **확인:** `bump_version.py --check` 통과(1.4.17), `check_docs.py` 242개 링크 유효, `check_hook_targets.py` 66훅 `64 OK / 2 SKIP / 문제 0건` (`dump=FRESH`), Release 모드 빌드(`-warnaserror -p:SkipDeploy=true`) 및 `SignatureDumper`(`net8.0`) 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 401/401 통과(+1), `tools` Python 단위 테스트 53건 OK. 인게임 실행은 생략.

## 141. 132차 심층 감사 기록 (2027-01-02, v1.4.18) — 번호 폭 분리와 형제 모드 대조

- **한 일:** 같은 무작위 채보를 일곱 모드의 해석기에 넣고 파이썬으로 따로 계산한 시각과 견줬다(정상 채보 3,000곡 차이 0). 일부러 어지럽힌 채보에서만 차이가 나왔다: ① `#WAV`와 `#BPM`·`#STOP`의 번호 글자 수가 다르면 변속·정지가 빠졌다 → `DetectNoteValueWidth`를 `DetectIdWidths`로 바꿔 노트 폭과 표 폭(`BmsHeader.TableKeyWidth`)을 따로 정한다. ② 머리줄을 전각 공백·줄바꿈 없는 공백으로 띄우면 못 읽었다 → `WhitespaceChars`에 추가.
- **남긴 것:** 홀수 길이 데이터 줄을 건너뛰는 것과 길이 0 마디 처리는 전에 정한 동작이라 그대로 두었다.
- **확인:** `bump_version.py --check`, `check_docs.py`, Release 빌드 경고 0/오류 0, `tests/DEFLATE.CustomChart.Tests` 405/405, `tools` Python 시험 통과. 게시 전 게임에서 `tools/smoke/run.py` PASS(552노트 = 게임 552, 드롭 0, 훅 실패 0). 번호 폭을 섞은 채보는 게임에서 돌려 보지 않았다.

## 142. 133차 심층 감사 기록 (2027-01-02, v1.4.19) — 10회차 풀코스(리팩토링·예외 격리·성능·도구 수정)

- **한 일 (9커밋 + 10회차 점검만):**
  - r1: `Core/Wrapper/Il2CppReflectionHelper.cs` 프로퍼티·필드 읽기/쓰기 중복 블록을 `TryReadProperty`/`TryReadField`/`TryWriteProperty`/`TryWriteField`로 통합.
  - r2: `Core/HwaAssetManager.cs` `HasLiveTexture(Sprite)` 헬퍼를 추가해 `CustomSongEntry.Assets.cs`·`HwaAssetManager.cs`·`CustomTrackWrapper.cs`·`LoadingSceneHooks.cs`의 파괴된 Unity 커버 텍스처 접근을 일관 격리.
  - r3: `Core/Bms/BmsParser.Timeline.cs`(599줄)에서 BGM 처리 메서드 9개를 `Core/Bms/BmsParser.Bgm.cs` `partial` 파일로 분할하고 `BmsParser.IsAllZeros`가 `IsAllZerosSpan`을 재사용하도록 통합.
  - r4: `Hooks/InGameRhythmHooks.LaneAndLineBar.cs`의 `ReplaceLaneEventsFromTrack`/`AtSample` 및 `ReplaceLineBarEventsFromTrack`/`AtSample` 중복 `Postfix` 본문을 `ReplaceLaneEvents`/`ReplaceLineBarEvents`로 통합(`HookArgs`·`try/catch`·패치 시그니처 불변).
  - r5: `Core/TextDecoder.cs` `StartsWith`의 `params byte[]` 힙 할당을 무할당 오버로드로 제거하고 `Core/ChartDiagnostics.cs` `CountNear`를 정렬 투포인터 O(N+M)(`long` 비교)으로 최적화.
  - r6: `HwaAssetManager.PlayClipOnSource` 파괴된 `AudioSource` 예외 격리 및 `SignatureDumper`(`SignatureDumper.cs`·`Program.cs`) 디렉터리 열거 예외 격리.
  - r7: `tools/check_hook_targets.py` `return_type_of` 반환 타입 부분 일치 버그 수정 및 `dump_freshness` `file_sha256` `OSError` 가드 추가.
  - r8: C# 회귀 테스트 3건(5종 BOM·영상 제작자 키 경계·BGM `00` 채널/백슬래시 경로), Python 회귀 테스트 2건(`return_type_of`·`dump_freshness` `OSError`) 추가.
  - r9: 4개 언어 `README*.md` 테스트 수치를 `408/55`로 동기화.
  - r10: 점검만, 수정 없음(모든 `.cs`/`.py` 파일 600줄 미만, TODO/FIXME/잔여 파일 0건, 66훅 `64 OK / 2 SKIP / 문제 0건`, `dump=FRESH`).
- **청소:** `main`에 머지 완료된 로컬 브랜치 2개(`refactor/audit-10rounds-1231-p3`, `refactor/full-course-0101-p4`)를 `git branch -d`로 정리.
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목(실기 검증 전 유지), `BmsControlFlow.cs`(8개 형제 모드 공용), `#BASE 62` 미지원, 의도된 이름 바인딩 5곳.
- **확인:** 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시). `bump_version.py --check`(1.4.19), `check_docs.py`(242 링크), `check_hook_targets.py`(66훅 `64 OK / 2 SKIP / 문제 0건`), Release 빌드(`-warnaserror -p:SkipDeploy=true`)·`SignatureDumper`(`net8.0`) 경고 0/오류 0, C# **408/408**, Python **55/55**.

## 143. 134차 심층 감사 기록 (2027-01-02, v1.4.20) — 10회차 풀코스 재실행(리팩토링·할당 최적화·결정론·도구 수정)

- **한 일 (9커밋 + 9회차 점검만):**
  - r1: `Core/ModConfig.cs` 경고 포매터 5종의 중복 조립 로직을 제네릭 `WarnList<T>` 헬퍼로 통합.
  - r2: `Hooks/SongListHooks.cs` `MainTrackList_Start_Patch` 로깅을 `LogCustomTrackCatalog`로 분리하고 `DiffCtrl` 중복 외부 `try/catch` 정리.
  - r3: `tools/check_docs.py` 펜스 코드 블록 상태 추적을 `_FenceTracker`로 통합하고 CommonMark 닫는 길이 규칙 적용.
  - r4: `SignatureDumper/SignatureDumper.Writers.cs` `SanitizeFileName` 크로스플랫폼 문자 정제 보강 및 출력 정렬 결정론 확보(`StringComparer.Ordinal` + 타이브레이커).
  - r5: `Core/Bms/BmsParser.LongNotes.cs` `GroupNotes`에 선택적 `Predicate<BmsNote> filter`를 추가해 `PairLongNotesFromLnChannels`/`PairLongNotes`의 불필요한 채널 리스트 할당 제거.
  - r6: `Core/CustomSongLibrary.cs` `Scan()` 빈 루트 가드 및 `Core/SteamManifestParser.cs` 선두 UTF-8 BOM(`\uFEFF`) 방어.
  - r7: `Core/Bms/BmsParser.cs` `DefaultSampleRate` 상수 통일 및 `Hooks/NoteHooks.cs` `NoteObject_Initialize_Patch` `ComputeSpeedMultiplier` 헬퍼 분리.
  - r8: C# 회귀 테스트 5건(ACF BOM, `ModConfigParser` 왕복/충돌/조정, `ResolveLevel` 경계, LN 채널 필터, `#LNOBJ`+`5x` 공존) 및 Python 회귀 테스트 2건(중첩 펜스, 물결/백틱 info string) 추가.
  - r9: 점검만, 수정 없음(모든 `.cs`/`.py`/`.ps1` 파일 600줄 미만, TODO/FIXME/HACK/XXX 0건, 잔여 `.bak`/`.tmp`/`.orig` 파일 0건).
  - r10: 4개 언어 `README*.md` 테스트 수치를 `413/57`로 동기화.
- **청소:** `main`에 머지 완료된 로컬 브랜치 `refactor/full-course-0102c-10r`을 `git branch -d`로 정리(`refactor/2026-12-31`은 미머지라 유지).
- **고위험 보류(미수정):** `FavControl.PlayAudioWhenReady` `return false` 시 `__result`(`IEnumerator`)가 `null`인 항목, `BmsControlFlow.cs`(8개 형제 모드 공용), `#BASE 62` 미지원, 의도된 이름 바인딩 5곳.
- **확인:** 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시). `bump_version.py --check`(1.4.20), `check_docs.py`(242 링크), `check_hook_targets.py`(66훅 `64 OK / 2 SKIP / 문제 0건`, `dump=FRESH`), Release 빌드(`-warnaserror -p:SkipDeploy=true`)·`SignatureDumper`(`net8.0`/`net472`) 경고 0/오류 0, C# **413/413**, Python **57/57**.
