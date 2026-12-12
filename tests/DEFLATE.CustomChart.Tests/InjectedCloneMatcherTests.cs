using System.Collections.Generic;
using DEFLATE_custom_chart.Core;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    /// <summary>곡 목록에 이미 들어 있는 사본 ↔ hwa/ 곡 짝짓기 (InjectedCloneMatcher, v1.1.74).</summary>
    public class InjectedCloneMatcherTests
    {
        private sealed record Song(string Album, string Folder);

        private static Song Pick(IReadOnlyList<Song> songs, string album, string cloneName, HashSet<Song> matched)
        {
            var picked = InjectedCloneMatcher.Pick(songs, album, InjectedCloneMatcher.FolderNameFromClone(cloneName), s => s.Album, s => s.Folder, matched);
            if (picked != null) matched.Add(picked);
            return picked;
        }

        [Fact]
        public void 같은_제목_앨범의_곡이_둘이면_사본도_각각_짝지어_새로_만들_곡이_남지_않는다()
        {
            var a = new Song("앨범", "MySong (A 매퍼)");
            var b = new Song("앨범", "MySong (B 매퍼)");
            var matched = new HashSet<Song>(ReferenceEqualityComparer.Instance);

            // 곡 목록의 사본 순서가 스캔 순서와 달라도 폴더 이름으로 제 짝을 찾는다.
            Assert.Same(b, Pick(new[] { a, b }, "앨범", InjectedCloneMatcher.BuildCloneName("Track", b.Folder), matched));
            Assert.Same(a, Pick(new[] { a, b }, "앨범", InjectedCloneMatcher.BuildCloneName("Track", a.Folder), matched));
            Assert.Equal(2, matched.Count);
        }

        [Fact]
        public void 폴더_이름을_모르면_아직_짝짓지_않은_첫_곡을_고른다()
        {
            var a = new Song("앨범", "A");
            var b = new Song("앨범", "B");
            var matched = new HashSet<Song>(ReferenceEqualityComparer.Instance);
            Assert.Same(a, Pick(new[] { a, b }, "앨범", "이름이 바뀐 블록", matched));
            Assert.Same(b, Pick(new[] { a, b }, "앨범", "이름이 바뀐 블록", matched));
            Assert.Null(Pick(new[] { a, b }, "앨범", "이름이 바뀐 블록", matched));
        }

        [Fact]
        public void 앨범이_다르면_폴더_이름이_같아도_고르지_않고_앨범을_모르면_폴더로_고른다()
        {
            var a = new Song("1집", "MySong");
            var b = new Song("2집", "MySong");
            string clone = InjectedCloneMatcher.BuildCloneName("Track", "MySong");
            Assert.Same(b, Pick(new[] { a, b }, "2집", clone, new HashSet<Song>(ReferenceEqualityComparer.Instance)));
            Assert.Null(Pick(new[] { a, b }, "3집", clone, new HashSet<Song>(ReferenceEqualityComparer.Instance)));
            Assert.Same(a, Pick(new[] { a, b }, "", clone, new HashSet<Song>(ReferenceEqualityComparer.Instance)));
            Assert.Null(Pick(null, "2집", clone, new HashSet<Song>(ReferenceEqualityComparer.Instance)));
        }

        [Theory]
        [InlineData("Track_Custom_My Song", "My Song")]
        [InlineData("Track_Custom_My Song(Clone)(Clone)", "My Song")]
        [InlineData("Track_Custom_a_Custom_b", "a_Custom_b")] // 폴더 이름에 표식이 들어 있어도 첫 표식 기준
        [InlineData("Track_Custom_", null)]
        [InlineData("Track", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void 사본_이름에서_폴더_이름을_꺼낸다(string name, string expected)
        {
            Assert.Equal(expected, InjectedCloneMatcher.FolderNameFromClone(name));
        }

        [Fact]
        public void 사본_표식_판정()
        {
            Assert.True(InjectedCloneMatcher.IsCloneName(InjectedCloneMatcher.BuildCloneName("Track", "x")));
            Assert.False(InjectedCloneMatcher.IsCloneName("Track_custom_x"));
            Assert.False(InjectedCloneMatcher.IsCloneName(null));
        }
    }
}
