[한국어](CUSTOM_CHART_FOUNDATION.md) · [English](CUSTOM_CHART_FOUNDATION.en.md) · [日本語](CUSTOM_CHART_FOUNDATION.ja.md) · [简体中文](CUSTOM_CHART_FOUNDATION.zh-CN.md)

> 本文档为韩语原版的翻译。

# DEFLATE Custom Chart Foundation Guide
> **DEFLATE 游戏（dizzylab）MelonLoader Il2Cpp 自制谱面开发与内部架构基础文档**  
> **作者：** Hwa-young-wang | **基准构建：** DEFLATE 1.2（Steam Build `26402105`，v1.3.1 现行）

---

## 1. 概述（Overview）

本文档分析了基于 Unity 与 SonicBloom Koreography 引擎制作的节奏游戏 **DEFLATE**（`dizzylab.castor`）的内部数据结构与运行时管线，并提供利用 **MelonLoader (Il2Cpp)** 和 **Harmony Patching** 拦截与注入自制谱面（Custom Chart）、音频（BGM）及 BGA（Video）的基础指南。

模组的核心目标如下三项：
1. **曲目与谱面元数据探测/日志化：** 扫描游戏内登记的全部曲目目录与谱面 Key
2. **运行时音视频资源拦截：** 监控 Addressable 资源加载过程并获取自制资源替换点
3. **Koreography 与轨道（Lane）事件控制：** 解析运行时谱面数据并控制音符生成逻辑

---

## 2. 内部数据架构与管线

### 2.1 曲目元数据结构（`MainTrackList` & `MainTrackListBlock`）
DEFLATE 在 `MainTrackList` 组件内管理全部曲目数据数组（`MainTrackListBlock[] tracks`，Il2Cpp 侧类型为 `Il2CppReferenceArray<MainTrackListBlock>`）。一首曲目 = 一个 `MainTrackListBlock` 组件。

| 字段 / 属性 | 类型 | 说明 |
| :--- | :--- | :--- |
| `uniqueID` | `string` / `int` | 曲目的唯一标识符 ID |
| `TrackTitle` | `string` | 曲目标题 |
| `TrackAuthor` | `string` | 曲目艺术家 / 作曲家 |
| `TrackAlbum` | `string` | 专辑名 |
| `DiscID` | `string` | 光盘编号（按 Il2Cpp 转储为 `string`） |
| `TrackCover` | `Sprite` | 曲目封面 / 夹克图片精灵（`sprite.name`、`texture`） |
| `audioClip_Key` | `string` | BGM 音频资源键（Addressables Key） |
| `videoClip_Key` | `string` | BGA 视频资源键（Addressables Key） |
| `EZ_TrackKore_Key` | `string` | Easy 难度 Koreography 谱面键 |
| `NM_TrackKore_Key` | `string` | Normal 难度 Koreography 谱面键 |
| `HD_TrackKore_Key` | `string` | Hard 难度 Koreography 谱面键 |
| `EZ_Star` / `NM_Star` / `HD_Star` | `int` | 各难度标定星级（显示星数） |

---

### 2.2 场景切换管线（Scene Transition Pipeline）

```mermaid
graph TD
    A["选曲场景<br/>(MainTrackList / TrackListBlockCtrl)"] -->|GoToTrack / SelectDifficulty| B["难度与曲目选定<br/>(DiffCtrl)"]
    B -->|GotoSceneData 确认| C["进入加载场景<br/>(LoadingGamePlay / LoadingManager)"]
    C -->|准备 GameData| D["局内游玩场景<br/>(RhythmGameController)"]
    D -->|InitializeKoreographyTracks| E["Koreography 事件解析<br/>(Koreography / LaneController)"]
```

