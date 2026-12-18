[한국어](../docs/custom_asset_modding_guide.md) · [English](../docs-en/custom_asset_modding_guide.md) · [日本語](custom_asset_modding_guide.md) · [简体中文](../docs-zh-CN/custom_asset_modding_guide.md)

> このドキュメントは韓国語版の翻訳です。

# DEFLATE カスタムアセット注入 MOD 開発 & フックマニュアル（DEFLATE Custom Asset Modding）

*DEFLATE*（Unity / Il2Cpp）ゲームにおいて外部メディアアセット（`hwa/` フォルダ）である **BGM オーディオ**、**BGA ビデオ**、**PNG ジャケットカバー** をオフラインオーバーライドしインゲームへ完全に連携するために構築された **`HwaAssetManager`** アーキテクチャおよびフックポイントの技術ドキュメントです。

---

## 1. 概要およびフォルダ構造

### 📁 Custom Asset Directory（`hwa/`）
ゲーム実行ルートディレクトリに位置し、MOD 起動時に `CustomSongLibrary` がディレクトリをスキャンして**カスタム曲カタログ**を作成し、曲数分だけ曲リストにコピーを注入します。`HwaAssetManager` はそのうち**現在選択中の曲（Active）**のアセットを各フックへ公開するファサードです。

```
DEFLATE/
├── MelonLoader/
├── Mods/
│   └── DEFLATE custom chart.dll
└── hwa/
    ├── info.txt / music.ogg / video.mp4 / cover.png ...   # (旧方式) ルート直接配置 = 1曲
    ├── ホールド集/                                         # .wav のみのフォルダ = キー音保管庫とみなし無視
    ├── 単独曲フォルダ/                                     # アルバムなしの 1曲
    │   ├── info.txt / chart.bms / music.ogg / video.mp4 / cover.png
    └── アルバム名/                                         # 配下に曲フォルダのみあれば = アルバムフォルダ
        ├── 曲 A/
        │   └── info.txt, chart.bms, music.ogg, video.mp4, cover.png
        └── 曲 B/
            └── ...
```

**フォルダ判定規則（`CustomSongEntry.TryCreate` / `CustomSongLibrary.Scan`）**

| フォルダ状態 | 判定 |
| :--- | :--- |
| `info.txt`（または他の `.txt`）・`.bms/.bme/.bml`・`.png`（またはキーワード含む `.jpg`/`.jpeg`）・`.mp4/.webm/.mov/.m4v` のいずれかが直下にある | **曲フォルダ** |
| オーディオファイルのみある（`.wav` キー音集等） | 曲ではない → 無視 |
| アセットがなくサブフォルダのみある | **アルバムフォルダ**（配下サブフォルダを曲としてスキャン） |
| `__MACOSX/`・`.` で始まる隠しフォルダ（`.git` 等）・`$RECYCLE.BIN`・`System Volume Information` | システム／ツールフォルダ → 無視（v1.1.72〜） |
| 曲フォルダ内の `._*`（macOS AppleDouble）・`.DS_Store` ファイル | アセット候補から除外 — `._cover.png` が本物の `cover.png` より先に拾われカバーが壊れる問題を防止（v1.1.72〜） |
| 読込不可（権限なし・260文字超パス・同期中クラウドフォルダ等） | そのフォルダのみ警告してスキップ → 残りの曲は正常スキャン、要約行に「`읽지 못해 건너뛴 폴더 N개`」表示（v1.1.71〜） |

**メタデータ優先順位**
- 曲タイトル: `info.txt` の `title/제목` → 曲フォルダ名（ルート直接配置はフォルダ名を使わずデフォルト値維持）
- アルバム名: `info.txt` の `album/앨범` → 上位アルバムフォルダ名 → デフォルト値 `custom albums`
- 曲リスト注入順: アルバムフォルダ名 → 曲フォルダ名昇順（ゲームの `tracks` 配列はフラット配列のため、アルバムは**グループ UI ではなく `TrackAlbum` ラベル + 注入順**のみで表現されます）

---

## 2. 主要アセットマネージャアーキテクチャ

アセットロジックは 3クラスに分かれています。

| クラス | 役割 |
| :--- | :--- |
| `CustomSongLibrary` | `hwa/` フォルダスキャン、カスタム曲カタログ（`Entries`）、現在選択中の曲（`Active`）判定 |
| `CustomSongEntry` | 曲フォルダ 1つ: ファイル分類（BGM/BGA/カバー/info/BMS）、`info.txt`・BMS パース、PNG カバースプライト読込、BGM `UnityWebRequest` 非同期読込とキャッシュ（`SongAssetRules` 純粋規則使用） |
| `HwaAssetManager` | `Active` 曲のアセットをフックへ公開するファサード + `VideoPlayer` URL バインディング（`ApplyCustomBga`）、UI ジャケット置換（`ApplyCustomCover*`） |

