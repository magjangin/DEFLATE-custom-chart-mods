[한국어](../docs/CUSTOM_CHART_FOUNDATION.md) · [English](../docs-en/CUSTOM_CHART_FOUNDATION.md) · [日本語](CUSTOM_CHART_FOUNDATION.md) · [简体中文](../docs-zh-CN/CUSTOM_CHART_FOUNDATION.md)

> このドキュメントは韓国語版の翻訳です。

# DEFLATE Custom Chart Foundation Guide
> **DEFLATE ゲーム（dizzylab）MelonLoader Il2Cpp ベース カスタム譜面開発 & 内部アーキテクチャ基礎ドキュメント**  
> **作成者:** Hwa-young-wang | **基準ビルド:** DEFLATE 1.2（Steam Build `27472588`、v1.3.2 現行）

---

## 1. 概要（Overview）

本ドキュメントは、Unity および SonicBloom Koreography エンジンベースで制作されたリズムゲーム **DEFLATE**（`dizzylab.castor`）の内部データ構造とランタイムパイプラインを解析し、**MelonLoader (Il2Cpp)** および **Harmony Patching** を活用してカスタム譜面（Custom Chart）、オーディオ（BGM）、BGA（Video）をインターセプトおよび注入するための基礎ガイドです。

MOD の主要目標は次の 3つです:
1. **曲および譜面メタデータの探索／ログ化:** ゲーム内に登録された全トラックカタログおよび譜面キーのスキャン
2. **ランタイムオーディオ／ビデオアセットのインターセプト:** Addressable アセットロード過程の監視とカスタムアセット置換ポイントの確保
3. **Koreography およびノーツ（Lane）イベントの制御:** ランタイム譜面データパースおよびノーツ生成ロジックの制御

---

## 2. 内部データアーキテクチャ & パイプライン

### 2.1 曲メタデータ構造（`MainTrackList` & `MainTrackListBlock`）
DEFLATE は `MainTrackList` コンポーネント内に全曲データ配列（`MainTrackListBlock[] tracks`、Il2Cpp 側の型は `Il2CppReferenceArray<MainTrackListBlock>`）を管理します。曲 1つ = `MainTrackListBlock` コンポーネント 1つです。

| フィールド / プロパティ | 型 | 説明 |
| :--- | :--- | :--- |
| `uniqueID` | `string` / `int` | 曲の固有識別子 ID |
| `TrackTitle` | `string` | 曲タイトル |
| `TrackAuthor` | `string` | アーティスト / 作曲者 |
| `TrackAlbum` | `string` | アルバム名 |
| `DiscID` | `string` | ディスク番号（Il2Cpp ダンプ基準 `string`） |
| `TrackCover` | `Sprite` | 曲カバー / ジャケット画像スプライト（`sprite.name`, `texture`） |
| `audioClip_Key` | `string` | BGM オーディオアセットキー（Addressables Key） |
| `videoClip_Key` | `string` | BGA ビデオアセットキー（Addressables Key） |
| `EZ_TrackKore_Key` | `string` | Easy 難易度 Koreography 譜面キー |
| `NM_TrackKore_Key` | `string` | Normal 難易度 Koreography 譜面キー |
| `HD_TrackKore_Key` | `string` | Hard 難易度 Koreography 譜面キー |
| `EZ_Star` / `NM_Star` / `HD_Star` | `int` | 各難易度の難易度表記（表示星数） |

---

### 2.2 シーン遷移パイプライン（Scene Transition Pipeline）

```mermaid
graph TD
    A["選曲シーン<br/>(MainTrackList / TrackListBlockCtrl)"] -->|GoToTrack / SelectDifficulty| B["難易度・楽曲選択完了<br/>(DiffCtrl)"]
    B -->|GotoSceneData 確定| C["ローディングシーン進入<br/>(LoadingGamePlay / LoadingManager)"]
    C -->|GameData 準備| D["インゲームプレイシーン<br/>(RhythmGameController)"]
    D -->|InitializeKoreographyTracks| E["Koreography イベントパース<br/>(Koreography / LaneController)"]
```

