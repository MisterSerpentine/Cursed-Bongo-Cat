using CursedBongo.Core;
using Xunit;

public class TriggerGateTests
{
    static TriggerCheck Ok() => new TriggerCheck
    {
        FriendEffects = true, FriendTriggers = true, Me = 5, Target = 0,
        Spec = new EventSpec("Fart", 1, remoteSafe: true),
        Abilities = new Abilities { Monitors = 1 },
    };

    [Fact] public void Ok_Runs() => Assert.Equal(TriggerVerdict.Run, TriggerGate.Decide(Ok()));

    [Fact]
    public void Target_MeOrEveryone()
    {
        var c = Ok(); c.Target = 5; Assert.Equal(TriggerVerdict.Run, TriggerGate.Decide(c));
        c.Target = 6; Assert.Equal(TriggerVerdict.NotForMe, TriggerGate.Decide(c));
    }

    [Fact]
    public void Toggles_EitherOffBlocks()
    {
        var c = Ok(); c.FriendEffects = false; Assert.Equal(TriggerVerdict.Off, TriggerGate.Decide(c));
        c = Ok(); c.FriendTriggers = false; Assert.Equal(TriggerVerdict.Off, TriggerGate.Decide(c));
    }

    [Fact] public void UnknownEvent() { var c = Ok(); c.Spec = null; Assert.Equal(TriggerVerdict.Unknown, TriggerGate.Decide(c)); }

    [Fact]
    public void NotRemoteSafe_Blocks()
    {
        var c = Ok(); c.Spec = new EventSpec("Melt", 3); Assert.Equal(TriggerVerdict.NotRemoteSafe, TriggerGate.Decide(c));
        c.Spec = new EventSpec("Kidnap", 2, needs: Needs.RealTricks, remoteSafe: true);
        c.Abilities = new Abilities { Monitors = 1, RealTricks = true };
        Assert.Equal(TriggerVerdict.NotRemoteSafe, TriggerGate.Decide(c));
    }

    [Fact]
    public void MissingAbility()
    {
        var c = Ok(); c.Spec = new EventSpec("Hop", 2, needs: Needs.MultiMonitor, remoteSafe: true);
        Assert.Equal(TriggerVerdict.MissingAbility, TriggerGate.Decide(c));
    }

    [Fact]
    public void Paused_And_Busy()
    {
        var c = Ok(); c.Paused = true; Assert.Equal(TriggerVerdict.Paused, TriggerGate.Decide(c));
        c = Ok(); c.Busy = true; Assert.Equal(TriggerVerdict.Busy, TriggerGate.Decide(c));
    }

    [Fact]
    public void ReceiverLevelIsIrrelevant()
    {
        // The user decided a friend's chaos level never limits triggers: the gate has no level input at all.
        var c = Ok(); c.Spec = new EventSpec("Ransom", 3, remoteSafe: true);
        Assert.Equal(TriggerVerdict.Run, TriggerGate.Decide(c));
    }

    [Fact]
    public void Limiter_OnePer15Seconds()
    {
        var l = new CueLimiter(1, TriggerGate.PerSenderSeconds);
        Assert.True(l.Allow(7, 0)); Assert.False(l.Allow(7, 14.9f)); Assert.True(l.Allow(7, 15f)); Assert.True(l.Allow(8, 1));
    }
}
