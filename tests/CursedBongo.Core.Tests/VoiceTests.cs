using System;
using CursedBongo.Core;
using Xunit;

namespace CursedBongo.Core.Tests
{
    public class VoiceTests
    {
        [Fact] public void Off_is_silent() => Assert.Equal(VoiceKind.None, VoiceRules.Choose(VoiceMode.Off, 0.0, true));
        [Fact] public void Babble_never_speaks() => Assert.Equal(VoiceKind.Babble, VoiceRules.Choose(VoiceMode.Babble, 0.0, true));
        [Fact] public void Speech_speaks() => Assert.Equal(VoiceKind.Speech, VoiceRules.Choose(VoiceMode.Speech, 0.99, true));

        [Theory, InlineData(0.0, VoiceKind.Speech), InlineData(0.24, VoiceKind.Speech), InlineData(0.25, VoiceKind.Babble), InlineData(0.9, VoiceKind.Babble)]
        public void Mixed_speaks_about_one_in_four(double roll, VoiceKind want) => Assert.Equal(want, VoiceRules.Choose(VoiceMode.Mixed, roll, true));

        [Theory, InlineData(VoiceMode.Speech), InlineData(VoiceMode.Mixed)]
        public void No_voice_installed_falls_back_to_babble(VoiceMode m) => Assert.Equal(VoiceKind.Babble, VoiceRules.Choose(m, 0.0, false));

        [Fact]
        public void Old_babble_off_becomes_off_once()
        {
            Assert.Equal((VoiceMode.Off, true), VoiceRules.Migrate(false, VoiceMode.Mixed));
            Assert.Equal((VoiceMode.Mixed, true), VoiceRules.Migrate(true, VoiceMode.Mixed));
        }

        [Fact] public void Clean_strips_tags_and_space() => Assert.Equal("hello there", SpeechText.Clean("  <b>hello</b>\n  there "));

        [Theory, InlineData("..."), InlineData("!"), InlineData(""), InlineData(null), InlineData("<i></i>")]
        public void Clean_rejects_unspeakable(string s) => Assert.Null(SpeechText.Clean(s));

        [Fact] public void Clean_caps_length() => Assert.Equal(140, SpeechText.Clean(new string('a', 500)).Length);

        [Fact] public void Update_starts_at_zero() => Assert.Equal(0f, UpdateCurve.Percent(0f, 20f));

        [Fact]
        public void Update_peaks_at_97_then_drops()
        {
            float peak = 0;
            for (float t = 0; t < 10f; t += 0.1f) peak = Math.Max(peak, UpdateCurve.Percent(t, 20f));
            Assert.Equal(97f, peak, 1);
            Assert.True(UpdateCurve.Percent(0.6f * 20f, 20f) < 60f);
        }

        [Fact] public void Update_ends_at_404() => Assert.Equal(404f, UpdateCurve.Percent(20f, 20f));

        [Fact]
        public void Update_never_negative()
        {
            for (float t = -1f; t < 25f; t += 0.25f) Assert.InRange(UpdateCurve.Percent(t, 20f), 0f, 404f);
        }
    }
}