1. **曲選択シーン（`MainTrackList`）**:
   - `GoToTrack(index)`: ユーザーがカーソルを動かす際にトラック選択を変更
   - `TrackListBlockCtrl.SetSelected(true)` / `OnPointerClick`: トラック UI ブロック選択
   - `DiffCtrl.SelectNextDifficulty()`: 難易度（EZ/NM/HD）変更
   - `GotoSceneData()`: 曲プレイ最終確定
2. **ローディングシーン（`LoadingGamePlay` / `LoadingManager`）**:
   - `LoadingGamePlay.Start()`: 確定した `gameData`（`NowTrackID`, `NowTrackTitle`, `targetKorePath`, `audioClip_Key`, `pv_Key`）を受け取りシーンとアセットを準備
3. **インゲームシーン（`RhythmGameController`）**:
   - `Start()`: ゲームコントローラ初期化
   - `InitializeKoreographyTracks()`: Koreography オブジェクトを受信しトラック／イベントをパース
   - `TriggerAudioStartIfReady()`: BGM オーディオ再生開始
   - `LoadVideo()` / `PlayVideoWithOffset()`: BGA 映像読込およびディレイオフセット同期再生

---

### 2.3 Koreography 譜面データ構造（SonicBloom Koreography）

DEFLATE は Unity 専用リズムゲームミドルウェアである **SonicBloom Koreography** を使用します。

- **`Koreography`**: 譜面の最上位クラス
  - `SampleRate`: オーディオサンプルレート（例: `44100` Hz）
  - `Tracks`: `List<KoreographyTrack>`（各トラックはレーンまたは特定イベントチャンネルを担当） — **読み込まれた純正譜面データ**であり、実行時に `LaneController.laneEvents` をいくら空にしたり差し替えたりしてもこちらはそのまま維持される（実測確認済み）。
    - 例外: この MOD は **BMS がないカスタム曲**のとき `InitializeKoreographyTracks` Postfix で `hihat_3` 以外のトラックの `mEventList` を直接空にする（[drop_note_analysis.md](drop_note_analysis.md) 第4節）。BMS がある曲は純正トラックに触れない。
  - ⚠️ 注意: 「`laneEvents` が本物のノーツデータだからそこだけ触ればよい」と**プロパティ自体を正解と誤解しやすい**。実際の核心はプロパティではなく**タイミング**である — 詳細は 4.5.1 参照。
- **`KoreographyTrack`**:
  - `EventID`: トラック識別子
  - `mEventList`: `List<KoreographyEvent>`
- **`KoreographyEvent`**:
  - `StartSample`: ノーツ開始オーディオサンプルタイムスタンプ（`int`）
  - `EndSample`: ノーツ終了オーディオサンプルタイムスタンプ（ロングノーツ／Hold 処理時に使用）
  - 引数なし public コンストラクタ（`new KoreographyEvent()`）があり実行時に直接生成可能。`StartSample`/`EndSample` は `set` 可能。

> ✅ **実測確認されたトラック構成（曲 `074_ez` 基準、全 10トラック）**
>
> | EventID | 担当レーン（`RhythmGameController` フィールド） | ノーツ数（例） |
> | :--- | :--- | :--- |
> | `hihat_1` ~ `hihat_4` | `lane_hihat_1` ~ `lane_hihat_4` | 86 / 102 / 94 / 76 |
> | `kick_left` / `kick_right` | `lane_kick_left` / `lane_kick_right` | 83 / 84 |
> | `snare_left` / `snare_right` | `lane_snare_left` / `lane_snare_right` | 41 / 50 |
> | `drop` | `lane_drop` | 6 |
> | `beat` | `linebar`（`LineBarController`、`LaneController` とは別型） | 524 |
>
> `EventID` 文字列が上記 9個（±`beat`）と完全に一致して初めてゲームが該当レーンにノーツをスポーンする。`beat` は `LineBarController` が処理するため `LaneController` 基準フックでは捕捉されない。

---

## 3. 主要時間計算および譜面パース公式

### 3.1 Sample - 時間（秒）変換公式
Koreography のタイムスタンプは **Audio Sample** 単位で保存されます。

$$\text{Time (seconds)} = \frac{\text{StartSample}}{\text{SampleRate}}$$

$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

---