**曲フォルダ内のファイル選択（`CustomSongEntry.ScanFiles`）**
- BGM: `.ogg` › 名前に `music`/`bgm`/`song`/`track`/`audio` が入るファイル › サイズの大きいファイル順（対応拡張子 `.ogg`/`.wav`/`.mp3`）
- BGA: `.mp4`/`.webm`/`.mov`/`.m4v` 対応（`BgaRank`: 名前に `pv`/`bga`/`video`/`movie`/`영상` が入るファイル優先）
- カバー: 名前に `cover`・`jacket`・`thumbnail`・`thumb`・`커버`・`자켓` が入る `.png`/`.jpg` が優先、なければ最初に出る `.png`
- 譜面: `.bms`・`.bme`・`.bml` 対応。`info.txt` の `chart_easy`/`chart_normal`/`chart_hard` 指定を最優先で使い、なければファイル名の難易度キーワード（`easy`/`normal`/`hard` 等 — `ez`/`nm`/`hd` 略語は単語／区切り境界検査適用）を自動マッチングし、未指定難易度はデフォルト BMS へフォールバック
- メタデータ: `info.txt` 優先、なければ最初に出る `.txt`（`#`、`//` コメント行は無視）

### 🖼️ PNG Cover Sprite Caching & Filtering
- `ImageConversion.LoadImage` により PNG/JPG バイトデータを `Texture2D`（RGBA32、Mipmap 無効）として読み込みます。
- UI 専用スプライトのため Mipmap を切り（`false`）`SpriteMeshType.FullRect` を使用してメモリ（+33%）と輪郭メッシュ計算コストを削減し、`FilterMode.Bilinear` および `TextureWrapMode.Clamp` を適用します。`Texture2D` と `CoverSprite` には `HideFlags.DontUnloadUnusedAsset` を付与し、シーン遷移時に未使用アセット整理で解放されないよう保護します。2048×2048 超の画像はログで警告します。
- 重複再割り当ておよびフレームノイズを抑えるため同一スプライト割り当て検査を行います。

### 🎬 VideoPlayer Addressables Override Pattern
- Unity Addressables ベースの `VideoPlayer` はデフォルトで `VideoSource.VideoClip` に設定されています。
- 外部 MP4 注入時は必ず `VideoSource.Url` へ切り替えた後、`url` 設定および `Prepare() → Play()` 呼び出しを実行します。

```csharp
player.source = VideoSource.Url;
player.url = bgaUrl;
player.Prepare();
player.Play();
```

### 🎵 BGM AudioSource Streaming Playback
- `UnityWebRequestMultimedia.GetAudioClip` を用いて OGG/WAV/MP3 を非同期取得します。読み込んだ `BgmClip` には `HideFlags.DontUnloadUnusedAsset` を適用し、`_bgmRequest` 寿命をクリップと一緒に管理して（`ResetLoadedAssets` または新規リクエスト上書き時に解放）ストリーミングバッファ早期解放を防ぎます。
- 注入直後に既存の `audioCom.Stop()` → `audioCom.clip = customClip` → `audioCom.Play()` を呼び出して純正オーディオをオーバーライドします。インゲーム待機中はリクエスト時点の曲エントリ（`requestedEntry`）をキャプチャし、完了時も現在のインゲームコンテキストとアクティブ曲が一致するときのみ `koreo.SourceClip` を更新します。
- 音源長に合わせて `RhythmGameController.UpdateSongDurationScrollbar` 進行率バーが自動連動します。

---

## 3. シーン／コンポーネント別フックポイント解析

### 1) 曲選択シーン（Song Select & Main Track List）
- **ターゲットクラス**: `MainTrackList`, `MainTrackListBlock`
- **注入メカニズム**:
  - `MainTrackList.Start` 時点でソースデータ配列 `__instance.tracks`（`Il2CppReferenceArray<MainTrackListBlock>`）を探索します。
  - ターゲット曲データオブジェクトの `MainTrackListBlock.TrackCover` 自体をカスタム PNG スプライトに設定します。
  - これにより**カーソル位置と無関係にターゲット曲カードとメイン詳細ジャケット（`UI_Cover`）へピンポイントでジャケットが適用**され、リスト内の他の純正曲カードは自身の固有ジャケットを維持します。

### 2) ローディングシーン（Loading Scene）
- **ターゲットクラス**: `LoadingGamePlay`
- **注入メカニズム**:
  - `LoadingGamePlay.Start`, `InitializeAndPlayAnimations`, `HandleEmptyFields` の 3か所の `Postfix` すべてで同じ注入（`ApplyLoadingUiMetadata`）を実行し、後から純正値へ戻る現象を防ぎます。
  - 注入対象: `gameData`（タイトル/アーティスト/BGA 制作者/アルバム/難易度/カバー）とローディング UI（`NowTrackTitle`, `NowTrackAurthor`, `NowTrackPVAuthor`, `NowTracLabel`, `NowTrackScore`(譜面作者表記), `NowTrackDifficulty`, 星数, `NowTrackCover`, `NowTrackCover_bg`）。
  - `LoadingGamePlay.Start` でカスタム BGM 事前読込も開始します。

