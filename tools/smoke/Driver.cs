using System;
using Il2Cppdizzylab.castor;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(Smoke.Driver), "smoke-offline", "1.0", "화영왕")]
[assembly: MelonGame]

namespace Smoke;

/// <summary>
/// 타이틀의 로그인 메뉴에서 "Offline mode" 버튼과 같은 <c>Intro_ctrl.GoToOfflineMode()</c>를 부른다.
/// 그 뒤(곡 고르기·플레이·판정)는 본 모드의 <c>SmokeTest=1</c>이 한다.
/// </summary>
public class Driver : MelonMod
{
    private float _next, _since = -1f;
    private int _calls;

    public override void OnUpdate()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _next || _calls >= 3) return;
        _next = now + 0.5f;
        try
        {
            Application.runInBackground = true;
            var intro = UnityEngine.Object.FindObjectOfType<Intro_ctrl>();
            if (intro == null || intro.isIntroFadePlaying) { _since = -1f; return; }
            if (_since < 0f) { _since = now; return; }
            if (now - _since < 15f) return;     // 타이틀 연출이 끝나고 메뉴가 뜰 때까지
            _calls++;
            _since = now;                       // 그래도 타이틀이면 15초 뒤 다시
            LoggerInstance.Msg($"[smoke] Offline mode 선택 ({_calls}회째)");
            intro.GoToOfflineMode();
        }
        catch (Exception ex)
        {
            _calls = 3;
            LoggerInstance.Error($"[smoke] {ex.GetType().Name}: {ex.Message}");
        }
    }
}
