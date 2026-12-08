using CursedBongo.Core;
using Xunit;

public class NuclearTimelineTests
{
    [Theory]
    [InlineData(-1f, Act.Ramp)] [InlineData(0f, Act.Ramp)] [InlineData(14.9f, Act.Ramp)]
    [InlineData(15f, Act.Frenzy)] [InlineData(45f, Act.Swarm)] [InlineData(70f, Act.Climax)]
    [InlineData(100f, Act.Implode)] [InlineData(106f, Act.Boom)] [InlineData(110f, Act.Aftermath)]
    [InlineData(120f, Act.Done)]
    public void ActAt_Boundaries(float s, Act expected) => Assert.Equal(expected, ShowTimeline.ActAt(s));

    [Fact] public void Total_IsTwoMinutes() => Assert.Equal(120f, ShowTimeline.TotalSeconds);

    [Fact] public void Progress_MidClimax() => Assert.Equal(0.5f, ShowTimeline.Progress(Act.Climax, 85f), 3);

    [Fact]
    public void Progress_Clamps()
    {
        Assert.Equal(0f, ShowTimeline.Progress(Act.Swarm, 10f));
        Assert.Equal(1f, ShowTimeline.Progress(Act.Swarm, 80f));
    }
}

public class RageMeterTests
{
    [Fact]
    public void Rage_RisesWithTaps_AndDecays()
    {
        // 10 taps/s for 1 s with a 0.5 s half-life converges to ~75% of the true rate.
        var r = new RageMeter(halfLifeSeconds: 0.5f);
        for (int i = 0; i < 10; i++) { r.AddTaps(1); r.Tick(0.1f); }
        Assert.True(r.TapsPerSecond > 5f, $"tps {r.TapsPerSecond}");
        r.Tick(5f);
        Assert.True(r.TapsPerSecond < 0.5f, $"tps after idle {r.TapsPerSecond}");
    }

    [Fact]
    public void Idle_TracksSecondsSinceLastTap()
    {
        var r = new RageMeter(1f);
        r.Tick(3f);
        Assert.Equal(3f, r.SecondsSinceTap, 3);
        r.AddTaps(1);
        Assert.Equal(0f, r.SecondsSinceTap, 3);
    }
}

public class LinesTests
{
    [Fact]
    public void Pick_NeverRepeatsBackToBack()
    {
        var pool = new LinePool(new[] { "a", "b", "c" }, new System.Random(3));
        string prev = pool.Next();
        for (int i = 0; i < 50; i++) { string cur = pool.Next(); Assert.NotEqual(prev, cur); prev = cur; }
    }

    [Theory]
    [InlineData("Discord", "discord")] [InlineData("chrome", "browser")] [InlineData("firefox", "browser")]
    [InlineData("msedge", "browser")] [InlineData("Code", "code")] [InlineData("devenv", "code")]
    [InlineData("steam", "steam")] [InlineData("Spotify", "spotify")] [InlineData("notepad", null)]
    public void AppRoast_Categories(string process, string expected) => Assert.Equal(expected, AppRoast.Category(process));
}