### 3.2 BMS / Tick ベース時間公式連携
BMS または標準 MIDI/Tick ベースのカスタム譜面を Koreography イベントへ変換する際に用いられる基本時間計算公式です:

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times \text{resolution}}$$

ここで `240` は 4/4 の 1小節（4拍 × 60秒）なので **resolution は「1小節あたりのティック数」**です。この MOD の `BmsParser` は `TicksPerMeasure = 3840`（1拍 = 960ティック）を使用します:

$$\text{Time (seconds)} = \frac{\text{tick} \times 240}{\text{bpm} \times 3840}$$

*（resolution に「1拍あたりのティック数」（例: 960）を入れると 4倍ずれた値になります。1拍基準で使うなら `tick × 60 / (bpm × 960)`）*

BPM が変わる曲は直前 BPM イベントまでの累積時間に上記公式をつなぎ合わせます（`BmsParser.CalculateTimeAtTick`）:

$$\text{Time} = \text{prevTime} + \frac{(\text{tick} - \text{prevTick}) \times 240}{\text{bpm} \times 3840}$$

オーディオサンプル連動変換公式:
$$\text{StartSample} = \text{Time (seconds)} \times \text{SampleRate}$$

*（パース段階では `BmsParser` がデフォルト `SampleRate = 44100` で `SamplePosition` を事前計算し、インゲーム注入段階（`InGameRhythmHooks.TimelineSampleRate` / `ResolveSamplePosition`）では実際に再生中のカスタム BGM クリップの `clip.frequency` を最優先で使って動的再計算します。クリップがまだなければ `playingKoreo.SampleRate` → 譜面デフォルトサンプルレート順にフォールバックします。）*

---

## 4. MOD アーキテクチャおよびフックポイント（Hooking Points）

本リポジトリ MOD（`DEFLATE_custom_chart`）は次のフッククラス群でモジュール化されています:

### 4.1 `SongListHooks.cs`（曲リストおよびパネル監視）
- `MainTrackList.Start`（Postfix、`Priority.Last`）: 曲リストプレビューコンテキスト（`IsInSongSelectContext`）を再び有効化し、`LogLevel >= 1` のとき注入されたカスタムトラック要約と総曲数をログ出力（自動 `SmokeTest=1` 入口含む）。
- `MainTrackList.GoToTrack` / `TrackListBlockCtrl.OnPointerClick`: 曲探索カーソル／クリックログ。
- `TrackListBlockCtrl.SetSelected`（Postfix）: 選択ブロックの ID（および UI タイトルフォールバック）でアクティブカスタム曲（`Active`）を O(1) 更新し、カスタム曲ならリスト UI ジャケットを差し替えて BGM 非同期ストリーミング事前読込（Preload）を開始。
- `MainTrackList.GotoSceneData`（Prefix）: プレイ確定時にカスタム曲なら `ApplyMetaToGameData` で `gameData` のタイトル／アーティスト／譜面作者（`NowTrackScore`）／BGA 制作者／アルバム／難易度／カバーをカスタム値で事前注入。
- `DiffCtrl.UpdateStarDisplay` / `SelectNextDifficulty` / `SelectPreviousDifficulty`（Postfix）: カスタム曲の難易度星数（info.txt の easy/normal/hard）を UI および `gameData.NowTrackLevel` へ耐性リフレクションで反映。

### 4.2 `SongInjectorHooks.cs`（カスタム曲コピー注入）
- `MainTrackList.Start`（Postfix、`Priority.High`）: `WindShifter` トラック（なければ最初の有効原曲ブロックへ自動フォールバック）を複製して `hwa/` カスタム曲数だけ `MainTrackListBlock` コピーを作り `tracks` 配列を拡張。コピーごとに `RegenerateID()` で新 ID を取得（動作しない場合は `CUSTOM_<Guid>` 固有フォールバック ID 自動割当）し、メタデータ／カバー／難易度星を付与。コピー GameObject 名には `_Custom_` が付き、`tracks` に既に同一曲のコピーがあれば新設せず再利用する（原曲はタイトル+アルバムが同じでも再利用対象外）。

