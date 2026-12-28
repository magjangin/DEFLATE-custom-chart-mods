[한국어](../docs/bms_mapping_spec.md) · [English](bms_mapping_spec.md) · [日本語](../docs-ja/bms_mapping_spec.md) · [简体中文](../docs-zh-CN/bms_mapping_spec.md)

> This is a translation of the Korean document.

# DEFLATE BMS Channel & #WAV Mapping Specification (Hwa Custom Spec)

> [!NOTE]
> This document defines the **#WAV sample table** and **BMS channel ↔ DEFLATE in-game lane mapping specification** used when authoring **DEFLATE custom charts (BMS)**.

---

## 1. BMS Channel ↔ DEFLATE Lane Mapping

**Each note enters exactly one game lane.**
- **The column (columns 1–4)** is determined by the BMS **channel**.
- **Whether it is a hi-hat or kick/snare** is determined by that note's **keysound (`#WAV`) filename**. If the filename contains `kick` or `snare` (case-insensitive), or `킥` / `스네어` (v1.1.3+), it goes to kick/snare; everything else (`hihat_*.wav`, etc.) goes to hi-hat.

| BMS Channel (1P / 2P · 5x/6x LN) | Screen Column (Pad) | When Hi-Hat Keysound | When `kick`/`snare` Keysound |
| :--- | :--- | :--- | :--- |
| **`16`** (`26` / LN `56`, `66`) | Column 1 (KEY_1) | `hihat_1` | `snare_left` |
| **`11`** (`21` / LN `51`, `61`) | Column 2 (KEY_2) | `hihat_2` | `kick_left` |
| **`12`** (`22` / LN `52`, `62`) | Column 3 (KEY_3) | `hihat_3` | `kick_right` |
| **`13`** (`23` / LN `53`, `63`) | Column 4 (KEY_4) | `hihat_4` | `snare_right` |
| **`14`** (`24` / LN `54`, `64`) | Drop | `drop` (keysound ignored) | — |

> [!IMPORTANT]
> **Kick/snare column placement differs from the names (measured in game 1.2).** `kick_left` is not column 1 — it is **column 2**, and `snare_left` is **column 1**.
> Columns are always decided by the channel, so placing e.g. `kick_left.wav` on `16` (column 1) puts it in column 1's kick/snare lane, `snare_left`.
> The log reports the count of such notes as `[BMS 파싱] … 킥·스네어 키음 이름과 열이 다른 노트 N개`.
>
> Hi-hat numbers (`hihat_1~4.wav`) do not change the column. You may use `hihat_1.wav` across all columns as a shared hi-hat sound.
>
> Objects placed on 2P channels (`#00021:016`, etc.) whose filename (without extension) matches the song's BGM file are automatically excluded from notes (v1.1.77+).

### Measured Evidence (2026-11-20, Game 1.2 / Build 26402105)

- Logging each `LaneController`'s linked pad (`thisPad`) and screen X coordinate showed that column 1 pad `KEY_1` binds both `hihat_1` and `snare_left`, while column 2 `KEY_2` binds `hihat_2` and `kick_left` (columns 3 & 4 as in the table above).
- Analyzing the host song (WindShifter) chart showed **0 cases where any of the 258 kick/snare notes and 358 hi-hat notes occurred at the same time (±15ms)**. Thus the two sets are **distinct notes**, not "two mode representations of the same note".

### What the Old Rule Got Wrong (Fixed 2026-11-20)

Older docs and code assumed "4 lanes are shared between hi-hat and kick/snare modes so notes should go into both," **duplicating** channel `16` notes into both `hihat_1` and `kick_left`. That caused two problems:
- One note appeared in **two different columns** (`hihat_1` is column 1, `kick_left` is column 2).
- Every note was **spawned and judged twice** (game `AllNoteCount` was double the BMS note count).

After fixing, `AllNoteCount` equals the BMS note count. The unattended smoke test (`SmokeTest=1`) verifies this condition (injected note count = chart note count) every run.

### Timing Baseline

Note timestamps are computed with the standard BMS formula `time = prevTime + Δtick × 240 / (bpm × 3840)`, and converted to game sample positions using **the sample rate of the custom music actually playing**, because the game clock is the playing clip's `timeSamples`.
- If the music sample rate differs from the host chart (44100Hz), note positions still align, but **judgment windows and progress display** (which the game computes at 44100Hz) skew by that ratio (8.8% at 48000Hz). In this case, a one-time `[BMS 타이밍]` warning is logged.
- **Converting music (`.ogg`) to 44100Hz guarantees exact alignment.**