1. **选曲场景（`MainTrackList`）**：
   - `GoToTrack(index)`：用户移动光标时切换曲目选择
   - `TrackListBlockCtrl.SetSelected(true)` / `OnPointerClick`：选中曲目 UI 块
   - `DiffCtrl.SelectNextDifficulty()`：切换难度（EZ/NM/HD）
   - `GotoSceneData()`：最终确认游玩曲目
2. **加载场景（`LoadingGamePlay` / `LoadingManager`）**：
   - `LoadingGamePlay.Start()`：接收已确认的 `gameData`（`NowTrackID`、`NowTrackTitle`、`targetKorePath`、`audioClip_Key`、`pv_Key`）并准备场景与资源
3. **局内场景（`RhythmGameController`）**：
   - `Start()`：初始化游戏控制器
   - `InitializeKoreographyTracks()`：接收 Koreography 对象并解析轨道/事件
   - `TriggerAudioStartIfReady()`：开始播放 BGM 音频
   - `LoadVideo()` / `PlayVideoWithOffset()`：加载 BGA 视频并同步延迟偏移播放

---

### 2.3 Koreography 谱面数据结构（SonicBloom Koreography）

DEFLATE 使用 Unity 专用节奏游戏中间件 **SonicBloom Koreography**。

- **`Koreography`**：谱面顶层类
  - `SampleRate`：音频采样率（如 `44100` Hz）
  - `Tracks`：`List<KoreographyTrack>`（每条轨道负责一条游玩轨或特定事件通道）——**已加载的原版谱面数据**，运行时无论怎样清空或替换 `LaneController.laneEvents`，这里都会保持原样（实测确认）。
    - 例外：本模组在**没有 BMS 的自制曲目**时，会在 `InitializeKoreographyTracks` Postfix 中直接清空除 `hihat_3` 外其余轨道的 `mEventList`（[drop_note_analysis.zh-CN.md](drop_note_analysis.zh-CN.md) 第 4 节）。有 BMS 的曲目不会触碰原版轨道。
  - ⚠️ 注意：很容易误以为“既然 `laneEvents` 才是真正的音符数据，只改那个属性就行”。真正的关键不是属性，而是**时机** — 详见 4.5.1。
- **`KoreographyTrack`**：
  - `EventID`：轨道标识符
  - `mEventList`：`List<KoreographyEvent>`
- **`KoreographyEvent`**：
  - `StartSample`：音符起始音频采样时间戳（`int`）
  - `EndSample`：音符结束音频采样时间戳（处理长条/Hold 时使用）
  - 拥有无参 public 构造函数（`new KoreographyEvent()`），可在运行时直接创建。`StartSample`/`EndSample` 均可 `set`。

> ✅ **实测确认的轨道构成（以曲目 `074_ez` 为基准，共 10 轨）**
>
> | EventID | 负责轨道（`RhythmGameController` 字段） | 音符数（示例） |
> | :--- | :--- | :--- |
> | `hihat_1` ~ `hihat_4` | `lane_hihat_1` ~ `lane_hihat_4` | 86 / 102 / 94 / 76 |
> | `kick_left` / `kick_right` | `lane_kick_left` / `lane_kick_right` | 83 / 84 |
> | `snare_left` / `snare_right` | `lane_snare_left` / `lane_snare_right` | 41 / 50 |
> | `drop` | `lane_drop` | 6 |
> | `beat` | `linebar`（`LineBarController`，与 `LaneController` 不同类型） | 524 |
>
> `EventID` 字符串必须与上述 9 个（±`beat`）精确一致，游戏才会在对应轨道生成音符。`beat` 由 `LineBarController` 处理，因此不会被基于 `LaneController` 的 Hook 捕获。

---

## 3. 核心时间计算与谱面解析公式

### 3.1 Sample - 时间（秒）换算公式
Koreography 的时间戳以 **Audio Sample** 为单位存储。

$$\text{Time (seconds)} = \frac{\text{StartSample}}{\text{SampleRate}}$$

$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

---