### 4.3 `LoadingSceneHooks.cs`（ローディングおよびシーン遷移）
- `LoadingGamePlay.Start`（Postfix）: 曲リストプレビューコンテキストを切り、カスタム曲ならローディング UI メタデータ注入 + BGM 事前読込開始。
- `LoadingGamePlay.InitializeAndPlayAnimations` / `HandleEmptyFields`（Postfix）: ローディング UI が純正値に戻らないようカスタムメタデータ（タイトル／アーティスト／譜面作者／アルバム／難易度／カバー）を耐性リフレクション（`NowTrackAurthor`/`NowTracLabel` 誤記フィールドフォールバック含む）で再適用。
- `LoadingManager.LoadScene`（Prefix）: 遷移するシーン名ログ。

### 4.4 `AssetManagerHooks.cs`（アセットマネージャインターセプタ）
- `TrackAssetManager.LoadAudioClip`（Prefix）: 曲リストプレビューでカスタム曲のオーディオ Key が要求されたら純正ロードをスキップしカスタム BGM を `onSuccess` へ渡す。読込失敗時は `onFail` を呼ぶ。
- `TrackAssetManager.LoadVideoURL`（Prefix）: アクティブカスタム曲のホストビデオ Key 要求のみカスタム BGA URL へ置換。（`LoadVideoClip` フックは動作しないため 2026-11-23 削除）
- `Bank_PV_Ctrl.PlayPVVideo` / `LoadVideoAndAudio`、`SimpleRandomVideo.LoadVideoSmart` / `LoadVideo`（Prefix）: カスタム曲ならカスタム BGA に差し替え。
- `VideoPlayer.Play` / `Prepare`（Prefix、グローバル）: カスタム曲がアクティブなら全 VideoPlayer のソースをカスタム BGA URL へ強制。
- `MainTrackList.Start`（Postfix、`Priority.Normal`）: コピーブロックの `TrackCover` を各自のカスタム PNG に差し替え。
- `Panel_Result.GetPreviewClip` / `Awake` / `ApplyText`: リザルト画面プレビュー BGM・ジャケット・BGA をカスタムアセットに差し替え。

### 4.5 `InGameRhythmHooks.cs`（インゲームリズムゲーム制御）
- `RhythmGameController.Start`（Postfix）: インゲーム進入ログ、アクティブカスタム曲更新、`AutoPlay` 設定時オートモード強制、カスタム BGM/BGA/カバー事前割当。
- `RhythmGameController.InitializeKoreographyTracks`（Postfix）: トラック数／総ノーツ数ログ。カスタム曲なら `PopulateCustomDropEvents` で `dropEventSamples` を空にし BMS 14番チャンネルドロップノーツを再充填（BMS がない曲は `hihat_3` 以外の純正トラックイベントを空にする）。
- `RhythmGameController.LoadDropEventTimesFromKore`（Postfix）: ループリセット／再読込経路でホスト側ドロップノーツが復元されないよう `PopulateCustomDropEvents` で遮断・再注入。
  > ⚠️ **実測確認:** このメソッドの **Prefix 時点では `__instance.playingKoreo` がまだ `null`** である。`playingKoreo` は `InitializeKoreographyTracks` メソッド内部で設定されるため、Prefix で `playingKoreo` を読んだりトラックを事前操作する試みはすべて静かに失敗する（例外なく null チェックに掛かり return される）。ノーツデータを触るなら 4.5.1 の `LoadKoreographyEvents` を狙うべき。
- `RhythmGameController.LoadKoreographyEvents`（Postfix）: レーンノーツを BMS ノーツへ置換（4.5.1）。
- `RhythmGameController.ReplaceLaneEventsFromTrack` / `ReplaceLaneEventsFromTrackAtSample`（Postfix）: リスタート・モード切替などレーンイベント再読込時に純正譜面へ戻らないようカスタム BMS ノーツを再注入。
- `RhythmGameController.LoadLineBarEvents` / `ReplaceLineBarEventsFromTrack` / `ReplaceLineBarEventsFromTrackAtSample`（Postfix）: ラインバーを BMS 小節線／拍線へ置換。
- `RhythmGameController.TriggerAudioStartIfReady`（Prefix）: BGM 再生直前にカスタム BGM クリップを割り当て（まだ読込中ならミュートし読込後に再生）。
- `RhythmGameController.LoadVideo`（Prefix） / `PlayVideoWithOffset`（Prefix） / `OnVideoStarted`（Postfix）: BGA ビデオ URL をカスタム BGA に置換、再生ログ。
- `CoverArtController.Initialize`（Postfix）: インゲームカバー画像階層をカスタム PNG へ置換。
- `RhythmGameController.ChangeDrumMode` / `ChangeDrumModeScore` / `UpdateSongDurationScrollbar`: ドラムモード切替、再生進行率（10秒ごと）ログ。

