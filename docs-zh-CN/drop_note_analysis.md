[한국어](../docs/drop_note_analysis.md) · [English](../docs-en/drop_note_analysis.md) · [日本語](../docs-ja/drop_note_analysis.md) · [简体中文](drop_note_analysis.md)

> 本文档为韩语原版的翻译。

# DEFLATE 下落（Drop）音符系统分析与模组指南

> [!NOTE]
> 本文档为 **DEFLATE** 游戏内部下落（Drop）镲片音符结构、双重采样时序机制，以及制作模组时音符注入与残留音符清理（Purge）方法的技术文档。

---

## 1. 下落（Drop）音符概述

DEFLATE 的下落音符不同于普通鼓轨（`kick`、`snare`、`hihat`）音符，是一套采用独立渲染器与两段偏移时序（双重采样）的特殊音符系统。

```mermaid
flowchart LR
    A["预告/生成起点 (Spawn Sample)"] --> B["到达判定线/击打 (Hit Trigger Sample)"]
    B --> C["下落光环动画 (DropEffectRing)"]
```

---

## 2. 双重采样结构与字段分析

下落音符不归属轨道控制器（`LaneController`），而是在 `RhythmGameController` 层级管理。

### 🔑 核心字段（`RhythmGameController`）

| 字段名 | 数据类型 | 说明 |
| :--- | :--- | :--- |
| `dropEventSamples` | `List<int>` / `Il2CppSystem.Collections.Generic.List<int>` | 每个下落音符的**击打/触发采样时间点**列表 |
| `processedDropSamples` | `HashSet<int>` / `Il2CppSystem.Collections.Generic.HashSet<int>` | 追踪已完成判定或已处理的下落采样时间点哈希集 |
| `nextDropEventIdx` | `int` | 下一个将到达的下落音符数组索引指针 |
| `dropRightTirggle` | `bool` | 决定下落镲片从左侧还是右侧落下的开关 |
| `dropSpriteToggle` | `bool` | 下落音符精灵渲染开关状态 |
| `DropNoteComming` | `bool` | 当前是否有下落音符正在接近（用于 UI 警告提示） |
| `isPlayingDropEffect` | `bool` | 击中下落音符时是否播放默认轰鸣音效/特效 |
| `isPlayingDropEffectRing` | `bool` | 下落光环波形特效动画播放状态 |

> [!IMPORTANT]
> **为何采用双重采样？**  
> 普通单键由单一 `StartSample` 表示，而下落音符则动态计算**屏幕顶部开始下落的采样**与**音符实际触及判定线击鼓的采样**之间的采样跨度（Offset）来驱动。

---

## 3. 注入自制谱面时的注意事项

1. **独立数组分离问题**
   * 若仅清空普通轨道（`lane.laneEvents.Clear()`），`dropEventSamples` 中残留的采样会导致空中凭空出现下落镲片音符或干扰判定窗口。
2. **诱发 `MISMATCH` 判定**
   * 当 `dropEventSamples` 中仍登记着下落音符采样时，若玩家按下其他按键（军鼓/底鼓），就会触发 `MISMATCH`（按键不匹配）判定。

---

## 4. 自制谱面注入 & 残留音符清理（Purge）指南

以下是在注入自制谱面时清理原曲下落音符并替换为 BMS 下落音符的补丁（`InGameRhythmHooks.cs` 实际代码摘要）。轨道音符更早地在 `LoadKoreographyEvents` Postfix 中替换，而下落音符的清理与注入由共用辅助方法 `PopulateCustomDropEvents` 负责，并在 `InitializeKoreographyTracks` Postfix 与 `LoadDropEventTimesFromKore` Postfix（防止循环重置/重载时恢复宿主下落音符）两侧调用。

```csharp
private static void PopulateCustomDropEvents(RhythmGameController instance, Koreography koreo, string source)
{
    if (instance == null) return;
    EnsureActiveTrackFromGameData(instance);
    if (!HwaAssetManager.IsTargetTrackActive) return;

    // 1. 初始化下落镲片专用独立数组
    if (instance.dropEventSamples != null) instance.dropEventSamples.Clear();
    if (instance.processedDropSamples != null) instance.processedDropSamples.Clear();
    instance.nextDropEventIdx = 0;

    // 2. 通过 O(1) 轨道索引将 BMS 14 号通道（下落轨道）音符重新填入 dropEventSamples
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

在 `InitializeKoreographyTracks` Postfix 中，除了上述 `PopulateCustomDropEvents` 调用外，仅在**没有 BMS 的曲目**中才会清空 `koreo.Tracks` 中除 `hihat_3` 外其余轨道的 `mEventList`（因为会直接修改原资源 `mEventList`，故对 BMS 曲目不执行）。

---

> [!TIP]
> **BMS 解析器与下落音符联动时的通道映射**  
> 下落音符**专属于 `14` 号通道**（规格：[`bms_mapping_spec.md`](bms_mapping_spec.md)）。放置在 `14` 号通道的音符在注入 `lane_drop` 轨道的同时也会登记到 `dropEventSamples` 数组中，使原版的下落镲片演出在自制谱面中得以完整再现。
