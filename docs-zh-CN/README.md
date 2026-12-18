[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](README.md)

> 本文档为韩语原版的翻译。

# DEFLATE Custom Chart Documentation

本目录包含 DEFLATE（`dizzylab.castor`）游戏自制谱面与资源注入模组的相关开发技术文档。

## 文档列表

1. [**CUSTOM_CHART_FOUNDATION.md**](CUSTOM_CHART_FOUNDATION.md)
   - DEFLATE 节奏游戏内部元数据与资源管线分析
   - Koreography 引擎结构与时间/音符计算公式（$\text{Time} = \frac{\text{StartSample}}{\text{SampleRate}}$、BMS/Tick 公式）
   - MelonLoader / Harmony Hook 点完整列表（按 `Hooks/` 文件夹中的文件整理）
   - 自制谱面与资源注入工作流
2. [**bms_mapping_spec.md**](bms_mapping_spec.md)
   - BMS 通道（`16`/`11`/`12`/`13`/`14`）↔ 游戏内轨道映射规格
   - `#WAV` 键音表与基于键音名称的长按（长条）匹配规则、线条自动生成
3. [**custom_asset_modding_guide.md**](custom_asset_modding_guide.md)
   - `hwa/` 文件夹结构与曲目/专辑文件夹判定规则
   - 封面 PNG / BGA MP4 / BGM 音频注入架构、按场景 Hook 与故障排除
4. [**drop_note_analysis.md**](drop_note_analysis.md)
   - 下落（Drop）音符的 `dropEventSamples` 结构与自制谱面注入时的残留音符清理

## 交接与维护文档（`docs/handover/`，韩语）

1. [**environment-and-build.md**](../docs/handover/environment-and-build.md)
   - 目标游戏版本/Steam Build ID、Unity/MelonLoader 环境、`.acf`/回滚、`SignatureDumper` 与构建/发布规则
2. [**hook-targets.md**](../docs/handover/hook-targets.md)
   - 曲目列表、场景、BGM/BGA、BMS 轨道、线条、下落音符、存档/云同步拦截核心 Hook 表
3. [**rationale-and-design.md**](../docs/handover/rationale-and-design.md)
   - 运行时复制注入、场景上下文分离、11 层更新耐受性、冒烟测试、单元测试/Hook 比对结构
4. [**dead-ends.md**](../docs/handover/dead-ends.md)
   - IL2CPP/Harmony/BMS/BGM/BGA/冒烟测试开发过程中踩过的坑与解决方案汇总
5. [**update-playbook.md**](../docs/handover/update-playbook.md)
   - 游戏更新时的日志诊断 → 重新转储 → `check_hook_targets.py` → 单点修复 → 验证恢复流程
6. [**audit-history.md**](../docs/handover/audit-history.md)
   - 从初始验证到第 1~106 次深度审计的全部变更与验证历史

---
*Created by Hwa-young-wang / DEFLATE Custom Chart Mod Project*