#### 4.5.1 `RhythmGameController.LoadKoreographyEvents` — ✅ 実戦検証済みノーツ注入「タイミング」

> ❗ **訂正:** 最初は「`LaneController.laneEvents` が実際にプレイされるノーツリストだからそのプロパティ自体が操作地点」と整理していたが、これは半分しか正しくない。`laneEvents` はゲーム各所（`Update`、`CheckSpawnNext`、`pendingEventIdx` 進行等）で絶えず読み書きされる**生きたランタイム状態**のため、いつでも触ればよいわけではない。本当に重要なのは**「いつ触るか」**であり、`koreo.Tracks[].mEventList`（純正、常に有効）が `laneEvents`（ランタイムコピー）へ**移されるその瞬間**を正確に捉える必要があり、その瞬間こそ下の `LoadKoreographyEvents` である。プロパティ名ではなく**呼び出しタイミング**を見つけた点が今回検証された内容だ。

`InitializeKoreographyTracks` 内部で `playingKoreo` が設定された直後、**トラック（EventID）ごとに 1回ずつ**非公開メソッド `LoadKoreographyEvents(string trackID, LaneController lane)` が呼ばれ、`koreo.Tracks[].mEventList` の内容を各 `LaneController.laneEvents` へ実際に移し替える。このメソッドの **Postfix が発火するその瞬間** がゲーム全体を通じて**「譜面データ → 実プレイされるノーツリスト」へ切り替わる唯一のタイミング**であり、次が実測で確認された:

- Postfix で `lane.laneEvents` を空にすれば（`Clear()`）そのレーンはノーツなしで正常プレイされる（クラッシュ／例外なし、BGM・BGA・判定ロジックすべて正常動作）。
- `koreo.Tracks[].mEventList`（純正）はこの時点でも常に健全なため、ここから純正データを参照し望むノーツだけ選んで `lane.laneEvents` に詰め直せばよい。
- `laneEvents` の実際の型は `Il2CppSystem.Collections.Generic.List<KoreographyEvent>` だ（Il2CppInterop は mscorlib 型を `Il2CppSystem.*` として生成する。以前の逆コンパイルダンプは名前空間を削った状態で `List<KoreographyEvent>` と出力したため `System.Collections.Generic.List` に見えていた）。`Clear()` / `Add()` はそのまま動き、リストを丸ごと差し替えるときは `new Il2CppSystem.Collections.Generic.List<KoreographyEvent>()` を入れる必要がある（ラインバー置換コード参照）。
- `beat`（ラインバー）トラックは `LaneController` ではなく `LineBarController` が処理するためこのフックでは捕捉されない。ラインバーは `LoadLineBarEvents` フックで別途差し替える。

現在 MOD の BMS 注入部分（`BuildBmsLaneEvents` 要約）:

