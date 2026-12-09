using CursedBongo.Core;
using Xunit;

public class ChaosProfileTests
{
    [Theory]
    [InlineData(-4, 0)] [InlineData(0, 0)] [InlineData(3, 3)] [InlineData(5, 5)] [InlineData(99, 5)]
    public void For_ClampsLevel(int asked, int got) => Assert.Equal(got, ChaosProfile.For(asked).Level);

    [Fact]
    public void Level3_IsTodaysUnhinged()
    {
        var p = ChaosProfile.For(3);
        Assert.Equal(3.5f, p.Intensity); Assert.Equal(1f, p.GapScale); Assert.Equal(1f, p.RareScale);
        Assert.True(p.RealTricksAllowed);
        Assert.Equal(1, p.EffectiveTier(1)); Assert.Equal(2, p.EffectiveTier(2)); Assert.Equal(3, p.EffectiveTier(3));
    }

    [Theory]
    [InlineData(1, 3, 1)] [InlineData(2, 3, 2)] [InlineData(4, 1, 2)] [InlineData(4, 3, 3)] [InlineData(5, 1, 3)] [InlineData(0, 3, 0)]
    public void EffectiveTier_AppliesCapAndFloor(int level, int meterTier, int expected) =>
        Assert.Equal(expected, ChaosProfile.For(level).EffectiveTier(meterTier));

    [Fact]
    public void Mild_HasNoRealTricksOrDisturbingStuff()
    {
        Assert.False(ChaosProfile.For(1).RealTricksAllowed); Assert.False(ChaosProfile.For(1).Disturbing);
        Assert.True(ChaosProfile.For(2).Disturbing);
    }

    [Fact]
    public void Floors_DoNotTouchControl()
    {
        var meter = new ControlMeter(10f);
        ChaosProfile.For(5).EffectiveTier(meter.Tier);
        Assert.Equal(10f, meter.Value);
        Assert.Equal(3f, SessionMemory.StartingControl(new SessionState { LastPeak = 10f }));
    }

    [Fact]
    public void Names_AreInOrder() =>
        Assert.Equal(new[] { "Off", "Mild", "Spicy", "Unhinged", "Feral", "Possessed" },
            Enumerable.Range(0, 6).Select(l => ChaosProfile.For(l).Name));

    [Fact]
    public void Ambient_Slots() =>
        Assert.Equal(new[] { 0, 1, 1, 1, 2, 3 }, Enumerable.Range(0, 6).Select(l => ChaosProfile.For(l).AmbientSlots));
}
