[한국어](custom_asset_modding_guide.md) · [English](../docs-en/custom_asset_modding_guide.md) · [日本語](../docs-ja/custom_asset_modding_guide.md) · [简体中文](../docs-zh-CN/custom_asset_modding_guide.md)

# DEFLATE 커스텀 에셋 주입 모드 개발 & 훅 매뉴얼 (DEFLATE Custom Asset Modding)

*DEFLATE* (Unity / Il2Cpp) 게임에서 외부 미디어 에셋(`hwa/` 폴더)인 **BGM 오디오**, **BGA 비디오**, **PNG 자켓 커버**를 오프라인 오버라이드하고 인게임에 완벽히 연동하기 위해 구축된 **`HwaAssetManager`** 아키텍처 및 훅 포인트 기술 문서입니다.

---

## 1. 개요 및 폴더 구조

### 📁 Custom Asset Directory (`hwa/`)
게임 실행 루트 디렉터리에 위치하며, 모드가 실행될 때 `CustomSongLibrary`가 디렉터리를 스캔해 **커스텀 곡 카탈로그**를 만들고, 곡 수만큼 곡 목록에 사본을 주입합니다. `HwaAssetManager`는 그중 **현재 선택된 곡(Active)**의 에셋을 각 훅에 노출하는 파사드입니다.

```
DEFLATE/
├── MelonLoader/
├── Mods/
│   └── DEFLATE custom chart.dll
└── hwa/
    ├── info.txt / music.ogg / video.mp4 / cover.png ...   # (구방식) 루트 직접 배치 = 곡 1개
    ├── 홀드 모음/                                          # .wav만 있는 폴더 = 키음 보관함으로 간주, 무시됨
    ├── 단독 곡 폴더/                                        # 앨범 없는 곡 1개
    │   ├── info.txt / chart.bms / music.ogg / video.mp4 / cover.png
    └── 앨범 이름/                                           # 하위에 곡 폴더만 있으면 = 앨범 폴더
        ├── 곡 A/
        │   └── info.txt, chart.bms, music.ogg, video.mp4, cover.png
        └── 곡 B/
            └── ...
```

**폴더 판정 규칙 (`CustomSongEntry.TryCreate` / `CustomSongLibrary.Scan`)**

| 폴더 상태 | 판정 |
| :--- | :--- |
| `info.txt`(또는 다른 `.txt`) · `.bms/.bme/.bml` · `.png`(또는 키워드 포함 `.jpg`/`.jpeg`) · `.mp4/.webm/.mov/.m4v` 중 하나라도 직접 있음 | **곡 폴더** |
| 오디오 파일만 있음 (`.wav` 키음 모음 등) | 곡 아님 → 무시 |
| 에셋 없이 하위 폴더만 있음 | **앨범 폴더** (하위 폴더들을 곡으로 스캔) |
| `__MACOSX/` · '.'로 시작하는 숨김 폴더(`.git` 등) · `$RECYCLE.BIN` · `System Volume Information` | 시스템/도구 폴더 → 무시 (v1.1.72~) |
| 곡 폴더 안의 `._*`(macOS AppleDouble) · `.DS_Store` 파일 | 에셋 후보에서 제외 — `._cover.png`가 진짜 `cover.png`보다 먼저 잡혀 커버가 깨지던 문제 방지 (v1.1.72~) |
| 읽을 수 없음 (권한 없음 · 260자 초과 경로 · 동기화 중인 클라우드 폴더 등) | 그 폴더만 경고 후 건너뜀 → 나머지 곡은 정상 스캔, 요약 줄에 "읽지 못해 건너뛴 폴더 N개" 표시 (v1.1.71~) |

**메타데이터 우선순위**
- 곡 제목: `info.txt`의 `title/제목` → 곡 폴더 이름 (루트 직접 배치는 폴더 이름을 쓰지 않고 기본값 유지)
- 앨범명: `info.txt`의 `album/앨범` → 상위 앨범 폴더 이름 → 기본값 `custom albums`
- 곡 목록 주입 순서: 앨범 폴더명 → 곡 폴더명 오름차순 (게임의 `tracks` 배열은 평면 배열이라 앨범은 **그룹 UI가 아니라 `TrackAlbum` 라벨 + 주입 순서**로만 표현됩니다)

