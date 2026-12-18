[한국어](../docs/custom_asset_modding_guide.md) · [English](../docs-en/custom_asset_modding_guide.md) · [日本語](../docs-ja/custom_asset_modding_guide.md) · [简体中文](custom_asset_modding_guide.md)

> 本文档为韩语原版的翻译。

# DEFLATE 自制资源注入模组开发与 Hook 手册（DEFLATE Custom Asset Modding）

为在 *DEFLATE*（Unity / Il2Cpp）游戏中对外部媒体资源（`hwa/` 文件夹）——**BGM 音频**、**BGA 视频**、**PNG 封面图**——进行离线覆写并与游戏内完美联动而构建的 **`HwaAssetManager`** 架构与 Hook 点技术文档。

---

## 1. 概述与文件夹结构

### 📁 Custom Asset Directory（`hwa/`）
位于游戏运行根目录，模组启动时由 `CustomSongLibrary` 扫描该目录建立**自制曲目目录**，并按曲目数量向曲目列表注入副本。`HwaAssetManager` 是将其中**当前选中曲目（Active）**的资源暴露给各 Hook 的门面（Facade）。

```
DEFLATE/
├── MelonLoader/
├── Mods/
│   └── DEFLATE custom chart.dll
└── hwa/
    ├── info.txt / music.ogg / video.mp4 / cover.png ...   # （旧方式）直接放在根目录 = 1 首曲目
    ├── 长条合集/                                           # 只有 .wav 的文件夹 = 视为键音库，忽略
    ├── 单曲文件夹/                                         # 无专辑的 1 首曲目
    │   ├── info.txt / chart.bms / music.ogg / video.mp4 / cover.png
    └── 专辑名/                                             # 下面只有曲目文件夹 = 专辑文件夹
        ├── 曲目 A/
        │   └── info.txt, chart.bms, music.ogg, video.mp4, cover.png
        └── 曲目 B/
            └── ...
```

**文件夹判定规则（`CustomSongEntry.TryCreate` / `CustomSongLibrary.Scan`）**

| 文件夹状态 | 判定 |
| :--- | :--- |
| 直接包含 `info.txt`（或其他 `.txt`）、`.bms/.bme/.bml`、`.png`（或含关键词的 `.jpg`/`.jpeg`）、`.mp4/.webm/.mov/.m4v` 中的任意一项 | **曲目文件夹** |
| 仅包含音频文件（如 `.wav` 键音合集等） | 非曲目 → 忽略 |
| 无资源、仅有子文件夹 | **专辑文件夹**（将其子文件夹扫描为曲目） |
| `__MACOSX/`、以 `.` 开头的隐藏文件夹（`.git` 等）、`$RECYCLE.BIN`、`System Volume Information` | 系统/工具文件夹 → 忽略（v1.1.72+） |
| 曲目文件夹内的 `._*`（macOS AppleDouble）与 `.DS_Store` 文件 | 从资源候选中排除 — 防止 `._cover.png` 抢在真正的 `cover.png` 之前被选中导致封面损坏（v1.1.72+） |
| 无法读取（无权限、路径超 260 字符、同步中的云盘文件夹等） | 仅警告并跳过该文件夹 → 其余曲目正常扫描，摘要行显示“`읽지 못해 건너뛴 폴더 N개`”（v1.1.71+） |

**元数据优先级**
- 曲目标题：`info.txt` 中的 `title/제목` → 曲目文件夹名（直接放在根目录时不采用文件夹名，保持默认值）
- 专辑名：`info.txt` 中的 `album/앨범` → 上级专辑文件夹名 → 默认值 `custom albums`
- 曲目列表注入顺序：按 专辑文件夹名 → 曲目文件夹名 升序（游戏 `tracks` 数组为扁平数组，因此专辑**并非分组 UI，而仅通过 `TrackAlbum` 标签 + 注入顺序**体现）

---

## 2. 核心资源管理器架构

资源逻辑划分为三个类：

| 类 | 作用 |
| :--- | :--- |
| `CustomSongLibrary` | 扫描 `hwa/` 文件夹、维护自制曲目目录（`Entries`）、判定当前选中曲目（`Active`） |
| `CustomSongEntry` | 单个曲目文件夹：文件分类（BGM/BGA/封面/info/BMS）、解析 `info.txt` 与 BMS、加载 PNG 封面精灵、异步加载并缓存 BGM `UnityWebRequest`（使用 `SongAssetRules` 纯规则） |
| `HwaAssetManager` | 将 `Active` 曲目资源暴露给 Hook 的门面 + `VideoPlayer` URL 绑定（`ApplyCustomBga`）、UI 封面替换（`ApplyCustomCover*`） |

