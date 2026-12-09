using System;
using System.Collections.Generic;
using CursedBongo.Core;
using Xunit;

namespace CursedBongo.Core.Tests
{
    public class AmbientTests
    {
        static readonly AmbientSpec[] Specs =
        {
            new AmbientSpec("Drift", 2, 600),
            new AmbientSpec("Twin", 2, 600),
            new AmbientSpec("Ghost", 99, 0, auto: false),
        };

        static AmbientScheduler S() => new AmbientScheduler(Specs, startGapSeconds: 120, warmupSeconds: 60);

        [Fact] public void Nothing_at_level_0() => Assert.Null(S().Pick(1000, 0, 1, new HashSet<string>(), new Random(1)));
        [Fact] public void Nothing_below_min_level() => Assert.Null(S().Pick(1000, 1, 1, new HashSet<string>(), new Random(1)));
        [Fact] public void Nothing_during_warmup() => Assert.Null(S().Pick(30, 3, 1, new HashSet<string>(), new Random(1)));

        [Fact]
        public void Picks_an_auto_effect_when_a_slot_is_free()
        {
            var name = S().Pick(1000, 3, 1, new HashSet<string>(), new Random(1));
            Assert.Contains(name, new[] { "Drift", "Twin" });
        }

        [Fact] public void Respects_slots() => Assert.Null(S().Pick(1000, 3, 1, new HashSet<string> { "Drift" }, new Random(1)));

        [Fact]
        public void Never_starts_a_running_effect_twice()
        {
            for (int seed = 0; seed < 20; seed++)
                Assert.Equal("Twin", S().Pick(1000, 4, 2, new HashSet<string> { "Drift" }, new Random(seed)));
        }

        [Fact]
        public void Gap_between_starts()
        {
            var s = S();
            s.Started("Drift", 1000);
            Assert.Null(s.Pick(1100, 5, 3, new HashSet<string> { "Drift" }, new Random(1)));
            Assert.Equal("Twin", s.Pick(1121, 5, 3, new HashSet<string> { "Drift" }, new Random(1)));
        }

        [Fact]
        public void Cooldown_after_stop()
        {
            var s = S();
            s.Started("Drift", 1000); s.Stopped("Drift", 1000);
            s.Started("Twin", 1000); s.Stopped("Twin", 1000);
            Assert.Null(s.Pick(1500, 3, 1, new HashSet<string>(), new Random(1)));
            Assert.NotNull(s.Pick(1601, 3, 1, new HashSet<string>(), new Random(1)));
        }

        [Fact]
        public void Non_auto_effects_are_never_picked()
        {
            for (int seed = 0; seed < 50; seed++)
                Assert.NotEqual("Ghost", S().Pick(1000, 5, 3, new HashSet<string>(), new Random(seed)));
        }

        [Theory, InlineData(1), InlineData(7), InlineData(42), InlineData(99)]
        public void Drift_changes_at_most_one_percent_a_minute(int seed)
        {
            var d = DriftPlan.Make(new Random(seed));
            Assert.InRange(d.Minutes, 20.0, 40.0);
            var prev = d.Sample(0);
            Assert.Equal(1f, prev.scale, 3); Assert.Equal(0f, prev.rotation, 3); Assert.Equal(0f, prev.hue, 3);
            for (double m = 0.5; m <= d.Minutes; m += 0.5)
            {
                var now = d.Sample(m / d.Minutes);
                Assert.True(Math.Abs(now.scale - prev.scale) <= 0.005f + 1e-4f, "scale");
                Assert.True(Math.Abs(now.hue - prev.hue) <= 0.005f + 1e-4f, "hue");
                Assert.True(Math.Abs(now.rotation - prev.rotation) <= 90f / 40f + 1e-3f, "rotation");
                prev = now;
            }
        }

        [Theory, InlineData(1), InlineData(7), InlineData(42)]
        public void Drift_ends_near_its_targets(int seed)
        {
            var d = DriftPlan.Make(new Random(seed));
            var end = d.Sample(1);
            Assert.InRange(Math.Abs(end.rotation), 80f, 95f);
            Assert.True(end.scale <= 0.86f || end.scale >= 1.19f);
        }

        [Fact] public void Subliminal_never_at_level_1() => Assert.False(SubliminalRules.Due(10000, -1e9, 1));
        [Fact] public void Subliminal_waits_five_minutes() { Assert.False(SubliminalRules.Due(1299, 1000, 3)); Assert.True(SubliminalRules.Due(1300, 1000, 3)); }

        [Fact]
        public void Subliminal_never_the_same_variant_twice_in_a_row()
        {
            var rng = new Random(3);
            int last = -1;
            for (int i = 0; i < 200; i++) { int v = SubliminalRules.NextVariant(rng, last, 4); Assert.NotEqual(last, v); Assert.InRange(v, 0, 3); last = v; }
            Assert.Equal(0, SubliminalRules.NextVariant(rng, 0, 1));
        }

        [Fact]
        public void Hue_tint_zero_is_white()
        {
            var (r, g, b) = ColorMath.HueTint(0.4f, 0f);
            Assert.Equal(1f, r, 3); Assert.Equal(1f, g, 3); Assert.Equal(1f, b, 3);
        }

        [Fact]
        public void Hue_tint_leans_toward_its_hue()
        {
            var (r, g, b) = ColorMath.HueTint(1f / 3f, 0.5f); // green
            Assert.True(g > r && g > b);
            Assert.InRange(r, 0f, 1f); Assert.InRange(b, 0f, 1f);
        }

        [Fact]
        public void Echo_adds_a_tail_and_stays_in_range()
        {
            var s = new float[1000]; s[0] = 1f;
            var e = SoundSynth.Echo(s);
            Assert.True(e.Length > s.Length);
            int d = (int)(SoundSynth.Rate * 0.18);
            Assert.True(e[d] > 0.2f);
            foreach (var x in e) Assert.InRange(x, -1f, 1f);
        }

        [Theory, InlineData("flatline"), InlineData("tick")]
        public void New_sounds_exist(string name)
        {
            Assert.Contains(name, SoundSynth.All);
            Assert.True(SoundSynth.Make(name, 1).Length > 1000);
        }
    }
}