---

## 2. 핵심 에셋 관리자 아키텍처

에셋 로직은 세 클래스로 나뉘어 있습니다.

| 클래스 | 역할 |
| :--- | :--- |
| `CustomSongLibrary` | `hwa/` 폴더 스캔, 커스텀 곡 카탈로그(`Entries`), 현재 선택된 곡(`Active`) 판정 |
| `CustomSongEntry` | 곡 폴더 하나: 파일 분류(BGM/BGA/커버/info/BMS), info.txt·BMS 파싱, PNG 커버 스프라이트 로딩, BGM `UnityWebRequest` 비동기 로딩과 캐싱 (`SongAssetRules` 순수 규칙 사용) |
| `HwaAssetManager` | `Active` 곡의 에셋을 훅에 노출하는 파사드 + `VideoPlayer` URL 바인딩(`ApplyCustomBga`), UI 자켓 교체(`ApplyCustomCover*`) |

**곡 폴더 안의 파일 고르기 (`CustomSongEntry.ScanFiles`)**
- BGM: `.ogg` › 이름에 `music`/`bgm`/`song`/`track`/`audio`가 들어간 파일 › 용량이 큰 파일 순 (지원 확장자 `.ogg`/`.wav`/`.mp3`)
- BGA: `.mp4`/`.webm`/`.mov`/`.m4v` 지원 (`BgaRank`: 이름에 `pv`/`bga`/`video`/`movie`/`영상`이 들어간 파일 우선)
- 커버: 이름에 `cover`·`jacket`·`thumbnail`·`thumb`·`커버`·`자켓`이 들어간 `.png`/`.jpg`가 우선, 없으면 처음 나오는 `.png`
- 차트: `.bms`·`.bme`·`.bml` 지원. `info.txt`의 `chart_easy`/`chart_normal`/`chart_hard` 지정을 최우선으로 쓰고, 없으면 파일명의 난이도 키워드(`easy`/`normal`/`hard` 등 — `ez`/`nm`/`hd` 약어는 단어/구분자 경계 검사 적용)를 자동 매칭하며, 미지정 난이도는 기본 BMS로 폴백
- 메타데이터: `info.txt` 우선, 없으면 처음 나오는 `.txt` (`#`, `//` 주석 줄은 무시)

### 🖼️ PNG Cover Sprite Caching & Filtering
- `ImageConversion.LoadImage`를 통해 PNG/JPG 바이트 데이터를 `Texture2D`(RGBA32, Mipmap 비활성화)로 읽어옵니다.
- UI 전용 스프라이트이므로 Mipmap을 끄고(`false`) `SpriteMeshType.FullRect`를 사용해 메모리(+33%)와 윤곽 메시 계산 비용을 줄이며, `FilterMode.Bilinear` 및 `TextureWrapMode.Clamp`를 적용합니다. `Texture2D`와 `CoverSprite`에는 `HideFlags.DontUnloadUnusedAsset`을 부여해 씬 전환 시 미사용 에셋 정리에 의해 해제되지 않도록 보호합니다. 2048×2048 초과 이미지는 로그로 경고합니다.
- 중복 재할당 및 프레임 노이즈를 억제하기 위해 동일 스프라이트 할당 검사를 수행합니다.

### 🎬 VideoPlayer Addressables Override Pattern
- Unity Addressables 기반 `VideoPlayer`는 기본적으로 `VideoSource.VideoClip`으로 설정되어 있습니다.
- 외부 MP4 주입 시 반드시 `VideoSource.Url`로 전환 후 `url` 설정 및 `Prepare() → Play()` 호출을 수행합니다.

```csharp
player.source = VideoSource.Url;
player.url = bgaUrl;
player.Prepare();
player.Play();
```

