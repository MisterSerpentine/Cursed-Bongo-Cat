using CursedBongo.Core;
using Xunit;

public class AmbushSchedulerTests
{
    [Fact]
    public void AmbushScheduler_FiresOnceWithinRange()
    {
        var s = new AmbushScheduler(180, 420, new Random(1));
        Assert.InRange(s.SecondsUntilNext, 180, 420);
        float t = s.SecondsUntilNext;
        Assert.False(s.Tick(t - 0.01f, false));
        Assert.True(s.Tick(0.02f, false));
        Assert.InRange(s.SecondsUntilNext, 180, 420);
    }

    [Fact]
    public void AmbushScheduler_SkipsWhileBusy()
    {
        var s = new AmbushScheduler(180, 420, new Random(1));
        Assert.False(s.Tick(s.SecondsUntilNext + 1, busy: true));
        Assert.InRange(s.SecondsUntilNext, 180, 420);
    }

    [Fact]
    public void AmbushScheduler_SwapsAndClamps()
    {
        var s = new AmbushScheduler(5, 1, new Random(1));
        Assert.InRange(s.SecondsUntilNext, 10, 10);
    }
}

public class HotkeyEdgeTests
{
    [Fact]
    public void HotkeyEdge_HeldFiresOnce()
    {
        var e = new HotkeyEdge();
        Assert.True(e.Update(true));
        Assert.False(e.Update(true));
        Assert.False(e.Update(false));
        Assert.True(e.Update(true));
    }
}

public class ShareGateTests
{
    [Theory]
    [InlineData(true, LobbyKind.Private, true)] [InlineData(true, LobbyKind.FriendsOnly, true)]
    [InlineData(true, LobbyKind.Public, false)] [InlineData(true, LobbyKind.Invisible, false)]
    [InlineData(true, LobbyKind.None, false)] [InlineData(false, LobbyKind.Private, false)]
    public void CanShare_OnlyPrivateOrFriends(bool on, LobbyKind k, bool expected) =>
        Assert.Equal(expected, new ShareGate(3).CanShare(on, k));

    [Fact]
    public void SpeechSlot_Cooldown()
    {
        var g = new ShareGate(3);
        Assert.True(g.TryTakeSpeechSlot(0));
        Assert.False(g.TryTakeSpeechSlot(2.9f));
        Assert.True(g.TryTakeSpeechSlot(3f));
    }
}
