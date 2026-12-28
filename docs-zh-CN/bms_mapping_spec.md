[한국어](../docs/bms_mapping_spec.md) · [English](../docs-en/bms_mapping_spec.md) · [日本語](../docs-ja/bms_mapping_spec.md) · [简体中文](bms_mapping_spec.md)

> 本文档为韩语原版的翻译。

# DEFLATE BMS 通道与 #WAV 映射规格文档（Hwa Custom Spec）

> [!NOTE]
> 本文档为制作 **DEFLATE 自制谱面（BMS）**时使用的 **#WAV 采样表定义**及 **BMS 通道 ↔ DEFLATE 游戏内轨道映射规格**。

---

## 1. BMS 通道 ↔ DEFLATE 轨道映射

**一个音符只会进入唯一一条游戏轨道。**
- **列（第 1~4 列）**由 BMS **通道**决定。
- **是踩镲还是底鼓/军鼓**由该音符的**键音（`#WAV`）文件名**决定。文件名包含 `kick`·`snare`（不区分大小写）或 `킥`·`스네어`（v1.1.3+）时为底鼓/军鼓，其余（`hihat_*.wav` 等）全部为踩镲。

| BMS 通道（1P / 2P · 5x/6x LN） | 屏幕列（打击垫） | 为踩镲键音时 | 为 `kick`/`snare` 键音时 |
| :--- | :--- | :--- | :--- |
| **`16`**（`26` / LN `56`·`66`） | 第 1 列（KEY_1） | `hihat_1` | `snare_left` |
| **`11`**（`21` / LN `51`·`61`） | 第 2 列（KEY_2） | `hihat_2` | `kick_left` |
| **`12`**（`22` / LN `52`·`62`） | 第 3 列（KEY_3） | `hihat_3` | `kick_right` |
| **`13`**（`23` / LN `53`·`63`） | 第 4 列（KEY_4） | `hihat_4` | `snare_right` |
| **`14`**（`24` / LN `54`·`64`） | 下落（Drop） | `drop`（无关键音） | — |

> [!IMPORTANT]
> **底鼓/军鼓的列布局与名称不同（游戏 1.2 实测）。** `kick_left` 不在第 1 列而在**第 2 列**，`snare_left` 才在**第 1 列**。
> 列永远由通道决定，因此若把 `kick_left.wav` 放在 `16`（第 1 列），它会进入第 1 列的底鼓/军鼓轨道 `snare_left`。
> 日志会以 `[BMS 파싱] … 킥·스네어 키음 이름과 열이 다른 노트 N개` 提示此类音符数量。
>
> 踩镲编号（`hihat_1~4.wav`）不会改变列。所有列都用 `hihat_1.wav` 作为通用踩镲音也没问题。
>
> 2P 通道（`#00021:016` 等）上若放置了与曲目 BGM 文件同名（不含扩展名）的对象，会自动从音符中排除（v1.1.77+）。

### 实测依据（2026-11-20，游戏 1.2 / Build 26402105）

- 记录每个 `LaneController` 绑定的打击垫（`thisPad`）和屏幕 X 坐标后确认，第 1 列打击垫 `KEY_1` 绑定了 `hihat_1` 与 `snare_left`，第 2 列 `KEY_2` 绑定了 `hihat_2` 与 `kick_left`（第 3、4 列亦如上表）。
- 分析宿主原曲（WindShifter）谱面发现，**258 个底鼓/军鼓音符与 358 个踩镲音符在同一时刻（±15ms）同时出现的情况为 0 次**。即两组并非“同一音符的两种模式表现”，而是**彼此独立的音符**。

### 旧规则的错误之处（2026-11-20 修正）

旧文档和代码认为“4 条轨道由踩镲和底鼓/军鼓模式共享，把音符塞进两边就行”，于是将 `16` 通道的音符**同时复制**到了 `hihat_1` 和 `kick_left`。这导致了以下问题：
- 一个音符出现在**两个不同列**（`hihat_1` 在第 1 列，`kick_left` 在第 2 列）。
- 所有音符被**生成并判定两次**（游戏 `AllNoteCount` 变成 BMS 音符数的 2 倍）。

修正后 `AllNoteCount` 与 BMS 音符数一致。无人值守冒烟测试（`SmokeTest=1`）每次都会检查此条件（注入音符数 = 谱面音符数）。

### 定时基准

音符时间按 BMS 标准公式 `time = prevTime + Δtick × 240 / (bpm × 3840)` 计算，换算为游戏采样位置时使用**实际播放的自制音乐采样率**，因为游戏时钟取自正在播放剪辑的 `timeSamples`。
- 若音乐采样率与宿主谱面（44100Hz）不同，音符位置仍能对齐，但游戏按 44100Hz 计算的**判定范围与进度条显示会按该比例偏移**（48000Hz 时偏 8.8%）。此时日志会输出一次 `[BMS 타이밍]` 警告。
- **将音乐（`.ogg`）预先转为 44100Hz 即可完全一致。**

