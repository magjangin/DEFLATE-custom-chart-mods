[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

# DEFLATE Custom Chart & Song Injector Mod

DEFLATE (`dizzylab.castor`, Unity / Il2Cpp) 리듬게임을 위한 **MelonLoader + Harmony** 기반 모드입니다. 기존 곡(WindShifter)을 복제해 `hwa/` 폴더의 커스텀 곡마다 사본을 곡 목록에 추가하고, 사본에 커스텀 BMS 차트·BGM·BGA·자켓을 주입합니다. 곡/차트 메타데이터도 로그로 남깁니다.

## 주요 기능

- **로그 (`LogLevel`)**: 기본은 곡당 한 줄 요약과 경고만 남기고, `LogLevel=1`/`2`에서 레인별 주입·에셋 교체·커서 이동·진행률까지 기록
- **앨범/곡 폴더 라이브러리 (`CustomSongLibrary`)**: `hwa/` 아래 폴더를 스캔해 여러 커스텀 곡을 앨범 단위로 카탈로그화
- **곡 복제 주입 (`SongInjectorHooks`)**: 기존 트랙을 `CustomTrackWrapper`로 캐스트·복사해, 커스텀 곡 수만큼 새 `MainTrackListBlock` 인스턴스를 곡 목록에 주입 (ID 재생성 실패 시 자동 폴백 고유 ID 부여 및 안전 가드 내장)
- **BMS 차트 주입 (`BmsParser` / `BmsLaneMapper`)**: 곡 폴더의 BMS를 읽어 레인 노트·홀드·드롭 노트로 바꾸고, 라인바(마디선/박자선)도 BMS 기준으로 다시 만듦 — 규격은 [docs/bms_mapping_spec.md](docs/bms_mapping_spec.md)
- **커스텀 에셋 오버라이드 (`HwaAssetManager`)**: 선택된 커스텀 곡 폴더의 PNG/JPG 자켓·BGA(`.mp4`/`.webm`/`.mov`/`.m4v`)·BGM(`.ogg`/`.wav`/`.mp3`)을 주입된 사본에만 적용 (원본 곡은 그대로 유지)
- **곡 목록 프리뷰까지 연동**: 목록에서 커서를 옮길 때의 PV 자동 미리보기(BGA/BGM)에도 커스텀 에셋 적용. 사본이 원곡에서 물려받은 오디오·영상 Key 요청만 바꾸므로 다른 곡 미리보기·인게임 로드에는 끼어들지 않음
- **게임 업데이트 내성**: 필드·프로퍼티 이름이 바뀌면 후보 이름으로 대신 읽고(`Il2CppReflectionHelper`), 깨진 훅만 빠지고 나머지는 계속 동작(`SafePatcher`). 시작 로그에 게임 빌드 불일치 경고, 플레이 중 BMS 주입이 빠지면 경고
- **텍스트 인코딩 자동 판별 (`TextDecoder`)**: BMS·info.txt·config.txt를 UTF-8/BOM, Shift-JIS, CP949(EUC-KR), GB18030 중 맞는 것으로 읽음 (일본어 BMS의 제목·키음 이름이 깨지지 않음)
- **플레이 옵션 (`savecustomkey/config.txt`)**: 오토 플레이, 저장 차단, 노트 흔들림(NoteSway), 노트 카오스 배속(NoteSpeedChaos)
- **곡 시작 키 가이드 숨김 (`KeyIndicatorHooks`)**: 곡 시작 시 뜨는 `Key_indicator` UI를 모든 곡에서 항상 숨김 (설정으로 끌 수 없음)

## 폴더 구조

```
DEFLATE custom chart/   # 모드 본체 (MelonLoader Mod, .csproj)
  Core/                 # CustomSongLibrary/CustomSongEntry, HwaAssetManager, ModConfig, BMS 파서 등
  Hooks/                # Harmony 훅 (SongListHooks, AssetManagerHooks, InGameRhythmHooks ...)
SignatureDumper/         # 게임 Il2Cpp 어셈블리 시그니처 덤프 도구 (Reflection 기반 독립 툴)
docs/                    # 아키텍처/훅 포인트/모딩 가이드 문서
tests/                   # 게임 없이 도는 단위 테스트 (BMS 파서·레인 매퍼·인코딩 판별, CI에서 실행)
tools/                   # release.ps1(릴리즈), bump_version.py(버전 일괄 갱신·검사), check_docs.py(문서 링크 검사), check_hook_targets.py(게임 업데이트 후 훅 대상 대조)
AGENTS.md                # 멀티 에이전트 및 개발자 프로젝트 인수인계 핸드오버 문서
CLAUDE.md                # Claude Code 인수인계 링크
```

## 설치 및 사용

1. MelonLoader가 설치된 DEFLATE 게임 폴더의 `Mods/`에 빌드된 `.dll`을 배치합니다.
2. 게임 루트 `hwa/` 폴더에 곡을 배치합니다. 폴더 깊이는 자동 판별되며 세 가지 배치를 모두 지원합니다.

```
hwa/
  info.txt, music.ogg, video.mp4, cover.png   # (구방식) 루트 직접 배치 = 곡 1개
  단독 곡/                                     # 앨범 없는 곡
    info.txt, chart.bms, music.ogg, cover.png
  앨범 이름/                                   # 하위에 곡 폴더만 있으면 앨범 폴더
    곡 A/  info.txt, chart.bms, music.ogg, video.mp4, cover.png
    곡 B/  ...
```

  - 커버는 이름에 `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓`이 들어간 `.png`(또는 `.jpg`)를 먼저 고르고, 없으면 처음 나오는 `.png`를 씁니다. 2048×2048보다 큰 커버는 메모리를 많이 써서 로그에 경고가 남습니다(1024×1024 이하 권장). info.txt에 아티스트가 없으면 BMS `#ARTIST`를 씁니다.
- 하이햇/킥·스네어는 키음 파일명으로 정합니다: 이름에 `kick`·`snare` 또는 `킥`·`스네어`가 있으면 킥·스네어, 나머지는 하이햇([매핑 명세](docs/bms_mapping_spec.md)).
- BMS·info.txt는 UTF-8이 아니어도 됩니다(Shift-JIS, CP949 자동 판별).
- BMS의 `#RANDOM` 분기는 1번 분기(`#IF 1`)만 읽습니다. 롱노트는 키음 이름("홀드 시작/홀드 끝"), `#LNOBJ`, 또는 표준 5x/6x LN 채널을 지원하며, `#STOPxx` 및 `09` 채널 정지 기믹도 지원합니다.
- 곡 폴더로 인정되는 조건: `info.txt`(또는 다른 `.txt`) · BMS 차트(`.bms`/`.bme`/`.bml`) · 커버 이미지(`.png` 등) · BGA 영상(`.mp4`/`.webm`/`.mov`/`.m4v`) 중 하나라도 폴더에 직접 있을 것 (`.wav`만 모아둔 키음 폴더는 자동으로 제외됩니다)
  - 메타데이터 파일은 `info.txt`를 우선하고, 없으면 처음 나오는 `.txt`를 씁니다
  - BGM은 `.ogg` › 이름에 `music`/`bgm`/`song`/`track`/`audio`가 들어간 파일 › 용량이 큰 파일 순으로 고릅니다 (지원: `.ogg`/`.wav`/`.mp3`)
  - 곡 제목은 `info.txt`의 `title`, 없으면 곡 폴더 이름 / 앨범명은 `info.txt`의 `album`, 없으면 앨범 폴더 이름을 씁니다
### info.txt 형식

한 줄에 `키 : 값` 또는 `키 = 값`(전각 `：`·`＝`도 됨). 키는 대소문자를 가리지 않고 한국어·영어 모두 됩니다. 없는 항목은 폴더 이름이나 기본값을 씁니다. 난이도 숫자(0~99)가 없으면 차트의 `#PLAYLEVEL`을 쓰고(편집기 기본값인 1은 제외), 그것도 없으면 8입니다.

```
제목 : 곡 제목              (title)
부제 : [Another]            (subtitle — 제목에 영향 없음)
아티스트 : 작곡가           (artist / 작곡 / composer)
앨범 : 앨범 이름            (album — 없으면 앨범 폴더 이름)
채보 제작자 : 매퍼          (mapper / charter / 채보 / 제작자)
BGA 제작자 : 영상 담당      (bga / pv / 영상 제작자)
easy = 8                    (ez / 이지)
normal = 10                 (nm / 노멀 / 노말)
hard = 12                   (hd / 하드, "★12"처럼 써도 됨)
chart_easy = easy.bms       (이지 차트 / ez — 없으면 기본 BMS로 자동 폴백)
chart_normal = normal.bms   (노멀 차트 / nm)
chart_hard = hard.bms       (하드 차트 / hd)
```

- `앨범 아티스트`(album artist)는 무시합니다(곡 아티스트를 덮어쓰지 않게).
- `#` 또는 `//`로 시작하는 주석 줄은 무시합니다.
- 값을 따옴표로 감싸도 됩니다(`제목 : "My Song"` → `My Song`, 작은따옴표도 동일). 빈 따옴표(`""`)는 무시해 앞에 적은 값을 지우지 않습니다.
- 메모장 ANSI(CP949)·UTF-8 모두 읽습니다.

3. 첫 실행 시 `savecustomkey/config.txt`가 만들어집니다. 아래 [설정](#설정-savecustomkeyconfigtxt)을 참고하세요.
4. 자세한 훅 포인트와 트러블슈팅은 [`docs/`](docs/) 및 [`AGENTS.md`](AGENTS.md) 문서를 참고하세요.

### 지원 버전 & 게임 업데이트 후 확인
- 기준 빌드: DEFLATE **1.2** (Steam Build `27472588`) · Unity `2022.3.62f2` · MelonLoader **0.7.5** (0.7.3)
- 플레이 중 `[커스텀 차트] … 호출되지 않았습니다` 또는 `주입된 노트 N개 ≠ BMS` 경고가 보이면 게임 업데이트로 차트 주입이 빠진 것입니다(원곡 차트로 플레이됨).
- 게임이 업데이트되면 `MelonLoader/Latest.log` 첫머리에 `[GameCompat] … 불일치!` 경고가 뜹니다(MelonLoader 버전이 기준과 달라도 별도로 경고합니다). Steam 업데이트가 대기 중이면 `[GameCompat] Steam 업데이트가 대기 중입니다` 경고가 먼저 뜹니다. 이어서 `[SafePatcher] 훅 적용 요약`의 `실패` 개수를 확인하세요 — 깨진 훅만 빠지고 나머지 기능은 계속 동작합니다.
- 실제 플레이까지 한 번에 확인하려면 `config.txt`에 `SmokeTest=1`을 넣고 실행한 뒤 로그에서 `[SmokeTest] PASS`를 확인하세요. 타이틀의 로그인 메뉴에서 `Offline mode`도 자동으로 고릅니다(v1.4.5까지는 직접 골라야 합니다). 1~2분 동안 조작하지 마세요. 끝나면 `SmokeTest=0`으로 되돌리세요.
- 복구 절차는 [업데이트 대응 플레이북](docs/handover/update-playbook.md)을 따르세요.
- 게임은 Steam으로 실행하세요(`DEFLATE.exe`를 직접 실행하면 "Another instance is already running" 오류가 날 수 있습니다).

## 설정 (`savecustomkey/config.txt`)

| 키 | 기본값 | 설명 |
| :--- | :--- | :--- |
| `AutoPlay` | `0` | 오토 플레이 강제 |
| `BlockSave` | `1` | 게임 세이브(`GameData.SaveGameData`) 차단 |
| `NoteSway` | `0` | 노트 좌우 흔들림 연출 (`NoteSwayAmplitude` / `NoteSwaySpeed` / `NoteSwayDamping` / `NoteSwayDampingTime`) |
| `NoteSpeedChaos` | `0` | 노트마다/레인마다 낙하 속도를 다르게 (`NoteSpeedChaosMin` / `NoteSpeedChaosMax` / `NoteSpeedChaosPerLane`) |
| `LogLevel` | `0` | 로그 상세도. `0` 요약(곡당 한 줄 + 경고/오류), `1` 상세(레인별 주입·에셋 교체), `2` 디버그(커서 이동·10초 진행률·레인 배치/원곡 차트 진단) |
| `SmokeTest` | `0` | [개발용] 타이틀의 `Offline mode`와 첫 커스텀 곡을 자동 선택·오토플레이하고 로그에 `[SmokeTest] PASS/FAIL`을 남김. 켜져 있는 동안 게임 전체가 소리 없이 돎. 게임 업데이트 후 점검할 때만 켜고 끝나면 0으로 |

> 키 이름을 잘못 쓰면(예: `NoteSwy=1`) 그 줄은 무시되고 로그에 `[ModConfig] … 알 수 없는 설정 키` 경고와 비슷한 키 제안이 남습니다. 값 뒤 주석(`AutoPlay=1 # 켜짐`), `:` 구분자, 따옴표, 전각 글자(`＝`·`１`)는 그대로 읽습니다. `키=값`으로 읽히지 않는 줄과, 같은 키가 다른 값으로 여러 번 나온 경우(마지막 값 사용)도 로그에 남습니다.

> **`BlockSave` 동작 안내:** `BlockSave=1`(기본값)이면 원곡·커스텀 곡 구분 없이 `GameData` 저장 호출(`SaveGameData`/`SaveGamePlayDataToFile`/`UpdateGamePlayData`/`SaveLocalOnlyData`/`SaveCharBlockStates`/`QueueDeferredSave`/`FlushDeferredSaveIfNeeded`)과 클라우드 업로드(`GameDataCloudSync.ScheduleAutoUpload`/`HandleGameDataSaved`/`UploadLatestSave`/`KeepLocalSave`/`StartUpload`)를 차단합니다(키 설정·볼륨·오프셋 등도 저장되지 않음). 게임 설정을 저장하거나 원곡 기록을 남기려면 `BlockSave=0`으로 두세요 — `BlockSave=0`이어도 **커스텀 곡 플레이 중에는** 세이브·랭킹·클라우드 동기화 오염을 막기 위해 자동으로 저장을 차단합니다.

## 빌드

- 게임 설치 경로는 `.csproj`의 `GameDir` 속성 하나로 지정합니다 (기본값 `H:\steam\steamapps\common\DEFLATE\`). 다른 경로면 `dotnet build -p:GameDir=<게임 폴더>\`로 덮어쓰세요.
- 참조 DLL은 `MelonLoader/Il2CppAssemblies/`에서 가져옵니다. 이 폴더는 MelonLoader 설치(또는 버전 업그레이드) 후 게임을 **한 번 실행해야** 생성됩니다.
- 빌드가 끝나면 `DeployToMods` 타깃이 `<GameDir>Mods\`로 DLL을 복사합니다.
- 단위 테스트(게임 불필요): `dotnet test tests/DEFLATE.CustomChart.Tests` (**361개**) 및 Python 툴링 단위 테스트(`python -m unittest discover -s tools -p "test_*.py"`, **53개**). GitHub Actions가 PR마다 두 테스트 스위트·`SignatureDumper` 빌드·`tools/*.py` 문법 검사·문서 링크(`check_docs.py`)·버전 마커 검사를 돌리며, `tools/release.ps1`은 빌드 전에 버전·문서 마커 일치(`python tools/bump_version.py --check`)·C#/Python 단위 테스트·`check_hook_targets.py` 대조(`Decompiled/` 존재 시)·`SignatureDumper` 빌드를 함께 실행합니다.
- 게임 업데이트 후 훅이 깨질지 미리 보기: SignatureDumper로 `Decompiled/`를 다시 만든 뒤 `python tools/check_hook_targets.py` (재덤프를 잊어 덤프가 지금 게임 어셈블리와 다르면 `STALE_DUMP`로 멈춥니다).

## 릴리즈

- 최신 버전은 [Releases](https://github.com/magjangin/DEFLATE-custom-chart-mods/releases)에서 받으세요. 첨부된 `DEFLATE custom chart.dll`을 `<게임 폴더>\Mods\`에 넣으면 됩니다.
- 변경 내역은 [CHANGELOG.md](CHANGELOG.md), 빌드·릴리즈 절차는 [docs/handover/environment-and-build.md](docs/handover/environment-and-build.md)를 보세요.

## 문서

- [AGENTS.md](AGENTS.md) — 개발자/에이전트 인수인계 핸드오버 가이드 (버전, Rationale, 실패 사례, 후킹 파이프라인)
- [docs/CUSTOM_CHART_FOUNDATION.md](docs/CUSTOM_CHART_FOUNDATION.md) — 내부 데이터 구조, 씬 전환 파이프라인, 훅 포인트 전체 목록
- [docs/bms_mapping_spec.md](docs/bms_mapping_spec.md) — BMS 채널 ↔ 레인 매핑, `#WAV` 키음 테이블, 홀드 매칭 규칙
- [docs/custom_asset_modding_guide.md](docs/custom_asset_modding_guide.md) — 커스텀 에셋 주입 아키텍처 & 훅 매뉴얼
- [docs/drop_note_analysis.md](docs/drop_note_analysis.md) — 드롭 노트 구조와 잔여 노트 정리

## Contributors

- **화영왕 (Hwa-young-wang)** — 프로젝트 메인테이너
- **Antigravity**
- **Claude**
