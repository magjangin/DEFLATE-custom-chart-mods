[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# DEFLATE Custom Chart & Song Injector Mod

A **MelonLoader + Harmony** based mod for the rhythm game DEFLATE (`dizzylab.castor`, Unity / Il2Cpp). It clones an existing song (WindShifter), adds one copy to the song list for each custom song in the `hwa/` folder, and injects a custom BMS chart, BGM, BGA, and jacket into each copy. It also logs song/chart metadata.

## Features

- **Logging (`LogLevel`)**: By default it logs only a one-line summary per song plus warnings; at `LogLevel=1`/`2` it also records per-lane injection, asset replacement, cursor movement, and progress
- **Album/song folder library (`CustomSongLibrary`)**: Scans the folders under `hwa/` and catalogs multiple custom songs by album
- **Song clone injection (`SongInjectorHooks`)**: Casts and copies an existing track as a `CustomTrackWrapper` and injects as many new `MainTrackListBlock` instances into the song list as there are custom songs (with an automatic fallback unique ID when ID regeneration fails, and built-in safety guards)
- **BMS chart injection (`BmsParser` / `BmsLaneMapper`)**: Reads the BMS in the song folder, converts it into lane notes, holds, and drop notes, and rebuilds the line bars (measure lines/beat lines) from the BMS as well — see [docs-en/bms_mapping_spec.md](docs-en/bms_mapping_spec.md) for the specification
- **Custom asset override (`HwaAssetManager`)**: Applies the PNG/JPG jacket, BGA (`.mp4`/`.webm`/`.mov`/`.m4v`), and BGM (`.ogg`/`.wav`/`.mp3`) from the selected custom song folder only to the injected copy (the original song stays unchanged)
- **Song list preview support**: Custom assets also apply to the automatic PV preview (BGA/BGM) that plays when you move the cursor in the list. Only the audio/video Key requests that the copy inherited from the original song are swapped, so it does not interfere with other songs' previews or in-game loading
- **Resilience to game updates**: When a field or property is renamed, it reads a candidate name instead (`Il2CppReflectionHelper`), and only broken hooks are dropped while the rest keep working (`SafePatcher`). A game build mismatch warning appears in the startup log, and a warning is shown if BMS injection is skipped during play
- **Automatic text encoding detection (`TextDecoder`)**: Reads BMS, info.txt, and config.txt in whichever of UTF-8/BOM, Shift-JIS, CP949 (EUC-KR), or GB18030 fits (titles and keysound names in Japanese BMS files are not garbled)
- **Play options (`savecustomkey/config.txt`)**: Autoplay, save blocking, note sway (NoteSway), and note speed chaos (NoteSpeedChaos)
- **Hides the key guide at song start (`KeyIndicatorHooks`)**: Always hides the `Key_indicator` UI that appears at the start of a song, for every song (cannot be turned off in the settings)

## Folder structure

```
DEFLATE custom chart/   # Mod itself (MelonLoader Mod, .csproj)
  Core/                 # CustomSongLibrary/CustomSongEntry, HwaAssetManager, ModConfig, BMS parser, etc.
  Hooks/                # Harmony hooks (SongListHooks, AssetManagerHooks, InGameRhythmHooks ...)
SignatureDumper/         # Signature dump tool for the game's Il2Cpp assemblies (standalone Reflection-based tool)
docs/                    # Architecture / hook point / modding guide documentation
tests/                   # Unit tests that run without the game (BMS parser, lane mapper, encoding detection; run in CI)
tools/                   # release.ps1 (release), bump_version.py (bulk version update/check), check_docs.py (doc link check), check_hook_targets.py (compare hook targets after a game update)
AGENTS.md                # Project handover document for multiple agents and developers
CLAUDE.md                # Claude Code handover link
```

## Installation and usage

1. Place the built `.dll` in `Mods/` in the DEFLATE game folder where MelonLoader is installed.
2. Place songs in the `hwa/` folder in the game root. The folder depth is detected automatically, and all three layouts are supported.

```
hwa/
  info.txt, music.ogg, video.mp4, cover.png   # (legacy layout) placed directly in the root = 1 song
  Single song/                                 # song without an album
    info.txt, chart.bms, music.ogg, cover.png
  Album name/                                  # a folder that contains only song folders is an album folder
    Song A/  info.txt, chart.bms, music.ogg, video.mp4, cover.png
    Song B/  ...
```

  - For the cover, a `.png` (or `.jpg`) whose name contains `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓` is chosen first; if there is none, the first `.png` found is used. Covers larger than 2048×2048 use a lot of memory, so a warning is written to the log (1024×1024 or smaller is recommended). If info.txt has no artist, the BMS `#ARTIST` is used.
- Hi-hat vs. kick/snare is decided by the keysound file name: if the name contains `kick`/`snare` or `킥`/`스네어`, it is a kick/snare; everything else is a hi-hat ([mapping specification](docs-en/bms_mapping_spec.md)).
- BMS and info.txt do not have to be UTF-8 (Shift-JIS and CP949 are detected automatically).
- For `#RANDOM` branches in BMS, only branch 1 (`#IF 1`) is read. Long notes are supported via keysound names ("hold start/hold end"), `#LNOBJ`, or the standard 5x/6x LN channels, and `#STOPxx` and channel `09` stop gimmicks are also supported.
- A folder is recognized as a song folder if it directly contains at least one of the following: `info.txt` (or another `.txt`), a BMS chart (`.bms`/`.bme`/`.bml`), a cover image (`.png`, etc.), or a BGA video (`.mp4`/`.webm`/`.mov`/`.m4v`) (keysound folders that contain only `.wav` files are excluded automatically)
  - For the metadata file, `info.txt` takes priority; if it is missing, the first `.txt` found is used
  - The BGM is chosen in this order: `.ogg` › a file whose name contains `music`/`bgm`/`song`/`track`/`audio` › the largest file (supported: `.ogg`/`.wav`/`.mp3`)
  - The song title is `title` in `info.txt`, or the song folder name if missing; the album name is `album` in `info.txt`, or the album folder name if missing
### info.txt format

One `key : value` or `key = value` per line (full-width `：`/`＝` also work). Keys are case-insensitive and can be written in either Korean or English. Missing items fall back to the folder name or a default value. If there is no difficulty number (0–99), the chart's `#PLAYLEVEL` is used (except 1, the editor default); if that is missing too, it is 8.

```
제목 : Song Title           (title)
부제 : [Another]            (subtitle — does not affect the title)
아티스트 : Composer         (artist / 작곡 / composer)
앨범 : Album Name           (album — falls back to the album folder name)
채보 제작자 : Mapper        (mapper / charter / 채보 / 제작자)
BGA 제작자 : Video Credit   (bga / pv / 영상 제작자)
easy = 8                    (ez / 이지)
normal = 10                 (nm / 노멀 / 노말)
hard = 12                   (hd / 하드, "★12" style also works)
chart_easy = easy.bms       (이지 차트 / ez — falls back to the default BMS automatically if missing)
chart_normal = normal.bms   (노멀 차트 / nm)
chart_hard = hard.bms       (하드 차트 / hd)
```

- `앨범 아티스트` (album artist) is ignored (so that it does not overwrite the song artist).
- Comment lines starting with `#` or `//` are ignored.
- Values may be wrapped in quotes (`제목 : "My Song"` → `My Song`; single quotes work the same way). Empty quotes (`""`) are ignored, so they do not erase a value written earlier.
- Both Notepad ANSI (CP949) and UTF-8 are read.

3. On first launch, `savecustomkey/config.txt` is created. See [Settings](#settings-savecustomkeyconfigtxt) below.
4. For detailed hook points and troubleshooting, see the [`docs/`](docs-en/README.md) and [`AGENTS.md`](AGENTS.md) documentation.

### Supported version & checks after a game update
- Reference build: DEFLATE **1.2** (Steam Build `27472588`) · Unity `2022.3.62f2` · MelonLoader **0.7.5** (0.7.3)
- If you see a `[커스텀 차트] … 호출되지 않았습니다` or `주입된 노트 N개 ≠ BMS` warning during play, chart injection has been dropped because of a game update (the original chart is played instead).
- When the game is updated, a `[GameCompat] … 불일치!` warning appears at the top of `MelonLoader/Latest.log` (a separate warning is also shown if the MelonLoader version differs from the reference). If a Steam update is pending, the `[GameCompat] Steam 업데이트가 대기 중입니다` warning appears first. Then check the `실패` (failed) count in `[SafePatcher] 훅 적용 요약` — only the broken hooks are dropped, and the remaining features keep working.
- To check everything up to actual gameplay in one go, add `SmokeTest=1` to `config.txt`, launch the game, and check the log for `[SmokeTest] PASS`. It also chooses `Offline mode` in the title login menu for you (up to v1.4.5 you have to choose it yourself). Do not touch anything for one to two minutes. When it is done, set it back to `SmokeTest=0`.
- Follow the [update response playbook](docs/handover/update-playbook.md) for the recovery procedure.
- Launch the game through Steam (launching `DEFLATE.exe` directly may cause an "Another instance is already running" error).

## Settings (`savecustomkey/config.txt`)

| Key | Default | Description |
| :--- | :--- | :--- |
| `AutoPlay` | `0` | Force autoplay |
| `BlockSave` | `1` | Block game saves (`GameData.SaveGameData`) |
| `NoteSway` | `0` | Note left/right sway effect (`NoteSwayAmplitude` / `NoteSwaySpeed` / `NoteSwayDamping` / `NoteSwayDampingTime`) |
| `NoteSpeedChaos` | `0` | Vary the fall speed per note/per lane (`NoteSpeedChaosMin` / `NoteSpeedChaosMax` / `NoteSpeedChaosPerLane`) |
| `LogLevel` | `0` | Log verbosity. `0` summary (one line per song + warnings/errors), `1` detailed (per-lane injection, asset replacement), `2` debug (cursor movement, 10-second progress, lane layout/original chart diagnostics) |
| `SmokeTest` | `0` | [For development] Automatically chooses `Offline mode` on the title screen, selects the first custom song, plays it with autoplay, and writes `[SmokeTest] PASS/FAIL` to the log. While it is on, the whole game runs without sound. Turn it on only when checking after a game update, and set it back to 0 when done |

> If you misspell a key name (e.g. `NoteSwy=1`), that line is ignored and a `[ModConfig] … 알 수 없는 설정 키` (unknown setting key) warning with a suggestion for a similar key is written to the log. Trailing comments after a value (`AutoPlay=1 # 켜짐`), the `:` separator, quotes, and full-width characters (`＝`/`１`) are read as-is. Lines that cannot be read as `키=값` (key=value), and keys that appear several times with different values (the last value is used), are also logged.

> **About `BlockSave`:** With `BlockSave=1` (the default), `GameData` save calls (`SaveGameData`/`SaveGamePlayDataToFile`/`UpdateGamePlayData`/`SaveLocalOnlyData`/`SaveCharBlockStates`/`QueueDeferredSave`/`FlushDeferredSaveIfNeeded`) and cloud uploads (`GameDataCloudSync.ScheduleAutoUpload`/`HandleGameDataSaved`/`UploadLatestSave`/`KeepLocalSave`/`StartUpload`) are blocked for both original and custom songs (key bindings, volume, offset, and so on are not saved either). To save game settings or keep records for original songs, set `BlockSave=0` — even with `BlockSave=0`, saving is blocked automatically **while a custom song is being played** to prevent contaminating saves, leaderboards, and cloud sync.

## Build

- The game installation path is specified by a single `GameDir` property in the `.csproj` (default `H:\steam\steamapps\common\DEFLATE\`). If your path is different, override it with `dotnet build -p:GameDir=<game folder>\`.
- Reference DLLs are taken from `MelonLoader/Il2CppAssemblies/`. This folder is created only after you **launch the game once** after installing (or upgrading) MelonLoader.
- When the build finishes, the `DeployToMods` target copies the DLL to `<GameDir>Mods\`.
- Unit tests (no game required): `dotnet test tests/DEFLATE.CustomChart.Tests` (**401 tests**) and the Python tooling unit tests (`python -m unittest discover -s tools -p "test_*.py"`, **53 tests**). GitHub Actions runs both test suites, the `SignatureDumper` build, a syntax check of `tools/*.py`, the doc link check (`check_docs.py`), and the version marker check on every PR, and `tools/release.ps1` runs the version/doc marker consistency check (`python tools/bump_version.py --check`), the C#/Python unit tests, the `check_hook_targets.py` comparison (when `Decompiled/` exists), and the `SignatureDumper` build before building.
- To preview whether hooks will break after a game update: regenerate `Decompiled/` with SignatureDumper, then run `python tools/check_hook_targets.py` (if you forgot to re-dump and the dump differs from the current game assemblies, it stops with `STALE_DUMP`).

## Release

- Download the latest version from [Releases](https://github.com/magjangin/DEFLATE-custom-chart-mods/releases). Put the attached `DEFLATE custom chart.dll` into `<game folder>\Mods\`.
- See [CHANGELOG.md](CHANGELOG.md) for the changelog, and [docs/handover/environment-and-build.md](docs/handover/environment-and-build.md) for the build and release procedure.

## Documentation

- [AGENTS.md](AGENTS.md) — Handover guide for developers/agents (version, rationale, failure cases, hooking pipeline)
- [docs-en/CUSTOM_CHART_FOUNDATION.md](docs-en/CUSTOM_CHART_FOUNDATION.md) — Internal data structures, scene transition pipeline, full list of hook points
- [docs-en/bms_mapping_spec.md](docs-en/bms_mapping_spec.md) — BMS channel ↔ lane mapping, `#WAV` keysound table, hold matching rules
- [docs-en/custom_asset_modding_guide.md](docs-en/custom_asset_modding_guide.md) — Custom asset injection architecture & hook manual
- [docs-en/drop_note_analysis.md](docs-en/drop_note_analysis.md) — Drop note structure and cleanup of leftover notes

## Contributors

- **화영왕 (Hwa-young-wang)** — Project maintainer
- **Antigravity**
- **Claude**
