using System.IO;
using CursedBongo.Core;
using Xunit;

namespace CursedBongo.Core.Tests
{
    public class Wave5Tests
    {
        [Fact]
        public void PartyMessagesRoundTripAndRejectJunk()
        {
            Assert.True(PartyGames.TryDecodePotato(PartyGames.EncodePotato(7, 76561198000000001, 3, 12345), out var r, out var h, out var hop, out var ms));
            Assert.Equal((7u, 76561198000000001ul, 3, 12345), (r, h, hop, ms));
            Assert.False(PartyGames.TryDecodePotato("cb1:HP:7:1:3:999999", out _, out _, out _, out _)); // too long a fuse
            Assert.False(PartyGames.TryDecodePotato("cb1:HP:7:0:3:100", out _, out _, out _, out _));

            Assert.True(PartyGames.TryDecodeHive(PartyGames.EncodeHive("Sneeze", 42), out var ev, out var seed));
            Assert.Equal(("Sneeze", 42u), (ev, seed));
            Assert.False(PartyGames.TryDecodeHive("cb1:HV:Sne\"eze:1", out _, out _));

            Assert.True(PartyGames.TryDecodeFight(PartyGames.EncodeFight(5, 9, 1), out var a, out var b, out _));
            Assert.Equal((5ul, 9ul), (a, b));
            Assert.False(PartyGames.TryDecodeFight("cb1:FT:5:5:1", out _, out _, out _)); // can't fight yourself
        }

        [Fact]
        public void FightWinnerIsOneOfThemAndDependsOnlyOnTheMessage()
        {
            int aWins = 0;
            for (uint s = 0; s < 200; s++)
            {
                var w = PartyGames.FightWinner(5, 9, s);
                Assert.True(w == 5 || w == 9);
                Assert.Equal(w, PartyGames.FightWinner(5, 9, s));
                if (w == 5) aWins++;
            }
            Assert.InRange(aWins, 60, 140);
        }

        [Fact]
        public void PotatoIgnoresStaleHopsAndDropsASilentRound()
        {
            var p = new PotatoTracker();
            Assert.True(p.Accept(1, 10, 0, 30000, 0f));
            Assert.True(p.Accept(1, 11, 1, 26000, 4f));
            Assert.False(p.Accept(1, 10, 1, 26000, 4.1f)); // a duplicate / out-of-order hop
            Assert.Equal(11ul, p.Holder);
            Assert.False(p.Stale(15f));
            Assert.True(p.Stale(20.5f)); // due by 10 s, nothing until 20.5 s
            Assert.True(p.Accept(2, 12, 0, 1000, 21f)); // a new round starts over
            Assert.True(p.Exploded(22f));
        }

        [Fact]
        public void AchievementsUnlockOnceAndStatsSurviveTheStateFile()
        {
            var s = new SessionState();
            s.Judge.Panics = 10;
            s.Judge.Letters['e' - 'a'] = 4312;
            var earned = Achievements.NewlyEarned(s);
            Assert.Contains(earned, a => a.Id == "coward");
            foreach (var a in earned) Achievements.Unlock(s, a);
            Assert.Empty(Achievements.NewlyEarned(s));

            string path = Path.GetTempFileName();
            try
            {
                SessionMemory.Save(path, s);
                var back = SessionMemory.Load(path);
                Assert.Equal(10, back.Judge.Panics);
                Assert.Equal(4312, back.Judge.Letters[4]);
                Assert.Equal('e', back.Judge.TopLetter());
                Assert.Contains("coward", back.Judge.Achievements);
                Assert.Empty(Achievements.NewlyEarned(back));
            }
            finally { File.Delete(path); }
        }
    }
}
