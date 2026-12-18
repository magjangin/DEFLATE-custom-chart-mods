[한국어](../docs/drop_note_analysis.md) · [English](drop_note_analysis.md) · [日本語](../docs-ja/drop_note_analysis.md) · [简体中文](../docs-zh-CN/drop_note_analysis.md)

> This is a translation of the Korean document.

# DEFLATE Drop Note System Analysis & Modding Guide

> [!NOTE]
> This technical document covers the Drop cymbal note structure inside **DEFLATE**, its dual-sample timing mechanism, and how to inject notes and purge leftover notes when modding.

---

## 1. Drop Note Overview

Unlike ordinary drum lane notes (`kick`, `snare`, `hihat`), DEFLATE's drop notes use an independent renderer and two-stage offset timing (dual samples).

```mermaid
flowchart LR
    A["Preview/Spawn Start (Spawn Sample)"] --> B["Judgment Line Hit (Hit Trigger Sample)"]
    B --> C["Drop Ring Animation (DropEffectRing)"]
```

---

## 2. Dual-Sample Structure & Field Analysis

Drop notes do not belong to `LaneController`; they are managed at the `RhythmGameController` level.

### 🔑 Key Fields (`RhythmGameController`)

| Field Name | Data Type | Description |
| :--- | :--- | :--- |
| `dropEventSamples` | `List<int>` / `Il2CppSystem.Collections.Generic.List<int>` | List of **hit/trigger sample timestamps** for each drop note |
| `processedDropSamples` | `HashSet<int>` / `Il2CppSystem.Collections.Generic.HashSet<int>` | HashSet tracking drop sample timestamps already judged or processed |
| `nextDropEventIdx` | `int` | Array index pointer to the next incoming drop note |
| `dropRightTirggle` | `bool` | Toggle determining whether the drop cymbal falls from the left or right side |
| `dropSpriteToggle` | `bool` | Toggle state for drop note sprite rendering |
| `DropNoteComming` | `bool` | Whether a drop note is currently approaching (for UI warning display) |
| `isPlayingDropEffect` | `bool` | Whether to play the default boom SFX/effect on drop hit |
| `isPlayingDropEffectRing` | `bool` | Playback state of the drop ring waveform effect animation |

> [!IMPORTANT]
> **Why dual samples?**  
> Ordinary short notes are represented by a single `StartSample`, whereas drop notes dynamically compute the sample offset between **the sample when the note starts falling from the top of the screen** and **the sample when it actually hits the judgment line / drum**.

---

## 3. Cautions When Injecting Custom Charts

1. **Separate Independent Array**
   * Clearing only regular lanes (`lane.laneEvents.Clear()`) leaves samples in `dropEventSamples`, causing drop cymbal notes to appear in mid-air or enter the judgment window.
2. **Triggering `MISMATCH` Judgments**
   * If drop note samples remain in `dropEventSamples` and the player presses another key (snare/kick), a `MISMATCH` judgment is triggered.

---

## 4. Custom Chart Injection & Leftover Note Purge Guide

This patch purges the original host song's drop notes and replaces them with BMS drop notes when injecting a custom chart (summary of actual code in `InGameRhythmHooks.cs`). Lane notes are replaced earlier in `LoadKoreographyEvents` Postfix, while drop note cleanup and injection are handled by the shared helper `PopulateCustomDropEvents`, called from both `InitializeKoreographyTracks` Postfix and `LoadDropEventTimesFromKore` Postfix (preventing host drops from being restored on loop reset/reload).

```csharp
private static void PopulateCustomDropEvents(RhythmGameController instance, Koreography koreo, string source)
{
    if (instance == null) return;
    EnsureActiveTrackFromGameData(instance);
    if (!HwaAssetManager.IsTargetTrackActive) return;

    // 1. Clear independent arrays dedicated to drop cymbals
    if (instance.dropEventSamples != null) instance.dropEventSamples.Clear();
    if (instance.processedDropSamples != null) instance.processedDropSamples.Clear();
    instance.nextDropEventIdx = 0;

    // 2. Refill dropEventSamples with BMS channel 14 (drop lane) notes via O(1) lane index
    var bmsChart = GetActiveChartForGame(instance);
    if (bmsChart != null && bmsChart.Notes.Count > 0 && instance.dropEventSamples != null)
    {
        var dropNotes = bmsChart.GetNotesForLane(BmsLaneMapper.Drop);
        int targetSampleRate = TimelineSampleRate(koreo ?? instance.playingKoreo, bmsChart);
        for (int i = 0; i < dropNotes.Count; i++)
        {
            var n = dropNotes[i];
            instance.dropEventSamples.Add(ResolveSamplePosition(n.TimeSeconds, n.SamplePosition, bmsChart.SampleRate, targetSampleRate));
        }
        SmokeTest.RecordDropInjection(instance.dropEventSamples.Count);
    }
}

[HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.LoadDropEventTimesFromKore))]
public static class RhythmGameController_LoadDropEventTimesFromKore_Patch
{
    public static void Postfix(RhythmGameController __instance, object[] __args)
    {
        if (__instance == null) return;
        PopulateCustomDropEvents(__instance, HookArgs.First<Koreography>(__args), "LoadDropEventTimesFromKore");
    }
}
```

In `InitializeKoreographyTracks` Postfix, in addition to calling `PopulateCustomDropEvents`, only when **no BMS is present** does it clear `mEventList` on tracks in `koreo.Tracks` other than `hihat_3` (skipped for BMS songs because it mutates the original asset's `mEventList` directly).

---

> [!TIP]
> **Channel Mapping for BMS Parser & Drop Note Integration**  
> Drop notes are **exclusively channel `14`** (spec: [`bms_mapping_spec.md`](bms_mapping_spec.md)). Notes placed on `14` are injected into the `lane_drop` lane and also registered in `dropEventSamples`, reproducing the original drop cymbal presentation faithfully in custom charts.
