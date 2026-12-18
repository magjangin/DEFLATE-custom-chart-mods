[한국어](../docs/custom_asset_modding_guide.md) · [English](custom_asset_modding_guide.md) · [日本語](../docs-ja/custom_asset_modding_guide.md) · [简体中文](../docs-zh-CN/custom_asset_modding_guide.md)

> This is a translation of the Korean document.

# DEFLATE Custom Asset Injection Mod Development & Hook Manual (DEFLATE Custom Asset Modding)

Technical documentation for the **`HwaAssetManager`** architecture and hook points built to offline-override external media assets (`hwa/` folder) — **BGM audio**, **BGA video**, and **PNG jacket covers** — and integrate them seamlessly into *DEFLATE* (Unity / Il2Cpp).

---

## 1. Overview & Folder Structure

### 📁 Custom Asset Directory (`hwa/`)
Located in the game's execution root directory. When the mod runs, `CustomSongLibrary` scans the directory to build a **custom song catalog** and injects one clone per song into the track list. `HwaAssetManager` is the facade exposing the **currently selected song (`Active`)**'s assets to each hook.

```
DEFLATE/
├── MelonLoader/
├── Mods/
│   └── DEFLATE custom chart.dll
└── hwa/
    ├── info.txt / music.ogg / video.mp4 / cover.png ...   # (Legacy) Placed directly in root = 1 song
    ├── Hold Samples/                                      # Folder with only .wav = keysound pack, ignored
    ├── Single Song Folder/                                # 1 song without album
    │   ├── info.txt / chart.bms / music.ogg / video.mp4 / cover.png
    └── Album Name/                                        # Contains only song folders = album folder
        ├── Song A/
        │   └── info.txt, chart.bms, music.ogg, video.mp4, cover.png
        └── Song B/
            └── ...
```

**Folder Classification Rules (`CustomSongEntry.TryCreate` / `CustomSongLibrary.Scan`)**

| Folder State | Classification |
| :--- | :--- |
| Directly contains any of `info.txt` (or other `.txt`), `.bms/.bme/.bml`, `.png` (or keyworded `.jpg`/`.jpeg`), `.mp4/.webm/.mov/.m4v` | **Song folder** |
| Contains only audio files (e.g. `.wav` keysound packs) | Not a song -> ignored |
| No assets, only subfolders | **Album folder** (scans subfolders as songs) |
| `__MACOSX/`, hidden folders starting with `.` (`.git` etc.), `$RECYCLE.BIN`, `System Volume Information` | System/tool folder -> ignored (v1.1.72+) |
| `._*` (macOS AppleDouble) / `.DS_Store` inside a song folder | Excluded from asset candidates — prevents `._cover.png` from matching ahead of real `cover.png` and breaking covers (v1.1.72+) |
| Unreadable (no permission, path > 260 chars, syncing cloud folder, etc.) | Warn and skip only that folder -> remaining songs scan normally; summary line reports `"읽지 못해 건너뛴 폴더 N개"` (v1.1.71+) |

