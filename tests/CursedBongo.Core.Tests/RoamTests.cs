using CursedBongo.Core;
using Xunit;

public class RoamTests
{
    private static RoamInputs Ok() => new RoamInputs
    {
        ModeAuto = true, StretchHealthy = true, TakeoverOn = true, LevelOn = true, Monitors = 3,
    };

    [Fact]
    public void AllGood_Roams() => Assert.True(RoamRules.ShouldRoam(Ok()));

    [Theory]
    [InlineData("ModeAuto")] [InlineData("StretchHealthy")] [InlineData("TakeoverOn")] [InlineData("LevelOn")]
    [InlineData("Panicked")] [InlineData("Fullscreen")] [InlineData("MenuOpen")] [InlineData("RecentlyReset")] [InlineData("OneMonitor")]
    public void AnyBlocker_Stops(string blocker)
    {
        var i = Ok();
        switch (blocker)
        {
            case "ModeAuto": i.ModeAuto = false; break;
            case "StretchHealthy": i.StretchHealthy = false; break;
            case "TakeoverOn": i.TakeoverOn = false; break;
            case "LevelOn": i.LevelOn = false; break;
            case "Panicked": i.Panicked = true; break;
            case "Fullscreen": i.Fullscreen = true; break;
            case "MenuOpen": i.MenuOpen = true; break;
            case "RecentlyReset": i.RecentlyReset = true; break;
            case "OneMonitor": i.Monitors = 1; break;
        }
        Assert.False(RoamRules.ShouldRoam(i));
    }

    [Fact]
    public void Wander_InRange()
    {
        var rng = new System.Random(3);
        for (int k = 0; k < 1000; k++)
        {
            float s = RoamRules.NextWanderSeconds(rng);
            Assert.InRange(s, 60f, 240f);
        }
    }
}