> 判定逻辑集中于 [`BmsLaneMapper`](../DEFLATE%20custom%20chart/Core/Bms/BmsLaneMapper.cs)。

---

## 2. #WAV 采样定义表（#WAV Table）

> [!NOTE]
> `#WAV` 文件名**不会改变列（第 1~4 列）**。列永远由通道决定，文件名承担两个作用：① **区分踩镲与底鼓/军鼓**（是否包含 `kick`/`snare`/`킥`/`스네어`） ② **标识长条起点/终点**。

### 🥁 单键（#WAV001 ~ #WAV009）

| #WAV ID | 采样文件名 | 音符类型 |
| :--- | :--- | :--- |
| `#WAV001` | `hihat_1.wav` | HiHat 1 单键 |
| `#WAV002` | `hihat_2.wav` | HiHat 2 单键 |
| `#WAV003` | `hihat_3.wav` | HiHat 3 单键 |
| `#WAV004` | `hihat_4.wav` | HiHat 4 单键 |
| `#WAV005` | `kick_left.wav` | Kick Left（左底鼓）单键 |
| `#WAV006` | `kick_right.wav` | Kick Right（右底鼓）单键 |
| `#WAV007` | `snare_left.wav` | Snare Left（左军鼓）单键 |
| `#WAV008` | `snare_right.wav` | Snare Right（右军鼓）单键 |
| `#WAV009` | `drop.wav` | Drop 专用单键 |

---

### ⏳ 长按 / 长条配对（#WAV00A ~ #WAV00P）

| #WAV ID | 采样文件名 | 长条区分 |
| :--- | :--- | :--- |
| `#WAV00B` | `hihat_1 홀드 시작.wav` | HiHat 1 **长条起点 (Head)** |
| `#WAV00A` | `hihat_1 홀드 끝.wav` | HiHat 1 **长条终点 (Tail)** |
| `#WAV00D` | `hihat_2 홀드 시작.wav` | HiHat 2 **长条起点 (Head)** |
| `#WAV00C` | `hihat_2 홀드 끝.wav` | HiHat 2 **长条终点 (Tail)** |
| `#WAV00F` | `hihat_3 홀드 시작.wav` | HiHat 3 **长条起点 (Head)** |
| `#WAV00E` | `hihat_3 홀드 끝.wav` | HiHat 3 **长条终点 (Tail)** |
| `#WAV00H` | `hihat_4 홀드 시작.wav` | HiHat 4 **长条起点 (Head)** |
| `#WAV00G` | `hihat_4 홀드 끝.wav` | HiHat 4 **长条终点 (Tail)** |
| `#WAV00J` | `kick_left 홀드 시작.wav` | Kick Left **长条起点 (Head)** |
| `#WAV00I` | `kick_left 홀드 끝.wav` | Kick Left **长条终点 (Tail)** |
| `#WAV00L` | `kick_right 홀드 시작.wav` | Kick Right **长条起点 (Head)** |
| `#WAV00K` | `kick_right 홀드 끝.wav` | Kick Right **长条终点 (Tail)** |
| `#WAV00N` | `snare_left 홀드 시작.wav` | Snare Left **长条起点 (Head)** |
| `#WAV00M` | `snare_left 홀드 끝.wav` | Snare Left **长条终点 (Tail)** |
| `#WAV00P` | `snare_right 홀드 시작.wav` | Snare Right **长条起点 (Head)** |
| `#WAV00O` | `snare_right 홀드 끝.wav` | Snare Right **长条终点 (Tail)** |

---

## 3. BMS 解析器处理规则（Engine Parser Logic）

1. **轨道检测（`BmsLaneMapper.ResolveNoteLane`）：**
   * 仅凭**唯一标准**判定：通道映射表（`16` / `11` / `12` / `13` / `14`）。
   * 不在表内的通道将被忽略（BGM 标记等）。
   * `drop` 轨道音符会同步注册到 `RhythmGameController.dropEventSamples`。