### 3) インゲームシーン（In-Game HUD & Controller）
- **ターゲットクラス**: `RhythmGameController`, `CoverArtController`（`HUDControl` は `RefreshSongMetaUI` ログのみ残し値は変えない）
- **注入メカニズム**:
  - `RhythmGameController.Start` Postfix で事前読込済みカスタム BGM クリップ、カスタム BGA、`coverArtController` 配下 `Image` のカバーを先に割り当てます。
  - `CoverArtController.Initialize` Postfix でカバー画像階層（`ApplyCustomCoverToHierarchy`）を再度差し替えます。
  - `RhythmGameController.TriggerAudioStartIfReady` 時点でカスタム BGM クリップ割り当てを保証します（まだ読込中ならミュートし読込後に再生）。
  - `RhythmGameController.LoadVideo` および `PlayVideoWithOffset` 時点で BGA ビデオ URL を連携します。

### 4) リザルト画面（Result Scene） & グローバル BGA インターセプタ
- **ターゲットクラス**: `Panel_Result`, `SimpleRandomVideo`, `VideoPlayer`
- **注入メカニズム**:
  - `Panel_Result.GetPreviewClip` Prefix でリザルト画面波形／再生プレビューウィジェットがカスタム BGM `AudioClip` を直接受け取るようオーバーライドします。
  - `Panel_Result.Awake` Postfix で `GameData` メタデータ（`Title`, `Author`, `Cover`, 難易度星数）再同期、子レンダラ階層スキャン（`ApplyCustomCoverToHierarchy`）および内部 `VideoPlayer` URL バインディングを実行します（BGA のない曲はミュートのみ実行）。
  - `Panel_Result.ApplyText` Postfix でスコア表示時点の `VideoPlayer` へカスタム BGA を再バインドし背景映像が純正に戻るのを防ぎます（BGA のない曲はシーン全体 `FindObjectsOfType` スキャンを省略し子 `VideoPlayer` のみミュート）。
  - `SimpleRandomVideo.LoadVideoSmart` / `LoadVideo` およびグローバル `VideoPlayer.Play` / `Prepare` Prefix でカスタム曲がアクティブ状態のとき外部 MP4 URL を一貫して強制適用します。

---

## 4. モディングトラブルシューティングガイド

| 症状 | 原因 | 解決策 |
| :--- | :--- | :--- |
| **BGA ビデオ未出力／黒画面** | `VideoPlayer.source` が `VideoClip` の状態で `url` のみ設定した | `player.source = VideoSource.Url;` 設定後 `Prepare()` → `Play()` 呼び出し |
| **PNG 画像のジャギー／ギザつき** | `Texture2D` デフォルト読込フィルタが `FilterMode.Point` である | `tex.filterMode = FilterMode.Bilinear; tex.wrapMode = TextureWrapMode.Clamp;` 適用 |
| **インゲーム／ローディングシーンでのカバー復元現象** | ゲーム内非同期処理が後続で純正 `GameData` カバーを再割り当てする | ローディングシーンは `Start` / `InitializeAndPlayAnimations` / `HandleEmptyFields` Postfix で再適用、インゲームは `RhythmGameController.Start` / `CoverArtController.Initialize` Postfix で再適用 |
| **曲リスト全体のカバー差し替え問題** | `SetSelected` またはグローバル `TrackCover` Getter に無差別フックを張った | `MainTrackList.tracks` ターゲットデータオブジェクトの `MainTrackListBlock.TrackCover` ピンポイント注入へ変更 |
| **HUD 更新時の画像ちらつき／フレームドロップ** | `RefreshSongMetaUI` 等毎フレーム実行ループでスプライト再割り当て | `if (targetImage.sprite == sprite) return;` 重複設定防止検査を適用 |
| **ノーツの一部がゲームに出ない** | DEFLATE にレーンがないチャンネル（`15`・`17`・`18`・`19` 等）にノーツを置いた | ログの `[BMS 경고] … 레인이 없는 채널의 노트 N개를 버림` でチャンネルを確認し `16·11·12·13·14` へ移す |
| **最初から／途中から同期がずれる** | `#BPM` 欠落、未定義 `#BPMxx` 番号、読めない `#xxx02`、0秒以外に置かれた BGM | ログの `[BMS 경고]` が何が抜けているか 1行ずつ教える（v1.1.78〜）。ゲームは BGM を常に 0秒から再生するため BGM は `#000` 小節の先頭に置く |
| **`info.txt` / `config.txt` 1行目キー無視** | メモ帳等で UTF-8 BOM（`\uFEFF`）がファイル先頭に記録されている | パーサーで `TrimStart('\uFEFF')` により BOM を自動除去し正常認識 |
