[한국어](../docs/CUSTOM_CHART_FOUNDATION.md) · [English](CUSTOM_CHART_FOUNDATION.md) · [日本語](../docs-ja/CUSTOM_CHART_FOUNDATION.md) · [简体中文](../docs-zh-CN/CUSTOM_CHART_FOUNDATION.md)

> This is a translation of the Korean document.

# DEFLATE Custom Chart Foundation Guide
> **Foundation documentation for MelonLoader Il2Cpp custom chart development & internal architecture on DEFLATE (dizzylab)**  
> **Author:** Hwa-young-wang | **Reference Build:** DEFLATE 1.2 (Steam Build `27472588`, v1.3.2 current)

---

## 1. Overview

This document analyzes the internal data structures and runtime pipeline of the Unity / SonicBloom Koreography-based rhythm game **DEFLATE** (`dizzylab.castor`), and provides a foundation guide for intercepting and injecting custom charts, audio (BGM), and BGA (video) using **MelonLoader (Il2Cpp)** and **Harmony Patching**.

The mod has three core goals:
1. **Song & chart metadata discovery/logging:** Scan the full registered track catalog and chart keys in-game.
2. **Runtime audio/video asset interception:** Monitor Addressable asset loading and secure swap points for custom assets.
3. **Koreography & lane event control:** Parse runtime chart data and control note spawning logic.

---

## 2. Internal Data Architecture & Pipeline

### 2.1 Song Metadata Structure (`MainTrackList` & `MainTrackListBlock`)
DEFLATE manages the full track array inside `MainTrackList` (`MainTrackListBlock[] tracks`, Il2Cpp side type `Il2CppReferenceArray<MainTrackListBlock>`). One song = one `MainTrackListBlock` component.

| Field / Property | Type | Description |
| :--- | :--- | :--- |
| `uniqueID` | `string` / `int` | Unique song identifier ID |
| `TrackTitle` | `string` | Song title |
| `TrackAuthor` | `string` | Artist / composer |
| `TrackAlbum` | `string` | Album name |
| `DiscID` | `string` | Disc number (`string` per Il2Cpp dump) |
| `TrackCover` | `Sprite` | Cover / jacket image sprite (`sprite.name`, `texture`) |
| `audioClip_Key` | `string` | BGM audio Addressables Key |
| `videoClip_Key` | `string` | BGA video Addressables Key |
| `EZ_TrackKore_Key` | `string` | Easy difficulty Koreography chart key |
| `NM_TrackKore_Key` | `string` | Normal difficulty Koreography chart key |
| `HD_TrackKore_Key` | `string` | Hard difficulty Koreography chart key |
| `EZ_Star` / `NM_Star` / `HD_Star` | `int` | Difficulty ratings (displayed star count) |

---

### 2.2 Scene Transition Pipeline

```mermaid
graph TD
    A["Song Selection Scene<br/>(MainTrackList / TrackListBlockCtrl)"] -->|GoToTrack / SelectDifficulty| B["Difficulty & Track Selected<br/>(DiffCtrl)"]
    B -->|GotoSceneData Confirm| C["Loading Scene Entry<br/>(LoadingGamePlay / LoadingManager)"]
    C -->|Prepare GameData| D["In-Game Play Scene<br/>(RhythmGameController)"]
    D -->|InitializeKoreographyTracks| E["Koreography Event Parsing<br/>(Koreography / LaneController)"]
```

1. **Song Selection Scene (`MainTrackList`)**:
   - `GoToTrack(index)`: Changes track selection as user moves cursor
   - `TrackListBlockCtrl.SetSelected(true)` / `OnPointerClick`: Selects track UI block
   - `DiffCtrl.SelectNextDifficulty()`: Switches difficulty (EZ/NM/HD)
   - `GotoSceneData()`: Confirms song play
2. **Loading Scene (`LoadingGamePlay` / `LoadingManager`)**:
   - `LoadingGamePlay.Start()`: Receives confirmed `gameData` (`NowTrackID`, `NowTrackTitle`, `targetKorePath`, `audioClip_Key`, `pv_Key`) and prepares scene & assets