### 3.2 BMS / 基于 Tick 的时间公式联动
将 BMS 或标准 MIDI/Tick 自制谱面转换为 Koreography 事件时使用的基本时间计算公式：

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times \text{resolution}}$$

其中 `240` 代表 4/4 拍一小节（4 拍 × 60 秒），因此 **resolution 为“每小节 tick 数”**。本模组的 `BmsParser` 使用 `TicksPerMeasure = 3840`（1 拍 = 960 tick）：

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times 3840}$$

*（若将“每拍 tick 数”（如 960）填入 resolution，结果会偏差 4 倍。若按每拍计算需写为 `tick × 60 / (bpm × 960)`）*

存在 BPM 变化的曲目将在前一 BPM 事件的累计时间上续接上述公式（`BmsParser.CalculateTimeAtTick`）：

$$\text{Time} = \text{prevTime} + \frac{(\text{tick} - \text{prevTick}) \times 240}{\text{bpm} \times 3840}$$

音频采样联动转换公式：
$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

*（解析阶段 `BmsParser` 先按默认 `SampleRate = 44100` 预计算 `SamplePosition`，而在局内注入阶段（`InGameRhythmHooks.TimelineSampleRate` / `ResolveSamplePosition`）会最优先使用实际正在播放的自制 BGM 剪辑的 `clip.frequency` 进行动态重算；若剪辑尚未就绪，则按 `playingKoreo.SampleRate` → 谱面默认采样率依次回退。）*

---

## 4. 模组架构与 Hook 点（Hooking Points）

本仓库模组（`DEFLATE_custom_chart`）模块化为以下 Hook 类：

### 4.1 `SongListHooks.cs`（曲目列表与面板监控）
- `MainTrackList.Start`（Postfix，`Priority.Last`）：重新开启曲目列表试听上下文（`IsInSongSelectContext`），在 `LogLevel >= 1` 时日志输出已注入的自制曲目摘要及总曲数（含自动 `SmokeTest=1` 入口）。
- `MainTrackList.GoToTrack` / `TrackListBlockCtrl.OnPointerClick`：曲目浏览光标/点击日志。
- `TrackListBlockCtrl.SetSelected`（Postfix）：根据选中块的 ID（及 UI 标题回退）O(1) 更新活跃自制曲目（`Active`），若为自制曲目则替换列表 UI 封面并启动 BGM 异步流式预加载（Preload）。
- `MainTrackList.GotoSceneData`（Prefix）：确认游玩时若为自制曲目，通过 `ApplyMetaToGameData` 提前向 `gameData` 注入标题/曲师/谱师（`NowTrackScore`）/BGA 作者/专辑/难度/封面等自制值。
- `DiffCtrl.UpdateStarDisplay` / `SelectNextDifficulty` / `SelectPreviousDifficulty`（Postfix）：通过耐受性反射将自制曲目的难度星数（`info.txt` 中的 easy/normal/hard）反映到 UI 与 `gameData.NowTrackLevel`。

### 4.2 `SongInjectorHooks.cs`（自制曲目副本注入）
- `MainTrackList.Start`（Postfix，`Priority.High`）：复制 `WindShifter` 曲目（若无则自动回退到首个有效原曲块），按 `hwa/` 中的自制曲目数量创建 `MainTrackListBlock` 副本并扩展 `tracks` 数组。每个副本通过 `RegenerateID()` 获取新 ID（失效时自动分配 `CUSTOM_<Guid>` 唯一备用 ID），并填入元数据/封面/难度星级。副本 GameObject 名称带有 `_Custom_`，若 `tracks` 中已存在同一曲目的副本则复用而不新建（原曲即使标题+专辑相同也不参与复用）。

