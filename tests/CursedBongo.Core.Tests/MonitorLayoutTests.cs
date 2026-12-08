using CursedBongo.Core;
using Xunit;

public class MonitorLayoutTests
{
    // The author's setup: left 1920x1200 raised 72px, laptop, right 1920x1080.
    static readonly IntRect L = IntRect.FromXYWH(-1920, -72, 1920, 1200);
    static readonly IntRect P = IntRect.FromXYWH(0, 0, 1920, 1200);
    static readonly IntRect R = IntRect.FromXYWH(1920, 0, 1920, 1080);
    static MonitorLayout Three() => new MonitorLayout(new[] { P, L, R }); // enumeration order is not spatial

    [Fact] public void Bounds_CoverAll() => Assert.Equal(new IntRect(-1920, -72, 3840, 1200), Three().Bounds);
    [Fact] public void IndexAt_OnMonitor() { Assert.Equal(0, Three().IndexAt(100, 100)); Assert.Equal(1, Three().IndexAt(-100, -50)); }
    [Fact] public void IndexAt_DeadSpace() => Assert.Equal(-1, Three().IndexAt(3000, 1150));
    [Fact] public void Clamp_DeadSpaceToNearest() => Assert.Equal((3000, 1079), Three().Clamp(3000, 1150));
    [Fact] public void Clamp_OnMonitorUnchanged() => Assert.Equal((10, 10), Three().Clamp(10, 10));
    [Fact] public void Neighbor_SideBySide() { var m = Three(); Assert.Equal(2, m.Neighbor(0, Dir.Right)); Assert.Equal(1, m.Neighbor(0, Dir.Left)); Assert.Equal(-1, m.Neighbor(2, Dir.Right)); }
    [Fact] public void Neighbor_Stacked()
    {
        var m = new MonitorLayout(new[] { IntRect.FromXYWH(0, 0, 1920, 1080), IntRect.FromXYWH(0, -1080, 1920, 1080) });
        Assert.Equal(1, m.Neighbor(0, Dir.Up)); Assert.Equal(0, m.Neighbor(1, Dir.Down)); Assert.Equal(-1, m.Neighbor(0, Dir.Left));
    }
    [Fact] public void Single_NoNeighbors()
    {
        var m = new MonitorLayout(new[] { P });
        foreach (Dir d in Enum.GetValues(typeof(Dir))) Assert.Equal(-1, m.Neighbor(0, d));
    }
    [Fact] public void RandomPoint_AlwaysOnAMonitor()
    {
        var m = Three(); var rng = new Random(1);
        for (int i = 0; i < 1000; i++) { var (x, y) = m.RandomPoint(rng, 50); Assert.NotEqual(-1, m.IndexAt(x, y)); }
    }
    [Fact] public void Empty_Throws() => Assert.Throws<ArgumentException>(() => new MonitorLayout(Array.Empty<IntRect>()));
    [Fact] public void DesktopToWindow_TopLeftOrigin()
    {
        var win = Three().Bounds;
        Assert.Equal((1920f, 1200f), MonitorLayout.DesktopToWindow(0, 0, win));
        Assert.Equal((0f, 1272f), MonitorLayout.DesktopToWindow(-1920, -72, win));
    }
    [Fact] public void WindowToDesktop_RoundTrips()
    {
        var win = Three().Bounds; var (ux, uy) = MonitorLayout.DesktopToWindow(123, 456, win);
        Assert.Equal((123f, 456f), MonitorLayout.WindowToDesktop(ux, uy, win));
    }
    [Fact] public void StretchShift_FromPrimary() => Assert.Equal((1920, 0), MonitorLayout.StretchShift(P, Three().Bounds));
    [Fact] public void StretchShift_FromRight() => Assert.Equal((3840, 120), MonitorLayout.StretchShift(R, Three().Bounds));
}
