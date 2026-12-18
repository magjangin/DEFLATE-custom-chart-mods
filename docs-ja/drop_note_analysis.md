[한국어](../docs/drop_note_analysis.md) · [English](../docs-en/drop_note_analysis.md) · [日本語](drop_note_analysis.md) · [简体中文](../docs-zh-CN/drop_note_analysis.md)

> このドキュメントは韓国語版の翻訳です。

# DEFLATE ドロップ（Drop）ノーツシステム解析およびモディングガイド

> [!NOTE]
> 本ドキュメントは、**DEFLATE** ゲーム内部のドロップ（Drop）シンバルノーツ構造、2重サンプルタイミングメカニズム、およびモディング時のノーツ注入と残留ノーツ掃討（Purge）方法に関する技術ドキュメントです。

---

## 1. ドロップ（Drop）ノーツ概要

DEFLATE のドロップノーツは通常のドラムレーン（`kick`, `snare`, `hihat`）ノーツとは異なり、独立したレンダラーと 2段階オフセットタイミング（2重サンプル）を使用する特殊ノーツシステムです。

```mermaid
flowchart LR
    A["予告／スポーン開始 (Spawn Sample)"] --> B["判定線到達／打撃 (Hit Trigger Sample)"]
    B --> C["ドロップリングアニメーション (DropEffectRing)"]
```

---

## 2. 2重サンプル構造およびフィールド解析

ドロップノーツはレーンコントローラ（`LaneController`）に属さず、`RhythmGameController` レベルで管理されます。

### 🔑 主要フィールド（`RhythmGameController`）

| フィールド名 | データ型 | 説明 |
| :--- | :--- | :--- |
| `dropEventSamples` | `List<int>` / `Il2CppSystem.Collections.Generic.List<int>` | 各ドロップノーツの**打撃／トリガーサンプル時点**リスト |
| `processedDropSamples` | `HashSet<int>` / `Il2CppSystem.Collections.Generic.HashSet<int>` | すでに判定済みまたは処理済みのドロップサンプル時点追跡ハッシュセット |
| `nextDropEventIdx` | `int` | 次に到達するドロップノーツの配列インデックスポインタ |
| `dropRightTirggle` | `bool` | ドロップシンバルが左側／右側のどちらから落ちるかを決めるトグル |
| `dropSpriteToggle` | `bool` | ドロップノーツのスプライト描画トグル状態 |
| `DropNoteComming` | `bool` | 現在ドロップノーツが接近中かどうか（UI 警告表示用） |
| `isPlayingDropEffect` | `bool` | ドロップ打撃時の基本ブーム効果音／エフェクト再生有無 |
| `isPlayingDropEffectRing` | `bool` | ドロップリング波形エフェクトアニメーション再生状態 |

> [!IMPORTANT]
> **なぜ 2重サンプルなのか？**  
> 通常の単ノーツは単一の `StartSample` で表されますが、ドロップノーツは**画面上端からの落下開始サンプル**と**実際にノーツが判定線に触れてドラムを叩くサンプル**との間のサンプル幅（Offset）が動的に計算されて動作します。

---

## 3. カスタム譜面注入時の注意点

1. **独立配列の分離問題**
   * 通常レーン（`lane.laneEvents.Clear()`）だけを空にすると、`dropEventSamples` に残っているサンプルによって空中にドロップシンバルノーツが出現したり判定ウィンドウに割り込んだりします。
2. **`MISMATCH` 判定の誘発**
   * ドロップノーツのサンプルが `dropEventSamples` に登録された状態でユーザーが別のキー（スネア／キック）を押すと、`MISMATCH`（キー不一致）判定が発生します。

---

## 4. カスタム譜面注入 & 残留ノーツ掃討（Purge）ガイド

カスタム譜面を注入する際、既存の純正楽曲のドロップノーツを掃討して BMS ドロップノーツへ差し替えるパッチです（`InGameRhythmHooks.cs` の実コード要約）。レーンノーツはそれより先に `LoadKoreographyEvents` Postfix で置換され、ドロップノーツ整理・注入は `PopulateCustomDropEvents` 共用ヘルパーが担当し、`InitializeKoreographyTracks` Postfix と `LoadDropEventTimesFromKore` Postfix（ループリセット／再読込時のホスト側ドロップ復元防止）の両方から呼ばれます。

```csharp
private static void PopulateCustomDropEvents(RhythmGameController instance, Koreography koreo, string source)
{
    if (instance == null) return;
    EnsureActiveTrackFromGameData(instance);
    if (!HwaAssetManager.IsTargetTrackActive) return;

    // 1. ドロップシンバル専用独立配列を初期化
    if (instance.dropEventSamples != null) instance.dropEventSamples.Clear();
    if (instance.processedDropSamples != null) instance.processedDropSamples.Clear();
    instance.nextDropEventIdx = 0;

    // 2. BMS 14番チャンネル（ドロップレーン）のノーツを O(1) レーンインデックスで dropEventSamples に再充填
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

`InitializeKoreographyTracks` Postfix では上の `PopulateCustomDropEvents` 呼び出しに加え、**BMS がない曲**のときのみ `koreo.Tracks` のうち `hihat_3` 以外のトラックの `mEventList` を空にします（純正アセットの `mEventList` を直接変更するため BMS 曲では実行しません）。

---

> [!TIP]
> **BMS パーサーとドロップノーツ連携時のチャンネルマッピング**  
> ドロップノーツは **`14`番チャンネル専用**です（規格: [`bms_mapping_spec.md`](bms_mapping_spec.md)）。`14`番に置かれたノーツは `lane_drop` レーンに注入されると同時に `dropEventSamples` 配列にも登録され、純正のドロップシンバル演出がカスタム譜面でもそのまま再現されます。