```csharp
// DEFLATE custom chart/Hooks/InGameRhythmHooks.cs — BuildBmsLaneEvents 内 BMS 分岐
var bmsChart = GetActiveChartForGame(instance);
if (bmsChart != null && bmsChart.Notes.Count > 0)
{
    // trackID("hihat_2") または laneType 列挙型 '名前' ➔ ゲームレーン ID("hihat_2")。ノーツはパース時にチャンネル(列)+キー音(ハイハット/キック・スネア)で正確に 1レーンへ配属される
    // ゲーム 1.2 から LaneType は LaneController.LaneType(ネスト) のため型を直接参照せずリフレクションで値のみ読む。
    string targetLane = BmsLaneMapper.ResolveLaneId(trackID, ReadLaneTypeValue(lane));
    if (targetLane != null)
    {
        // パース時点で事前インデックス化されたレーン別ノーツを O(1) で照会
        var laneNotes = bmsChart.GetNotesForLane(targetLane);
        int targetSampleRate = TimelineSampleRate(koreo, bmsChart); // 再生中カスタム音楽クリップの周波数 (ゲーム時計 = audioCom.timeSamples)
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

#### 4.5.2 ロングノーツ（Hold Note / Long Note）ランタイム生成原理および検証 — ✅ 実戦検証完了

Koreography エンジンベースの DEFLATE で通常単打（ショートノーツ）とロングノーツ（Hold Note）を区別する核心プロパティは `KoreographyEvent` の **`StartSample` と `EndSample` オーディオサンプル差（`Duration = EndSample - StartSample`）**です。

- **単打ノーツ（Short Note）:** `EndSample == StartSample`、または持続時間オフセットが非常に小さい。
- **ロングノーツ（Hold Note）:** `EndSample - StartSample >= TargetDurationInSamples`
  - オーディオサンプルレートが `SampleRate = 44,100Hz` のとき **1.5秒持続するロングノーツ**を生成するには `longNoteDuration = (int)(koreo.SampleRate * 1.5f)` = `66,150` サンプルを指定します。
  - すなわち `new KoreographyEvent { StartSample = start, EndSample = start + longNoteDuration }` の形で生成して `lane.laneEvents` に追加すれば、ランタイム `LaneController` および `NoteObject` がこれを自動認識してロングノーツ描画（Hold Visual Ribbon）およびロングノーツホールド判定ロジックを実行します。

下はこの検証に使ったコードで、現在は **BMS ファイルがないカスタム曲**の代替経路として `InGameRhythmHooks.cs` に残っています（曲全体で `StartSample > 0` である最も早いノーツ位置 `globalFirstStart` から 5秒間隔で 10個）。

```csharp
// 実戦検証完了: 特定レーン(hihat_3)に 1.5秒ロングノーツ 10連発ランタイム注入 (BMS がない曲の代替経路)
bool isTargetLane = string.Equals(trackID, "hihat_3", StringComparison.OrdinalIgnoreCase)
    || string.Equals(ReadLaneTypeValue(lane)?.ToString(), "HiHat_3", StringComparison.OrdinalIgnoreCase);

lane.laneEvents?.Clear();

