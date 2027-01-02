using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DEFLATE_custom_chart.Core.Wrapper;
using Il2Cppdizzylab.castor;
using MelonLoader;
using UnityEngine;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 무인 스모크 테스트 (config.txt <c>SmokeTest=1</c>).
    ///
    /// 게임 업데이트 직후 "곡 목록 주입 → 커스텀 곡 선택 → 로딩 → 인게임 BMS 노트/BGM/BGA 주입"까지의
    /// 핵심 파이프라인을 사람 손 없이 한 번에 돌려보고, 결과를 <c>[SmokeTest] PASS/FAIL</c> 한 줄로 로그에 남깁니다.
    /// 게임 실행 1회당 1번만 동작하며(결과 화면 후 곡 목록 복귀 시 재실행 방지), 테스트 곡은 오토플레이로 진행됩니다.
    ///
    /// 실행: config.txt에 <c>SmokeTest=1</c> → <c>Start-Process "steam://rungameid/3921360"</c> →
    /// <c>Latest.log</c>에서 <c>[SmokeTest]</c> 검색. 끝나면 <c>SmokeTest=0</c>으로 되돌릴 것.
    /// </summary>
    public static class SmokeTest
    {
        private const float SelectDelaySeconds = 3f;
        // 곡 목록 UI(FavControl)가 켜지고 항목이 채워질 때까지 기다리는 시간과 다시 찾는 간격.
        private const float ListUiWaitSeconds = 10f;
        private const float ListUiPollSeconds = 0.5f;
        // 곡 목록 UI가 지난번 곡 복원·애니메이션을 끝내고 플레이를 받을 때까지 기다리는 최대 시간, 그 뒤 덧붙이는 여유, 선택 재시도 횟수.
        private const float UiSettleWaitSeconds = 20f;
        private const float SettleExtraSeconds = 1f;
        private const int MaxSelectAttempts = 3;
        // 고른 뒤 플레이 버튼을 누르기 전 여유(미디어·곡 데이터 로드), 플레이 버튼 뒤 인게임 시작까지 기다리는 최대 시간.
        private const float SelectionHoldSeconds = 3f;
        private const float PlayStartTimeoutSeconds = 30f;
        // 1.2는 실행할 때 타이틀 화면에 로그인 메뉴(Login with dizzylab / Offline mode …)를 띄우고 선택을 기다릴 수 있다.
        // 그동안 곡 목록 #1(타이틀 배경용)에는 켜진 곡 목록 UI가 없거나 곡 데이터가 로드되지 않는다.
        // SmokeTest=1일 때만 ChooseOfflineMode가 'Offline mode'를 대신 고르고, 새 목록(#2)을 이 시간까지 기다린다.
        private const float StuckListWaitSeconds = 180f;
        // 타이틀 연출이 끝나고 로그인 메뉴가 뜰 때까지 두는 여유(그래도 타이틀이면 이 간격으로 다시), 다시 고르는 최대 횟수, 살피는 간격.
        private const float LoginMenuWaitSeconds = 15f;
        private const int MaxOfflineAttempts = 3;
        private const float LoginMenuPollSeconds = 0.5f;
        private const float InGameProbeSeconds = 12f;
        private const float BgmProgressSeconds = 1f;

        // 게임은 시작 직후 MainTrackList를 두 번 만든다(인트로 → 곡 목록 재로드). 새 목록이 오면 세대를 올려
        // 이전 목록에서 돌던 실행을 조용히 폐기하고 새 목록에서 다시 시작한다. 플레이 확정 후에는 다시 돌지 않는다.
        private static int _generation;
        private static bool _playConfirmed;
        private static bool _inGameProbeStarted;
        private static int _injectedLaneEvents;
        private static int _injectedLanes;
        private static int _injectedLineBars;
        private static int _injectedDropEvents;

        public static bool Enabled => ModConfig.Instance.SmokeTest;

        /// <summary>스모크 테스트가 이번 실행에서 커스텀 곡 플레이를 시작시켰는지 (오토플레이 강제 판단용).</summary>
        public static bool IsRunning => Enabled && _playConfirmed;

        private static bool _unattendedStarted;

        /// <summary>
        /// 첫 씬이 열릴 때 한 번, 사람 손 없이 도는 데 필요한 두 가지를 시작합니다: 게임 전체 음소거와 로그인 메뉴 고르기.
        /// <c>SmokeTest=0</c>(기본)이면 아무것도 하지 않습니다.
        /// </summary>
        public static void StartUnattended()
        {
            if (!Enabled || _unattendedStarted) return;
            _unattendedStarted = true;
            MelonLogger.Msg("[SmokeTest] 소리 없이 진행합니다(SmokeTest=1인 동안 게임 전체 음소거).");
            MelonCoroutines.Start(KeepSilent());
            MelonCoroutines.Start(ChooseOfflineMode());
        }

        /// <summary>
        /// 스모크 테스트는 사람이 듣지 않는 점검이므로 게임 전체를 소리 없이 돌린다(v1.1.85~).
        /// 게임이 옵션을 적용하며 음량을 되돌릴 수 있어 계속 0으로 맞춥니다. 재생 자체는 그대로라 BGM 진행 판정에는 영향이 없습니다.
        /// 영상 자체 소리는 <see cref="AudioListener"/>를 거치지 않아 <c>VideoPlayer.Play</c>/<c>Prepare</c> 훅에서 따로 끕니다.
        /// 다른 창을 쓰는 동안에도 멈추지 않도록 백그라운드 실행도 함께 켜 둡니다.
        /// </summary>
        private static IEnumerator KeepSilent()
        {
            while (true)
            {
                try
                {
                    if (AudioListener.volume != 0f) AudioListener.volume = 0f;
                    if (!Application.runInBackground) Application.runInBackground = true;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SmokeTest] 음소거 실패: {ex.Message}");
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>
        /// 타이틀에 로그인 메뉴가 남아 있으면 "Offline mode" 버튼과 같은 <c>Intro_ctrl.GoToOfflineMode()</c>를 부릅니다.
        /// 온라인으로 하려던 사용자를 방해하지 않도록 <c>SmokeTest=1</c>일 때만 돌고, 곡 플레이를 시작하면 끝납니다.
        /// </summary>
        private static IEnumerator ChooseOfflineMode()
        {
            float readySince = -1f;
            int attempts = 0;
            while (attempts < MaxOfflineAttempts && !_playConfirmed)
            {
                try
                {
                    float now = Time.realtimeSinceStartup;
                    if (!IsTitleReady()) readySince = -1f;
                    else if (readySince < 0f) readySince = now;
                    else if (now - readySince >= LoginMenuWaitSeconds)
                    {
                        attempts++;
                        readySince = now;
                        MelonLogger.Msg($"[SmokeTest] 타이틀에서 Offline mode를 고릅니다({attempts}/{MaxOfflineAttempts}).");
                        PressOfflineMode();
                    }
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SmokeTest] Offline mode를 고르지 못했습니다(메뉴가 떠 있으면 직접 골라 주세요): {ex.GetType().Name}: {ex.Message}");
                    yield break;
                }
                var wait = WaitRealtime(LoginMenuPollSeconds);
                while (wait.MoveNext()) yield return wait.Current;
            }
        }

        // Intro_ctrl을 직접 쓰는 코드는 두 메서드에만 둔다. 게임 업데이트로 타입이 바뀌면 부를 때 예외가 나 위의 catch가 받는다.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsTitleReady()
        {
            var intro = UnityEngine.Object.FindObjectOfType<Intro_ctrl>();
            return intro != null && !intro.isIntroFadePlaying;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PressOfflineMode()
        {
            var intro = UnityEngine.Object.FindObjectOfType<Intro_ctrl>();
            if (intro != null) intro.GoToOfflineMode();
        }

        /// <summary>곡 목록 준비 완료 시 호출. 첫 커스텀 곡을 선택하고 플레이를 시작합니다.</summary>
        public static void OnSongListReady(MainTrackList list, Func<MainTrackListBlock, bool> isCustomBlock)
        {
            if (!Enabled || _playConfirmed || list == null || isCustomBlock == null) return;
            int generation = ++_generation;
            MelonCoroutines.Start(SelectAndPlay(list, isCustomBlock, generation));
        }

        /// <summary>
        /// 인게임 진입 직전(RhythmGameController.Start Prefix) 호출: 레인·라인바 주입 집계를 곡 단위로 초기화합니다.
        /// 예전에는 실행 내내 누적돼, 스모크 판정 전에 다른 곡(사용자 경로 플레이 등)이 한 번 돌면 "1104개/18레인 ≠ 552"로 거짓 FAIL했다(2026-11-24).
        /// </summary>
        public static void OnGameplayStarting()
        {
            _injectedLaneEvents = 0;
            _injectedLanes = 0;
            _injectedLineBars = 0;
            _injectedDropEvents = 0;
        }

        public static void RecordLaneInjection(int eventCount)
        {
            if (!Enabled) return;
            _injectedLanes++;
            _injectedLaneEvents += eventCount;
        }

        public static void RecordLineBarInjection(int eventCount)
        {
            if (!Enabled) return;
            _injectedLineBars += eventCount;
        }

        public static void RecordDropInjection(int eventCount)
        {
            if (!Enabled) return;
            _injectedDropEvents = eventCount;
        }

        /// <summary>인게임 진입 시 호출. 일정 시간 뒤 BGM/BGA/노트 주입 상태를 점검해 PASS/FAIL을 기록합니다.</summary>
        public static void OnInGameStart(RhythmGameController controller)
        {
            if (!IsRunning || _inGameProbeStarted || controller == null) return;
            _inGameProbeStarted = true;
            MelonCoroutines.Start(ProbeInGame(controller));
        }

        private static IEnumerator WaitRealtime(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>타이틀 메뉴에서 넘어갈 때까지 새 곡 목록(세대 교체)을 최대 <see cref="StuckListWaitSeconds"/>초 기다립니다.</summary>
        private static IEnumerator WaitForNewList(int generation)
        {
            float until = Time.realtimeSinceStartup + StuckListWaitSeconds;
            while (Time.realtimeSinceStartup < until && generation == _generation) yield return null;
        }

        /// <summary>이 곡 목록(MainTrackList)을 다루는 켜진 곡 목록 UI(FavControl). 없거나 다른 목록의 UI뿐이면 null.</summary>
        private static FavControl FindSongListUi(MainTrackList list)
        {
            if (list == null) return null;
            var all = UnityEngine.Object.FindObjectsOfType<FavControl>();
            if (all == null) return null;
            for (int i = 0; i < all.Length; i++)
            {
                var ui = all[i];
                if (ui == null || !ui.isActiveAndEnabled) continue;
                try
                {
                    var owner = ui.mainTrackList;
                    // 필드를 못 읽으면(null) 켜진 UI를 그대로 쓰고, 읽었는데 다른 목록이면 건너뛴다.
                    if (owner == null || owner.Pointer == list.Pointer) return ui;
                }
                catch
                {
                    // 파괴 중이거나 Pointer 접근이 실패한 UI는 건너뛴다.
                }
            }
            return null;
        }

        /// <summary>곡 목록 UI가 복원·이동을 끝내고 플레이를 받는 상태인지. 필드를 못 읽으면 준비된 것으로 봅니다.</summary>
        private static bool IsSongListUiSettled(FavControl ui)
        {
            try
            {
                return ui != null && ui.canEnterGameplay && !ui.isRestoringFromScene && !ui.isMoving && !ui.isTransitioningToGameplay;
            }
            catch
            {
                return true;
            }
        }

        /// <summary>커스텀 곡이 활성이고 MainTrackList 커서도 커스텀 블록에 있는지.</summary>
        private static bool IsCustomSelectionHeld(MainTrackList list, int customTrackIndex)
        {
            int now = int.MinValue;
            try { if (list != null) now = list.NowIndex; } catch { }
            return HwaAssetManager.IsTargetTrackActive && now == customTrackIndex;
        }

        /// <summary>선택 상태를 한 줄로(다음 실행에서 무엇이 선택을 되돌렸는지 보기 위함).</summary>
        private static string DescribeSelectionState(FavControl ui, MainTrackList list)
        {
            string Read(Func<object> get) { try { return get()?.ToString() ?? "null"; } catch { return "?"; } }
            return $"NowIndex {Read(() => list.NowIndex)} · 커스텀 곡 활성 {HwaAssetManager.IsTargetTrackActive} · 핸들 {Read(() => list.hasKoreHandle)}"
                + $" · canEnterGameplay {Read(() => ui.canEnterGameplay)} · isRestoringFromScene {Read(() => ui.isRestoringFromScene)}"
                + $" · isMoving {Read(() => ui.isMoving)} · isLoadingMedia {Read(() => ui.isLoadingMedia)}";
        }

        /// <summary>FavControl.items에서 커스텀 곡 블록의 위치(<c>SelectItem</c> 인자)를 찾습니다. 판정은 <see cref="SmokeNavigation"/>.</summary>
        private static int FindCustomItemPosition(FavControl ui, int customTrackIndex, out int itemCount)
        {
            itemCount = 0;
            var items = ui.items;
            if (items == null) return -1;
            itemCount = items.Count;
            var ids = new List<string>(itemCount);
            var trackIndices = new List<int>(itemCount);
            for (int i = 0; i < itemCount; i++)
            {
                string id = null;
                int trackIndex = -1;
                try
                {
                    var item = items[i];
                    var ctrl = item != null ? item.GetComponent<TrackListBlockCtrl>() : null;
                    if (ctrl != null)
                    {
                        id = Il2CppReflectionHelper.GetValueResilient(ctrl, () => ctrl.UniqueID, "UniqueID", MemberFallbacks.TrackList.BlockCtrlUniqueId, string.Empty);
                        try { trackIndex = ctrl.IndexInTrackList; } catch { }
                    }
                }
                catch { }
                ids.Add(id);
                trackIndices.Add(trackIndex);
            }
            return SmokeNavigation.FindCustomItemPosition(ids, trackIndices, customTrackIndex, trackId => CustomSongLibrary.FindByTrackID(trackId) != null);
        }

        /// <summary>더 새 곡 목록이 생겼거나 현재 목록이 파괴되었으면 이 실행을 조용히 종료해야 합니다.</summary>
        private static bool Superseded(int generation, MainTrackList list)
        {
            if (generation != _generation) return true;
            bool gone;
            try { gone = list == null || list.tracks == null; } catch { gone = true; }
            if (gone) MelonLogger.Msg("[SmokeTest] 곡 목록이 교체되었습니다. 새 목록이 준비되면 다시 시작합니다.");
            return gone;
        }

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

        private static bool EvaluateInGameProbe(RhythmGameController controller, float t1, out string detail)
        {
            var audio = controller.audioCom;
            var customClip = HwaAssetManager.CustomBgmClip;
            bool customActive = HwaAssetManager.IsTargetTrackActive;
            bool bgmIsCustom = audio != null && customClip != null && audio.clip == customClip;
            bool bgmPlaying = audio != null && audio.isPlaying && !audio.mute;
            float t2 = audio != null ? audio.time : -1f;
            bool bgmAdvancing = t1 >= 0f && t2 - t1 >= BgmProgressSeconds * 0.5f;
            int currentDiff = HwaAssetManager.ReadGameDataDifficulty(controller.gameData, 1);
            var activeChart = HwaAssetManager.GetLoadedBmsChart(currentDiff) ?? HwaAssetManager.LoadedBmsChart;
            bool hasChart = activeChart != null;
            int chartNotes = hasChart && activeChart.Notes != null ? activeChart.Notes.Count : 0;
            // 노트 하나는 정확히 한 레인(또는 드롭)에만 들어가야 한다(하이햇/킥·스네어 양쪽 복제 회귀 검사).
            int totalInjectedNotes = _injectedLaneEvents + _injectedDropEvents;
            bool notesOk = !hasChart || (totalInjectedNotes > 0 && totalInjectedNotes == chartNotes);
            int allNoteCount = -1;
            try { allNoteCount = controller.AllNoteCount; } catch { }
            string videoUrl = null;
            string videoAudio = "없음";
            try
            {
                var vp = controller.videoPlayer;
                if (vp != null)
                {
                    videoUrl = vp.url;
                    videoAudio = vp.audioOutputMode.ToString();
                }
            }
            catch { }
            bool bgaOk = string.IsNullOrEmpty(HwaAssetManager.BgaFileUrl)
                || string.Equals(videoUrl, HwaAssetManager.BgaFileUrl, StringComparison.Ordinal);
            int activeNotes = -1;
            try { if (controller.activeNotes != null) activeNotes = controller.activeNotes.Count; } catch { }

            bool contextOk = HwaAssetManager.IsInGameplayContext && !HwaAssetManager.IsInSongSelectContext;

            string clipName = audio != null && audio.clip != null ? audio.clip.name : "null";
            detail = $"커스텀 곡 활성={customActive} | BGM 커스텀={bgmIsCustom}('{clipName}') 재생중={bgmPlaying} t={t1:F1}→{t2:F1}s{(bgmAdvancing ? "" : " 멈춤!")}"
                + $" | BMS 노트 주입 {_injectedLaneEvents}개/{_injectedLanes}레인 (차트 {chartNotes}개{(notesOk ? "" : " ≠ 중복/누락!")}) · 라인바 {_injectedLineBars}개 · 드롭 {_injectedDropEvents}개 | 게임 AllNoteCount {allNoteCount} | 활성 노트 {activeNotes}"
                + $" | BGA={(bgaOk ? "OK" : $"불일치('{videoUrl}')")} 영상오디오={videoAudio}"
                + $" | 컨텍스트={(contextOk ? "인게임" : "곡선택 잔류!")}"
                + DescribeHookFailures();

            return customActive && bgmIsCustom && bgmPlaying && bgmAdvancing && notesOk && bgaOk && contextOk;
        }

        private static IEnumerator ProbeInGame(RhythmGameController controller)
        {
            var wait = WaitRealtime(InGameProbeSeconds);
            while (wait.MoveNext()) yield return wait.Current;

            if (controller == null)
            {
                MelonLogger.Warning("[SmokeTest] FAIL: 점검 전에 인게임 컨트롤러가 사라졌습니다.");
                yield break;
            }

            // BGM이 실제로 흘러가는지(멈춘 스트리밍·음소거 클립 검출): 1초 간격으로 재생 위치를 두 번 읽는다.
            float t1 = -1f;
            try { if (controller.audioCom != null) t1 = controller.audioCom.time; } catch { }
            var progressWait = WaitRealtime(BgmProgressSeconds);
            while (progressWait.MoveNext()) yield return progressWait.Current;

            try
            {
                if (controller == null)
                {
                    MelonLogger.Warning("[SmokeTest] FAIL: 점검 전에 인게임 컨트롤러가 사라졌습니다.");
                    yield break;
                }

                bool pass = EvaluateInGameProbe(controller, t1, out string detail);
                if (pass) MelonLogger.Msg($"[SmokeTest] PASS — {detail}");
                else MelonLogger.Warning($"[SmokeTest] FAIL — {detail}");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SmokeTest] FAIL: 인게임 점검 중 예외: {ex.Message}");
            }
        }

        /// <summary>
        /// SafePatcher가 적용하지 못한 훅을 결과 줄에 붙인다. 게임 업데이트 뒤 PASS여도 일부 기능(예: 드롭·세이브 차단)이 빠졌을 수 있어
        /// 로그 첫머리의 요약을 따로 찾지 않고 한 줄에서 판단하게 한다(판정에는 영향 없음, v1.1.35).
        /// </summary>
        private static string DescribeHookFailures()
        {
            var report = SafePatcher.LastReport;
            if (report == null) return string.Empty;
            if (report.Failed.Count == 0) return $" | 훅 실패 0 (적용 {report.Applied})";
            return $" | 훅 실패 {report.Failed.Count}개: {string.Join(", ", report.Failed)}";
        }
    }
}
