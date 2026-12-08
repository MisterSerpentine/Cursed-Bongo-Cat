using CursedBongo.Core;
using Xunit;

public class DirectorTests
{
    static EventSpec E(string n, int tier = 1, float weight = 1f, float cooldown = 0f, Needs needs = Needs.None, bool rare = false, int minSessions = 0)
        => new EventSpec(n, tier, weight, cooldown, needs, rare, minSessions);

    static readonly Abilities All = new Abilities { Monitors = 3, StretchOk = true, RealTricks = true, Sessions = 10 };

    static EventSpec PickRecord(Director d, float now, int tier, Abilities a)
    {
        var e = d.Pick(now, tier, a);
        if (e != null) d.Record(e, now);
        return e;
    }

    [Fact]
    public void Pick_RespectsTier()
    {
        var d = new Director(new[] { E("a", 1), E("b", 2), E("c", 3), E("d", 1) }, new Random(1));
        for (int i = 0; i < 500; i++) Assert.True(PickRecord(d, i, 1, All).Tier <= 1);
    }

    [Fact]
    public void Pick_NoRepeatWithinHistory()
    {
        var cat = Enumerable.Range(0, 12).Select(i => E("e" + i)).ToArray();
        var d = new Director(cat, new Random(2));
        var picks = Enumerable.Range(0, 300).Select(i => PickRecord(d, i, 1, All).Name).ToList();
        for (int i = 0; i + 8 <= picks.Count; i++) Assert.Equal(8, picks.Skip(i).Take(8).Distinct().Count());
    }

    [Fact]
    public void Pick_FewEvents_StillPicksAndNeverBackToBack()
    {
        var d = new Director(new[] { E("a"), E("b"), E("c") }, new Random(3));
        string prev = null;
        for (int i = 0; i < 100; i++)
        {
            var e = PickRecord(d, i, 1, All);
            Assert.NotNull(e);
            Assert.NotEqual(prev, e.Name);
            prev = e.Name;
        }
    }

    [Fact]
    public void Pick_Cooldown()
    {
        var a = E("A", cooldown: 100);
        var d = new Director(new[] { a, E("B") }, new Random(4));
        d.Record(a, 0);
        for (int i = 0; i < 50; i++) Assert.NotEqual("A", d.Pick(50, 1, All).Name);

        var only = new Director(new[] { a }, new Random(4));
        only.Record(a, 0);
        Assert.Null(only.Pick(50, 1, All));
        Assert.Equal("A", only.Pick(150, 1, All).Name);
    }

    [Fact]
    public void Pick_Needs()
    {
        var d = new Director(new[] { E("multi", needs: Needs.MultiMonitor), E("plain") }, new Random(5));
        for (int i = 0; i < 50; i++) Assert.Equal("plain", d.Pick(i, 1, new Abilities { Monitors = 1, StretchOk = true, RealTricks = true, Sessions = 9 }).Name);

        d = new Director(new[] { E("stretch", needs: Needs.Stretch), E("plain") }, new Random(5));
        for (int i = 0; i < 50; i++) Assert.Equal("plain", d.Pick(i, 1, new Abilities { Monitors = 3, StretchOk = false, RealTricks = true, Sessions = 9 }).Name);

        d = new Director(new[] { E("real", needs: Needs.RealTricks), E("plain") }, new Random(5));
        for (int i = 0; i < 50; i++) Assert.Equal("plain", d.Pick(i, 1, new Abilities { Monitors = 3, StretchOk = true, RealTricks = false, Sessions = 9 }).Name);

        d = new Director(new[] { E("veteran", minSessions: 3), E("plain") }, new Random(5));
        for (int i = 0; i < 50; i++) Assert.Equal("plain", d.Pick(i, 1, new Abilities { Monitors = 3, StretchOk = true, RealTricks = true, Sessions = 2 }).Name);
    }

    [Fact]
    public void Pick_Forced()
    {
        var esc = E("Escape", tier: 3, cooldown: 1000);
        var d = new Director(new[] { esc, E("plain") }, new Random(6));
        d.Record(esc, 0);
        Assert.Equal("Escape", d.Pick(1, 1, All, forced: "Escape").Name);
        Assert.Equal("plain", d.Pick(1, 1, All, forced: "Nope").Name);
    }

    [Fact]
    public void Pick_RareAboutOnePercent()
    {
        var cat = Enumerable.Range(0, 20).Select(i => E("n" + i)).Append(E("rare", rare: true)).ToArray();
        var d = new Director(cat, new Random(7));
        int rare = Enumerable.Range(0, 20000).Count(i => PickRecord(d, i, 1, All).Rare);
        Assert.InRange(rare, 100, 400);
    }

    [Fact]
    public void Pick_NothingEligible_Null()
    {
        var d = new Director(new[] { E("big", tier: 3), E("bigger", tier: 3) }, new Random(8));
        Assert.Null(d.Pick(0, 1, All));
    }

    [Fact]
    public void NextGap_Bounds()
    {
        var d = new Director(new[] { E("a") }, new Random(9));
        for (int i = 0; i < 1000; i++) Assert.InRange(d.NextGap(0, 1), 20f, 90f);
        for (int i = 0; i < 1000; i++) Assert.InRange(d.NextGap(100, 3.5f), 2.857f, 12.858f);
    }

    [Fact]
    public void Control_TierThresholds()
    {
        Assert.Equal(1, new ControlMeter(29.9f).Tier);
        Assert.Equal(2, new ControlMeter(30f).Tier);
        Assert.Equal(2, new ControlMeter(64.9f).Tier);
        Assert.Equal(3, new ControlMeter(65f).Tier);
        var m = new ControlMeter(0); m.Add(500);
        Assert.Equal(100f, m.Value);
    }

    /// <summary>Seconds until each tier is reached at ChaosLevel 3, with events firing at the director's real gaps.</summary>
    static (float tier2, float tier3) SimulatePacing(int seed)
    {
        var d = new Director(new[] { E("a") }, new Random(seed));
        var m = new ControlMeter(0);
        float t = 0, next = 20f, t2 = -1, t3 = -1;
        while (t < 3600 && t3 < 0)
        {
            m.Tick(1f, 3.5f, false); t += 1f;
            if (t >= next) { m.Add(ControlMeter.EventBump); next = t + d.NextGap(m.Value, 3.5f); }
            if (t2 < 0 && m.Tier >= 2) t2 = t;
            if (t3 < 0 && m.Tier >= 3) t3 = t;
        }
        return (t2, t3);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Pacing_WithEvents_MatchesSpec(int seed)
    {
        // Spec: Tier 2 in about 10 minutes, Tier 3 in about 25, at ChaosLevel 3, counting the events themselves.
        var (t2, t3) = SimulatePacing(seed);
        Assert.InRange(t2, 8 * 60f, 13 * 60f);
        Assert.InRange(t3, 20 * 60f, 30 * 60f);
    }

    [Fact]
    public void Control_RagingDoubles()
    {
        var calm = new ControlMeter(0); var rage = new ControlMeter(0);
        for (int i = 0; i < 10; i++) { calm.Tick(1, 2f, false); rage.Tick(1, 2f, true); }
        Assert.Equal(calm.Value * 2, rage.Value, 3);
    }
}