### 🎵 BGM AudioSource Streaming Playback
- `UnityWebRequestMultimedia.GetAudioClip`을 사용하여 OGG/WAV/MP3를 비동기로 받아옵니다. 로드된 `BgmClip`에는 `HideFlags.DontUnloadUnusedAsset`을 적용하고 `_bgmRequest` 수명을 클립과 함께 관리해(`ResetLoadedAssets` 또는 새 요청 덮어쓰기 시 해제) 스트리밍 버퍼 조기 해제를 방지합니다.
- 주입 직후 기존 `audioCom.Stop()` → `audioCom.clip = customClip` → `audioCom.Play()`를 호출하여 원본 오디오를 오버라이드합니다. 인게임 대기 중에는 요청 시점의 곡 엔트리(`requestedEntry`)를 캡처해 완료 시에도 현재 인게임 컨텍스트와 활성 곡이 일치할 때만 `koreo.SourceClip`을 갱신합니다.
- 음원 길이에 맞춰 `RhythmGameController.UpdateSongDurationScrollbar` 진행률 바가 자동 연동됩니다.

---

## 3. 씬/컴포넌트별 훅 포인트 분석

### 1) 곡 선택 씬 (Song Select & Main Track List)
- **타겟 클래스**: `MainTrackList`, `MainTrackListBlock`
- **주입 메커니즘**:
  - `MainTrackList.Start` 시점에 원천 데이터 배열 `__instance.tracks` (`Il2CppReferenceArray<MainTrackListBlock>`)를 탐색합니다.
  - 타겟 곡 데이터 객체의 `MainTrackListBlock.TrackCover` 자체를 커스텀 PNG 스프라이트로 세팅합니다.
  - 이를 통해 **커서 위치와 상관없이 타겟 곡 카드와 메인 상세 자켓(`UI_Cover`)에 핀포인트로 자켓이 적용**되며, 리스트의 다른 원본 곡 카드들은 자기 고유 자켓을 유지합니다.

### 2) 로딩 씬 (Loading Scene)
- **타겟 클래스**: `LoadingGamePlay`
- **주입 메커니즘**:
  - `LoadingGamePlay.Start`, `InitializeAndPlayAnimations`, `HandleEmptyFields` 세 지점의 `Postfix`에서 모두 같은 주입(`ApplyLoadingUiMetadata`)을 실행해, 뒤늦게 원본 값으로 되돌아가는 현상을 막습니다.
  - 주입 대상: `gameData`(제목/아티스트/BGA 제작자/앨범/난이도/커버)와 로딩 UI(`NowTrackTitle`, `NowTrackAurthor`, `NowTrackPVAuthor`, `NowTracLabel`, `NowTrackScore`(매퍼 표기), `NowTrackDifficulty`, 별 개수, `NowTrackCover`, `NowTrackCover_bg`).
  - `LoadingGamePlay.Start`에서 커스텀 BGM 사전 로딩도 시작합니다.

### 3) 인게임 씬 (In-Game HUD & Controller)
- **타겟 클래스**: `RhythmGameController`, `CoverArtController` (`HUDControl`은 `RefreshSongMetaUI` 로그만 남기고 값은 바꾸지 않음)
- **주입 메커니즘**:
  - `RhythmGameController.Start` Postfix에서 미리 로드된 커스텀 BGM 클립, 커스텀 BGA, `coverArtController` 하위 `Image`의 커버를 먼저 할당합니다.
  - `CoverArtController.Initialize` Postfix에서 커버 이미지 계층(`ApplyCustomCoverToHierarchy`)을 다시 교체합니다.
  - `RhythmGameController.TriggerAudioStartIfReady` 시점에 커스텀 BGM 클립 할당을 보장합니다 (아직 로딩 중이면 음소거 후 로드되면 재생).
  - `RhythmGameController.LoadVideo` 및 `PlayVideoWithOffset` 시점에 BGA 비디오 URL을 연동합니다.