**曲目文件夹内选文件规则（`CustomSongEntry.ScanFiles`）**
- BGM：`.ogg` › 文件名含 `music`/`bgm`/`song`/`track`/`audio` › 体积较大文件（支持扩展名 `.ogg`/`.wav`/`.mp3`）
- BGA：支持 `.mp4`/`.webm`/`.mov`/`.m4v`（`BgaRank`：文件名含 `pv`/`bga`/`video`/`movie`/`영상` 优先）
- 封面：文件名含 `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓` 的 `.png`/`.jpg` 优先，若无则取首个 `.png`
- 谱面：支持 `.bms`/`.bme`/`.bml`。最优先使用 `info.txt` 指定的 `chart_easy`/`chart_normal`/`chart_hard`，若无则自动匹配文件名难度关键词（`easy`/`normal`/`hard` 等 — `ez`/`nm`/`hd` 缩写适用单词/分隔符边界检查），未指定难度回退到默认 BMS
- 元数据：`info.txt` 优先，若无则取首个 `.txt`（忽略 `#`、`//` 注释行）

### 🖼️ PNG Cover Sprite Caching & Filtering
- 通过 `ImageConversion.LoadImage` 将 PNG/JPG 字节数据读入 `Texture2D`（RGBA32，禁用 Mipmap）。
- 由于是 UI 专用精灵，关闭 Mipmap（`false`）并使用 `SpriteMeshType.FullRect` 以减少内存占用（+33%）和轮廓网格计算开销，同时应用 `FilterMode.Bilinear` 与 `TextureWrapMode.Clamp`。为 `Texture2D` 与 `CoverSprite` 赋予 `HideFlags.DontUnloadUnusedAsset`，防止切场景时被未用资源清理释放。超过 2048×2048 的图片会在日志中发出警告。
- 进行相同精灵赋值检查以抑制重复分配与画面闪烁。

### 🎬 VideoPlayer Addressables Override Pattern
- 基于 Unity Addressables 的 `VideoPlayer` 默认配置为 `VideoSource.VideoClip`。
- 注入外部 MP4 时务必先切换至 `VideoSource.Url`，设置 `url` 并调用 `Prepare() → Play()`。

```csharp
player.source = VideoSource.Url;
player.url = bgaUrl;
player.Prepare();
player.Play();
```

### 🎵 BGM AudioSource Streaming Playback
- 使用 `UnityWebRequestMultimedia.GetAudioClip` 异步获取 OGG/WAV/MP3。对已加载的 `BgmClip` 应用 `HideFlags.DontUnloadUnusedAsset`，并将 `_bgmRequest` 生命周期与剪辑一同管理（在 `ResetLoadedAssets` 或新请求覆盖时释放），防止流式缓冲区提前释放。
- 注入后立即调用 `audioCom.Stop()` → `audioCom.clip = customClip` → `audioCom.Play()` 覆写原版音频。局内等待时捕获请求发起时的曲目条目（`requestedEntry`），仅在完成时当前局内上下文与活跃曲目仍一致才更新 `koreo.SourceClip`。
- `RhythmGameController.UpdateSongDurationScrollbar` 进度条会自动与音频时长联动。

---

## 3. 按场景/组件划分的 Hook 点分析

### 1) 选曲场景（Song Select & Main Track List）
- **目标类**：`MainTrackList`、`MainTrackListBlock`
- **注入机制**：
  - 在 `MainTrackList.Start` 时遍历源数据数组 `__instance.tracks`（`Il2CppReferenceArray<MainTrackListBlock>`）。
  - 直接将目标曲目数据对象的 `MainTrackListBlock.TrackCover` 设为自制 PNG 精灵。
  - 由此**无论光标位置如何，目标曲目卡片和主详情封面（`UI_Cover`）都能精准应用封面**，列表中的其他原曲卡片则保持各自的封面。

### 2) 加载场景（Loading Scene）
- **目标类**：`LoadingGamePlay`
- **注入机制**：
  - 在 `LoadingGamePlay.Start`、`InitializeAndPlayAnimations`、`HandleEmptyFields` 三个 `Postfix` 中均执行相同注入（`ApplyLoadingUiMetadata`），防止后续被还原回原版值。
  - 注入目标：`gameData`（标题/曲师/BGA 作者/专辑/难度/封面）与加载 UI（`NowTrackTitle`、`NowTrackAurthor`、`NowTrackPVAuthor`、`NowTracLabel`、`NowTrackScore`（谱师显示）、`NowTrackDifficulty`、星数、`NowTrackCover`、`NowTrackCover_bg`）。
  - 同时在 `LoadingGamePlay.Start` 启动自制 BGM 预加载。

