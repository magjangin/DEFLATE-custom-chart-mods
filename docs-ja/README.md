[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](README.md) · [简体中文](../docs-zh-CN/README.md)

> このドキュメントは韓国語版の翻訳です。

# DEFLATE Custom Chart Documentation

このディレクトリには、DEFLATE (`dizzylab.castor`) ゲームのカスタム譜面およびアセット注入 MOD に関する開発技術ドキュメントを収めています。

## ドキュメント一覧

1. [**CUSTOM_CHART_FOUNDATION.md**](CUSTOM_CHART_FOUNDATION.md)
   - DEFLATE リズムゲームの内部メタデータおよびアセットパイプライン解析
   - Koreography エンジン構造および時間／ノーツ計算公式（$\text{Time} = \frac{\text{StartSample}}{\text{SampleRate}}$、BMS/Tick 公式）
   - MelonLoader / Harmony フックポイント全一覧（`Hooks/` フォルダのファイル別整理）
   - カスタム譜面およびアセット注入ワークフロー
2. [**bms_mapping_spec.md**](bms_mapping_spec.md)
   - BMS チャンネル（`16`/`11`/`12`/`13`/`14`）↔ インゲームレーンマッピング規格
   - `#WAV` キー音テーブルとキー音名ベースのホールド（ロングノーツ）マッチング規則、ラインバー自動生成
3. [**custom_asset_modding_guide.md**](custom_asset_modding_guide.md)
   - `hwa/` フォルダ構造と曲／アルバムフォルダ判定規則
   - カバー PNG / BGA MP4 / BGM オーディオ注入構造とシーン別フック、トラブルシューティング
4. [**drop_note_analysis.md**](drop_note_analysis.md)
   - ドロップ（Drop）ノーツの `dropEventSamples` 構造とカスタム譜面注入時の残留ノーツ整理

## 引き継ぎ & メンテナンスドキュメント（`docs/handover/`、韓国語）

1. [**environment-and-build.md**](../docs/handover/environment-and-build.md)
   - 対象ゲームバージョン/Steam Build ID、Unity/MelonLoader 環境、`.acf`/ロールバック、`SignatureDumper` およびビルド・リリースルール
2. [**hook-targets.md**](../docs/handover/hook-targets.md)
   - 曲リスト・シーン・BGM/BGA・BMS レーン・ラインバー・ドロップ・セーブ/クラウド遮断の主要フックテーブル
3. [**rationale-and-design.md**](../docs/handover/rationale-and-design.md)
   - ランタイム複製注入、シーンコンテキスト分離、11階層アップデート耐性、スモークテスト、単体テスト/フック照合構造
4. [**dead-ends.md**](../docs/handover/dead-ends.md)
   - IL2CPP/Harmony/BMS/BGM/BGA/スモークテスト開発過程で試行し失敗した罠と解決策の整理
5. [**update-playbook.md**](../docs/handover/update-playbook.md)
   - ゲームアップデート発生時のログ診断 → 再ダンプ → `check_hook_targets.py` → 単一箇所修正 → 検証の復旧手順
6. [**audit-history.md**](../docs/handover/audit-history.md)
   - 初期検証から第1〜106次深層監査までの全変更・検証履歴

---
*Created by Hwa-young-wang / DEFLATE Custom Chart Mod Project*
