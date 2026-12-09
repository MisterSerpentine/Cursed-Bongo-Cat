using CursedBongo.Core;
using Xunit;

public class DirectorHookTests
{
    static readonly Abilities All = new Abilities { Monitors = 3, StretchOk = true, RealTricks = true, Sessions = 10 };

    [Fact]
    public void RemoteSafe_IsForcedOffForRealTricks()
    {
        Assert.False(new EventSpec("X", 1, needs: Needs.RealTricks, remoteSafe: true).RemoteSafe);
        Assert.True(new EventSpec("Y", 1, remoteSafe: true).RemoteSafe);
        Assert.False(new EventSpec("Z", 1).RemoteSafe);
    }

    [Fact]
    public void RareScale_RaisesRareChance()
    {
        var cat = new[] { new EventSpec("N", 1, cooldown: 0f), new EventSpec("R", 1, cooldown: 0f, rare: true) };
        int Count(float scale)
        {
            var d = new Director(cat, new System.Random(1));
            int rares = 0;
            for (int i = 0; i < 2000; i++) if (d.Pick(0, 3, All, null, scale).Rare) rares++;
            return rares;
        }
        Assert.InRange(Count(50f), 800, 1200);
        Assert.True(Count(1f) < 60);
    }

    [Fact]
    public void IgnoreCooldowns_AllowsRecentEvent()
    {
        var e = new EventSpec("E", 1, cooldown: 60f);
        var d = new Director(new[] { e }, new System.Random(1));
        d.Record(e, 0);
        Assert.Null(d.Pick(1, 3, All));
        d.IgnoreCooldowns = true;
        Assert.Same(e, d.Pick(1, 3, All));
    }

    [Fact]
    public void History_IsOldestFirstAndCapped()
    {
        var d = new Director(new EventSpec[0], new System.Random(1));
        for (int i = 0; i < 10; i++) d.Record(new EventSpec("E" + i, 1), i);
        Assert.Equal(8, d.History.Count);
        Assert.Equal("E2", d.History[0]);
    }

    [Fact]
    public void CooldownLeft_CountsDown()
    {
        var e = new EventSpec("E", 1, cooldown: 60f);
        var d = new Director(new[] { e }, new System.Random(1));
        d.Record(e, 10);
        Assert.Equal(30f, d.CooldownLeft(e, 40));
        Assert.Equal(0f, d.CooldownLeft(e, 80));
    }

    [Fact]
    public void Meter_Set_Clamps()
    {
        var m = new ControlMeter(0);
        m.Set(150); Assert.Equal(100f, m.Value);
        m.Set(-3); Assert.Equal(0f, m.Value);
    }
}