### 3) 局内场景（In-Game HUD & Controller）
- **目标类**：`RhythmGameController`、`CoverArtController`（`HUDControl` 仅在 `RefreshSongMetaUI` 记录日志而不修改值）
- **注入机制**：
  - 在 `RhythmGameController.Start` Postfix 中先行分配预加载的自制 BGM 剪辑、自制 BGA 以及 `coverArtController` 子 `Image` 的封面。
  - 在 `CoverArtController.Initialize` Postfix 中再次替换封面图像层级（`ApplyCustomCoverToHierarchy`）。
  - 在 `RhythmGameController.TriggerAudioStartIfReady` 时保证分配自制 BGM 剪辑（若仍在加载则先静音，加载完后播放）。
  - 在 `RhythmGameController.LoadVideo` 与 `PlayVideoWithOffset` 时联动 BGA 视频 URL。

### 4) 结算界面（Result Scene）& 全局 BGA 拦截器
- **目标类**：`Panel_Result`、`SimpleRandomVideo`、`VideoPlayer`
- **注入机制**：
  - 在 `Panel_Result.GetPreviewClip` Prefix 中覆写结算界面的波形/播放试听控件，使其直接接收自制 BGM `AudioClip`。
  - 在 `Panel_Result.Awake` Postfix 中重新同步 `GameData` 元数据（`Title`、`Author`、`Cover`、难度星数），扫描子渲染器层级（`ApplyCustomCoverToHierarchy`）并绑定内部 `VideoPlayer` URL（无 BGA 的曲目仅执行静音）。
  - 在 `Panel_Result.ApplyText` Postfix 中于显示分数时向 `VideoPlayer` 重新绑定自制 BGA，防止背景视频变回原版（无 BGA 曲目跳过全场景 `FindObjectsOfType` 扫描，仅静音子 `VideoPlayer`）。
  - 在 `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` 与全局 `VideoPlayer.Play` / `Prepare` Prefix 中，当自制曲目处于激活状态时一致强制应用外部 MP4 URL。

---

## 4. 模组制作故障排除指南

| 症状 | 原因 | 解决方法 |
| :--- | :--- | :--- |
| **BGA 视频不显示/黑屏** | `VideoPlayer.source` 仍为 `VideoClip` 时仅设置了 `url` | 先设置 `player.source = VideoSource.Url;` 后再调用 `Prepare()` → `Play()` |
| **PNG 图片锯齿/毛边** | `Texture2D` 默认加载过滤模式为 `FilterMode.Point` | 应用 `tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;` |
| **局内/加载场景封面被还原** | 游戏内部异步逻辑后续重新赋值了原版 `GameData` 封面 | 加载场景在 `Start` / `InitializeAndPlayAnimations` / `HandleEmptyFields` Postfix 重应用，局内在 `RhythmGameController.Start` / `CoverArtController.Initialize` Postfix 重应用 |
| **曲目列表全员封面被替换** | 对 `SetSelected` 或全局 `TrackCover` Getter 无差别挂钩 | 改为对 `MainTrackList.tracks` 中目标数据对象的 `MainTrackListBlock.TrackCover` 精准注入 |
| **HUD 刷新时图片闪烁/掉帧** | 在 `RefreshSongMetaUI` 等每帧循环中重复赋值精灵 | 增加防重复设置检查 `if (targetImage.sprite == sprite) return;` |
| **部分音符游戏中不出现** | 把音符放在了 DEFLATE 没有对应轨道的通道（`15`·`17`·`18`·`19` 等） | 在日志 `[BMS 경고] … 레인이 없는 채널의 노트 N개를 버림` 确认通道后移至 `16·11·12·13·14` |
| **从头或中途起同步偏移** | 缺少 `#BPM`、未定义的 `#BPMxx` 编号、无法读取的 `#xxx02`、BGM 未放在 0 秒处 | 日志中的 `[BMS 경고]` 会逐行指出缺失项（v1.1.78+）。游戏总是从 0 秒起播 BGM，故 BGM 应放在 `#000` 小节最开头 |
| **忽略 `info.txt` / `config.txt` 首行键** | 记事本等在文件开头写入了 UTF-8 BOM（`\uFEFF`） | 解析器通过 `TrimStart('\uFEFF')` 自动剥离 BOM 以正常识别 |
