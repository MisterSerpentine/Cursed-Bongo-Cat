using CursedBongo.Core;
using Xunit;

public class SessionAndRulesTests
{
    static string TempPath() { var p = Path.GetTempFileName(); File.Delete(p); return p; }

    [Fact] public void Load_Missing_Defaults() => Assert.Equal(0, SessionMemory.Load(TempPath()).Sessions);

    [Fact]
    public void RoundTrip()
    {
        var p = TempPath();
        var s = new SessionState { Sessions = 3, TotalMinutes = 42.5, LastPeak = 71f };
        s.Seen.Add("Escape"); s.Seen.Add("BSOD");
        SessionMemory.Save(p, s);
        var back = SessionMemory.Load(p);
        Assert.Equal(3, back.Sessions);
        Assert.Equal(42.5, back.TotalMinutes, 3);
        Assert.Equal(71f, back.LastPeak, 3);
        Assert.True(back.Seen.SetEquals(new[] { "Escape", "BSOD" }));
    }

    [Fact]
    public void Load_Garbage_Defaults()
    {
        var p = TempPath();
        File.WriteAllText(p, "\0\0{{{\nsessions=banana\npeak=");
        var s = SessionMemory.Load(p);
        Assert.Equal(0, s.Sessions);
        Assert.Equal(0f, s.LastPeak);
    }

    [Fact] public void StartingControl_ThirtyPercent() => Assert.Equal(24f, SessionMemory.StartingControl(new SessionState { LastPeak = 80f }), 3);

    static readonly IntRect Mon = IntRect.FromXYWH(0, 0, 1920, 1080);

    [Fact] public void IsFullscreen_Equal() => Assert.True(RealTrickRules.IsFullscreen(Mon, Mon));
    [Fact] public void IsFullscreen_Larger() => Assert.True(RealTrickRules.IsFullscreen(new IntRect(-8, -8, 1928, 1088), Mon));
    [Fact] public void IsFullscreen_Smaller() => Assert.False(RealTrickRules.IsFullscreen(new IntRect(0, 0, 1920, 1040), Mon));

    [Theory]
    [InlineData(false, false, true)] [InlineData(true, false, false)]
    [InlineData(false, true, false)] [InlineData(true, true, false)]
    public void KidnapAllowed(bool button, bool fullscreen, bool expected) => Assert.Equal(expected, RealTrickRules.KidnapAllowed(button, fullscreen));

    [Fact] public void BrokeFree_Below() => Assert.False(RealTrickRules.BrokeFree((100, 100), (159, 100)));
    [Fact] public void BrokeFree_Above() => Assert.True(RealTrickRules.BrokeFree((100, 100), (161, 100)));

    [Fact]
    public void ShoveTarget_Clamped()
    {
        var layout = new MonitorLayout(new[] { Mon });
        Assert.Equal((500, 300), RealTrickRules.ShoveTarget(new IntRect(300, 300, 800, 700), 900, 0, layout));
    }

    [Fact]
    public void ShoveTarget_StaysOnMonitor()
    {
        var layout = new MonitorLayout(new[] { Mon });
        var win = new IntRect(1300, 100, 1900, 600); // top-centre x = 1600
        var (x, y) = RealTrickRules.ShoveTarget(win, 200, 0, layout);
        int cx = x + win.Width / 2;
        Assert.NotEqual(-1, layout.IndexAt(cx, y + 20));
        Assert.True(x > 1300);
    }

    [Fact]
    public void ShoveTarget_TitleBarOffScreen_PulledBack()
    {
        var layout = new MonitorLayout(new[] { Mon });
        var (x, y) = RealTrickRules.ShoveTarget(new IntRect(1600, 100, 2200, 600), 200, 0, layout); // centre 2000 → 2100, off monitor
        Assert.NotEqual(-1, layout.IndexAt(x + 300, y + 20));
    }
}