3. **In-Game Scene (`RhythmGameController`)**:
   - `Start()`: Initializes game controller
   - `InitializeKoreographyTracks()`: Receives Koreography object and parses tracks/events
   - `TriggerAudioStartIfReady()`: Starts BGM audio playback
   - `LoadVideo()` / `PlayVideoWithOffset()`: Loads BGA video and syncs playback with delay offset

---

### 2.3 Koreography Chart Data Structure (SonicBloom Koreography)

DEFLATE uses the Unity rhythm-game middleware **SonicBloom Koreography**.

- **`Koreography`**: Top-level chart class
  - `SampleRate`: Audio sample rate (e.g., `44100` Hz)
  - `Tracks`: `List<KoreographyTrack>` (each track handles a lane or specific event channel) — **loaded original chart data**; no matter how you clear or swap `LaneController.laneEvents` at runtime, this remains intact (verified by measurement).
    - Exception: For **custom songs without BMS**, this mod clears `mEventList` on tracks other than `hihat_3` in `InitializeKoreographyTracks` Postfix ([drop_note_analysis.md](drop_note_analysis.md) Section 4). Songs with BMS do not touch original tracks.
  - ⚠️ Caution: It is easy to mistakenly think "`laneEvents` is the real note list so touching that property alone is the answer." The real key is not the property, but the **timing** — see 4.5.1 for details.
- **`KoreographyTrack`**:
  - `EventID`: Track identifier
  - `mEventList`: `List<KoreographyEvent>`
- **`KoreographyEvent`**:
  - `StartSample`: Note start audio sample timestamp (`int`)
  - `EndSample`: Note end audio sample timestamp (used for long notes / holds)
  - Has a parameterless public constructor (`new KoreographyEvent()`), allowing runtime instantiation. `StartSample`/`EndSample` are settable.

> ✅ **Measured Track Layout (Song `074_ez`, 10 tracks total)**
>
> | EventID | Assigned Lane (`RhythmGameController` field) | Note Count (example) |
> | :--- | :--- | :--- |
> | `hihat_1` ~ `hihat_4` | `lane_hihat_1` ~ `lane_hihat_4` | 86 / 102 / 94 / 76 |
> | `kick_left` / `kick_right` | `lane_kick_left` / `lane_kick_right` | 83 / 84 |
> | `snare_left` / `snare_right` | `lane_snare_left` / `lane_snare_right` | 41 / 50 |
> | `drop` | `lane_drop` | 6 |
> | `beat` | `linebar` (`LineBarController`, distinct type from `LaneController`) | 524 |
>
> `EventID` strings must match these 9 (±`beat`) exactly for the game to spawn notes in the corresponding lane. `beat` is handled by `LineBarController`, so it is not caught by `LaneController` hooks.

---

## 3. Core Timing & Chart Parsing Formulas

### 3.1 Sample ↔ Time (Seconds) Conversion Formulas
Koreography timestamps are stored in **Audio Samples**.

$$\text{Time (seconds)} = \frac{\text{StartSample}}{\text{SampleRate}}$$

$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

---

### 3.2 BMS / Tick-Based Time Formula Integration
Base time calculation formula used when converting BMS or standard MIDI/Tick custom charts into Koreography events:

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times \text{resolution}}$$

Here `240` represents one 4/4 measure (4 beats × 60 seconds), so **resolution is "ticks per measure"**. This mod's `BmsParser` uses `TicksPerMeasure = 3840` (1 beat = 960 ticks):

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times 3840}$$

*(Passing "ticks per beat" such as 960 as resolution yields a 4× wrong value. For per-beat units, use `tick × 60 / (bpm × 960)`.)*

For songs with BPM changes, accumulate from the previous BPM event using (`BmsParser.CalculateTimeAtTick`):

$$\text{Time} = \text{prevTime} + \frac{(\text{tick} - \text{prevTick}) \times 240}{\text{bpm} \times 3840}$$

Audio sample conversion formula:
$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

