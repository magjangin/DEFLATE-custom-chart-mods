[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

# DEFLATE Custom Chart & Song Injector Mod

リズムゲーム DEFLATE (`dizzylab.castor`, Unity / Il2Cpp) 向けの **MelonLoader + Harmony** ベースの MOD です。既存の楽曲 (WindShifter) を複製し、`hwa/` フォルダにあるカスタム楽曲ごとにコピーを楽曲リストへ追加して、そのコピーにカスタム BMS 譜面・BGM・BGA・ジャケットを注入します。楽曲/譜面のメタデータもログに記録します。

## 主な機能

- **ログ (`LogLevel`)**: 既定では楽曲ごとの 1 行の要約と警告のみを記録し、`LogLevel=1`/`2` ではレーンごとの注入・アセット差し替え・カーソル移動・進行状況まで記録します
- **アルバム/楽曲フォルダライブラリ (`CustomSongLibrary`)**: `hwa/` 以下のフォルダをスキャンし、複数のカスタム楽曲をアルバム単位でカタログ化します
- **楽曲複製による注入 (`SongInjectorHooks`)**: 既存のトラックを `CustomTrackWrapper` にキャスト・コピーし、カスタム楽曲の数だけ新しい `MainTrackListBlock` インスタンスを楽曲リストに注入します (ID の再生成に失敗した場合の自動フォールバック用ユニーク ID の付与と安全ガードを内蔵)
- **BMS 譜面の注入 (`BmsParser` / `BmsLaneMapper`)**: 楽曲フォルダの BMS を読み込んでレーンのノーツ・ホールド・ドロップノーツに変換し、ラインバー (小節線/拍線) も BMS を基準に作り直します — 仕様は [docs-ja/bms_mapping_spec.md](docs-ja/bms_mapping_spec.md) を参照してください
- **カスタムアセットのオーバーライド (`HwaAssetManager`)**: 選択したカスタム楽曲フォルダの PNG/JPG ジャケット・BGA (`.mp4`/`.webm`/`.mov`/`.m4v`)・BGM (`.ogg`/`.wav`/`.mp3`) を、注入したコピーにのみ適用します (元の楽曲はそのまま維持されます)
- **楽曲リストのプレビューにも対応**: リストでカーソルを動かしたときに自動再生される PV プレビュー (BGA/BGM) にもカスタムアセットを適用します。コピーが元の楽曲から引き継いだ音声・映像の Key リクエストだけを差し替えるため、ほかの楽曲のプレビューやゲーム内のロードには干渉しません
- **ゲームアップデートへの耐性**: フィールドやプロパティの名前が変わった場合は候補名で代わりに読み取り (`Il2CppReflectionHelper`)、壊れたフックだけを外して残りは動作し続けます (`SafePatcher`)。起動ログにはゲームビルドの不一致警告が出て、プレイ中に BMS の注入が抜けた場合も警告します
- **テキストエンコーディングの自動判別 (`TextDecoder`)**: BMS・info.txt・config.txt を UTF-8/BOM、Shift-JIS、CP949 (EUC-KR)、GB18030 のうち合うもので読み込みます (日本語 BMS のタイトルやキー音の名前が文字化けしません)
- **プレイオプション (`savecustomkey/config.txt`)**: オートプレイ、セーブのブロック、ノーツの揺れ (NoteSway)、ノーツのカオス速度 (NoteSpeedChaos)
- **楽曲開始時のキーガイドを非表示 (`KeyIndicatorHooks`)**: 楽曲の開始時に表示される `Key_indicator` UI を、すべての楽曲で常に非表示にします (設定でオフにすることはできません)

## フォルダ構成

```
DEFLATE custom chart/   # MOD 本体 (MelonLoader Mod, .csproj)
  Core/                 # CustomSongLibrary/CustomSongEntry, HwaAssetManager, ModConfig, BMS パーサーなど
  Hooks/                # Harmony フック (SongListHooks, AssetManagerHooks, InGameRhythmHooks ...)
SignatureDumper/         # ゲームの Il2Cpp アセンブリのシグネチャをダンプするツール (Reflection ベースの独立ツール)
docs/                    # アーキテクチャ/フックポイント/MOD 制作ガイドのドキュメント
tests/                   # ゲームなしで動く単体テスト (BMS パーサー・レーンマッパー・エンコーディング判別、CI で実行)
tools/                   # release.ps1 (リリース), bump_version.py (バージョンの一括更新・検査), check_docs.py (ドキュメントのリンク検査), check_hook_targets.py (ゲームアップデート後のフック対象の照合)
AGENTS.md                # 複数エージェントおよび開発者向けのプロジェクト引き継ぎドキュメント
CLAUDE.md                # Claude Code 引き継ぎ用リンク
```

## インストールと使い方

1. MelonLoader をインストールした DEFLATE のゲームフォルダの `Mods/` に、ビルドした `.dll` を配置します。
2. ゲームのルートにある `hwa/` フォルダに楽曲を配置します。フォルダの深さは自動で判別され、次の 3 種類の配置すべてに対応しています。

```
hwa/
  info.txt, music.ogg, video.mp4, cover.png   # (旧方式) ルートに直接配置 = 楽曲 1 曲
  単独の楽曲/                                  # アルバムに属さない楽曲
    info.txt, chart.bms, music.ogg, cover.png
  アルバム名/                                  # 下に楽曲フォルダだけがあればアルバムフォルダ
    楽曲 A/  info.txt, chart.bms, music.ogg, video.mp4, cover.png
    楽曲 B/  ...
```

  - カバーは、名前に `cover`/`jacket`/`thumbnail`/`thumb`/`커버`/`자켓` を含む `.png` (または `.jpg`) を優先して選び、なければ最初に見つかった `.png` を使います。2048×2048 より大きいカバーはメモリを多く使うため、ログに警告が出ます (1024×1024 以下を推奨)。info.txt にアーティストがない場合は BMS の `#ARTIST` を使います。
- ハイハットとキック・スネアはキー音のファイル名で決まります。名前に `kick`・`snare` または `킥`・`스네어` が含まれていればキック・スネア、それ以外はハイハットです ([マッピング仕様](docs-ja/bms_mapping_spec.md))。
- BMS・info.txt は UTF-8 でなくてもかまいません (Shift-JIS、CP949 を自動判別します)。
- BMS の `#RANDOM` 分岐は 1 番目の分岐 (`#IF 1`) だけを読み込みます。ロングノーツはキー音の名前 (「ホールド開始/ホールド終了」)、`#LNOBJ`、または標準の 5x/6x LN チャンネルに対応しており、`#STOPxx` および `09` チャンネルの停止ギミックにも対応しています。
- 楽曲フォルダとして認識される条件: `info.txt` (またはほかの `.txt`)・BMS 譜面 (`.bms`/`.bme`/`.bml`)・カバー画像 (`.png` など)・BGA 動画 (`.mp4`/`.webm`/`.mov`/`.m4v`) のうち、いずれか 1 つでもフォルダ内に直接あること (`.wav` だけを集めたキー音フォルダは自動的に除外されます)
  - メタデータファイルは `info.txt` を優先し、なければ最初に見つかった `.txt` を使います
  - BGM は `.ogg` › 名前に `music`/`bgm`/`song`/`track`/`audio` を含むファイル › サイズの大きいファイルの順に選びます (対応形式: `.ogg`/`.wav`/`.mp3`)
  - 楽曲タイトルは `info.txt` の `title`、なければ楽曲フォルダ名を、アルバム名は `info.txt` の `album`、なければアルバムフォルダ名を使います
### info.txt の形式

1 行に `キー : 値` または `キー = 値` で書きます (全角の `：`・`＝` も使えます)。キーは大文字・小文字を区別せず、韓国語・英語のどちらでも書けます。書かれていない項目はフォルダ名や既定値を使います。難易度の数値 (0~99) がない場合は譜面の `#PLAYLEVEL` を使い (エディタの既定値である 1 は除く)、それもなければ 8 になります。

```
제목 : 楽曲タイトル         (title)
부제 : [Another]            (subtitle — タイトルには影響しない)
아티스트 : 作曲者           (artist / 작곡 / composer)
앨범 : アルバム名           (album — なければアルバムフォルダ名)
채보 제작자 : 譜面制作者    (mapper / charter / 채보 / 제작자)
BGA 제작자 : 映像担当       (bga / pv / 영상 제작자)
easy = 8                    (ez / 이지)
normal = 10                 (nm / 노멀 / 노말)
hard = 12                   (hd / 하드, "★12" のように書いても可)
chart_easy = easy.bms       (이지 차트 / ez — なければ既定の BMS に自動フォールバック)
chart_normal = normal.bms   (노멀 차트 / nm)
chart_hard = hard.bms       (하드 차트 / hd)
```

- `앨범 아티스트` (album artist) は無視します (楽曲のアーティストを上書きしないようにするため)。
- `#` または `//` で始まるコメント行は無視します。
- 値は引用符で囲んでもかまいません (`제목 : "My Song"` → `My Song`、シングルクォートも同様)。空の引用符 (`""`) は無視されるため、前に書いた値を消すことはありません。
- メモ帳の ANSI (CP949)・UTF-8 のどちらも読み込めます。

3. 初回起動時に `savecustomkey/config.txt` が作成されます。下の[設定](#設定-savecustomkeyconfigtxt)を参照してください。
4. フックポイントの詳細とトラブルシューティングは、[`docs/`](docs-ja/README.md) および [`AGENTS.md`](AGENTS.md) のドキュメントを参照してください。

### 対応バージョンとゲームアップデート後の確認
- 基準ビルド: DEFLATE **1.2** (Steam Build `27472588`) · Unity `2022.3.62f2` · MelonLoader **0.7.5** (0.7.3)
- プレイ中に `[커스텀 차트] … 호출되지 않았습니다` または `주입된 노트 N개 ≠ BMS` の警告が表示された場合は、ゲームアップデートによって譜面の注入が抜けています (元の楽曲の譜面でプレイされます)。
- ゲームがアップデートされると、`MelonLoader/Latest.log` の冒頭に `[GameCompat] … 불일치!` (不一致) の警告が出ます (MelonLoader のバージョンが基準と異なる場合も別途警告します)。Steam のアップデートが保留中の場合は、`[GameCompat] Steam 업데이트가 대기 중입니다` の警告が先に表示されます。続いて `[SafePatcher] 훅 적용 요약` の `실패` (失敗) の数を確認してください — 壊れたフックだけが外れ、ほかの機能は動作し続けます。
- 実際のプレイまで一度に確認するには、`config.txt` に `SmokeTest=1` を書いて起動し、ログで `[SmokeTest] PASS` を確認してください。タイトル画面のログインメニューの `Offline mode` も自動で選びます (v1.4.5 までは自分で選ぶ必要があります)。1〜2 分間は操作しないでください。終わったら `SmokeTest=0` に戻してください。
- 復旧手順は [アップデート対応プレイブック](docs/handover/update-playbook.md) に従ってください。
- ゲームは Steam から起動してください (`DEFLATE.exe` を直接起動すると「Another instance is already running」エラーが出ることがあります)。

## 設定 (`savecustomkey/config.txt`)

| キー | 既定値 | 説明 |
| :--- | :--- | :--- |
| `AutoPlay` | `0` | オートプレイを強制 |
| `BlockSave` | `1` | ゲームのセーブ (`GameData.SaveGameData`) をブロック |
| `NoteSway` | `0` | ノーツが左右に揺れる演出 (`NoteSwayAmplitude` / `NoteSwaySpeed` / `NoteSwayDamping` / `NoteSwayDampingTime`) |
| `NoteSpeedChaos` | `0` | ノーツごと/レーンごとに落下速度を変える (`NoteSpeedChaosMin` / `NoteSpeedChaosMax` / `NoteSpeedChaosPerLane`) |
| `LogLevel` | `0` | ログの詳細度。`0` 要約 (楽曲ごとに 1 行 + 警告/エラー)、`1` 詳細 (レーンごとの注入・アセット差し替え)、`2` デバッグ (カーソル移動・10 秒ごとの進行状況・レーン配置/元の譜面の診断) |
| `SmokeTest` | `0` | [開発用] タイトル画面の `Offline mode` と最初のカスタム楽曲を自動で選択してオートプレイし、ログに `[SmokeTest] PASS/FAIL` を記録します。オンの間はゲーム全体が無音で動作します。ゲームアップデート後の点検時にだけオンにし、終わったら 0 に戻してください |

> キー名を書き間違えると (例: `NoteSwy=1`)、その行は無視され、ログに `[ModConfig] … 알 수 없는 설정 키` (不明な設定キー) の警告と似たキーの候補が記録されます。値の後ろのコメント (`AutoPlay=1 # 켜짐`)、`:` 区切り、引用符、全角文字 (`＝`・`１`) はそのまま読み込みます。`키=값` (キー=値) として読めない行や、同じキーが異なる値で複数回出てきた場合 (最後の値を使用) もログに記録されます。

> **`BlockSave` の動作について:** `BlockSave=1` (既定値) の場合、元の楽曲・カスタム楽曲の区別なく、`GameData` の保存呼び出し (`SaveGameData`/`SaveGamePlayDataToFile`/`UpdateGamePlayData`/`SaveLocalOnlyData`/`SaveCharBlockStates`/`QueueDeferredSave`/`FlushDeferredSaveIfNeeded`) とクラウドへのアップロード (`GameDataCloudSync.ScheduleAutoUpload`/`HandleGameDataSaved`/`UploadLatestSave`/`KeepLocalSave`/`StartUpload`) をブロックします (キー設定・音量・オフセットなども保存されません)。ゲームの設定を保存したり元の楽曲の記録を残したりするには、`BlockSave=0` にしてください — `BlockSave=0` でも、**カスタム楽曲のプレイ中は**セーブ・ランキング・クラウド同期の汚染を防ぐため、自動的に保存をブロックします。

## ビルド

- ゲームのインストールパスは `.csproj` の `GameDir` プロパティ 1 つで指定します (既定値 `H:\steam\steamapps\common\DEFLATE\`)。パスが異なる場合は `dotnet build -p:GameDir=<ゲームフォルダ>\` で上書きしてください。
- 参照 DLL は `MelonLoader/Il2CppAssemblies/` から取得します。このフォルダは、MelonLoader のインストール (またはバージョンアップ) 後にゲームを**一度起動しないと**作成されません。
- ビルドが終わると、`DeployToMods` ターゲットが `<GameDir>Mods\` に DLL をコピーします。
- 単体テスト (ゲーム不要): `dotnet test tests/DEFLATE.CustomChart.Tests` (**401 件**) および Python ツールの単体テスト (`python -m unittest discover -s tools -p "test_*.py"`, **53 件**)。GitHub Actions は PR ごとに 2 つのテストスイート・`SignatureDumper` のビルド・`tools/*.py` の構文チェック・ドキュメントのリンク (`check_docs.py`)・バージョンマーカーの検査を実行し、`tools/release.ps1` はビルドの前にバージョン・ドキュメントマーカーの一致 (`python tools/bump_version.py --check`)・C#/Python の単体テスト・`check_hook_targets.py` による照合 (`Decompiled/` がある場合)・`SignatureDumper` のビルドをあわせて実行します。
- ゲームアップデート後にフックが壊れるかを事前に確認するには: SignatureDumper で `Decompiled/` を作り直してから `python tools/check_hook_targets.py` を実行します (再ダンプを忘れてダンプが現在のゲームアセンブリと異なる場合は、`STALE_DUMP` で停止します)。

## リリース

- 最新バージョンは [Releases](https://github.com/magjangin/DEFLATE-custom-chart-mods/releases) から入手してください。添付の `DEFLATE custom chart.dll` を `<ゲームフォルダ>\Mods\` に入れれば完了です。
- 変更履歴は [CHANGELOG.md](CHANGELOG.md)、ビルド・リリースの手順は [docs/handover/environment-and-build.md](docs/handover/environment-and-build.md) を参照してください。

## ドキュメント

- [AGENTS.md](AGENTS.md) — 開発者/エージェント向け引き継ぎガイド (バージョン、Rationale、失敗事例、フックのパイプライン)
- [docs-ja/CUSTOM_CHART_FOUNDATION.md](docs-ja/CUSTOM_CHART_FOUNDATION.md) — 内部データ構造、シーン遷移のパイプライン、フックポイントの全一覧
- [docs-ja/bms_mapping_spec.md](docs-ja/bms_mapping_spec.md) — BMS チャンネル ↔ レーンのマッピング、`#WAV` キー音テーブル、ホールドのマッチング規則
- [docs-ja/custom_asset_modding_guide.md](docs-ja/custom_asset_modding_guide.md) — カスタムアセット注入のアーキテクチャとフックのマニュアル
- [docs-ja/drop_note_analysis.md](docs-ja/drop_note_analysis.md) — ドロップノーツの構造と残留ノーツの整理

## Contributors

- **화영왕 (Hwa-young-wang)** — プロジェクトメンテナー
- **Antigravity**
- **Claude**
