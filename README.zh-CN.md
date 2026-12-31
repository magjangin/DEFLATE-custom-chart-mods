[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# DEFLATE Custom Chart & Song Injector Mod

这是一个面向节奏游戏 DEFLATE（`dizzylab.castor`，Unity / Il2Cpp）的、基于 **MelonLoader + Harmony** 的模组。它会复制一首现有曲目（WindShifter），为 `hwa/` 文件夹中的每首自制曲目向曲目列表添加一个副本，并向副本注入自制 BMS 谱面、BGM、BGA 和封面。曲目/谱面的元数据也会记录到日志中。

## 主要功能

- **日志（`LogLevel`）**：默认只记录每首曲目一行的摘要和警告；在 `LogLevel=1`/`2` 下还会记录按轨道的注入、资源替换、光标移动和进度
- **专辑/曲目文件夹库（`CustomSongLibrary`）**：扫描 `hwa/` 下的文件夹，按专辑为多首自制曲目建立目录
- **复制曲目注入（`SongInjectorHooks`）**：将现有曲目转换（cast）并复制为 `CustomTrackWrapper`，按自制曲目的数量向曲目列表注入新的 `MainTrackListBlock` 实例（内置 ID 重新生成失败时自动分配备用唯一 ID 的机制以及安全防护）
- **BMS 谱面注入（`BmsParser` / `BmsLaneMapper`）**：读取曲目文件夹中的 BMS，将其转换为轨道音符、长按和下落音符（drop note），并以 BMS 为基准重新生成线条（小节线/拍线）——规格见 [docs-zh-CN/bms_mapping_spec.md](docs-zh-CN/bms_mapping_spec.md)
- **自制资源覆盖（`HwaAssetManager`）**：将所选自制曲目文件夹中的 PNG/JPG 封面、BGA（`.mp4`/`.webm`/`.mov`/`.m4v`）、BGM（`.ogg`/`.wav`/`.mp3`）仅应用于注入的副本（原曲保持不变）
- **同样适用于曲目列表试听**：在列表中移动光标时自动播放的 PV 试听（BGA/BGM）也会应用自制资源。由于只替换副本从原曲继承的音频/视频 Key 请求，不会干扰其他曲目的试听和游戏内加载
- **应对游戏更新**：字段或属性改名时会改用候选名称读取（`Il2CppReflectionHelper`），只有失效的 Hook 会被跳过，其余部分继续工作（`SafePatcher`）。启动日志中会显示游戏构建版本不一致的警告，游玩时如果 BMS 注入被跳过也会发出警告
- **文本编码自动识别（`TextDecoder`）**：以 UTF-8/BOM、Shift-JIS、CP949（EUC-KR）、GB18030 中合适的编码读取 BMS、info.txt 和 config.txt（日文 BMS 的标题和键音名称不会出现乱码）
- **游玩选项（`savecustomkey/config.txt`）**：自动演奏、阻止存档、音符摇摆（NoteSway）、音符混乱速度（NoteSpeedChaos）
- **隐藏曲目开始时的按键提示（`KeyIndicatorHooks`）**：在所有曲目中始终隐藏曲目开始时出现的 `Key_indicator` UI（无法通过设置关闭）

## 文件夹结构

```
DEFLATE custom chart/   # 模组本体（MelonLoader Mod，.csproj）
  Core/                 # CustomSongLibrary/CustomSongEntry、HwaAssetManager、ModConfig、BMS 解析器等
  Hooks/                # Harmony Hook（SongListHooks、AssetManagerHooks、InGameRhythmHooks ...）
SignatureDumper/         # 游戏 Il2Cpp 程序集签名转储工具（基于 Reflection 的独立工具）
docs/                    # 架构/Hook 点/模组制作指南文档
tests/                   # 无需游戏即可运行的单元测试（BMS 解析器、轨道映射器、编码识别，在 CI 中运行）
tools/                   # release.ps1（发布）、bump_version.py（批量更新·检查版本）、check_docs.py（文档链接检查）、check_hook_targets.py（游戏更新后比对 Hook 目标）
AGENTS.md                # 面向多个代理和开发者的项目交接文档
CLAUDE.md                # Claude Code 交接链接
```

## 安装与使用

1. 将构建好的 `.dll` 放入已安装 MelonLoader 的 DEFLATE 游戏文件夹的 `Mods/` 中。
2. 将曲目放入游戏根目录的 `hwa/` 文件夹。文件夹层级会自动识别，以下三种布局均受支持。

```
hwa/
  info.txt, music.ogg, video.mp4, cover.png   # （旧方式）直接放在根目录 = 1 首曲目
  单曲/                                        # 不属于专辑的曲目
    info.txt, chart.bms, music.ogg, cover.png
  专辑名/                                      # 下面只有曲目文件夹时即为专辑文件夹
    曲目 A/  info.txt, chart.bms, music.ogg, video.mp4, cover.png
    曲目 B/  ...
```

  - 封面优先选择名称中包含 `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓` 的 `.png`（或 `.jpg`），没有时使用找到的第一个 `.png`。大于 2048×2048 的封面会占用大量内存，因此会在日志中留下警告（建议 1024×1024 以下）。info.txt 中没有艺术家时，使用 BMS 的 `#ARTIST`。
- 踩镲与底鼓·军鼓由键音文件名决定：名称中包含 `kick`·`snare` 或 `킥`·`스네어` 时为底鼓·军鼓，其余为踩镲（[映射规格](docs-zh-CN/bms_mapping_spec.md)）。
- BMS 和 info.txt 不必是 UTF-8（会自动识别 Shift-JIS、CP949）。
- BMS 的 `#RANDOM` 分支只读取第 1 个分支（`#IF 1`）。长条支持通过键音名称（“长按开始/长按结束”）、`#LNOBJ` 或标准 5x/6x LN 通道指定，也支持 `#STOPxx` 以及 `09` 通道的停顿机制。
- 被识别为曲目文件夹的条件：文件夹中直接包含 `info.txt`（或其他 `.txt`）、BMS 谱面（`.bms`/`.bme`/`.bml`）、封面图片（`.png` 等）、BGA 视频（`.mp4`/`.webm`/`.mov`/`.m4v`）中的至少一项（只存放 `.wav` 的键音文件夹会被自动排除）
  - 元数据文件优先使用 `info.txt`，没有时使用找到的第一个 `.txt`
  - BGM 按 `.ogg` › 名称中包含 `music`/`bgm`/`song`/`track`/`audio` 的文件 › 体积较大的文件 的顺序选择（支持：`.ogg`/`.wav`/`.mp3`）
  - 曲目标题使用 `info.txt` 中的 `title`，没有时使用曲目文件夹名；专辑名使用 `info.txt` 中的 `album`，没有时使用专辑文件夹名
### info.txt 格式

每行写一条 `键 : 值` 或 `键 = 值`（全角的 `：`·`＝` 也可以）。键不区分大小写，韩文和英文均可。未填写的项目使用文件夹名或默认值。如果没有难度数字（0~99），则使用谱面的 `#PLAYLEVEL`（编辑器默认值 1 除外），如果也没有则为 8。

```
제목 : 曲目标题             (title)
부제 : [Another]            (subtitle — 不影响标题)
아티스트 : 作曲者           (artist / 작곡 / composer)
앨범 : 专辑名               (album — 没有时使用专辑文件夹名)
채보 제작자 : 谱师          (mapper / charter / 채보 / 제작자)
BGA 제작자 : 视频制作       (bga / pv / 영상 제작자)
easy = 8                    (ez / 이지)
normal = 10                 (nm / 노멀 / 노말)
hard = 12                   (hd / 하드，也可以写成 "★12")
chart_easy = easy.bms       (이지 차트 / ez — 没有时自动回退到默认 BMS)
chart_normal = normal.bms   (노멀 차트 / nm)
chart_hard = hard.bms       (하드 차트 / hd)
```

- 会忽略 `앨범 아티스트`（album artist），以免覆盖曲目艺术家。
- 以 `#` 或 `//` 开头的注释行会被忽略。
- 值可以用引号包起来（`제목 : "My Song"` → `My Song`，单引号同样适用）。空引号（`""`）会被忽略，因此不会清除前面写的值。
- 记事本的 ANSI（CP949）和 UTF-8 均可读取。

3. 首次运行时会生成 `savecustomkey/config.txt`。请参阅下方的[设置](#设置savecustomkeyconfigtxt)。
4. 有关详细的 Hook 点和故障排除，请参阅 [`docs/`](docs-zh-CN/README.md) 和 [`AGENTS.md`](AGENTS.md) 文档。

### 支持的版本与游戏更新后的检查
- 基准构建：DEFLATE **1.2**（Steam Build `27472588`）· Unity `2022.3.62f2` · MelonLoader **0.7.5** (0.7.3)
- 如果游玩时看到 `[커스텀 차트] … 호출되지 않았습니다` 或 `주입된 노트 N개 ≠ BMS` 警告，说明谱面注入因游戏更新而失效（将以原曲谱面游玩）。
- 游戏更新后，`MelonLoader/Latest.log` 开头会出现 `[GameCompat] … 불일치!`（不一致）警告（MelonLoader 版本与基准不同时也会另行警告）。如果有待安装的 Steam 更新，会先出现 `[GameCompat] Steam 업데이트가 대기 중입니다` 警告。接着请确认 `[SafePatcher] 훅 적용 요약` 中 `실패`（失败）的数量——只有失效的 Hook 会被跳过，其余功能继续工作。
- 如需一次性确认到实际游玩为止，请在 `config.txt` 中加入 `SmokeTest=1` 后运行，并在日志中确认 `[SmokeTest] PASS`。标题画面登录菜单中的 `Offline mode` 也会自动选择（v1.4.5 及之前需要自己选择）。请在一到两分钟内不要操作。结束后请改回 `SmokeTest=0`。
- 恢复步骤请按照[更新应对手册](docs/handover/update-playbook.md)进行。
- 请通过 Steam 启动游戏（直接运行 `DEFLATE.exe` 可能会出现 “Another instance is already running” 错误）。

## 设置（`savecustomkey/config.txt`）

| 键 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `AutoPlay` | `0` | 强制自动演奏 |
| `BlockSave` | `1` | 阻止游戏存档（`GameData.SaveGameData`） |
| `NoteSway` | `0` | 音符左右摇摆效果（`NoteSwayAmplitude` / `NoteSwaySpeed` / `NoteSwayDamping` / `NoteSwayDampingTime`） |
| `NoteSpeedChaos` | `0` | 让每个音符/每条轨道的下落速度各不相同（`NoteSpeedChaosMin` / `NoteSpeedChaosMax` / `NoteSpeedChaosPerLane`） |
| `LogLevel` | `0` | 日志详细程度。`0` 摘要（每首曲目一行 + 警告/错误），`1` 详细（按轨道的注入、资源替换），`2` 调试（光标移动、每 10 秒的进度、轨道布局/原曲谱面诊断） |
| `SmokeTest` | `0` | [开发用] 自动选择标题画面的 `Offline mode` 和第一首自制曲目并自动演奏，在日志中记录 `[SmokeTest] PASS/FAIL`。开启期间整个游戏静音运行。仅在游戏更新后检查时开启，结束后改回 0 |

> 如果键名写错（例如 `NoteSwy=1`），该行会被忽略，日志中会留下 `[ModConfig] … 알 수 없는 설정 키`（未知设置键）警告以及相似键的建议。值后面的注释（`AutoPlay=1 # 켜짐`）、`:` 分隔符、引号、全角字符（`＝`·`１`）都会照常读取。无法按 `키=값`（键=值）读取的行，以及同一个键以不同的值出现多次的情况（使用最后一个值）也会记录到日志中。

> **`BlockSave` 行为说明：** 当 `BlockSave=1`（默认值）时，无论原曲还是自制曲目，都会阻止 `GameData` 的保存调用（`SaveGameData`/`SaveGamePlayDataToFile`/`UpdateGamePlayData`/`SaveLocalOnlyData`/`SaveCharBlockStates`/`QueueDeferredSave`/`FlushDeferredSaveIfNeeded`）和云端上传（`GameDataCloudSync.ScheduleAutoUpload`/`HandleGameDataSaved`/`UploadLatestSave`/`KeepLocalSave`/`StartUpload`）（按键设置、音量、偏移等也不会被保存）。如需保存游戏设置或保留原曲记录，请设为 `BlockSave=0`——即使 `BlockSave=0`，**在游玩自制曲目期间**，为防止污染存档、排行榜和云同步，也会自动阻止保存。

## 构建

- 游戏安装路径只通过 `.csproj` 中的一个 `GameDir` 属性指定（默认值 `H:\steam\steamapps\common\DEFLATE\`）。如果路径不同，请用 `dotnet build -p:GameDir=<游戏文件夹>\` 覆盖。
- 引用的 DLL 取自 `MelonLoader/Il2CppAssemblies/`。该文件夹只有在安装（或升级）MelonLoader 后**运行一次游戏**才会生成。
- 构建完成后，`DeployToMods` 目标会将 DLL 复制到 `<GameDir>Mods\`。
- 单元测试（无需游戏）：`dotnet test tests/DEFLATE.CustomChart.Tests`（**391 个**）以及 Python 工具的单元测试（`python -m unittest discover -s tools -p "test_*.py"`，**53 个**）。GitHub Actions 会在每个 PR 上运行这两套测试、`SignatureDumper` 构建、`tools/*.py` 语法检查、文档链接检查（`check_docs.py`）和版本标记检查；`tools/release.ps1` 会在构建前一并执行版本·文档标记一致性检查（`python tools/bump_version.py --check`）、C#/Python 单元测试、`check_hook_targets.py` 比对（存在 `Decompiled/` 时）以及 `SignatureDumper` 构建。
- 预先检查游戏更新后 Hook 是否会失效：用 SignatureDumper 重新生成 `Decompiled/`，然后运行 `python tools/check_hook_targets.py`（如果忘记重新转储，导致转储与当前游戏程序集不一致，会以 `STALE_DUMP` 停止）。

## 发布

- 请从 [Releases](https://github.com/magjangin/DEFLATE-custom-chart-mods/releases) 下载最新版本。将附带的 `DEFLATE custom chart.dll` 放入 `<游戏文件夹>\Mods\` 即可。
- 更新日志请参阅 [CHANGELOG.md](CHANGELOG.md)，构建与发布流程请参阅 [docs/handover/environment-and-build.md](docs/handover/environment-and-build.md)。

## 文档

- [AGENTS.md](AGENTS.md) — 面向开发者/代理的交接指南（版本、Rationale、失败案例、Hook 流程）
- [docs-zh-CN/CUSTOM_CHART_FOUNDATION.md](docs-zh-CN/CUSTOM_CHART_FOUNDATION.md) — 内部数据结构、场景切换流程、全部 Hook 点列表
- [docs-zh-CN/bms_mapping_spec.md](docs-zh-CN/bms_mapping_spec.md) — BMS 通道 ↔ 轨道映射、`#WAV` 键音表、长按匹配规则
- [docs-zh-CN/custom_asset_modding_guide.md](docs-zh-CN/custom_asset_modding_guide.md) — 自制资源注入架构与 Hook 手册
- [docs-zh-CN/drop_note_analysis.md](docs-zh-CN/drop_note_analysis.md) — 下落音符的结构与残留音符的清理

## Contributors

- **화영왕 (Hwa-young-wang)** — 项目维护者
- **Antigravity**
- **Claude**
