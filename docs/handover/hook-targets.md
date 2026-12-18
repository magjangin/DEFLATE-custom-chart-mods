# DEFLATE — 핵심 후킹 타깃 시그니처 & 주입 파이프라인

> 상위 허브 문서: [AGENTS.md](../../AGENTS.md)  
> 이 문서는 `AGENTS.md` 경량화를 위해 §4 훅 테이블을 손실 없이 분리한 상세 문서입니다.  
> 훅 대조 자동화(`tools/check_hook_targets.py`, `--json`, 총 65패치 `63 OK / 2 SKIP`) 및 업데이트 복구 절차는 [update-playbook.md](update-playbook.md), 설계 배경(§3-②·⑤·⑦·⑧)은 [rationale-and-design.md](rationale-and-design.md)를 참조하세요.

---

## 4. 핵심 후킹 타깃 시그니처 & 주입 파이프라인

| 후킹 클래스 & 메서드 | 타이밍 | 역할 및 주입 로직 |
| :--- | :--- | :--- |
| `MainTrackList.Start` | Postfix | `High` 우선순위로 원본 `WindShifter` 복제 및 O(1) 등록, `Normal` 커버 주입, `Last` 카탈로그 로깅 |
| `TrackListBlockCtrl.SetSelected` | Postfix | 곡 목록 커서 이동 시 현재 활성 트랙(`HwaAssetManager.Active`) 갱신 및 커버 적용. 1.2에서 시그니처가 `(bool isSelected, bool animated = true)`로 확장됨 — Postfix는 `isSelected`만 받아도 Harmony 바인딩 유지 |
| `MainTrackList.GotoSceneData` | Prefix / Postfix | Prefix: `ApplyMetaToGameData`로 커스텀 메타데이터 주입. Postfix: `EnterGameplay`. ⚠ 1.2 **사용자 플레이 경로에서는 호출되지 않음**(로딩 씬 경유) — 메타데이터는 `LoadingGamePlay` 훅이 담당 |
| `MainTrackList.GoToScene` | Prefix | 진단 전용: 전환 씬 이름 로깅(`[씬 전환 탐지]`) |
| `TrackAssetManager.LoadAudioClip` / `LoadVideoURL` | Prefix (`__args`) | 활성 커스텀 곡의 **숙주 Key와 일치하는 요청만** 커스텀 BGM/BGA로 대체(곡 선택·인게임 공통, [rationale-and-design.md](rationale-and-design.md) §3-②). 1.2 인게임 BGA는 이 경로로 적용됨 |
| `SimpleRandomVideo.LoadVideoSmart` | Prefix | 곡 선택/결과/인게임 BGA VideoPlayer에 커스텀 MP4 URL 주입 |
| `LoadingGamePlay.Start` | Postfix | `EnterGameplay`, 로딩 UI 메타데이터 주입(오타 필드 폴백 포함) |
| `RhythmGameController.Start` | Prefix / Postfix | Prefix: `EnterGameplay`(최후 안전망). Postfix: 인게임 BGM 0ms 즉시 할당(`EnsureInGameCustomBgm`), 오토플레이(`AutoMode` 또는 스모크 테스트) 강제, 판정 파라미터 로깅, 스모크 테스트 점검 예약 |
| `RhythmGameController.InitializeKoreographyTracks` | Postfix | `dropEventSamples`에 O(1) 드롭 레인 노트 주입(`PopulateCustomDropEvents`) 및 원본 잔여 이벤트 정리 |
| `RhythmGameController.LoadDropEventTimesFromKore` | Postfix (`__args`) | 루프 리셋/재로드 시 숙주 드롭 노트가 복원되지 않도록 `PopulateCustomDropEvents`로 차단·재주입 |
| `RhythmGameController.LoadKoreographyEvents` | Postfix (`__args`) | **[핵심]** 게임 레인(`hihat_1~4`, `snare_left`/`kick_left`/`kick_right`/`snare_right`, `drop`)별로 BMS 노트를 O(1) 인덱스로 주입. 노트는 파싱 시 **채널=열, 키음=하이햇/킥·스네어**로 정확히 한 레인에 배정([bms_mapping_spec.md](../bms_mapping_spec.md)) |
| `RhythmGameController.ReplaceLaneEventsFromTrack` / `AtSample` | Postfix | 재시작·모드 전환 시 레인 이벤트가 원본 차트로 복원되지 않도록 커스텀 BMS 노트 재주입 |
| `RhythmGameController.LoadLineBarEvents` / `ReplaceLineBarEventsFromTrack` / `AtSample` | Postfix | BMS 마디/박자 기반 커스텀 라인바 이벤트 주입 및 재시작 복원 방지 |
| `GameData.SaveGameData` / `SaveGamePlayDataToFile` / `UpdateGamePlayData` / `SaveLocalOnlyData` / `SaveCharBlockStates` / `QueueDeferredSave` / `FlushDeferredSaveIfNeeded` & `GameDataCloudSync.ScheduleAutoUpload` / `HandleGameDataSaved` / `UploadLatestSave` / `KeepLocalSave` / `StartUpload` | Prefix | `BlockSave=1` 또는 커스텀 곡 활성(`ShouldBlockSave`) 시 상시 차단 — `BlockSave=0`의 순정 곡 저장·클라우드 동기화는 정상 유지 (`UploadLatestSave`/`KeepLocalSave`/`StartUpload`는 실패 콜백을 즉시 호출해 UI 무한 대기 방지; `StartUpload`는 Build `27472588` 신규 진입점이며 `Prepare()` 가드로 구 빌드 호환) |
| `GameData.IsTrackUnlockedOrFree` | Prefix (`__args`) | 커스텀 곡 사본 ID에 한해 `true` 반환으로 잠금/DLC 체크에 의한 비활성화 방지 (원곡 ID는 원본 통과) |
| `Key_indicator.Start` | Prefix | 곡 시작 시 거슬리는 키 가이드 UI 강제 숨김 |
