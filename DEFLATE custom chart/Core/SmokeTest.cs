using System;
using System.Collections;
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
        private const float ConfirmDelaySeconds = 2f;
        private const float StepDelaySeconds = 0.3f;
        private const float KoreographyWaitSeconds = 10f;
        private const int MaxNavigationSteps = 200;
        private const int MaxStuckSteps = 15;
        // 1.2는 실행할 때 타이틀 화면에 로그인 메뉴(Login with dizzylab / Offline mode …)를 띄우고 선택을 기다릴 수 있다.
        // 그동안 곡 목록 #1(타이틀 배경용)은 커서가 움직이지 않는다. 사람이 메뉴를 고를 시간을 준다.
        // (Intro_ctrl.GoToOfflineMode를 자동 호출하지 않는 이유: 로그인/프로필 내부 동작을 모르는 채로 계정 상태를 바꿀 수 있음)
        private const float StuckListWaitSeconds = 180f;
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

        private static bool _silenceStarted;

        /// <summary>
        /// 스모크 테스트는 사람이 듣지 않는 점검이므로 게임 전체를 소리 없이 돌린다(v1.1.85~). 첫 씬이 열릴 때 한 번 시작합니다.
        /// 게임이 옵션을 적용하며 음량을 되돌릴 수 있어 계속 0으로 맞춥니다. 재생 자체는 그대로라 BGM 진행 판정에는 영향이 없습니다.
        /// 영상 자체 소리는 <see cref="AudioListener"/>를 거치지 않아 <c>VideoPlayer.Play</c>/<c>Prepare</c> 훅에서 따로 끕니다.
        /// </summary>
        public static void StartSilence()
        {
            if (!Enabled || _silenceStarted) return;
            _silenceStarted = true;
            MelonLogger.Msg("[SmokeTest] 소리 없이 진행합니다(SmokeTest=1인 동안 게임 전체 음소거).");
            MelonCoroutines.Start(KeepSilent());
        }

        private static IEnumerator KeepSilent()
        {
            while (true)
            {
                try
                {
                    if (AudioListener.volume != 0f) AudioListener.volume = 0f;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SmokeTest] 음소거 실패: {ex.Message}");
                    yield break;
                }
                yield return null;
            }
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

        /// <summary>사람이 타이틀 메뉴를 고를 때까지 새 곡 목록(세대 교체)을 최대 <see cref="StuckListWaitSeconds"/>초 기다립니다.</summary>
        private static IEnumerator WaitForNewList(int generation)
        {
            float until = Time.realtimeSinceStartup + StuckListWaitSeconds;
            while (Time.realtimeSinceStartup < until && generation == _generation) yield return null;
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

        private static IEnumerator SelectAndPlay(MainTrackList list, Func<MainTrackListBlock, bool> isCustomBlock, int generation)
        {
            MelonLogger.Msg($"[SmokeTest] 시작(#{generation}): 곡 목록에서 첫 커스텀 곡을 찾습니다.");
            var wait = WaitRealtime(SelectDelaySeconds);
            while (wait.MoveNext()) yield return wait.Current;
            if (Superseded(generation, list)) yield break;

            int index = -1;
            try
            {
                for (int i = 0; i < list.tracks.Length; i++)
                {
                    var block = list.tracks[i];
                    if (block != null && isCustomBlock(block)) { index = i; break; }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[SmokeTest] FAIL: 커스텀 곡 탐색 중 예외: {ex.Message}");
                yield break;
            }

            if (index < 0)
            {
                MelonLogger.Warning("[SmokeTest] FAIL: 곡 목록에 주입된 커스텀 곡이 없습니다 (곡 목록 주입 단계 실패).");
                yield break;
            }

            // 사용자 조작과 같은 경로(Next/Last → ChangeTrack → Koreography 비동기 로드)로 이동한다.
            // GoToTrack만 호출하면 currentKoreHandle이 채워지지 않아 GotoSceneData가 네이티브 NRE를 던진다(2026-11-20 확인).
            int maxSteps = MaxNavigationSteps;
            try { maxSteps = SmokeNavigation.MaxSteps(MaxNavigationSteps, list.tracks.Length); } catch { }
            int steps = 0;
            int lastIndex = int.MinValue;
            int stuckSteps = 0;
            while (steps < maxSteps)
            {
                int now;
                try
                {
                    now = list.NowIndex;
                    if (now == index) break;

                    stuckSteps = now == lastIndex ? stuckSteps + 1 : 0;
                    lastIndex = now;
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SmokeTest] FAIL: 곡 이동(Next/Last) 예외: {ex.Message}");
                    yield break;
                }

                // 커서가 움직이지 않는 목록: 게임 시작 직후의 인트로용 첫 목록이 정상적으로 이렇다(약 25초 뒤 두 번째 목록이 온다).
                // 이동을 멈추고 새 목록(세대 교체)을 기다리고, 끝내 안 오면 원인 힌트와 함께 FAIL한다(200회 헛이동 대신).
                if (stuckSteps >= MaxStuckSteps)
                {
                    MelonLogger.Msg($"[SmokeTest] 곡 목록 커서가 움직이지 않습니다. 타이틀 로그인 메뉴가 떠 있으면 'Offline mode'를 골라 주세요({StuckListWaitSeconds:F0}초 대기).");
                    var stuckWait = WaitForNewList(generation);
                    while (stuckWait.MoveNext()) yield return stuckWait.Current;
                    if (generation != _generation) yield break; // 새 목록에서 다시 시작됨
                    MelonLogger.Warning($"[SmokeTest] FAIL: 곡 목록 커서가 {lastIndex}에서 움직이지 않고 {StuckListWaitSeconds:F0}초 동안 새 곡 목록도 오지 않았습니다. "
                        + "타이틀 화면의 로그인 메뉴에서 선택을 기다리는 중일 수 있습니다 → 'Offline mode'(또는 로그인)를 고르면 새 곡 목록에서 테스트가 다시 시작됩니다.");
                    yield break;
                }

                try
                {
                    int count = list.tracks.Length;
                    if (count <= 0)
                    {
                        MelonLogger.Warning("[SmokeTest] FAIL: 곡 목록이 비어 이동할 수 없습니다.");
                        yield break;
                    }
                    // Build 27472588부터 Next()/Last()가 목록 끝에서 반대쪽으로 넘어가지 않는다(SmokeNavigation 참고).
                    // 예전의 '가까운 쪽' 선택은 0번에서 Last()가 헛돌아 커서가 멈췄다(2026-12-19 스모크 FAIL) → 목표 쪽으로 곧게 간다.
                    if (SmokeNavigation.Direction(now, index) > 0) list.Next(); else list.Last();
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[SmokeTest] FAIL: 곡 이동(Next/Last) 예외: {ex.Message}");
                    yield break;
                }
                steps++;
                var stepWait = WaitRealtime(StepDelaySeconds);
                while (stepWait.MoveNext()) yield return stepWait.Current;
                if (Superseded(generation, list)) yield break;
            }

            // 반복기(코루틴) 안의 IL2CPP 읽기는 try 밖에서 예외가 나면 코루틴 전체가 PASS/FAIL 줄 없이 끝난다(v1.1.32 보호).
            int finalIndex = int.MinValue;
            try { if (list != null) finalIndex = list.NowIndex; } catch { }
            if (finalIndex != index)
            {
                MelonLogger.Warning($"[SmokeTest] FAIL: {steps}회 이동 후에도 커스텀 곡(인덱스 {index})에 도달하지 못했습니다.");
                yield break;
            }
            MelonLogger.Msg($"[SmokeTest] 커스텀 곡 선택: 인덱스 {index} ({steps}회 이동) | 커스텀 곡 활성: {HwaAssetManager.IsTargetTrackActive}");

            // 선택 곡 Koreography 핸들이 준비될 때까지 대기
            float deadline = Time.realtimeSinceStartup + KoreographyWaitSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (generation != _generation) yield break;
                bool ready = false;
                try { ready = list != null && list.hasKoreHandle; } catch { }
                if (ready) break;
                yield return null;
            }

            // 타이틀 배경용 목록(#1)에서는 Build 27472588부터 커서는 움직이지만(순환 없는 Next/Last 대응 후) 곡 데이터가 로드되지 않는다.
            // 그 상태로 GotoSceneData를 부르면 네이티브 NullReferenceException이 난다(2026-12-19, 핸들 False·커스텀 곡 활성 False).
            // 예전 PASS는 모두 둘 다 True였다 → 둘 중 하나라도 아니면 플레이를 확정하지 않고 'Offline mode' 뒤의 새 목록(#2)을 기다린다.
            bool handleReady = false;
            try { handleReady = list != null && list.hasKoreHandle; } catch { }
            bool customActive = HwaAssetManager.IsTargetTrackActive;
            if (!handleReady || !customActive)
            {
                MelonLogger.Msg($"[SmokeTest] 커스텀 곡으로 옮겼지만 곡 데이터가 준비되지 않았습니다(Koreography 핸들 {handleReady}, 커스텀 곡 활성 {customActive}). "
                    + $"타이틀 화면의 곡 목록일 수 있습니다 → 로그인 메뉴가 떠 있으면 'Offline mode'를 골라 주세요({StuckListWaitSeconds:F0}초 대기).");
                var titleWait = WaitForNewList(generation);
                while (titleWait.MoveNext()) yield return titleWait.Current;
                if (generation != _generation) yield break; // 새 목록에서 다시 시작됨
                MelonLogger.Warning($"[SmokeTest] FAIL: 커스텀 곡(인덱스 {index})으로 옮겼지만 Koreography 핸들 {handleReady} · 커스텀 곡 활성 {customActive}이고 "
                    + $"{StuckListWaitSeconds:F0}초 동안 새 곡 목록도 오지 않았습니다. 플레이 확정(GotoSceneData)은 호출하지 않았습니다.");
                yield break;
            }

            var confirmWait = WaitRealtime(ConfirmDelaySeconds);
            while (confirmWait.MoveNext()) yield return confirmWait.Current;
            if (Superseded(generation, list)) yield break;

            try
            {
                _playConfirmed = true;
                MelonLogger.Msg($"[SmokeTest] 플레이 확정(GotoSceneData) 호출 | Koreography 핸들 준비: {list.hasKoreHandle} | 커스텀 곡 활성: {HwaAssetManager.IsTargetTrackActive}");
                list.GotoSceneData();
            }
            catch (Exception ex)
            {
                _playConfirmed = false;
                MelonLogger.Warning($"[SmokeTest] FAIL: GotoSceneData 예외: {ex.Message}");
            }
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
                var vp = controller.videoPlayer;
                string videoUrl = vp != null ? vp.url : null;
                bool bgaOk = string.IsNullOrEmpty(HwaAssetManager.BgaFileUrl)
                    || string.Equals(videoUrl, HwaAssetManager.BgaFileUrl, StringComparison.Ordinal);
                int activeNotes = controller.activeNotes != null ? controller.activeNotes.Count : -1;

                bool contextOk = HwaAssetManager.IsInGameplayContext && !HwaAssetManager.IsInSongSelectContext;
                string videoAudio = vp != null ? vp.audioOutputMode.ToString() : "없음";

                bool pass = customActive && bgmIsCustom && bgmPlaying && bgmAdvancing && notesOk && bgaOk && contextOk;

                string clipName = audio != null && audio.clip != null ? audio.clip.name : "null";
                string detail = $"커스텀 곡 활성={customActive} | BGM 커스텀={bgmIsCustom}('{clipName}') 재생중={bgmPlaying} t={t1:F1}→{t2:F1}s{(bgmAdvancing ? "" : " 멈춤!")}"
                    + $" | BMS 노트 주입 {_injectedLaneEvents}개/{_injectedLanes}레인 (차트 {chartNotes}개{(notesOk ? "" : " ≠ 중복/누락!")}) · 라인바 {_injectedLineBars}개 · 드롭 {_injectedDropEvents}개 | 게임 AllNoteCount {allNoteCount} | 활성 노트 {activeNotes}"
                    + $" | BGA={(bgaOk ? "OK" : $"불일치('{videoUrl}')")} 영상오디오={videoAudio}"
                    + $" | 컨텍스트={(contextOk ? "인게임" : "곡선택 잔류!")}"
                    + DescribeHookFailures();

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
