using System.Collections.Generic;
using DEFLATE_custom_chart.Core;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public class SmokeNavigationTests
    {
        private static bool IsCustom(string id) => id == "custom-clone-id";

        [Fact]
        public void 커스텀_곡_ID가_있는_위치를_고른다()
        {
            var ids = new List<string> { "a", "b", "custom-clone-id", "d" };
            var trackIndices = new List<int> { 0, 1, 116, 3 };
            Assert.Equal(2, SmokeNavigation.FindCustomItemPosition(ids, trackIndices, 116, IsCustom));
        }

        [Fact]
        public void 정렬된_목록에서도_UI_위치를_돌려준다()
        {
            // 곡 목록 UI는 정렬 때문에 MainTrackList 순서와 다를 수 있다: UI 위치 0이 MainTrackList 116번 커스텀 곡.
            var ids = new List<string> { "custom-clone-id", "x", "y" };
            var trackIndices = new List<int> { 116, 0, 1 };
            Assert.Equal(0, SmokeNavigation.FindCustomItemPosition(ids, trackIndices, 116, IsCustom));
        }

        [Fact]
        public void ID를_못_읽으면_MainTrackList_인덱스로_찾는다()
        {
            var ids = new List<string> { null, "", null };
            var trackIndices = new List<int> { 5, 116, 7 };
            Assert.Equal(1, SmokeNavigation.FindCustomItemPosition(ids, trackIndices, 116, IsCustom));
        }

        [Fact]
        public void ID가_인덱스보다_우선한다()
        {
            var ids = new List<string> { "a", "custom-clone-id" };
            var trackIndices = new List<int> { 116, 3 };
            Assert.Equal(1, SmokeNavigation.FindCustomItemPosition(ids, trackIndices, 116, IsCustom));
        }

        [Fact]
        public void 없으면_음수를_돌려준다()
        {
            Assert.Equal(-1, SmokeNavigation.FindCustomItemPosition(new List<string> { "a" }, new List<int> { 0 }, 116, IsCustom));
            Assert.Equal(-1, SmokeNavigation.FindCustomItemPosition(new List<string>(), new List<int>(), 116, IsCustom));
            Assert.Equal(-1, SmokeNavigation.FindCustomItemPosition(null, null, -1, null));
        }
    }
}
