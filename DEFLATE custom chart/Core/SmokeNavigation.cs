using System;
using System.Collections.Generic;

namespace DEFLATE_custom_chart.Core
{
    /// <summary>
    /// 스모크 테스트가 커스텀 곡을 고를 때 쓰는 순수 계산(게임 타입 없음, 단위 테스트 대상).
    /// </summary>
    /// <remarks>
    /// Build <c>27472588</c>에서 모드의 커스텀 곡 활성은 <c>TrackListBlockCtrl.SetSelected</c> Postfix에서 켜지는데,
    /// 게임은 이 메서드를 곡 목록 UI(<c>FavControl.SelectItem</c> 등)에서만 부른다. <c>MainTrackList.Next()</c>/<c>Last()</c>로 커서를 옮기면
    /// 커스텀 곡이 켜지지 않는다(ISIL 확인, 2026-12-19). 그래서 스모크 테스트는 <c>FavControl.items</c>에서 커스텀 곡 블록의 위치를 찾아
    /// <c>FavControl.SelectItem(위치)</c>를 부른다. 사용자가 목록에서 고르는 것과 같은 경로다.
    /// </remarks>
    public static class SmokeNavigation
    {
        /// <summary>
        /// <c>FavControl.items</c> 순서대로 받은 블록의 <c>UniqueID</c>와 <c>IndexInTrackList</c>로 커스텀 곡 블록의 위치를 돌려준다.
        /// 커스텀 곡 ID로 찾으면 그 위치(모드가 <c>SetSelected</c>에서 커스텀 곡을 켜는 판정과 같음), 없으면 <c>IndexInTrackList</c>가
        /// <c>MainTrackList</c>의 커스텀 블록 인덱스와 같은 위치, 둘 다 없으면 <c>-1</c>.
        /// </summary>
        public static int FindCustomItemPosition(
            IReadOnlyList<string> uniqueIds,
            IReadOnlyList<int> trackIndices,
            int customTrackIndex,
            Func<string, bool> isCustomTrackId)
        {
            if (uniqueIds != null && isCustomTrackId != null)
            {
                for (int i = 0; i < uniqueIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(uniqueIds[i]) && isCustomTrackId(uniqueIds[i])) return i;
                }
            }
            if (trackIndices != null && customTrackIndex >= 0)
            {
                for (int i = 0; i < trackIndices.Count; i++)
                {
                    if (trackIndices[i] == customTrackIndex) return i;
                }
            }
            return -1;
        }
    }
}
