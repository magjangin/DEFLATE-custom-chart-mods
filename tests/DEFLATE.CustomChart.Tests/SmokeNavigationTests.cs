using DEFLATE_custom_chart.Core;
using Xunit;

namespace DEFLATE_custom_chart.Tests
{
    public class SmokeNavigationTests
    {
        [Theory]
        [InlineData(0, 116, 1)]   // 목록 끝의 커스텀 곡: 순환하지 않는 목록(Build 27472588)에서는 Next()로만 갈 수 있다
        [InlineData(116, 0, -1)]
        [InlineData(5, 3, -1)]
        [InlineData(3, 5, 1)]
        [InlineData(7, 7, 0)]
        public void 목표_쪽으로_곧게_이동한다(int now, int target, int expected)
        {
            Assert.Equal(expected, SmokeNavigation.Direction(now, target));
        }

        [Fact]
        public void 순환하지_않는_목록에서_끝까지_도착한다()
        {
            // 게임 1.2 Build 27472588의 Next()/Last() 동작을 그대로 흉내 낸다(끝에서 넘어가지 않음).
            const int count = 117;
            const int target = count - 1;
            int now = 0;
            int steps = 0;
            int maxSteps = SmokeNavigation.MaxSteps(200, count);
            while (now != target && steps < maxSteps)
            {
                int direction = SmokeNavigation.Direction(now, target);
                if (direction > 0 && now + 1 < count) now++;
                else if (direction < 0 && now >= 1) now--;
                steps++;
            }

            Assert.Equal(target, now);
            Assert.Equal(count - 1, steps);
        }

        [Theory]
        [InlineData(200, 117, 200)]
        [InlineData(200, 500, 501)]
        public void 이동_상한은_목록_길이보다_작지_않다(int baseSteps, int count, int expected)
        {
            Assert.Equal(expected, SmokeNavigation.MaxSteps(baseSteps, count));
        }
    }
}