### 4.3 `LoadingSceneHooks.cs`（加载与场景切换）
- `LoadingGamePlay.Start`（Postfix）：关闭曲目列表试听上下文，若为自制曲目则注入加载 UI 元数据 + 启动 BGM 预加载。
- `LoadingGamePlay.InitializeAndPlayAnimations` / `HandleEmptyFields`（Postfix）：为防止加载 UI 退回原版值，通过耐受性反射（含 `NowTrackAurthor`/`NowTracLabel` 拼写错误字段回退）再次应用自制元数据（标题/曲师/谱师/专辑/难度/封面）。
- `LoadingManager.LoadScene`（Prefix）：记录切换目标场景名。

### 4.4 `AssetManagerHooks.cs`（资源管理器拦截器）
- `TrackAssetManager.LoadAudioClip`（Prefix）：曲目列表试听中请求自制曲目的音频 Key 时跳过原版加载，并将自制 BGM 传给 `onSuccess`。加载失败时调用 `onFail`。
- `TrackAssetManager.LoadVideoURL`（Prefix）：仅将活跃自制曲目的宿主视频 Key 请求替换为自制 BGA URL。（`LoadVideoClip` Hook 无效，已于 2026-11-23 删除）
- `Bank_PV_Ctrl.PlayPVVideo` / `LoadVideoAndAudio`、`SimpleRandomVideo.LoadVideoSmart` / `LoadVideo`（Prefix）：若为自制曲目则替换为自制 BGA。
- `VideoPlayer.Play` / `Prepare`（Prefix，全局）：自制曲目激活期间强制将所有 VideoPlayer 的源设为自制 BGA URL。
- `MainTrackList.Start`（Postfix，`Priority.Normal`）：将副本块的 `TrackCover` 替换为各自的自制 PNG。
- `Panel_Result.GetPreviewClip` / `Awake` / `ApplyText`：将结算界面试听 BGM、封面、BGA 替换为自制资源。

### 4.5 `InGameRhythmHooks.cs`（局内节奏游戏控制）
- `RhythmGameController.Start`（Postfix）：记录局内进入日志、刷新活跃自制曲目、配置 `AutoPlay` 时强制自动模式、预分配自制 BGM/BGA/封面。
- `RhythmGameController.InitializeKoreographyTracks`（Postfix）：记录轨道数/总音符数。若为自制曲目则通过 `PopulateCustomDropEvents` 清空 `dropEventSamples` 并重新填入 BMS 14 号通道下落音符（无 BMS 的曲目会清空 `hihat_3` 外的原版轨道事件）。
- `RhythmGameController.LoadDropEventTimesFromKore`（Postfix）：在循环重置/重载路径通过 `PopulateCustomDropEvents` 拦截并重注，防止恢复宿主下落音符。
  > ⚠️ **实测确认：** 在该方法的 **Prefix 时点 `__instance.playingKoreo` 仍为 `null`**。由于 `playingKoreo` 是在 `InitializeKoreographyTracks` 方法内部赋值的，在 Prefix 中读取 `playingKoreo` 或提前操作轨道的尝试都会静默失败（不抛异常直接命中 null 检查返回）。若需改动音符数据，必须盯准 4.5.1 的 `LoadKoreographyEvents`。
- `RhythmGameController.LoadKoreographyEvents`（Postfix）：将轨道音符替换为 BMS 音符（4.5.1）。
- `RhythmGameController.ReplaceLaneEventsFromTrack` / `ReplaceLaneEventsFromTrackAtSample`（Postfix）：重开或切换模式等重新加载轨道事件时再次注入自制 BMS 音符，防止退回原谱。
- `RhythmGameController.LoadLineBarEvents` / `ReplaceLineBarEventsFromTrack` / `ReplaceLineBarEventsFromTrackAtSample`（Postfix）：将线条替换为 BMS 小节线/拍线。
- `RhythmGameController.TriggerAudioStartIfReady`（Prefix）：播放 BGM 前夕分配自制 BGM 剪辑（仍在加载时先静音，加载完后播放）。
- `RhythmGameController.LoadVideo`（Prefix） / `PlayVideoWithOffset`（Prefix） / `OnVideoStarted`（Postfix）：将 BGA 视频 URL 替换为自制 BGA 并记录播放日志。
- `CoverArtController.Initialize`（Postfix）：将局内封面图像层级替换为自制 PNG。
- `RhythmGameController.ChangeDrumMode` / `ChangeDrumModeScore` / `UpdateSongDurationScrollbar`：记录鼓模式切换与播放进度（每 10 秒）。