### 4) 결과 화면 (Result Scene) & 전역 BGA 인터셉터
- **타겟 클래스**: `Panel_Result`, `SimpleRandomVideo`, `VideoPlayer`
- **주입 메커니즘**:
  - `Panel_Result.GetPreviewClip` Prefix에서 결과 화면 파형/재생 미리듣기 위젯이 커스텀 BGM `AudioClip`을 직접 받도록 오버라이드합니다.
  - `Panel_Result.Awake` Postfix에서 `GameData` 메타데이터(`Title`, `Author`, `Cover`, 난이도 별점) 재동기화, 자식 렌더러 계층구조 스캔(`ApplyCustomCoverToHierarchy`) 및 내부 `VideoPlayer` URL 바인딩을 실행합니다(BGA 없는 곡은 음소거만 수행).
  - `Panel_Result.ApplyText` Postfix에서 점수 표출 시점의 `VideoPlayer`에 커스텀 BGA를 재바인딩하여 배경 영상이 원본으로 되돌아가는 것을 막습니다(BGA 없는 곡은 씬 전체 `FindObjectsOfType` 스캔을 생략하고 자식 `VideoPlayer`만 음소거).
  - `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` 및 전역 `VideoPlayer.Play` / `Prepare` Prefix에서 커스텀 곡이 활성 상태일 때 외부 MP4 URL을 일관되게 강제 적용합니다.

---

## 4. 모딩 트러블슈팅 가이드

| 증상 | 원인 | 해결책 |
| :--- | :--- | :--- |
| **BGA 비디오 미출력/검은 화면** | `VideoPlayer.source`가 `VideoClip`인 상태에서 `url`만 설정함 | `player.source = VideoSource.Url;` 설정 후 `Prepare()` → `Play()` 호출 |
| **PNG 이미지 자글거림/계단현상** | `Texture2D` 기본 로딩 필터가 `FilterMode.Point`임 | `tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;` 적용 |
| **인게임/로딩 씬 커버 복원 현상** | 게임 내 비동기 처리가 후속으로 원본 `GameData` 커버를 재할당함 | 로딩 씬은 `Start` / `InitializeAndPlayAnimations` / `HandleEmptyFields` Postfix에서 재적용, 인게임은 `RhythmGameController.Start` / `CoverArtController.Initialize` Postfix에서 재적용 |
| **곡 리스트 전체 커버 교체 문제** | `SetSelected` 혹은 전역 `TrackCover` Getter에 무차별 훅을 걺 | `MainTrackList.tracks` 타겟 데이터 객체의 `MainTrackListBlock.TrackCover` 핀포인트 주입으로 변경 |
| **HUD 갱신 시 이미지 떨림/프레임 드랍** | `RefreshSongMetaUI` 등 매 프레임 실행 루프에서 스프라이트 재할당 | `if (targetImage.sprite == sprite) return;` 중복 세팅 방지 검사 적용 |
| **노트 일부가 게임에 안 나옴** | DEFLATE에 레인이 없는 채널(`15`·`17`·`18`·`19` 등)에 노트를 둠 | 로그의 `[BMS 경고] … 레인이 없는 채널의 노트 N개를 버림`에서 채널을 확인해 `16·11·12·13·14`로 옮김 |
| **처음부터/중간부터 싱크가 밀림** | `#BPM` 누락, 정의 없는 `#BPMxx` 번호, 읽을 수 없는 `#xxx02`, 0초가 아닌 곳에 놓인 BGM | 로그의 `[BMS 경고]`가 무엇이 빠졌는지 한 줄씩 알려 줌(v1.1.78~). 게임은 BGM을 늘 0초부터 재생하므로 BGM은 `#000` 마디 맨 앞에 둠 |
| **`info.txt` / `config.txt` 첫 줄 키 무시** | 메모장 등에서 UTF-8 BOM(`\uFEFF`)이 파일 선두에 기록됨 | 파서에서 `TrimStart('\uFEFF')`로 BOM을 자동 제거하여 정상 인식 |
