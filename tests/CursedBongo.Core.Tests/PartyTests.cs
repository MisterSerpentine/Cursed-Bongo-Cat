using CursedBongo.Core;
using Xunit;

public class PartyProtocolTests
{
    [Theory]
    [InlineData(ModCue.Possessed)] [InlineData(ModCue.Boom)] [InlineData(ModCue.Haunt)]
    public void Cue_RoundTripsThroughLobbyJson(ModCue cue)
    {
        string json = PartyProtocol.ToJson(PartyProtocol.Channel, PartyProtocol.Encode(cue));
        Assert.True(PartyProtocol.TryReadLobbyMessage(json, out int channel, out string message));
        Assert.Equal(PartyProtocol.Channel, channel);
        Assert.True(PartyProtocol.TryDecode(message, out ModCue back));
        Assert.Equal(cue, back);
    }

    [Fact]
    public void LobbyJson_HasTheFieldsTheGameReads() =>
        Assert.Equal("{\"Channel\":42,\"Message\":\"cb1:Boom\"}", PartyProtocol.ToJson(42, "cb1:Boom"));

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("Boom")] [InlineData("cb1:")] [InlineData("cb1:3")]
    [InlineData("cb1:Nope")] [InlineData("cb2:Boom")] [InlineData("cb1:boom")] [InlineData("cb1:Boom,Haunt")]
    public void Decode_RejectsAnythingElse(string message) => Assert.False(PartyProtocol.TryDecode(message, out _));

    [Theory]
    [InlineData("{\"Channel\":3,\"Message\":\"hi\"}", 3, "hi")]
    [InlineData("{ \"Message\" : \"cb1:Swarm\", \"Channel\" : 42 }", 42, "cb1:Swarm")]
    public void ReadLobbyMessage_ParsesFieldsInAnyOrder(string json, int channel, string message)
    {
        Assert.True(PartyProtocol.TryReadLobbyMessage(json, out int c, out string m));
        Assert.Equal(channel, c);
        Assert.Equal(message, m);
    }

    [Theory]
    [InlineData(null)] [InlineData("not json")] [InlineData("{\"Channel\":42}")] [InlineData("{\"Message\":\"x\"}")]
    public void ReadLobbyMessage_RejectsBrokenInput(string json) => Assert.False(PartyProtocol.TryReadLobbyMessage(json, out _, out _));
}

public class CueLimiterTests
{
    [Fact]
    public void Limiter_AllowsBurstThenBlocksUntilWindowPasses()
    {
        var l = new CueLimiter(3, 10f);
        Assert.True(l.Allow(1, 0f));
        Assert.True(l.Allow(1, 1f));
        Assert.True(l.Allow(1, 2f));
        Assert.False(l.Allow(1, 3f));
        Assert.True(l.Allow(1, 10.5f)); // the first one has left the window
    }

    [Fact]
    public void Limiter_CountsEachSenderOnItsOwn()
    {
        var l = new CueLimiter(1, 10f);
        Assert.True(l.Allow(1, 0f));
        Assert.False(l.Allow(1, 1f));
        Assert.True(l.Allow(2, 1f));
    }
}

public class ChestTimerTests
{
    [Fact]
    public void Chest_OpensOnlyAfterBeingReadyForTheGracePeriod()
    {
        var c = new ChestTimer(graceSeconds: 10f, cooldownSeconds: 30f);
        Assert.False(c.ShouldOpen(true, 0f));
        Assert.False(c.ShouldOpen(true, 9.9f));
        Assert.True(c.ShouldOpen(true, 10f));
    }

    [Fact]
    public void Chest_NotReadyResetsTheGrace()
    {
        var c = new ChestTimer(10f, 30f);
        c.ShouldOpen(true, 0f);
        c.ShouldOpen(false, 5f);
        Assert.False(c.ShouldOpen(true, 12f));
        Assert.True(c.ShouldOpen(true, 22f));
    }

    [Fact]
    public void Chest_WaitsForCooldownAfterAnAttempt()
    {
        var c = new ChestTimer(0f, 30f);
        Assert.True(c.ShouldOpen(true, 0f));
        Assert.False(c.ShouldOpen(true, 29f));
        Assert.True(c.ShouldOpen(true, 30f));
    }
}

public class TriggerProtocolTests
{
    [Theory]
    [InlineData("Fart", 0UL, "cb1:T:Fart:*")]
    [InlineData("CloneBurst", 76561197960287930UL, "cb1:T:CloneBurst:76561197960287930")]
    public void Trigger_RoundTrips(string name, ulong target, string wire)
    {
        string msg = PartyProtocol.EncodeTrigger(name, target);
        Assert.Equal(wire, msg);
        string json = PartyProtocol.ToJson(PartyProtocol.Channel, msg);
        Assert.True(PartyProtocol.TryReadLobbyMessage(json, out _, out string back));
        Assert.True(PartyProtocol.TryDecodeTrigger(back, out string n, out ulong t));
        Assert.Equal(name, n);
        Assert.Equal(target, t);
    }

    [Theory]
    [InlineData(null)] [InlineData("cb1:T:")] [InlineData("cb1:T:Fart")] [InlineData("cb1:T:Fart:")] [InlineData("cb1:T:Far t:*")]
    [InlineData("cb1:T:Fart:12a")] [InlineData("cb1:T:Fart:123456789012345678901")] [InlineData("cb1:T:Fart:99999999999999999999")]
    [InlineData("cb1:T:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA:*")] [InlineData("cb2:T:Fart:*")] [InlineData("cb1:T:Fart:*:x")]
    public void Trigger_RejectsMalformed(string message) => Assert.False(PartyProtocol.TryDecodeTrigger(message, out _, out _));

    [Fact]
    public void Trigger_IsNotACue() => Assert.False(PartyProtocol.TryDecode("cb1:T:Fart:*", out _));

    [Theory]
    [InlineData("a b")] [InlineData("")] [InlineData("x\"")]
    public void EncodeTrigger_RejectsBadNames(string name) =>
        Assert.Throws<System.ArgumentException>(() => PartyProtocol.EncodeTrigger(name, 0));
}