2. **长条（Hold）配对映射：** — ✅ 已实现（`BmsParser.PairHoldNotesByKeysound`）
   * 如 `#WAV00B` 与 `#WAV00A` 那样按 `홀드 시작` ➔ `홀드 끝` 顺序配对，转换注入为游戏内 `KoreographyEvent` 的 `StartSample` 和 `EndSample`。
   * **Head/Tail 判定标准为音符引用的 `#WAV` 文件名。** 文件名包含 `홀드 시작`（或 `hold 시작`、`hold start`、`ln start`）视为 Head，包含 `홀드 끝`（`hold 끝`、`hold end`、`ln end`）视为 Tail。长条直接放在与单键**相同的轨道通道（`16`/`11`/`12`/`13`/`14`）**即可。
   * 匹配规则（与 GRC2 `HoldNoteProcessor.MatchHoldNotes` / sxtg2 `CalculateHoldNoteLengths` 语义一致）：
     1. 在同一游戏轨道（`ResolvedLane`）中与 Head **之后最近的 Tail** 配对（跨小节也可匹配，不会与同列其他轨道键音混淆）
     2. 已被消耗的 Tail 不能再被其他 Head 复用
     3. 配对成功的 Tail 从音符列表中**移除**（若保留会在长条末端多生成一个幽灵单键）
     4. 找不到配对的 Head **降级为单键**，孤立 Tail 移除（两者均在日志输出数量）
   * **同时支持标准 BMS LN 通道（`56`/`51`/`52`/`53`/`54` 及 2P `66`/`61`/`62`/`63`/`64`）**（`PairLongNotesFromLnChannels`，v1.1.8+）。同一 LN 通道上的音符按 Tick 顺序两两配对（Head~Tail），奇数个或在同一 Tick 重叠（`tail.Tick <= head.Tick`）的孤立 Head 降级为单键。
   * `#LNOBJ xx` 同样有效：在轨道通道（`16`/`11`/`12`/`13`/`14`）内，`xx` 对象会将**同一通道紧邻的前一个音符**变为长条（该音符为 Head，`xx` 位置为 Tail），`xx` 自身移除。无配对的孤立 `#LNOBJ` 及已为长条的 Head 后的重复 `#LNOBJ` 也会被移除而不留幽灵单键。已通过 `#LNOBJ` 或 5x/6x LN 配对的音符会跳过键音名匹配（按 `NoteValue` 的底鼓·军鼓/提示分类在每个 `#WAV` 表预先计算一次），不会被当作 Tail 消耗。
3. **停顿机制（`#STOPxx` / `09` 通道）：** — ✅ 已实现（`BmsParser.BuildBpmTimeline`，v1.1.8~1.1.10）
   * 同时支持 `#STOPxx <192分音符单位>` 扩展表与 `09` 通道十六进制直接指定（`192 = 1 小节 = 240 / bpm` 秒）。
   * 位于 STOP 同一 Tick 的音符在停顿前一刻（`PreStopTimeSeconds`）判定，之后的音符与线条精确顺延停顿时长。
   * **数值格式（`#BPM`/`#BPMxx`/`#STOP`/`#STOPxx`/`#TOTAL`/`#xxx02`，v1.1.29+）：** 支持点号小数（`145.5`）、科学计数法（`1.2e2`）、正负号；若仅有单个逗号且无点号则读作小数逗号（`145,5` = 145.5）。千位分隔符（`1,000`）、货币符号、括号、单位后缀（`150 BPM`）、`Infinity`/`NaN` 会被忽略（保留前值）。
4. **小节线（线条）自动生成：** — `BmsParser.GenerateBarLines`
   * 随音符一同下落的横线（线条）默认跟随被复制原曲的 `beat` 轨道，因此在自制 BMS 曲目中会以当前难度谱面的 BMS 为基准重新生成并替换。无需专门绘制通道。
   * 每个小节开头生成小节线，小节内每四分音符（960 tick）生成拍线。BPM 变更（`03`/`08`）、停顿（`09`）、小节长度（`#XXX02`）均原样反映，并在最后一小节后附加一条结束小节线。
   * 游戏内注入在 `RhythmGameController.LoadLineBarEvents` Postfix 中完成（同步处理重开路径 `ReplaceLineBarEventsFromTrack(AtSample)`）。
5. **分支控制（`#RANDOM` / `#IF` / `#SWITCH`）：** — `BmsControlFlow`
   * **同一位置的应用顺序固定，与行顺序无关（v1.1.80+）：** BPM(`03`) → 扩展 BPM(`08`) → 停顿(`09`)。若 `03` 与 `08` 在同位置指定不同 BPM，则使用 `08`。因 0 长度小节（`#xxx02:0`）导致多个小节聚在同一时刻时，从前面的小节开始应用。
   * **同轨同位置重叠音符仅保留一个（v1.1.79+）：** 一条轨道对应一个按键，无法同时击打两个重叠音符。按 长条 › 单键、较长长条 › 较短长条 的优先级保留，并通过 `[BMS 경고]` 提示剔除数量与首个位置。长条终点与下一长条起点位于同一位置不算重叠。
   * `#RANDOM` 固定选择第 1 分支（`#IF 1`）以防分支音符重叠，若存在缺少 `#ENDIF` 的未闭合 `#IF` 块，会在解析警告（`chart.Warnings`）中记录数量。

```bms
; 在轨道 2（通道 11）放置一个 1/2 小节长度的长条
#00111:00D00C
;       ^   ^
;       │   └─ 00C = 长条终点 (Tail，配对后移除)
;       └───── 00D = 长条起点 (Head ➔ KoreographyEvent.StartSample)
```
