[한국어](../docs/README.md) · [English](README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> This is a translation of the Korean document.

# DEFLATE Custom Chart Documentation

This directory contains technical development documentation for the custom chart and asset injection mod for DEFLATE (`dizzylab.castor`).

## Document List

1. [**CUSTOM_CHART_FOUNDATION.md**](CUSTOM_CHART_FOUNDATION.md)
   - Analysis of DEFLATE rhythm game internal metadata and asset pipeline
   - Koreography engine structure and time/note formulas ($\text{Time} = \frac{\text{StartSample}}{\text{SampleRate}}$, BMS/Tick formula)
   - Full list of MelonLoader / Harmony hook points (organized by file in `Hooks/`)
   - Custom chart and asset injection workflow
2. [**bms_mapping_spec.md**](bms_mapping_spec.md)
   - BMS channel (`16`/`11`/`12`/`13`/`14`) ↔ in-game lane mapping specification
   - `#WAV` keysound table, keysound-name-based hold (long note) matching rules, and automatic line-bar generation
3. [**custom_asset_modding_guide.md**](custom_asset_modding_guide.md)
   - `hwa/` folder structure and song/album folder detection rules
   - Cover PNG / BGA MP4 / BGM audio injection architecture, per-scene hooks, and troubleshooting
4. [**drop_note_analysis.md**](drop_note_analysis.md)
   - `dropEventSamples` structure for drop notes and leftover note cleanup during custom chart injection

## Handover & Maintenance Docs (`docs/handover/`, in Korean)

1. [**environment-and-build.md**](../docs/handover/environment-and-build.md)
   - Target game version/Steam Build ID, Unity/MelonLoader environment, `.acf`/rollback, `SignatureDumper`, and build/release rules
2. [**hook-targets.md**](../docs/handover/hook-targets.md)
   - Core hook tables for song list, scenes, BGM/BGA, BMS lanes, line bars, drop notes, and save/cloud blocking
3. [**rationale-and-design.md**](../docs/handover/rationale-and-design.md)
   - Runtime clone injection, scene context separation, 11-layer update resilience, smoke test, and unit test/hook verification architecture
4. [**dead-ends.md**](../docs/handover/dead-ends.md)
   - Pitfalls and solutions encountered during IL2CPP/Harmony/BMS/BGM/BGA/smoke-test development
5. [**update-playbook.md**](../docs/handover/update-playbook.md)
   - Recovery procedure on game updates: log diagnosis -> re-dump -> `check_hook_targets.py` -> single-point fix -> verification
6. [**audit-history.md**](../docs/handover/audit-history.md)
   - Full change and verification history from initial verification through deep audits 1–106

---
*Created by Hwa-young-wang / DEFLATE Custom Chart Mod Project*