**Metadata Priority**
- Song title: `title`/`제목` in `info.txt` -> song folder name (root-placed legacy songs keep default instead of folder name)
- Album name: `album`/`앨범` in `info.txt` -> parent album folder name -> default `custom albums`
- Track list injection order: ascending by album folder name -> song folder name (because the game's `tracks` array is flat, albums are represented **only via the `TrackAlbum` label + injection order**, not a grouped UI)

---

## 2. Core Asset Manager Architecture

Asset logic is split across three classes:

| Class | Role |
| :--- | :--- |
| `CustomSongLibrary` | Scans `hwa/`, maintains custom song catalog (`Entries`), determines active song (`Active`) |
| `CustomSongEntry` | Single song folder: classifies files (BGM/BGA/cover/info/BMS), parses `info.txt` & BMS, loads PNG cover sprites, async-loads and caches BGM via `UnityWebRequest` (uses pure `SongAssetRules`) |
| `HwaAssetManager` | Facade exposing `Active` song assets to hooks + `VideoPlayer` URL binding (`ApplyCustomBga`), UI jacket replacement (`ApplyCustomCover*`) |

**File Selection Inside a Song Folder (`CustomSongEntry.ScanFiles`)**
- BGM: `.ogg` › filename containing `music`/`bgm`/`song`/`track`/`audio` › largest file (supported: `.ogg`/`.wav`/`.mp3`)
- BGA: supports `.mp4`/`.webm`/`.mov`/`.m4v` (`BgaRank`: prefers filenames containing `pv`/`bga`/`video`/`movie`/`영상`)
- Cover: prefers `.png`/`.jpg` containing `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓`; otherwise first `.png`
- Chart: supports `.bms`/`.bme`/`.bml`. Prioritizes `chart_easy`/`chart_normal`/`chart_hard` in `info.txt`, then auto-matches difficulty keywords in filenames (`easy`/`normal`/`hard` etc. — abbreviations `ez`/`nm`/`hd` enforce word/separator boundaries), falling back to default BMS for unspecified difficulties
- Metadata: prefers `info.txt`, otherwise first `.txt` (ignores `#`, `//` comment lines)

### 🖼️ PNG Cover Sprite Caching & Filtering
- Loads PNG/JPG bytes via `ImageConversion.LoadImage` into `Texture2D` (RGBA32, Mipmap disabled).
- Since these are UI-only sprites, disabling Mipmaps (`false`) and using `SpriteMeshType.FullRect` reduces memory (+33%) and contour-mesh computation overhead; applies `FilterMode.Bilinear` and `TextureWrapMode.Clamp`. Marks `Texture2D` and `CoverSprite` with `HideFlags.DontUnloadUnusedAsset` so scene transitions don't unload them. Logs a warning for images exceeding 2048×2048.
- Checks for identical sprite assignment to suppress redundant reassignments and frame flicker.

### 🎬 VideoPlayer Addressables Override Pattern
- Unity Addressables-based `VideoPlayer` defaults to `VideoSource.VideoClip`.
- When injecting an external MP4, always switch to `VideoSource.Url`, set `url`, and call `Prepare() -> Play()`.

```csharp
player.source = VideoSource.Url;
player.url = bgaUrl;
player.Prepare();
player.Play();
```

### 🎵 BGM AudioSource Streaming Playback
- Fetches OGG/WAV/MP3 asynchronously via `UnityWebRequestMultimedia.GetAudioClip`. Marks loaded `BgmClip` with `HideFlags.DontUnloadUnusedAsset` and manages `_bgmRequest` lifetime alongside the clip (disposing on `ResetLoadedAssets` or new request overwrite) to prevent premature streaming buffer release.
- Immediately overrides original audio via `audioCom.Stop() -> audioCom.clip = customClip -> audioCom.Play()`. While waiting in-game, captures the requested entry (`requestedEntry`) and updates `koreo.SourceClip` upon completion only if the current in-game context and active song still match.
- Progress bar `RhythmGameController.UpdateSongDurationScrollbar` automatically syncs to the audio clip duration.

---

## 3. Hook Point Analysis by Scene / Component

### 1) Song Selection Scene (Song Select & Main Track List)
- **Target classes:** `MainTrackList`, `MainTrackListBlock`
- **Injection mechanism:**
  - At `MainTrackList.Start`, inspects the source data array `__instance.tracks` (`Il2CppReferenceArray<MainTrackListBlock>`).
  - Sets `MainTrackListBlock.TrackCover` on the target song's data object directly to the custom PNG sprite.
  - This **pinpoints the jacket on both the target song card and the main detail jacket (`UI_Cover`) regardless of cursor position**, while other original song cards keep their own jackets.

### 2) Loading Scene
- **Target class:** `LoadingGamePlay`
- **Injection mechanism:**
  - Runs the same injection (`ApplyLoadingUiMetadata`) in all three `Postfix` hooks — `LoadingGamePlay.Start`, `InitializeAndPlayAnimations`, and `HandleEmptyFields` — preventing later steps from reverting to original values.
  - Targets: `gameData` (title/artist/BGA author/album/difficulty/cover) and loading UI (`NowTrackTitle`, `NowTrackAurthor`, `NowTrackPVAuthor`, `NowTracLabel`, `NowTrackScore` (mapper display), `NowTrackDifficulty`, star count, `NowTrackCover`, `NowTrackCover_bg`).
  - Also kicks off custom BGM preloading in `LoadingGamePlay.Start`.

### 3) In-Game Scene (In-Game HUD & Controller)
- **Target classes:** `RhythmGameController`, `CoverArtController` (`HUDControl` only logs in `RefreshSongMetaUI` without mutating values)
- **Injection mechanism:**
  - `RhythmGameController.Start` Postfix pre-assigns the preloaded custom BGM clip, custom BGA, and cover on `coverArtController` child `Image`s.
  - `CoverArtController.Initialize` Postfix re-applies cover replacement across the hierarchy (`ApplyCustomCoverToHierarchy`).
  - `RhythmGameController.TriggerAudioStartIfReady` guarantees custom BGM clip assignment (mutes if still loading and plays once loaded).
  - `RhythmGameController.LoadVideo` and `PlayVideoWithOffset` bind the BGA video URL.

### 4) Result Scene & Global BGA Interceptors
- **Target classes:** `Panel_Result`, `SimpleRandomVideo`, `VideoPlayer`
- **Injection mechanism:**
  - `Panel_Result.GetPreviewClip` Prefix overrides the result screen's waveform/preview player widget to receive the custom BGM `AudioClip` directly.
  - `Panel_Result.Awake` Postfix re-syncs `GameData` metadata (`Title`, `Author`, `Cover`, difficulty stars), scans child renderer hierarchy (`ApplyCustomCoverToHierarchy`), and binds the internal `VideoPlayer` URL (mutes only if the song has no BGA).
  - `Panel_Result.ApplyText` Postfix re-binds the custom BGA onto `VideoPlayer` when scores appear so background video does not revert to original (if no BGA, skips full-scene `FindObjectsOfType` and mutes only child `VideoPlayer`s).
  - `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` and global `VideoPlayer.Play` / `Prepare` Prefixes consistently force the external MP4 URL whenever a custom song is active.

---

## 4. Modding Troubleshooting Guide

| Symptom | Cause | Solution |
| :--- | :--- | :--- |
| **BGA video missing / black screen** | Set `url` while `VideoPlayer.source` was still `VideoClip` | Set `player.source = VideoSource.Url;` then call `Prepare()` -> `Play()` |
| **Jagged / aliased PNG images** | Default `Texture2D` load filter is `FilterMode.Point` | Apply `tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;` |
| **Cover reverts in-game or on loading screen** | Async game logic later reassigns original `GameData` cover | Reapply in `Start` / `InitializeAndPlayAnimations` / `HandleEmptyFields` Postfixes for loading; in `RhythmGameController.Start` / `CoverArtController.Initialize` Postfixes for in-game |
| **Every song in track list gets same cover** | Broad hook on `SetSelected` or global `TrackCover` getter | Switch to pinpoint injection on `MainTrackListBlock.TrackCover` of target data objects in `MainTrackList.tracks` |
| **Image flicker / frame drops on HUD refresh** | Reassigning sprites in per-frame loops like `RefreshSongMetaUI` | Guard against redundant assignment: `if (targetImage.sprite == sprite) return;` |
| **Some notes never appear in-game** | Notes placed on BMS channels without DEFLATE lanes (`15`, `17`, `18`, `19`, etc.) | Check `[BMS 경고] … 레인이 없는 채널의 노트 N개를 버림` in log and move them to `16, 11, 12, 13, 14` |
| **Desync from start or midway** | Missing `#BPM`, undefined `#BPMxx`, unreadable `#xxx02`, or BGM placed after 0s | Check `[BMS 경고]` lines detailing what is missing (v1.1.78+). Since the game always plays BGM from 0s, place BGM at the very start of measure `#000` |
| **First line key in `info.txt` / `config.txt` ignored** | UTF-8 BOM (`\uFEFF`) written at file start by Notepad etc. | Parser strips BOM automatically via `TrimStart('\uFEFF')` |