> Mapping logic lives in [`BmsLaneMapper`](../DEFLATE%20custom%20chart/Core/Bms/BmsLaneMapper.cs).

---

## 2. #WAV Sample Definition Table (#WAV Table)

> [!NOTE]
> `#WAV` filenames **never change the column (1–4)**. Columns are always determined by the channel; filenames serve two roles: (1) **hi-hat vs. kick/snare distinction** (contains `kick`/`snare`/`킥`/`스네어`), and (2) **hold start/end markers**.

### 🥁 Short Notes (#WAV001 ~ #WAV009)

| #WAV ID | Sample Filename | Note Type |
| :--- | :--- | :--- |
| `#WAV001` | `hihat_1.wav` | HiHat 1 short note |
| `#WAV002` | `hihat_2.wav` | HiHat 2 short note |
| `#WAV003` | `hihat_3.wav` | HiHat 3 short note |
| `#WAV004` | `hihat_4.wav` | HiHat 4 short note |
| `#WAV005` | `kick_left.wav` | Kick Left short note |
| `#WAV006` | `kick_right.wav` | Kick Right short note |
| `#WAV007` | `snare_left.wav` | Snare Left short note |
| `#WAV008` | `snare_right.wav` | Snare Right short note |
| `#WAV009` | `drop.wav` | Drop short note |

---

### ⏳ Hold / Long Note Pairs (#WAV00A ~ #WAV00P)

| #WAV ID | Sample Filename | Hold Role |
| :--- | :--- | :--- |
| `#WAV00B` | `hihat_1 홀드 시작.wav` | HiHat 1 **Long Note Start (Head)** |
| `#WAV00A` | `hihat_1 홀드 끝.wav` | HiHat 1 **Long Note End (Tail)** |
| `#WAV00D` | `hihat_2 홀드 시작.wav` | HiHat 2 **Long Note Start (Head)** |
| `#WAV00C` | `hihat_2 홀드 끝.wav` | HiHat 2 **Long Note End (Tail)** |
| `#WAV00F` | `hihat_3 홀드 시작.wav` | HiHat 3 **Long Note Start (Head)** |
| `#WAV00E` | `hihat_3 홀드 끝.wav` | HiHat 3 **Long Note End (Tail)** |
| `#WAV00H` | `hihat_4 홀드 시작.wav` | HiHat 4 **Long Note Start (Head)** |
| `#WAV00G` | `hihat_4 홀드 끝.wav` | HiHat 4 **Long Note End (Tail)** |
| `#WAV00J` | `kick_left 홀드 시작.wav` | Kick Left **Long Note Start (Head)** |
| `#WAV00I` | `kick_left 홀드 끝.wav` | Kick Left **Long Note End (Tail)** |
| `#WAV00L` | `kick_right 홀드 시작.wav` | Kick Right **Long Note Start (Head)** |
| `#WAV00K` | `kick_right 홀드 끝.wav` | Kick Right **Long Note End (Tail)** |
| `#WAV00N` | `snare_left 홀드 시작.wav` | Snare Left **Long Note Start (Head)** |
| `#WAV00M` | `snare_left 홀드 끝.wav` | Snare Left **Long Note End (Tail)** |
| `#WAV00P` | `snare_right 홀드 시작.wav` | Snare Right **Long Note Start (Head)** |
| `#WAV00O` | `snare_right 홀드 끝.wav` | Snare Right **Long Note End (Tail)** |

---

## 3. BMS Parser Rules (Engine Parser Logic)

1. **Lane Detection (`BmsLaneMapper.ResolveNoteLane`):**
   * Determined by **one single rule**: the channel mapping table (`16` / `11` / `12` / `13` / `14`).
   * Channels outside the table are ignored (BGM markers, etc.).
   * `drop` lane notes are also registered into `RhythmGameController.dropEventSamples`.