#### 4.5.1 `RhythmGameController.LoadKoreographyEvents` — ✅ 实战验证的音符注入“时机”

> ❗ **订正：** 最初总结为“既然 `LaneController.laneEvents` 是实际游玩的音符列表，那该属性本身就是操作点”，但这只对了一半。`laneEvents` 是在游戏各处（`Update`、`CheckSpawnNext`、`pendingEventIdx` 推进等）持续读写的**活运行时状态**，不是随便什么时候改都行。真正的核心在于**“何时修改”**——必须精准抓住 `koreo.Tracks[].mEventList`（原版，始终有效）被**搬运到 `laneEvents`**（运行时副本）的**那一瞬间**，而这一瞬间正是下面的 `LoadKoreographyEvents`。本次验证的正是找到了**调用时机**而非单纯的属性名。

在 `InitializeKoreographyTracks` 内部设置完 `playingKoreo` 后，紧接着会**为每条轨道（EventID）各调用一次**私有方法 `LoadKoreographyEvents(string trackID, LaneController lane)`，把 `koreo.Tracks[].mEventList` 的内容实际填入各自的 `LaneController.laneEvents`。该方法的 **Postfix 触发的那一刻**，就是整个游戏中**“谱面数据 → 实际游玩音符列表”切换的唯一时机**，以下已通过实测确认：

- 在 Postfix 中清空 `lane.laneEvents`（`Clear()`），该轨道就会在无音符状态下正常游玩（无崩溃/无异常，BGM、BGA、判定逻辑全部正常运转）。
- `koreo.Tracks[].mEventList`（原版）此时始终完好，可参考其中的原版数据挑选所需音符重新填入 `lane.laneEvents`。
- `laneEvents` 的实际类型为 `Il2CppSystem.Collections.Generic.List<KoreographyEvent>`（Il2CppInterop 会将 mscorlib 类型生成为 `Il2CppSystem.*`。旧反编译转储剥掉了命名空间只打印 `List<KoreographyEvent>`，看起来像 `System.Collections.Generic.List`）。`Clear()` / `Add()` 可直接使用，整表替换时必须传入 `new Il2CppSystem.Collections.Generic.List<KoreographyEvent>()`（参考线条替换代码）。
- `beat`（线条）轨道由 `LineBarController` 而非 `LaneController` 处理，因此不会被此 Hook 捕获。线条需在 `LoadLineBarEvents` Hook 中另行替换。

当前模组的 BMS 注入部分（`BuildBmsLaneEvents` 摘要）：

