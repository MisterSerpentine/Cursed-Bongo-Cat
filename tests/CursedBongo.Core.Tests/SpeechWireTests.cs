using CursedBongo.Core;
using Xunit;

namespace CursedBongo.Core.Tests
{
    public class SpeechWireTests
    {
        [Fact]
        public void Wire_round_trips_non_ascii_paths_and_text()
        {
            string line = SpeechWire.Encode(@"C:\Users\José\AppData\Local\Temp\CursedBongo\speech_1.wav", "héllo 🐱");
            Assert.Matches("^[A-Za-z0-9+/=]+$", line);
            var (path, text) = SpeechWire.Decode(line);
            Assert.Equal(@"C:\Users\José\AppData\Local\Temp\CursedBongo\speech_1.wav", path);
            Assert.Equal("héllo 🐱", text);
        }

        [Fact]
        public void Wire_flattens_tabs_and_newlines_in_text()
        {
            var (_, text) = SpeechWire.Decode(SpeechWire.Encode("a.wav", "x\ty\nz"));
            Assert.Equal("x y z", text);
        }

        [Fact]
        public void Three_failed_renders_in_a_row_give_up()
        {
            var s = new FailStreak(3);
            Assert.False(s.Fail());
            Assert.False(s.Fail());
            Assert.True(s.Fail());
        }

        [Fact]
        public void A_success_resets_the_streak()
        {
            var s = new FailStreak(3);
            s.Fail(); s.Fail(); s.Succeed();
            Assert.False(s.Fail());
            Assert.False(s.Fail());
        }
    }
}
