using System.Text;
using CursedBongo.Core;
using Xunit;

public class SoundSynthTests
{
    public static IEnumerable<object[]> Names => SoundSynth.All.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySound_IsAudibleFiniteAndInRange(string name)
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var s = SoundSynth.Make(name, seed);
            Assert.InRange(s.Length, SoundSynth.Rate / 50, SoundSynth.Rate * 7);
            Assert.All(s, v => Assert.True(!float.IsNaN(v) && v >= -1f && v <= 1f));
            Assert.True(s.Max(Math.Abs) > 0.05f, $"{name} is silent");
        }
    }

    [Fact]
    public void Sounds_AreDeterministicPerSeed_AndVaryAcrossSeeds()
    {
        Assert.Equal(SoundSynth.Make(SoundSynth.Fart, 7), SoundSynth.Make(SoundSynth.Fart, 7));
        Assert.NotEqual(SoundSynth.Make(SoundSynth.Fart, 7), SoundSynth.Make(SoundSynth.Fart, 8));
    }

    [Fact]
    public void UnknownSound_Throws() => Assert.Throws<ArgumentException>(() => SoundSynth.Make("nope", 1));

    [Theory]
    [InlineData("hi", 0.05f)]
    [InlineData("this is a hostage situation and you are the hostage, sorry", 1.5f)]
    [InlineData("", 0.05f)]
    public void Babble_LengthFollowsTextAndIsCapped(string text, float atLeastSeconds)
    {
        var s = SoundSynth.Babble(text, 1);
        Assert.InRange(s.Length / (float)SoundSynth.Rate, Math.Min(atLeastSeconds, 2.5f) - 0.01f, 2.51f);
        Assert.All(s, v => Assert.InRange(v, -1f, 1f));
    }

    [Theory]
    [InlineData("I AM BECOME BONGO", SoundSynth.Voice.Shout)]
    [InlineData("BOO", SoundSynth.Voice.Shout)]
    [InlineData("...", SoundSynth.Voice.Demon)]
    [InlineData("i'm in ur walls", SoundSynth.Voice.Normal)]
    [InlineData("ok", SoundSynth.Voice.Normal)]
    public void VoiceFor_PicksByText(string text, SoundSynth.Voice voice) => Assert.Equal(voice, SoundSynth.VoiceFor(text));
}

public class WavReaderTests
{
    private static byte[] Wav(short[] pcm, int channels, int rate)
    {
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + pcm.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
        w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("LIST")); w.Write(4); w.Write(Encoding.ASCII.GetBytes("INFO")); // chunk to skip
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(pcm.Length * 2);
        foreach (var s in pcm) w.Write(s);
        return ms.ToArray();
    }

    [Fact]
    public void Reads16BitStereo_MixedToMono()
    {
        var bytes = Wav(new short[] { 16384, -16384, 32767, 32767 }, 2, 44100);
        Assert.True(WavReader.TryRead(bytes, out var s, out int rate));
        Assert.Equal(44100, rate);
        Assert.Equal(2, s.Length);
        Assert.Equal(0f, s[0], 3);
        Assert.Equal(1f, s[1], 3);
    }

    [Fact]
    public void RejectsGarbage()
    {
        Assert.False(WavReader.TryRead(new byte[100], out _, out _));
        Assert.False(WavReader.TryRead(null, out _, out _));
        var truncated = Wav(new short[] { 1, 2, 3 }, 1, 8000).Take(30).ToArray();
        Assert.False(WavReader.TryRead(truncated, out _, out _));
    }
}

public class LoudnessTests
{
    private static double RmsDb(float[] s) => 20 * Math.Log10(Math.Sqrt(s.Sum(v => (double)v * v) / s.Length));

    [Theory]
    [MemberData(nameof(SoundSynthTests.Names), MemberType = typeof(SoundSynthTests))]
    public void EverySound_IsMasteredAtAComfortableLevel(string name)
    {
        // Desktop-sound loudness (about -24 dBFS RMS), not full-scale: these play over whatever you're doing.
        foreach (int seed in new[] { 1, 2, 3 })
            Assert.InRange(RmsDb(SoundSynth.Make(name, seed)), -32.0, -20.0);
    }

    [Theory]
    [InlineData(SoundSynth.Voice.Normal)]
    [InlineData(SoundSynth.Voice.Shout)]
    [InlineData(SoundSynth.Voice.Demon)]
    public void Babble_IsMasteredAtAComfortableLevel(SoundSynth.Voice voice) =>
        Assert.InRange(RmsDb(SoundSynth.Babble("i can see ur browser history", 1, voice)), -32.0, -20.0);
}