```csharp
// DEFLATE custom chart/Hooks/InGameRhythmHooks.cs — BuildBmsLaneEvents 中的 BMS 分支
var bmsChart = GetActiveChartForGame(instance);
if (bmsChart != null && bmsChart.Notes.Count > 0)
{
    // trackID("hihat_2") 或 laneType 枚举 '名称' ➔ 游戏轨道 ID("hihat_2")。音符在解析时按通道(列)+键音(踩镲/底鼓·军鼓)精确分配至单一轨道
    // 从游戏 1.2 起 LaneType 为 LaneController.LaneType(嵌套类型)，故不直接引用类型，仅用反射读取值。
    string targetLane = BmsLaneMapper.ResolveLaneId(trackID, ReadLaneTypeValue(lane));
    if (targetLane != null)
    {
        // O(1) 查询解析时预建索引的按轨道音符
        var laneNotes = bmsChart.GetNotesForLane(targetLane);
        int targetSampleRate = TimelineSampleRate(koreo, bmsChart); // 正在播放的自制音乐剪辑采样率 (游戏时钟 = audioCom.timeSamples)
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

#### 4.5.2 长条（Hold Note / Long Note）运行时生成原理与验证 — ✅ 实战验证完成

在基于 Koreography 引擎的 DEFLATE 中，区分普通单键（短音符）与长条（Hold Note）的核心属性是 `KoreographyEvent` 的 **`StartSample` 与 `EndSample` 音频采样差值（`Duration = EndSample - StartSample`）**。

- **单键（Short Note）：** `EndSample == StartSample` 或持续时间偏移极小。
- **长条（Hold Note）：** `EndSample - StartSample >= TargetDurationInSamples`
  - 当音频采样率为 `SampleRate = 44,100Hz` 时，要生成**持续 1.5 秒的长条**，需指定 `longNoteDuration = (int)(koreo.SampleRate * 1.5f)` = `66,150` 个采样。
  - 即按 `new KoreographyEvent { StartSample = start, EndSample = start + longNoteDuration }` 形式创建并加入 `lane.laneEvents`，运行时 `LaneController` 与 `NoteObject` 就会自动识别并执行长条渲染（Hold Visual Ribbon）及长按判定逻辑。

下方为本次验证所用代码，现作为**无 BMS 文件的自制曲目**备用路径保留在 `InGameRhythmHooks.cs` 中（从全曲 `StartSample > 0` 的最早音符位置 `globalFirstStart` 起每隔 5 秒生成 10 个）：

```csharp
// 实战验证完成：向特定轨道(hihat_3)运行时注入 10 连发 1.5 秒长条（无 BMS 曲目的备用路径）
bool isTargetLane = string.Equals(trackID, "hihat_3", StringComparison.OrdinalIgnoreCase)
    || string.Equals(ReadLaneTypeValue(lane)?.ToString(), "HiHat_3", StringComparison.OrdinalIgnoreCase);

lane.laneEvents?.Clear();