*(During parsing, `BmsParser` precomputes `SamplePosition` at default `SampleRate = 44100`, and during in-game injection (`InGameRhythmHooks.TimelineSampleRate` / `ResolveSamplePosition`), prioritizes the actual playing custom BGM clip's `clip.frequency` for dynamic recalculation, falling back to `playingKoreo.SampleRate` -> chart default sample rate if the clip is not yet ready.)*

---

## 4. Mod Architecture & Hooking Points

The mod (`DEFLATE_custom_chart`) is modularized into the following hook classes:

### 4.1 `SongListHooks.cs` (Song List & Panel Monitoring)
- `MainTrackList.Start` (Postfix, `Priority.Last`): Re-enables song list preview context (`IsInSongSelectContext`), logs injected custom track summary and total count when `LogLevel >= 1` (includes automatic `SmokeTest=1` entry point).
- `MainTrackList.GoToTrack` / `TrackListBlockCtrl.OnPointerClick`: Logs cursor navigation / clicks.
- `TrackListBlockCtrl.SetSelected` (Postfix): Updates active custom song (`Active`) in O(1) from selected block ID (and UI title fallback), swaps list UI jacket for custom songs, and kicks off async BGM streaming preload.
- `MainTrackList.GotoSceneData` (Prefix): When confirming play on a custom song, pre-injects custom title/artist/mapper (`NowTrackScore`)/BGA author/album/difficulty/cover into `gameData` via `ApplyMetaToGameData`.
- `DiffCtrl.UpdateStarDisplay` / `SelectNextDifficulty` / `SelectPreviousDifficulty` (Postfix): Applies custom song difficulty star counts (`easy`/`normal`/`hard` in `info.txt`) to UI and `gameData.NowTrackLevel` via resilient reflection.

### 4.2 `SongInjectorHooks.cs` (Custom Song Clone Injection)
- `MainTrackList.Start` (Postfix, `Priority.High`): Clones the `WindShifter` track (falling back to the first valid original block if missing) to create one `MainTrackListBlock` clone per custom song in `hwa/`, extending the `tracks` array. Assigns a fresh ID via `RegenerateID()` (auto-assigning unique fallback `CUSTOM_<Guid>` if it fails) and applies metadata/cover/difficulty stars. Cloned GameObject names include `_Custom_`, and existing clones in `tracks` for the same song are reused instead of recreated (original tracks are never reused even with matching title+album).

### 4.3 `LoadingSceneHooks.cs` (Loading & Scene Transitions)
- `LoadingGamePlay.Start` (Postfix): Disables song list preview context, injects loading UI metadata for custom songs, and starts BGM preload.
- `LoadingGamePlay.InitializeAndPlayAnimations` / `HandleEmptyFields` (Postfix): Re-applies custom metadata (title/artist/mapper/album/difficulty/cover) via resilient reflection (including typo fallbacks `NowTrackAurthor`/`NowTracLabel`) so the loading UI doesn't revert to original values.
- `LoadingManager.LoadScene` (Prefix): Logs transitioning scene name.

### 4.4 `AssetManagerHooks.cs` (Asset Manager Interceptors)
- `TrackAssetManager.LoadAudioClip` (Prefix): When a custom song's audio key is requested in song list preview, skips original load and passes custom BGM to `onSuccess` (calls `onFail` if load fails).
- `TrackAssetManager.LoadVideoURL` (Prefix): Replaces host video key requests only for the active custom song with the custom BGA URL (`LoadVideoClip` hook did nothing and was removed on 2026-11-23).
- `Bank_PV_Ctrl.PlayPVVideo` / `LoadVideoAndAudio`, `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` (Prefix): Swaps to custom BGA if a custom song is active.
- `VideoPlayer.Play` / `Prepare` (Prefix, global): Forces every `VideoPlayer`'s source to the custom BGA URL while a custom song is active.
- `MainTrackList.Start` (Postfix, `Priority.Normal`): Replaces `TrackCover` on cloned blocks with their respective custom PNGs.
- `Panel_Result.GetPreviewClip` / `Awake` / `ApplyText`: Replaces result screen preview BGM, jacket, and BGA with custom assets.

### 4.5 `InGameRhythmHooks.cs` (In-Game Rhythm Control)
- `RhythmGameController.Start` (Postfix): Logs in-game entry, refreshes active custom song, enforces autoplay if `AutoPlay` is set, and pre-assigns custom BGM/BGA/cover.
- `RhythmGameController.InitializeKoreographyTracks` (Postfix): Logs track count and total notes. For custom songs, clears `dropEventSamples` and refills BMS channel 14 drop notes via `PopulateCustomDropEvents` (if no BMS, clears original track events other than `hihat_3`).
- `RhythmGameController.LoadDropEventTimesFromKore` (Postfix): Blocks host drop notes from returning on loop reset/reload by re-running `PopulateCustomDropEvents`.
  > ⚠️ **Measured Fact:** At the **Prefix of this method, `__instance.playingKoreo` is still `null`**. Since `playingKoreo` is set inside `InitializeKoreographyTracks`, any Prefix attempt to read `playingKoreo` or modify tracks silently fails (hits null check and returns without throwing). To modify note data, target `LoadKoreographyEvents` in 4.5.1.
- `RhythmGameController.LoadKoreographyEvents` (Postfix): Replaces lane notes with BMS notes (4.5.1).
- `RhythmGameController.ReplaceLaneEventsFromTrack` / `ReplaceLaneEventsFromTrackAtSample` (Postfix): Re-injects custom BMS notes on restart or mode switch so original charts do not return.
- `RhythmGameController.LoadLineBarEvents` / `ReplaceLineBarEventsFromTrack` / `ReplaceLineBarEventsFromTrackAtSample` (Postfix): Replaces line bars with BMS measure/beat lines.
- `RhythmGameController.TriggerAudioStartIfReady` (Prefix): Assigns custom BGM clip right before playback starts (mutes while still loading and plays once loaded).
- `RhythmGameController.LoadVideo` (Prefix) / `PlayVideoWithOffset` (Prefix) / `OnVideoStarted` (Postfix): Replaces BGA video URL with custom BGA and logs playback.
- `CoverArtController.Initialize` (Postfix): Replaces in-game cover image hierarchy with custom PNG.
- `RhythmGameController.ChangeDrumMode` / `ChangeDrumModeScore` / `UpdateSongDurationScrollbar`: Logs drum mode switches and playback progress (every 10s).

#### 4.5.1 `RhythmGameController.LoadKoreographyEvents` — ✅ Field-Verified Note Injection "Timing"

> ❗ **Correction:** Initially we summarized "`LaneController.laneEvents` is the played note list so that property itself is the injection point," which is only half right. `laneEvents` is **live runtime state** continuously read and written throughout the game (`Update`, `CheckSpawnNext`, `pendingEventIdx` advancement, etc.), so touching it at an arbitrary moment fails. The true key is **"when to touch it"** — you must catch the exact moment `koreo.Tracks[].mEventList` (original, always valid) is **copied into `laneEvents`** (runtime copy), which is `LoadKoreographyEvents` below. Finding the **invocation timing**, rather than just the property name, is what was verified here.

Inside `InitializeKoreographyTracks`, right after `playingKoreo` is set, the private method `LoadKoreographyEvents(string trackID, LaneController lane)` is called **once per track (`EventID`)** to copy `koreo.Tracks[].mEventList` into each `LaneController.laneEvents`. The moment its **Postfix fires** is the single point in the entire game where **"chart data -> playable note list"** transitions, verified by measurement:

- Clearing `lane.laneEvents` (`Clear()`) in Postfix lets that lane play cleanly with zero notes (no crashes/exceptions; BGM, BGA, and judgment logic all run normally).
- `koreo.Tracks[].mEventList` (original) remains intact at this point, so you can inspect original data and populate `lane.laneEvents` with desired notes.
- The actual runtime type of `laneEvents` is `Il2CppSystem.Collections.Generic.List<KoreographyEvent>` (Il2CppInterop maps mscorlib types to `Il2CppSystem.*`; old decompiled dumps stripped namespaces and printed `List<KoreographyEvent>`, looking like `System.Collections.Generic.List`). `Clear()` / `Add()` work as-is, and when replacing the entire list you must pass `new Il2CppSystem.Collections.Generic.List<KoreographyEvent>()` (see line-bar replacement code).
- The `beat` (line bar) track is handled by `LineBarController` rather than `LaneController`, so this hook doesn't catch it; line bars are replaced separately in `LoadLineBarEvents`.

Summary of the mod's current BMS injection (`BuildBmsLaneEvents`):

```csharp
// DEFLATE custom chart/Hooks/InGameRhythmHooks.cs — BMS branch in BuildBmsLaneEvents
var bmsChart = GetActiveChartForGame(instance);
if (bmsChart != null && bmsChart.Notes.Count > 0)
{
    // trackID("hihat_2") or laneType enum 'name' -> game lane ID("hihat_2"). Notes are assigned to exactly one lane during parsing by channel (col) + keysound (hihat / kick·snare)
    // From game 1.2, LaneType is nested (LaneController.LaneType), so read value via reflection without referencing the type directly.
    string targetLane = BmsLaneMapper.ResolveLaneId(trackID, ReadLaneTypeValue(lane));
    if (targetLane != null)
    {
        // O(1) lookup of per-lane notes pre-indexed during parsing
        var laneNotes = bmsChart.GetNotesForLane(targetLane);
        int targetSampleRate = TimelineSampleRate(koreo, bmsChart); // Frequency of playing custom music clip (game clock = audioCom.timeSamples)
        int tapDurationSamples = (int)(targetSampleRate * 0.1f);

        for (int i = 0; i < laneNotes.Count; i++)
        {
            var bmsNote = laneNotes[i];
            int startSample = ResolveSamplePosition(bmsNote.TimeSeconds, bmsNote.SamplePosition, bmsChart.SampleRate, targetSampleRate);
            int endSample = bmsNote.IsLongNote
                ? ResolveSamplePosition(bmsNote.LongNoteEndTimeSeconds, bmsNote.LongNoteEndSamplePosition, bmsChart.SampleRate, targetSampleRate)
                : startSample + tapDurationSamples;

            var newEvt = new KoreographyEvent { StartSample = startSample, EndSample = endSample };
            events.Add(newEvt);
        }
    }
    lane.laneEvents = events;
    lane.pendingEventIdx = 0;
}
```

#### 4.5.2 Runtime Long Note (Hold Note) Generation & Verification — ✅ Field-Verified

In SonicBloom Koreography-based DEFLATE, the key property distinguishing ordinary short notes from long notes (Hold Notes) is the **audio sample difference (`Duration = EndSample - StartSample`)** on `KoreographyEvent`:

- **Short Note:** `EndSample == StartSample` or a very small duration offset.
- **Long Note (Hold Note):** `EndSample - StartSample >= TargetDurationInSamples`
  - At `SampleRate = 44,100Hz`, to create a **1.5-second long note**, set `longNoteDuration = (int)(koreo.SampleRate * 1.5f)` = `66,150` samples.
  - Adding `new KoreographyEvent { StartSample = start, EndSample = start + longNoteDuration }` to `lane.laneEvents` causes `LaneController` and `NoteObject` to automatically render the Hold Visual Ribbon and run hold-judgment logic.

The code used for this verification remains in `InGameRhythmHooks.cs` as the fallback path for **custom songs without BMS files** (10 notes at 5-second intervals starting from the earliest `StartSample > 0` note `globalFirstStart`):

```csharp
// Field-verified: runtime injection of ten 1.5s long notes into a specific lane (hihat_3) (fallback when no BMS exists)
bool isTargetLane = string.Equals(trackID, "hihat_3", StringComparison.OrdinalIgnoreCase)
    || string.Equals(ReadLaneTypeValue(lane)?.ToString(), "HiHat_3", StringComparison.OrdinalIgnoreCase);

lane.laneEvents?.Clear();

if (isTargetLane && globalFirstStart != int.MaxValue)
{
    int longNoteDuration = (int)(koreo.SampleRate * 1.5f); // 1.5s long note
    int intervalSamples = koreo.SampleRate * 5;             // 5s interval

    for (int copy = 0; copy < 10; copy++)
    {
        int start = globalFirstStart + intervalSamples * copy;
        var newEvt = new KoreographyEvent();
        newEvt.StartSample = start;
        newEvt.EndSample = start + longNoteDuration;
        lane.laneEvents.Add(newEvt);
    }
}
```

### 4.6 `NoteHooks.cs`
- `RhythmGameController.RecalculateAllNoteCount` (Postfix): Tracks total note count recalculation.
- `GameData.SaveGameData` / `SaveGamePlayDataToFile` / `UpdateGamePlayData` / `SaveLocalOnlyData` / `SaveCharBlockStates` / `QueueDeferredSave` / `FlushDeferredSaveIfNeeded` & `GameDataCloudSync.ScheduleAutoUpload` / `HandleGameDataSaved` / `UploadLatestSave` / `KeepLocalSave` (Prefix): Blocks saves and cloud uploads when `BlockSave=1` or a custom song is active (`ShouldBlockSave`) (vanilla song saves/sync work normally when `BlockSave=0`).
- `NoteObject.Initialize` (Postfix): When `NoteSpeedChaos=1`, shifts `moveStartSample` forward/backward to vary fall speed per note/lane (keeping judgment `moveEndSample` unchanged).
- `NoteObject.UpdateNotePosition` (Postfix): When `NoteSway=1`, adds sine-wave X-axis sway to notes (pause guard `Time.timeScale <= 0f` in `_cachedFrame`, local `transform` cache).

> `LaneController.AddEventToLane(KoreographyEvent evt)` also exists, but its signature takes **one note at a time**, requiring repeated calls for multiple notes. For swapping an entire chart at once, `LoadKoreographyEvents` in 4.5.1 is far better (verified). Consider `AddEventToLane` only for ad-hoc live note insertion.

### 4.7 `HUDHooks.cs` / `KeyIndicatorHooks.cs`
- `HUDControl.RefreshSongMetaUI` (Postfix): Logs only when in-game HUD cover/title changes (does not mutate values).
- `Key_indicator.Start` (Prefix): Turns off the song-start key guide UI and blocks original `Start` (all songs, no config).

---

## 5. Step-by-Step Custom Injection Workflow

Step-by-step guide for injecting brand-new custom songs and charts into DEFLATE.

```mermaid
flowchart LR
    Step1["1. Prepare Assets & Chart<br/>(Audio .wav / Chart .json or Koreo)"] --> Step2["2. AssetManager / Key Hooking<br/>(Intercept Asset Load Requests)"]
    Step2 --> Step3["3. TrackData / GameData Modifying<br/>(Override Title, Koreo Key)"]
    Step3 --> Step4["4. LaneController / Koreo Injection<br/>(Inject Runtime Events)"]
```

### 5.1 Runtime Track Cloning & Expansion in Song Select
DEFLATE's track metadata component is `MainTrackListBlock`, managed by the `tracks` (`Il2CppReferenceArray<MainTrackListBlock>`) array inside `MainTrackList`.

**Cloning Technique (Instantiate & Array Injection):**
1. Clone an existing `MainTrackListBlock.gameObject` at runtime via `UnityEngine.Object.Instantiate`.
2. Modify properties on the cloned `MainTrackListBlock` (`uniqueID`, `TrackTitle`, `TrackAuthor`, `audioClip_Key`, `EZ_TrackKore_Key`, etc.) to custom values.
3. Expand `MainTrackList.tracks` to `Il2CppReferenceArray<MainTrackListBlock>(oldLen + 1)` to add the runtime song.

```csharp
[HarmonyPatch(typeof(MainTrackList), nameof(MainTrackList.Start))]
public static class MainTrackList_Start_Patch
{
    public static void Prefix(MainTrackList __instance)
    {
        var originalBlock = __instance.tracks[0];
        var clonedGo = UnityEngine.Object.Instantiate(originalBlock.gameObject, __instance.transform);
        var clonedBlock = clonedGo.GetComponent<MainTrackListBlock>();

        clonedBlock.uniqueID = "custom_cloned_track_999";
        clonedBlock.TrackTitle = "[CUSTOM] Cloned Custom Song";
        clonedBlock.TrackAuthor = "Hwa-young-wang";

        // Expand tracks array N -> N+1
        var oldTracks = __instance.tracks;
        var newTracks = new Il2CppReferenceArray<MainTrackListBlock>(oldTracks.Length + 1);
        for (int i = 0; i < oldTracks.Length; i++) newTracks[i] = oldTracks[i];
        newTracks[oldTracks.Length] = clonedBlock;
        __instance.tracks = newTracks;
    }
}
```

> The snippet above is a minimal conceptual example. The actual implementation (`SongInjectorHooks`) differs as follows:
> - Runs in **Postfix (`Priority.High`)**, cloning the track whose title/ID contains `WindShifter` (falling back to the first valid original block).
> - Creates **one clone per custom song** scanned from `hwa/`, placing it under the same parent (`sourceBlock.transform.parent`) as the original.
> - Does not hardcode IDs; obtains a new ID via `RegenerateID()`, falling back to `CUSTOM_<Guid>` if `RegenerateID()` fails. Chart/audio/video keys keep the original values.

### Step 1: Prepare Custom Assets
- **Audio:** OGG / WAV / MP3 files
- **Chart:** BMS files (`.bms`/`.bme`/`.bml`) — see [bms_mapping_spec.md](bms_mapping_spec.md) for channel/keysound specs. `BmsParser` converts notes from ticks -> seconds -> sample positions, and in-game hooks populate `KoreographyEvent`s.

### Step 2: Audio Replacement
- Song list preview: When a custom song's audio key is requested in `TrackAssetManager.LoadAudioClip` Prefix, skip original load and pass custom BGM `AudioClip` to the callback.
- In-game: Swap `audioCom.clip` to custom BGM in `RhythmGameController.Start` / `TriggerAudioStartIfReady`.

### Step 3: Modify Song Metadata
Update `TrackTitle`, `TrackAuthor`, `TrackAlbum`, `TrackCover`, difficulty stars, etc. on **cloned blocks** created in `MainTrackList.Start` Postfix from `info.txt`, and apply the same values to `gameData` on play confirmation (`GotoSceneData`) and in the loading scene.

### Step 4: Runtime Note Event Injection (Verified)
In `RhythmGameController.LoadKoreographyEvents(trackID, lane)` (Postfix), construct custom `KoreographyEvent` lists matching `trackID` via `new KoreographyEvent { StartSample = ..., EndSample = ... }` and assign to `lane.laneEvents`. (See 4.5.1 — `playingKoreo` is still null in `InitializeKoreographyTracks` Prefix so that approach does not work.)

---

## 5.5 ⚠️ Gotchas When Modding IL2CPP (Lessons Learned the Hard Way)

Modding this game (Il2CppInterop + MelonLoader) is far trickier than ordinary C# reversing. Below are real pitfalls that cost significant time during this project:

1. **Decompiled headers have no method bodies.** `.cs` files in `Decompiled/` contain **only field/property/method signatures** — actual logic (native IL2CPP code) is hidden. You cannot know what a method does just by reading code; you must **add logging and measure execution order and state directly**. Discovering that `playingKoreo` is null during `InitializeKoreographyTracks` Prefix was impossible from reading code alone — only logs revealed it.

2. **There are 3 similar-looking lists at completely different layers.** Very easy to confuse:
   - `KoreographyTrack.mEventList` — **original chart data**. Always untouched unless explicitly mutated.
   - `LaneController.laneEvents` — **runtime note queue** copied from that original data. Populated at `LoadKoreographyEvents` and consumed via `pendingEventIdx` during play.
   - `RhythmGameController.activeNotes` — not even note data, but **spawned note GameObjects currently on screen** (visuals only).
   
   All three can casually be called "the note list," so touching the wrong one by name alone produces unexpected results.

3. **Being `null` in Prefix may be normal, not a bug.** For methods that initialize a value themselves (like `InitializeKoreographyTracks`), it is natural for that value to be absent at Prefix time. A classic mistake is writing a null check that **returns silently** and spending half a day wondering "why aren't my logs printing?" — early on, log every branch so you immediately see where execution stopped.

4. **A successful build does not guarantee the game loaded it.** Copying a DLL to MelonLoader's `Mods/` folder isn't enough. If the game is already running, it won't load the new DLL, and multiple log files (`Logs/<timestamp>.log`, `Latest.log`) accumulate so it's easy to read an old log by mistake. **Compare `Get-FileHash` SHA256 of the deployed DLL and build output against the `SHA256 Hash:` line in MelonLoader's log** to save hours of debugging.

5. **A misconfigured hook silently does nothing without throwing.** Even if a Harmony patch fails or a condition silently returns, the game runs smoothly. Never stop at "it didn't crash" — always verify that the **intended log line actually printed**.

---

## 6. Conclusion & Future Modding Direction

This foundation document was written based on the current architecture of the DEFLATE mod (reference game 1.2).
- **Next step:** Rather than replacing Addressables asset bundles themselves, stabilizing runtime memory injection provides a completely non-destructive offline custom chart play environment without modifying game files.
