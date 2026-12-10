using System.Collections.Generic;
using CursedBongo.Core;
using Xunit;

namespace CursedBongo.Core.Tests
{
    public class PlatformTests
    {
        [Fact]
        public void FrontWindowHidesThePartOfAnEdgeBehindIt()
        {
            var windows = new List<IntRect>
            {
                new IntRect(300, 50, 500, 400), // in front, covers row 100 from x 300 to 500
                new IntRect(0, 100, 1000, 600),
            };
            var tops = Platforms.VisibleTops(windows, 40);
            Assert.Contains((0, 300, 500, 50), tops);
            Assert.Contains((1, 0, 300, 100), tops);
            Assert.Contains((1, 500, 1000, 100), tops);
            Assert.Equal(3, tops.Count);
        }

        [Fact]
        public void WindowBelowTheRowDoesNotHideIt()
        {
            var windows = new List<IntRect> { new IntRect(0, 200, 1000, 600), new IntRect(0, 100, 1000, 600) };
            Assert.Equal(2, Platforms.VisibleTops(windows, 40).Count);
        }

        [Fact]
        public void JumpLandsOnTheTarget()
        {
            var plats = new List<Platform> { new Platform(7, 580, 620, 300) };
            var w = new PlatformWalker(100, 100);
            var (vx, vy) = Platforms.JumpTo(100, 100, 600, 300, w.Gravity, 120);
            w.Jump(vx, vy);
            for (int i = 0; i < 600 && w.Airborne; i++) w.Step(1 / 120f, plats, 0);
            Assert.Equal(7, w.On);
            Assert.InRange(w.X, 580, 620);
            Assert.Equal(300, w.Y);
        }

        [Fact]
        public void WalksOffTheEndFallsAndRidesAMovingPlatform()
        {
            var plats = new List<Platform> { new Platform(1, 0, 100, 500), new Platform(2, 0, 400, 200) };
            var w = new PlatformWalker(50, 500);
            w.Jump(0, 0);
            w.Step(0.01f, plats, 0); // lands on 1
            Assert.Equal(1, w.On);
            w.Vx = 300;
            for (int i = 0; i < 300 && w.On != 2; i++) w.Step(1 / 60f, plats, 0);
            Assert.Equal(2, w.On);

            plats[1] = new Platform(2, 50, 450, 260); // the window got dragged up
            w.Vx = 0;
            w.Step(1 / 60f, plats, 0);
            Assert.Equal(260, w.Y);
        }

        [Fact]
        public void FallsToTheFloorWhenNothingIsBelow()
        {
            var w = new PlatformWalker(50, 500);
            w.Jump(0, 0);
            for (int i = 0; i < 300 && w.Airborne; i++) w.Step(1 / 60f, new List<Platform>(), 40);
            Assert.Equal(PlatformWalker.FloorId, w.On);
            Assert.Equal(40, w.Y);
        }
    }
}
