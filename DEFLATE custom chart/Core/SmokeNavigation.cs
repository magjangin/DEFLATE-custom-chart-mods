using System;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 스모크 테스트가 곡 목록 커서를 커스텀 곡까지 옮길 때 쓰는 순수 계산(게임 타입 없음, 단위 테스트 대상).
    /// </summary>
    /// <remarks>
    /// Build <c>27472588</c>의 <c>MainTrackList.Next()</c>는 <c>NowIndex + 1 &lt; tracks.Length</c>일 때만 올리고,
    /// <c>Last()</c>는 <c>NowIndex &gt;= 1</c>일 때만 내린다(ISIL 확인, 2026-12-19). 목록 끝에서 반대쪽 끝으로 넘어가지 않는다.
    /// 그래서 '더 가까운 쪽'(순환 가정)으로 가면 0번에서 <c>Last()</c>가 헛돌아 커서가 멈춘다.
    /// 목표 쪽으로 곧게 가면 순환하는 목록에서도 순환하지 않는 목록에서도 도착한다.
    /// </remarks>
    public static class SmokeNavigation
    {
        /// <summary>다음 이동 방향: <c>+1</c>이면 <c>Next()</c>, <c>-1</c>이면 <c>Last()</c>, <c>0</c>이면 이미 도착.</summary>
        public static int Direction(int nowIndex, int targetIndex)
            => targetIndex > nowIndex ? 1 : targetIndex < nowIndex ? -1 : 0;

        /// <summary>이동 횟수 상한. 곧게 가면 최대 <c>trackCount - 1</c>번이 필요하므로 목록이 길어도 끝까지 갈 수 있게 한다.</summary>
        public static int MaxSteps(int baseSteps, int trackCount)
            => Math.Max(baseSteps, trackCount + 1);
    }
}
