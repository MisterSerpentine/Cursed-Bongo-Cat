using CursedBongo.Core;
using Xunit;

public class MixerTests
{
    private static short[] Render(Mixer m, int n)
    {
        var buf = new short[n];
        m.Render(buf);
        return buf;
    }

    [Fact]
    public void Silent_WhenNothingPlays() => Assert.All(Render(new Mixer(), 64), s => Assert.Equal(0, s));

    [Fact]
    public void SumsVoices_AppliesGainAndMaster()
    {
        var m = new Mixer { Master = 0.5f };
        m.Play(new[] { 0.4f, 0.4f }, 1f);
        m.Play(new[] { 0.2f, 0.2f }, 0.5f);
        var o = Render(m, 2);
        Assert.InRange(o[0], (short)(0.25f * 32767 - 2), (short)(0.25f * 32767 + 2)); // (0.4 + 0.1) * 0.5
    }

    [Fact]
    public void FinishedVoices_AreRemoved_AndLeaveSilence()
    {
        var m = new Mixer();
        m.Play(new[] { 0.5f, 0.5f, 0.5f }, 1f);
        var o = Render(m, 6);
        Assert.NotEqual(0, o[2]);
        Assert.Equal(0, o[3]);
        Assert.Equal(0, m.ActiveVoices);
    }

    [Fact]
    public void Loop_WrapsUntilStopped()
    {
        var m = new Mixer();
        m.SetLoop(new[] { 0.5f, -0.5f }, 1f);
        var o = Render(m, 6);
        Assert.True(o[0] > 0 && o[1] < 0 && o[4] > 0 && o[5] < 0);
        m.StopLoop();
        Assert.All(Render(m, 4), s => Assert.Equal(0, s));
    }

    [Fact]
    public void LoudSums_AreLimitedNotWrapped()
    {
        var m = new Mixer();
        for (int i = 0; i < 5; i++) m.Play(new[] { 0.9f }, 1f);
        Assert.InRange(Render(m, 1)[0], (short)20000, short.MaxValue);
        for (int i = 0; i < 5; i++) m.Play(new[] { -0.9f }, 1f);
        Assert.InRange(Render(m, 1)[0], short.MinValue, (short)-20000);
    }

    [Fact]
    public void VoiceCap_DropsOldest()
    {
        var m = new Mixer();
        for (int i = 0; i < Mixer.MaxVoices + 5; i++) m.Play(new float[100], 1f);
        Assert.Equal(Mixer.MaxVoices, m.ActiveVoices);
        m.StopAll();
        Assert.Equal(0, m.ActiveVoices);
    }

    [Fact]
    public void Resample_ChangesLengthByRateRatio()
    {
        var input = Enumerable.Range(0, 44100).Select(i => (float)Math.Sin(i * 0.01)).ToArray();
        var output = Mixer.Resample(input, 44100, SoundSynth.Rate);
        Assert.Equal(SoundSynth.Rate, output.Length);
        Assert.Same(input, Mixer.Resample(input, 22050, 22050));
    }
}
