using System;
using CursedBongo.Core;
using Xunit;

public class MindTests
{
    private static void Run(CatMind m, float seconds, float hour = 15f, float gap = 55f, bool typing = false)
    {
        for (float t = 0; t < seconds; t += 0.5f)
        {
            if (typing) m.Tap(2);
            m.Tick(0.5f, hour, gap, false);
        }
    }

    [Fact]
    public void Urge_paces_the_cat_roughly_like_the_old_timer()
    {
        // Over a long afternoon with someone typing, the cat acts about as often as the old 20-90 s timer (avg 55 s).
        var m = new CatMind(new Random(1), 15f);
        int acts = 0;
        for (float t = 0; t < 3600f; t += 0.5f)
        {
            m.Tap(1);
            m.Tick(0.5f, 15f, 55f, false);
            if (m.WantsToAct) { acts++; m.Acted(); }
        }
        Assert.InRange(acts, 30, 130);
    }

    [Fact]
    public void Panic_sulks_quietly_then_takes_revenge()
    {
        var m = new CatMind(new Random(2), 15f);
        m.Panicked(600f);
        Assert.Equal(Mood.Grumpy, m.Mood);
        Run(m, 600f, typing: true);
        Assert.Equal(Mood.Grumpy, m.Mood);
        Run(m, 300f, typing: true);
        Assert.NotEqual(Mood.Grumpy, m.Mood);
        bool revenge = false;
        for (string l; (l = m.TakeLine()) != null;) revenge |= Array.IndexOf(MoodLines.Revenge, l) >= 0;
        Assert.True(revenge);
    }

    [Fact]
    public void Ignored_cat_gets_needy_or_sleepy_and_greets_you_back()
    {
        var m = new CatMind(new Random(3), 15f);
        Run(m, 900f); // nobody typing
        Assert.Contains(m.Mood, new[] { Mood.Needy, Mood.Sleepy });
        while (m.TakeLine() != null) { }
        if (m.Mood == Mood.Needy)
        {
            m.Tap(1);
            Assert.Equal(Mood.Playful, m.Mood);
            Assert.NotNull(m.TakeLine());
        }
    }

    [Fact]
    public void Night_means_low_energy_and_moods_lean_the_pick()
    {
        Assert.True(CatMind.TargetEnergy(5f) < 0.25f);
        Assert.True(CatMind.TargetEnergy(17f) > 0.85f);
        var m = new CatMind(new Random(4), 15f);
        m.DevSetMood(Mood.Playful);
        Assert.Equal(5f, m.Bias("Hopscotch"));
        Assert.Equal(1f, m.Bias("BSOD"));
    }
}