if (isTargetLane && globalFirstStart != int.MaxValue)
{
    int longNoteDuration = (int)(koreo.SampleRate * 1.5f); // 1.5 秒长度长条
    int intervalSamples = koreo.SampleRate * 5;             // 5 秒间隔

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
- `RhythmGameController.RecalculateAllNoteCount`（Postfix）：追踪总音符数重算时点。
- `GameData.SaveGameData` / `SaveGamePlayDataToFile` / `UpdateGamePlayData` / `SaveLocalOnlyData` / `SaveCharBlockStates` / `QueueDeferredSave` / `FlushDeferredSaveIfNeeded` & `GameDataCloudSync.ScheduleAutoUpload` / `HandleGameDataSaved` / `UploadLatestSave` / `KeepLocalSave`（Prefix）：当 `BlockSave=1` 或自制曲目处于激活状态（`ShouldBlockSave`）时拦截存档与云上传（`BlockSave=0` 时的原版曲目保存与同步正常执行）。
- `NoteObject.Initialize`（Postfix）：`NoteSpeedChaos=1` 时提前或推迟 `moveStartSample` 以改变单音符/单轨下落速度（判定时刻 `moveEndSample` 不变）。
- `NoteObject.UpdateNotePosition`（Postfix）：`NoteSway=1` 时为音符 X 坐标叠加正弦波摇摆（`_cachedFrame` 内含 `Time.timeScale <= 0f` 暂停守卫、`transform` 局部缓存）。

> 虽然也存在 `LaneController.AddEventToLane(KoreographyEvent evt)`，但其签名为**逐个接收单个音符**，插入多个音符需要循环调用。用于一次性替换整张谱面时，4.5.1 的 `LoadKoreographyEvents` 更为合适（已验证）。`AddEventToLane` 仅在想实时临时追加单个音符时考虑。

### 4.7 `HUDHooks.cs` / `KeyIndicatorHooks.cs`
- `HUDControl.RefreshSongMetaUI`（Postfix）：仅在局内 HUD 封面/标题变化时输出日志（不修改值）。
- `Key_indicator.Start`（Prefix）：关闭开曲按键提示 UI 并阻止原版 `Start`（全曲生效，无配置项）。

---

## 5. 自制谱面 & 资源注入分步指南（Custom Injection Workflow）

向 DEFLATE 注入全新自制曲目与谱面的分步指南。

```mermaid
flowchart LR
    Step1["1. 准备资源与谱面<br/>(Audio .wav / Chart .json or Koreo)"] --> Step2["2. AssetManager / Key Hooking<br/>(拦截资源加载请求)"]
    Step2 --> Step3["3. TrackData / GameData Modifying<br/>(篡改曲目标题, Koreo Key)"]
    Step3 --> Step4["4. LaneController / Koreo Injection<br/>(注入运行时事件)"]
```

### 5.1 选曲轨道运行时复制与生成（Track Instantiation & Expansion）
DEFLATE 的曲目元数据组件为 `MainTrackListBlock`，由 `MainTrackList` 内的 `tracks`（`Il2CppReferenceArray<MainTrackListBlock>`）数组控制。

**复制手法（Instantiate & Array Injection）：**
1. 通过 `UnityEngine.Object.Instantiate` 运行时复制现有的 `MainTrackListBlock.gameObject`
2. 将复制出的 `MainTrackListBlock` 属性（`uniqueID`、`TrackTitle`、`TrackAuthor`、`audioClip_Key`、`EZ_TrackKore_Key` 等）修改为自制值
3. 将 `MainTrackList.tracks` 引用数组扩展为 `Il2CppReferenceArray<MainTrackListBlock>(oldLen + 1)` 以加入运行时曲目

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
        clonedBlock.TrackTitle = "[CUSTOM] 复制的自制曲目";
        clonedBlock.TrackAuthor = "Hwa-young-wang";

        // 扩展注入 tracks 数组 N -> N+1
        var oldTracks = __instance.tracks;
        var newTracks = new Il2CppReferenceArray<MainTrackListBlock>(oldTracks.Length + 1);
        for (int i = 0; i < oldTracks.Length; i++) newTracks[i] = oldTracks[i];
        newTracks[oldTracks.Length] = clonedBlock;
        __instance.tracks = newTracks;
    }
}
```

> 上述代码仅为阐明原理的最小示例。实际实现（`SongInjectorHooks`）有以下不同：
> - 在 **Postfix（`Priority.High`）**中运行，复制母本为标题/ID 含 `WindShifter` 的曲目（若无则回退到首个有效原曲块）。
> - 按从 `hwa/` 扫描到的自制曲目**数量**创建副本，并置于与原曲相同的父节点（`sourceBlock.transform.parent`）下。
> - 不硬编码 ID，而是通过 `RegenerateID()` 获取新 ID；若因补丁等原因 `RegenerateID()` 未生效，则自动赋予 `CUSTOM_<Guid>` 备用唯一 ID。谱面/音频/视频 Key 沿用原曲值。

### 第 1 步：准备自制资源
- **音频：** OGG / WAV / MP3 文件
- **谱面：** BMS 文件（`.bms`/`.bme`/`.bml`）——通道/键音规格见 [bms_mapping_spec.zh-CN.md](bms_mapping_spec.zh-CN.md)。`BmsParser` 将音符从 Tick ➔ 秒 ➔ 采样位置换算，局内 Hook 再构建为 `KoreographyEvent` 填入。

### 第 2 步：替换音频
- 曲目列表试听：在 `TrackAssetManager.LoadAudioClip` Prefix 中请求自制曲目音频 Key 时跳过原版加载，将自制 BGM `AudioClip` 传给回调。
- 局内：在 `RhythmGameController.Start` / `TriggerAudioStartIfReady` 中将 `audioCom.clip` 替换为自制 BGM。

### 第 3 步：修改曲目元数据
在 `MainTrackList.Start` Postfix 中创建的**副本块**上，按 `info.txt` 修改 `TrackTitle`、`TrackAuthor`、`TrackAlbum`、`TrackCover`、难度星数等，并在确认游玩（`GotoSceneData`）与加载场景中将相同值写入 `gameData`。

### 第 4 步：运行时注入音符事件（已验证）
在 `RhythmGameController.LoadKoreographyEvents(trackID, lane)` Hook（Postfix）中，通过 `new KoreographyEvent { StartSample = ..., EndSample = ... }` 生成符合 `trackID` 的自制 `KoreographyEvent` 列表填入 `lane.laneEvents`。（参见 4.5.1 — 在 `InitializeKoreographyTracks` Prefix 中 `playingKoreo` 仍为 null，故该方式无效。）

---

## 5.5 ⚠️ IL2CPP 模组开发易踩的坑（实战踩坑实录）

这款游戏（Il2CppInterop + MelonLoader）的模组开发比普通 C# 逆向更容易让人迷糊。以下是本次工作中实实在在消耗了大量时间的陷阱：

1. **反编译头文件里没有函数体。** `Decompiled/` 文件夹中的 `.cs` 文件**只有字段/属性/方法签名**，看不到实际逻辑（原生 IL2CPP 代码）。靠读代码无法知道“这个方法究竟干了什么”，**必须亲自打日志实测执行顺序与状态**才能确认。这次 `playingKoreo` 在 `InitializeKoreographyTracks` Prefix 阶段为 null 一事，靠读代码绝无可能看出来，全靠打日志才发现。

2. **长得相似的列表多达 3 个，且处于完全不同的层级。** 极易混淆：
   - `KoreographyTrack.mEventList` —— 谱面**原始数据**。只要不手动改它就始终保持原样。
   - `LaneController.laneEvents` —— 从原始数据复制出来的**运行时音符队列**。在 `LoadKoreographyEvents` 时点填充，随游戏推进按 `pendingEventIdx` 消耗。
   - `RhythmGameController.activeNotes` —— 连音符数据都不是，而是**实际生成在屏幕上的音符对象（GameObject）**列表。只是视觉对象而非谱面数据。
   
   三者都可以叫“音符列表”，只看名字随便改一个根本达不到预期效果。

3. **在 Prefix 为 null 未必是 Bug，很可能是正常现象。** 像 `InitializeKoreographyTracks` 这样，被 Hook 方法本身就是“给该变量赋值的当事人”时，Prefix 阶段还没赋值再正常不过。常见失误是写了 null 检查然后**静默 return**，结果对着“为什么不打日志？”苦恼半天 — 前期务必在所有分支都打上日志，先看清“卡在了哪里”最快。

4. **构建成功不代表游戏里真生效了。** 把文件拷进 MelonLoader `Mods` 文件夹并不算完。游戏还开着就不会读取新 dll，日志文件也会堆叠多个（`Logs/时间戳.log`、`Latest.log`），很容易看错旧日志。养成**用 `Get-FileHash` 比对部署的 dll 与构建产物的 SHA256**，再核对 MelonLoader 日志中的 `SHA256 Hash:` 行的习惯，能大幅缩短排查时间。

5. **Hook 挂错一个不会报错，只会静默什么都不发生。** 不论 Harmony 补丁失败还是条件语句静默 return，游戏都能照常运转。不能“没崩溃就算了”，必须确认**预期的日志行确实打印出来**才算真正验证通过。

---

## 6. 结论与后续模组方向

本基础文档基于 DEFLATE 模组当前架构（基准游戏 1.2）编写。
- **下一步：** 以稳定的运行时内存注入（Memory Injection）方式替代直接替换 Addressables 资源包本身，即可在不破坏游戏文件的前提下构建完整的离线自制谱面游玩环境。