2. **Hold / Long Note Pairing:** — ✅ Implemented (`BmsParser.PairHoldNotesByKeysound`)
   * Pairs `홀드 시작` -> `홀드 끝` (like `#WAV00B` and `#WAV00A`) and converts them into `StartSample` and `EndSample` on in-game `KoreographyEvent`s.
   * **Head/Tail is judged by the referenced `#WAV` filename.** Filenames containing `홀드 시작` (or `hold 시작`, `hold start`, `ln start`) are Heads; `홀드 끝` (`hold 끝`, `hold end`, `ln end`) are Tails. Place holds on the **exact same lane channel (`16`/`11`/`12`/`13`/`14`)** as short notes.
   * Matching rules (same semantics as GRC2 `HoldNoteProcessor.MatchHoldNotes` / sxtg2 `CalculateHoldNoteLengths`):
     1. In the same game lane (`ResolvedLane`), pair with the **nearest Tail after** the Head (matches across measures; never mixes with the other lane keysound in the same column).
     2. Once consumed, a Tail cannot be reused by another Head.
     3. Matched Tails are **removed** from the note list (leaving them would spawn an extra ghost short note at the hold end).
     4. Unmatched Heads are **demoted to short notes**, and orphan Tails are removed (both log their counts).
   * **Standard BMS LN channels (`56`/`51`/`52`/`53`/`54` and 2P `66`/`61`/`62`/`63`/`64`) are also supported** (`PairLongNotesFromLnChannels`, v1.1.8+). Pairs every 2 notes (Head~Tail) in tick order on the same LN channel; odd trailing Heads or overlapping zero-length Heads (`tail.Tick <= head.Tick`) are demoted to short notes.
   * **`#LNOBJ xx` also works:** Within lane channels (`16`/`11`/`12`/`13`/`14`), an `xx` object turns the **immediately preceding note on the same channel** into a hold (that note becomes Head, `xx`'s position becomes Tail), and `xx` itself is removed. Unmatched orphan `#LNOBJ` or duplicate `#LNOBJ` after an already-long Head are also removed cleanly without leaving ghost taps. Notes already paired via `#LNOBJ` or 5x/6x LN skip keysound-name matching (kick/snare & hold-hint classification per `NoteValue` is precomputed once per `#WAV` table) and are never consumed as Tails.
3. **Stop Gimmicks (`#STOPxx` / channel `09`):** — ✅ Implemented (`BmsParser.BuildBpmTimeline`, v1.1.8–1.1.10)
   * Supports both `#STOPxx <1/192 measure units>` extended tables and direct hex values on channel `09` (`192 = 1 measure = 240 / bpm` seconds).
   * Notes placed at the exact tick of a STOP are judged right before the stop (`PreStopTimeSeconds`), and all subsequent notes and line bars are delayed accurately by the stop duration.
   * **Numeric formats (`#BPM`/`#BPMxx`/`#STOP`/`#STOPxx`/`#TOTAL`/`#xxx02`, v1.1.29+):** Accepts period decimals (`145.5`), exponents (`1.2e2`), signs, and single comma without period as decimal comma (`145,5` = 145.5). Thousands separators (`1,000`), currency symbols, parentheses, unit suffixes (`150 BPM`), and `Infinity`/`NaN` are ignored (keeping previous value).
4. **Automatic Line-Bar Generation:** — `BmsParser.GenerateBarLines`
   * Horizontal lines scrolling with notes follow the cloned host song's `beat` track by default, so for custom BMS songs they are regenerated from the active difficulty's BMS chart. No dedicated channel is needed.
   * Generates measure lines at every measure start and beat lines every quarter note (960 ticks) inside measures. BPM changes (`03`/`08`), stops (`09`), and measure lengths (`#XXX02`) are reflected accurately, with a closing bar line appended after the last measure.
   * In-game injection happens in `RhythmGameController.LoadLineBarEvents` Postfix (plus restart paths `ReplaceLineBarEventsFromTrack(AtSample)`).
5. **Branch Control (`#RANDOM` / `#IF` / `#SWITCH`):** — `BmsControlFlow`
   * **Application order at the same tick is fixed regardless of line order (v1.1.80+):** BPM (`03`) -> extended BPM (`08`) -> stop (`09`). If `03` and `08` set different BPMs at the same tick, `08` wins. When zero-length measures (`#xxx02:0`) stack multiple measures at the same timestamp, earlier measures apply first.
   * **Duplicate notes at the same lane and tick keep only one (v1.1.79+):** Since one lane corresponds to one key, two overlapping notes cannot both be hit. Keeps long > short and longer hold > shorter hold, logging the dropped count and first position via `[BMS 경고]`. A hold ending at the same tick where the next hold starts is NOT treated as an overlap.
   * `#RANDOM` locks onto branch 1 (`#IF 1`) so branch notes never overlap, and unclosed `#IF` blocks missing `#ENDIF` log their count in parse warnings (`chart.Warnings`).

```bms
; One 1/2-measure hold in lane 2 (channel 11)
#00111:00D00C
;       ^   ^
;       │   └─ 00C = Hold End   (Tail, removed after matching)
;       └───── 00D = Hold Start (Head ➔ KoreographyEvent.StartSample)
```
