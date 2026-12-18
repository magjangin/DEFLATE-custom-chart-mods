[한국어](drop_note_analysis.md) · [English](../docs-en/drop_note_analysis.md) · [日本語](../docs-ja/drop_note_analysis.md) · [简体中文](../docs-zh-CN/drop_note_analysis.md)

# DEFLATE 드롭(Drop) 노트 시스템 분석 및 모딩 가이드

> [!NOTE]
> 본 문서는 **DEFLATE** 게임 내부의 드롭(Drop) 심벌 노트 구조, 2중 샘플 타이밍 메커니즘, 그리고 모딩 시 노트 주입 및 잔여 노트 소탕(Purge) 방법에 관한 기술 문서입니다.

---

## 1. 드롭(Drop) 노트 개요

DEFLATE의 드롭 노트는 일반 드럼 레인(`kick`, `snare`, `hihat`) 노트와 달리, 독립된 렌더러와 2단계 오프셋 타이밍(2중 샘플)을 사용하는 특수 노정 시스템입니다.

```mermaid
flowchart LR
    A["예고/스폰 시작 (Spawn Sample)"] --> B["판정선 도달 / 타격 (Hit Trigger Sample)"]
    B --> C["드롭 링 애니메이션 (DropEffectRing)"]
```

---

## 2. 2중 샘플 구조 및 필드 분석

드롭 노트는 레인 컨트롤러(`LaneController`)에 종속되지 않고, `RhythmGameController` 레벨에서 관리됩니다.

### 🔑 주요 필드 (RhythmGameController)

| 필드명 | 데이터 타입 | 설명 |
| :--- | :--- | :--- |
| `dropEventSamples` | `List<int>` / `Il2CppSystem.Collections.Generic.List<int>` | 각 드롭 노트의 **타격/트리거 샘플 시점** 목록 |
| `processedDropSamples` | `HashSet<int>` / `Il2CppSystem.Collections.Generic.HashSet<int>` | 이미 판정이 완료되었거나 처리된 드롭 샘플 시점 추적 해시셋 |
| `nextDropEventIdx` | `int` | 다음에 도달할 드롭 노트의 배열 인덱스 포인터 |
| `dropRightTirggle` | `bool` | 드롭 심벌이 좌측 / 우측 중 어느 방향에서 떨어지는지 결정하는 토글 |
| `dropSpriteToggle` | `bool` | 드롭 노트 스프라이트 렌더링 토글 상태 |
| `DropNoteComming` | `bool` | 현재 드롭 노트가 접근 중인지 여부 (UI 경고 표시용) |
| `isPlayingDropEffect` | `bool` | 드롭 타격 시 기본 붐 효과음/이펙트 재생 여부 |
| `isPlayingDropEffectRing` | `bool` | 드롭 링 파형 이펙트 애니메이션 재생 상태 |

> [!IMPORTANT]
> **왜 2중 샘플인가?**  
> 일반 단노트는 단일 `StartSample`로 표현되지만, 드롭 노트는 **화면 상단 낙하 시작 샘플**과 **실제 노드가 판정선에 닿아 드럼을 타격하는 샘플** 간의 샘플 폭(Offset)이 동적으로 계산되어 작동합니다.

---

## 3. 커스텀 차트 주입 시 주의사항

1. **독립 배열 분리 문제**
   * 일반 레인(`lane.laneEvents.Clear()`)만 비울 경우, `dropEventSamples`에 남아있는 샘플로 인해 공중에 드롭 심벌 노드가 출현하거나 판정 윈도우에 개입할 수 있습니다.
2. **MISMATCH 판정 유발**
   * 드롭 노트 샘플이 `dropEventSamples`에 등록된 상태에서 사용자가 다른 키(스네어/킥)를 누를 경우, `MISMATCH` (키 불일치) 판정이 연출됩니다.

---

## 4. 커스텀 차트 주입 & 잔여 노트 소탕(Purge) 가이드

커스텀 차트를 주입할 때 기존 원본 곡의 드롭 노트를 소탕하고 BMS 드롭 노트로 바꾸는 패치입니다 (`InGameRhythmHooks.cs`의 실제 코드 요약). 레인 노트는 그보다 먼저 `LoadKoreographyEvents` Postfix에서 교체되고, 드롭 노트 정리·주입은 `PopulateCustomDropEvents` 공용 헬퍼가 담당하며 `InitializeKoreographyTracks` Postfix와 `LoadDropEventTimesFromKore` Postfix(루프 리셋/재로드 시 숙주 드롭 복원 방지) 양쪽에서 호출됩니다.

```csharp
private static void PopulateCustomDropEvents(RhythmGameController instance, Koreography koreo, string source)
{
    if (instance == null) return;
    EnsureActiveTrackFromGameData(instance);
    if (!HwaAssetManager.IsTargetTrackActive) return;

    // 1. 드롭 심벌 전용 독립 배열 초기화
    if (instance.dropEventSamples != null) instance.dropEventSamples.Clear();
    if (instance.processedDropSamples != null) instance.processedDropSamples.Clear();
    instance.nextDropEventIdx = 0;

    // 2. BMS 14번 채널(드롭 레인) 노트를 O(1) 레인 인덱스로 dropEventSamples에 다시 채움
    var bmsChart = GetActiveChartForGame(instance);
    if (bmsChart != null && bmsChart.Notes.Count > 0 && instance.dropEventSamples != null)
    {
        var dropNotes = bmsChart.GetNotesForLane(BmsLaneMapper.Drop);
        int targetSampleRate = TimelineSampleRate(koreo ?? instance.playingKoreo, bmsChart);
        for (int i = 0; i < dropNotes.Count; i++)
        {
            var n = dropNotes[i];
            instance.dropEventSamples.Add(ResolveSamplePosition(n.TimeSeconds, n.SamplePosition, bmsChart.SampleRate, targetSampleRate));
        }
        SmokeTest.RecordDropInjection(instance.dropEventSamples.Count);
    }
}

[HarmonyPatch(typeof(RhythmGameController), nameof(RhythmGameController.LoadDropEventTimesFromKore))]
public static class RhythmGameController_LoadDropEventTimesFromKore_Patch
{
    public static void Postfix(RhythmGameController __instance, object[] __args)
    {
        if (__instance == null) return;
        PopulateCustomDropEvents(__instance, HookArgs.First<Koreography>(__args), "LoadDropEventTimesFromKore");
    }
}
```

`InitializeKoreographyTracks` Postfix에서는 위 `PopulateCustomDropEvents` 호출에 더해 **BMS가 없는 곡**일 때만 `koreo.Tracks` 중 `hihat_3` 외 트랙의 `mEventList`를 비웁니다(원본 에셋의 `mEventList`를 직접 수정하므로 BMS 곡에서는 수행하지 않음).

---

> [!TIP]
> **BMS 파서와 드롭 노트 연동 시 채널 매핑**  
> 드롭 노트는 **`14`번 채널 전용**입니다 (규격: [`bms_mapping_spec.md`](bms_mapping_spec.md)). `14`번에 찍힌 노트는 `lane_drop` 레인에 주입되는 동시에 `dropEventSamples` 배열에도 등록되어, 원본의 드롭 심벌 연출이 커스텀 차트에서도 그대로 재현됩니다.
