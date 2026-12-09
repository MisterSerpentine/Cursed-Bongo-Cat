using CursedBongo.Core;
using Xunit;

public class KeySequenceTests
{
    static KeySequence S() => new KeySequence("abc", 3f);

    [Fact]
    public void Completes()
    {
        var s = S();
        Assert.False(s.Feed('a', 0)); Assert.False(s.Feed('b', 1)); Assert.True(s.Feed('c', 2));
    }

    [Fact]
    public void GapTooLong_Resets()
    {
        var s = S();
        Assert.False(s.Feed('a', 0)); Assert.False(s.Feed('b', 3.5f)); Assert.False(s.Feed('c', 4));
        Assert.False(s.Feed('a', 10)); Assert.False(s.Feed('b', 11)); Assert.True(s.Feed('c', 12));
    }

    [Fact]
    public void WrongKey_Resets_ButCanRestartOnSameKey()
    {
        var s = S();
        Assert.False(s.Feed('a', 0)); Assert.False(s.Feed('a', 0.5f)); Assert.False(s.Feed('b', 1)); Assert.True(s.Feed('c', 1.5f));
    }

    [Fact]
    public void CaseInsensitive()
    {
        var s = S();
        Assert.False(s.Feed('A', 0)); Assert.False(s.Feed('B', 1)); Assert.True(s.Feed('C', 2));
    }

    [Fact]
    public void Repeats()
    {
        var s = S();
        s.Feed('a', 0); s.Feed('b', 1); Assert.True(s.Feed('c', 2));
        Assert.False(s.Feed('a', 3)); Assert.False(s.Feed('b', 4)); Assert.True(s.Feed('c', 5));
    }
}
