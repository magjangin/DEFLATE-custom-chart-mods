using System;
using System.Collections;
using System.Collections.Generic;
using Il2Cppdizzylab.castor;
using MelonLoader;
using UnityEngine;

namespace DEFLATE_custom_chart.Core
{
    public static partial class SmokeTest
    {
        private static int FindFirstCustomTrackIndex(MainTrackList list, Func<MainTrackListBlock, bool> isCustomBlock, out string error)
        {
            error = null;
            try
            {
                for (int i = 0; i < list.tracks.Length; i++)
                {
                    var block = list.tracks[i];
                    if (block != null && isCustomBlock(block)) return i;
                }
                return -1;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return -2;
            }
        }

        private static bool TryProbeSongListUi(MainTrackList list, int customTrackIndex, out FavControl songListUi, out int position, out int itemCount, out string error)
        {
            songListUi = null;
            position = -1;
            itemCount = 0;
            error = null;
            try
            {
                songListUi = FindSongListUi(list);
                position = songListUi != null ? FindCustomItemPosition(songListUi, customTrackIndex, out itemCount) : -1;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool TryInvokeSelectItem(FavControl songListUi, int customTrackIndex, out int position, out int itemCount, out string error)
        {
            position = -1;
            itemCount = 0;
            error = null;
            try
            {
                position = FindCustomItemPosition(songListUi, customTrackIndex, out itemCount);
                if (position >= 0) songListUi.SelectItem(position);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool TryConfirmPlay(FavControl songListUi, MainTrackList list, out string error)
        {
            error = null;
            try
            {
                _playConfirmed = true;
                MelonLogger.Msg($"[SmokeTest] 플레이 확정(FavControl.GotoGameplayScene, 플레이 버튼 경로) 호출 | {DescribeSelectionState(songListUi, list)}");
                songListUi.GotoGameplayScene();
                return true;
            }
            catch (Exception ex)
            {
                _playConfirmed = false;
                error = ex.Message;
                return false;
            }
        }

        /// <summary>곡을 골라 플레이를 누르기까지 단계들이 함께 보는 값.</summary>
        private sealed class SelectionRun
        {
            public MainTrackList List;
            public int Generation;
            public int Index;           // MainTrackList.tracks에서 커스텀 곡의 자리
            public FavControl Ui;       // 켜져 있는 곡 목록 UI
            public int Position = -1;   // 곡 목록 UI에서 커스텀 곡의 자리
            public int ItemCount;
            public bool Stopped;        // 실패했거나 새 곡 목록이 와서 이 실행을 접는다

            public bool Superseded() => Stopped = Stopped || SmokeTest.Superseded(Generation, List);
            public string Describe() => DescribeSelectionState(Ui, List);

            public void Fail(string reason)
            {
                Stopped = true;
                MelonLogger.Warning($"[SmokeTest] FAIL: {reason}");
            }
        }

        private static IEnumerator SelectAndPlay(MainTrackList list, Func<MainTrackListBlock, bool> isCustomBlock, int generation)
        {
            MelonLogger.Msg($"[SmokeTest] 시작(#{generation}): 곡 목록에서 첫 커스텀 곡을 찾습니다.");
            var wait = WaitRealtime(SelectDelaySeconds);
            while (wait.MoveNext()) yield return wait.Current;

            var run = new SelectionRun { List = list, Generation = generation };
            if (run.Superseded()) yield break;
            run.Index = FindFirstCustomTrackIndex(list, isCustomBlock, out string findError);
            if (findError != null) run.Fail($"커스텀 곡 탐색 중 예외: {findError}");
            else if (run.Index < 0) run.Fail("곡 목록에 주입된 커스텀 곡이 없습니다 (곡 목록 주입 단계 실패).");

            foreach (var start in new Func<SelectionRun, IEnumerator>[] { FindSongListUi, WaitUntilUiSettled, SelectUntilHeld, ConfirmPlay })
            {
                if (run.Stopped) yield break;
                var step = start(run);
                while (step.MoveNext()) yield return step.Current;
            }
        }

        // Build 27472588: 커스텀 곡을 켜는 TrackListBlockCtrl.SetSelected는 곡 목록 UI(FavControl.SelectItem 등)만 부르고
        // MainTrackList.Next()/Last()/ChangeTrack()은 부르지 않는다(ISIL, 2026-12-19). Next()로 옮기면 커서는 가도 커스텀 곡이 켜지지 않는다.
        // → 사용자가 목록에서 고르는 것과 같은 FavControl.SelectItem(위치) → changeTrack → GameData.SetTargetKore → MainTrackList.ChangeTrack 경로로 고른다.
        // 켜진 FavControl이 없으면(타이틀 화면의 곡 목록 #1) 'Offline mode' 뒤의 새 목록(#2)을 기다린다.
        private static IEnumerator FindSongListUi(SelectionRun run)
        {
            float deadline = Time.realtimeSinceStartup + ListUiWaitSeconds;
            while (true)
            {
                if (!TryProbeSongListUi(run.List, run.Index, out run.Ui, out run.Position, out run.ItemCount, out string probeError))
                {
                    run.Fail($"곡 목록 UI(FavControl) 탐색 중 예외: {probeError}");
                    yield break;
                }
                if (run.Position >= 0) yield break;
                if (Time.realtimeSinceStartup >= deadline) break;
                var pollWait = WaitRealtime(ListUiPollSeconds);
                while (pollWait.MoveNext()) yield return pollWait.Current;
                if (run.Superseded()) yield break;
            }

            string reason = run.Ui == null
                ? "켜진 곡 목록 UI(FavControl)가 없습니다"
                : $"곡 목록 UI 항목 {run.ItemCount}개 중 커스텀 곡 블록을 찾지 못했습니다";
            MelonLogger.Msg($"[SmokeTest] {reason}. 타이틀 화면의 곡 목록일 수 있습니다 → Offline mode를 고른 뒤의 새 목록을 기다립니다({StuckListWaitSeconds:F0}초).");
            var uiWait = WaitForNewList(run.Generation);
            while (uiWait.MoveNext()) yield return uiWait.Current;
            if (run.Generation != _generation) run.Stopped = true; // 새 목록에서 다시 시작됨
            else run.Fail($"{reason}. {StuckListWaitSeconds:F0}초 동안 새 곡 목록도 오지 않았습니다.");
        }

        // 게임은 곡 목록에 들어온 뒤 FavControl.DelayedStart에서 정렬 복원 → InitializeList → 지난번 곡 FocusOnItem/SelectItem을 늦게 하고,
        // 그 뒤에야 플레이를 받는다(canEnterGameplay). 그 전에 고르면 복원 선택에 덮인다
        // (2026-12-19: 목록 준비 3초 뒤 고르자 활성 True → 10초 뒤 False). 사람처럼 화면이 자리 잡은 뒤 고른다.
        private static IEnumerator WaitUntilUiSettled(SelectionRun run)
        {
            float deadline = Time.realtimeSinceStartup + UiSettleWaitSeconds;
            while (Time.realtimeSinceStartup < deadline && !IsSongListUiSettled(run.Ui))
            {
                yield return null;
                if (run.Superseded()) yield break;
            }
            var settleWait = WaitRealtime(SettleExtraSeconds);
            while (settleWait.MoveNext()) yield return settleWait.Current;
            if (!run.Superseded()) MelonLogger.Msg($"[SmokeTest] 곡 목록 UI 준비 | {run.Describe()}");
        }

        // 고른 뒤 커스텀 곡 활성과 NowIndex(커스텀 블록)가 유지되는지 본다. 무언가가 선택을 되돌리면 다시 고른다.
        // Build 27472588은 곡 데이터를 FavControl.changeTrack → GameData.SetTargetKore로 따로 로드해
        // MainTrackList.hasKoreHandle이 True가 되지 않는다(2026-12-19, 선택 유지 30초 동안 계속 False) → 판정에서 뺐다(상태 줄에만 남김).
        private static IEnumerator SelectUntilHeld(SelectionRun run)
        {
            for (int attempt = 1; attempt <= MaxSelectAttempts; attempt++)
            {
                if (!TryInvokeSelectItem(run.Ui, run.Index, out run.Position, out run.ItemCount, out string selectError))
                {
                    run.Fail($"곡 선택(FavControl.SelectItem({run.Position})) 예외: {selectError}");
                    yield break;
                }
                if (run.Position < 0)
                {
                    run.Fail($"곡 목록 UI 항목 {run.ItemCount}개 중 커스텀 곡 블록을 찾지 못했습니다(시도 {attempt}).");
                    yield break;
                }
                MelonLogger.Msg($"[SmokeTest] 커스텀 곡 선택(시도 {attempt}/{MaxSelectAttempts}): 곡 목록 UI 위치 {run.Position}/{run.ItemCount} (커스텀 블록 {run.Index}) | {run.Describe()}");

                // 사람이 고른 뒤 플레이 버튼을 누르기까지의 여유(미디어·곡 데이터 로드). 그동안 선택이 되돌려지는지 본다.
                var holdWait = WaitRealtime(SelectionHoldSeconds);
                while (holdWait.MoveNext()) yield return holdWait.Current;
                if (run.Superseded() || IsCustomSelectionHeld(run.List, run.Index)) yield break;
                MelonLogger.Msg($"[SmokeTest] 선택이 유지되지 않았습니다(시도 {attempt}/{MaxSelectAttempts}) | {run.Describe()}");
            }
            run.Fail($"커스텀 곡(인덱스 {run.Index})을 {MaxSelectAttempts}번 골랐지만 선택이 유지되지 않았습니다 | {run.Describe()}");
        }

        // 사람이 누르는 플레이 버튼과 같은 경로: FavControl.GotoGameplayScene → DelayedSceneTransition → GameData.SaveGameData → SceneManger.GoToScene(로딩 씬).
        // 예전의 MainTrackList.GotoSceneData 직접 호출은 로딩 씬을 건너뛰어 사용자 경로와 달랐다(rationale §3-⑥ '한계').
        private static IEnumerator ConfirmPlay(SelectionRun run)
        {
            if (!TryConfirmPlay(run.Ui, run.List, out string playError))
            {
                run.Fail($"GotoGameplayScene 예외: {playError}");
                yield break;
            }

            // 플레이 버튼이 막히면(잠금·난이도·전환 중 가드) 씬이 바뀌지 않는다 → 시간 안에 인게임이 시작되지 않으면 FAIL.
            float deadline = Time.realtimeSinceStartup + PlayStartTimeoutSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_inGameProbeStarted) yield break;
                yield return null;
            }
            string state;
            try { state = run.Describe(); } catch { state = "?"; }
            run.Fail($"플레이 버튼 경로(GotoGameplayScene)를 불렀지만 {PlayStartTimeoutSeconds:F0}초 안에 인게임이 시작되지 않았습니다 | {state}");
        }
    }
}