if (isTargetLane && globalFirstStart != int.MaxValue)
{
    int longNoteDuration = (int)(koreo.SampleRate * 1.5f); // 1.5秒長ロングノーツ
    int intervalSamples = koreo.SampleRate * 5;             // 5秒間隔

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
- `RhythmGameController.RecalculateAllNoteCount`（Postfix）: 総ノーツ数再計算時点追跡。
- `GameData.SaveGameData` / `SaveGamePlayDataToFile` / `UpdateGamePlayData` / `SaveLocalOnlyData` / `SaveCharBlockStates` / `QueueDeferredSave` / `FlushDeferredSaveIfNeeded` & `GameDataCloudSync.ScheduleAutoUpload` / `HandleGameDataSaved` / `UploadLatestSave` / `KeepLocalSave`（Prefix）: `BlockSave=1` またはカスタム曲がアクティブ状態（`ShouldBlockSave`）ならセーブ・クラウドアップロードを遮断（`BlockSave=0` の純正曲保存・同期は正常動作）。
- `NoteObject.Initialize`（Postfix）: `NoteSpeedChaos=1` なら `moveStartSample` を早めたり遅らせたりしてノーツ別／レーン別落下速度を変える（判定時点 `moveEndSample` はそのまま）。
- `NoteObject.UpdateNotePosition`（Postfix）: `NoteSway=1` ならノーツ x 位置にサイン波揺れを加える（`_cachedFrame` 内 `Time.timeScale <= 0f` 一時停止ガード、`transform` ローカルキャッシュ）。

> `LaneController.AddEventToLane(KoreographyEvent evt)` も存在するが**個別ノーツ 1つずつ**受け取るシグネチャのため複数ノーツを入れるには反復呼び出しが必要。譜面全体を一度に差し替える用途には 4.5.1 の `LoadKoreographyEvents` 側がより適している（検証完了）。`AddEventToLane` はリアルタイムにノーツ 1つを即席追加したい場合程度のみ検討。

### 4.7 `HUDHooks.cs` / `KeyIndicatorHooks.cs`
- `HUDControl.RefreshSongMetaUI`（Postfix）: インゲーム HUD のカバー／タイトルが変わったときのみログ（値は変えない）。
- `Key_indicator.Start`（Prefix）: 曲開始キーガイド UI を消し純正 `Start` を止める（全曲、設定なし）。

---

## 5. カスタム譜面 & アセット注入段階別ガイド（Custom Injection Workflow）

DEFLATE にまったく新しいカスタム曲と譜面を注入する段階別ガイドです。

```mermaid
flowchart LR
    Step1["1. アセット・譜面準備<br/>(Audio .wav / Chart .json or Koreo)"] --> Step2["2. AssetManager / Key Hooking<br/>(アセット読込要求インターセプト)"]
    Step2 --> Step3["3. TrackData / GameData Modifying<br/>(曲タイトル, Koreo Key 変調)"]
    Step3 --> Step4["4. LaneController / Koreo Injection<br/>(ランタイムイベント注入)"]
```

### 5.1 曲選択トラック ランタイム複製 & 生成（Track Instantiation & Expansion）
DEFLATE の曲メタデータコンポーネントは `MainTrackListBlock` であり、`MainTrackList` 内の `tracks`（`Il2CppReferenceArray<MainTrackListBlock>`）配列で統制されます。

**複製技法（Instantiate & Array Injection）:**
1. 既存の `MainTrackListBlock.gameObject` を `UnityEngine.Object.Instantiate` でランタイム複製
2. 複製された `MainTrackListBlock` のプロパティ（`uniqueID`, `TrackTitle`, `TrackAuthor`, `audioClip_Key`, `EZ_TrackKore_Key` 等）をカスタム値へ変調
3. `MainTrackList.tracks` 参照配列を `Il2CppReferenceArray<MainTrackListBlock>(oldLen + 1)` 形式で拡張しランタイム曲追加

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
        clonedBlock.TrackTitle = "[CUSTOM] 複製されたカスタム曲";
        clonedBlock.TrackAuthor = "Hwa-young-wang";

        // tracks 配列 N -> N+1 拡張注入
        var oldTracks = __instance.tracks;
        var newTracks = new Il2CppReferenceArray<MainTrackListBlock>(oldTracks.Length + 1);
        for (int i = 0; i < oldTracks.Length; i++) newTracks[i] = oldTracks[i];
        newTracks[oldTracks.Length] = clonedBlock;
        __instance.tracks = newTracks;
    }
}
```

> 上記コードは原理説明用の最小例です。実際の実装（`SongInjectorHooks`）は次の点が異なります:
> - **Postfix（`Priority.High`）**で実行し、複製元はタイトル/ID に `WindShifter` が入るトラック（なければ最初の有効原曲ブロックフォールバック）です。
> - `hwa/` からスキャンされたカスタム曲**数だけ**コピーを作り、元のトラックと同じ親（`sourceBlock.transform.parent`）の下に置きます。
> - ID はハードコードせず `RegenerateID()` で新規取得し、パッチ等で `RegenerateID()` が動かない場合は `CUSTOM_<Guid>` フォールバック固有 ID を自動付与します。譜面/オーディオ/ビデオ Key は元の値をそのまま使います。

### ステップ 1: カスタムアセット準備
- **オーディオ:** OGG / WAV / MP3 ファイル
- **譜面:** BMS ファイル（`.bms`/`.bme`/`.bml`） — チャンネル／キー音規格は [bms_mapping_spec.md](bms_mapping_spec.md)。`BmsParser` がノーツをティック ➔ 秒 ➔ サンプル位置に変換し、インゲームフックが `KoreographyEvent` として組み込みます。

### ステップ 2: オーディオ置換
- 曲リストプレビュー: `TrackAssetManager.LoadAudioClip` Prefix でカスタム曲のオーディオ Key が要求されたら純正ロードをスキップしカスタム BGM `AudioClip` をコールバックへ渡します。
- インゲーム: `RhythmGameController.Start` / `TriggerAudioStartIfReady` で `audioCom.clip` をカスタム BGM に差し替えます。

### ステップ 3: 曲メタデータ変調
`MainTrackList.Start` Postfix で作った**コピーブロック**の `TrackTitle`, `TrackAuthor`, `TrackAlbum`, `TrackCover`, 難易度星等を `info.txt` の値に変え、プレイ確定時（`GotoSceneData`）とローディングシーンで `gameData` にも同じ値を入れます。

### ステップ 4: ノーツイベントランタイム注入（検証済み）
`RhythmGameController.LoadKoreographyEvents(trackID, lane)` フック（Postfix）で `trackID` に合うカスタム `KoreographyEvent` リストを `new KoreographyEvent { StartSample = ..., EndSample = ... }` で生成し `lane.laneEvents` に詰め込みます。（4.5.1 参照 — `InitializeKoreographyTracks` Prefix では `playingKoreo` がまだ null のためこの方式は動きません。）

---

## 5.5 ⚠️ IL2CPP モディング時に混乱しやすいポイント（実戦で実際にハマった点）

このゲーム（Il2CppInterop + MelonLoader）のモディングは通常の C# リバーシングより遥かに紛らわしい。以下は今回の作業で実際に時間を取られた罠である。

1. **逆コンパイルヘッダには本体がない。** `Decompiled/` フォルダの `.cs` ファイル群はフィールド／プロパティ／メソッド**シグネチャのみ**があり実際のロジック（ネイティブ IL2CPP コード）は見えない。「このメソッドが何をしているか」はコードを読んで分かるものではなく、**直接ログを出して実行順序と状態を実測して初めて**確認できる。今回 `playingKoreo` が `InitializeKoreographyTracks` Prefix 時点では null だということもコードリーディングでは絶対分からず、ログを出してみて初めて分かった。

2. **似たようなリストが 3つもあり、互いに別レイヤーである。** 非常に紛らわしい:
   - `KoreographyTrack.mEventList` — 譜面**オリジナルデータ**。何をしてもしなくても触らない限り常にそのまま。
   - `LaneController.laneEvents` — そのオリジナルからコピーされた**ランタイムノーツキュー**。`LoadKoreographyEvents` 時点で充填され、ゲームが進むにつれ `pendingEventIdx` で消費される。
   - `RhythmGameController.activeNotes` — それですらなく、**実際に画面にスポーンされたノーツオブジェクト（GameObject）**リスト。ノーツデータではなくビジュアル。
   
   3つとも「ノーツリスト」と呼べてしまうため名前だけ見て適当に触ると望む効果が出ない。

3. **Prefix で null なのはバグではなく正常な場合がある。** `InitializeKoreographyTracks` のように、フック対象メソッドが「その値をセットする当人」である場合、Prefix 時点ではまだないのが当然だ。このときよくある失敗は null チェックに引っ掛かって**静かに return** するコードを書いてしまい「なぜログが出ないのか？」と半日悩むこと — 序盤は迷わず全分岐にログを残して「どこで止まったか」から確認する方が速い。

4. **ビルドが成功してもゲームに実際反映されたかは別問題。** MelonLoader `Mods` フォルダにファイルをコピーしただけで終わりではない。ゲームが既に起動中なら新しい dll を読まないし、ログファイルも複数（`Logs/タイムスタンプ.log`, `Latest.log`）溜まるため古いログを見て勘違いしやすい。**`Get-FileHash` で配備した dll とビルド成果物の SHA256 を照合**し、MelonLoader ログの `SHA256 Hash:` 行とも突き合わせる習慣がデバッグ時間を大きく減らす。

5. **フック 1つ掛け違えると例外なくただ何も起きない。** Harmony パッチが失敗しても、条件文で静かに return してもゲームは普通に動く。「クラッシュしなかったからよし」ではなく「意図したログ行が実際に出たか」まで確認して初めて真の検証となる。

---

## 6. 結論および今後のモディング方向

本基礎ドキュメントは DEFLATE MOD の現在アーキテクチャ（基準ゲーム 1.2）をもとに作成されました。
- **次ステップ:** Addressables アセットバンドル自体の差し替え方式の代わりにランタイムメモリ注入（Memory Injection）方式を安定化することで、ゲームアセットを毀損せず完璧なオフラインカスタム譜面プレイ環境を構成できます。
