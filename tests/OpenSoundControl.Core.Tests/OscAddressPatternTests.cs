namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscAddressPatternTests
{
    [TestMethod]
    [DataRow("/avatar/parameters/*", "/avatar/parameters/Smile", true)]
    [DataRow("/avatar/parameters/*", "/avatar/parameters/face/Smile", false)]
    [DataRow("/avatar/*/Smile", "/avatar/parameters/Smile", true)]
    [DataRow("/a/b?d", "/a/bcd", true)]
    [DataRow("/a/b?d", "/a/b/d", false)]
    [DataRow("/a/*c*e", "/a/abcde", true)]
    [DataRow("/a/*c*e", "/a/abcdf", false)]
    [DataRow("/a/[bc]x", "/a/cx", true)]
    [DataRow("/a/[!bc]x", "/a/cx", false)]
    [DataRow("/a[!b]c", "/a/c", false)]
    [DataRow("/a/[a-c]x", "/a/bx", true)]
    [DataRow("/a/[a-]x", "/a/-x", true)]
    [DataRow("/a/[b!]x", "/a/!x", true)]
    [DataRow("/VMC/Ext/{Blend,Bone}/*", "/VMC/Ext/Bone/Pos", true)]
    [DataRow("/VMC/Ext/{Blend,Bone}/*", "/VMC/Ext/Root/Pos", false)]
    [DataRow("/{a,ab}c", "/abc", true)]
    [DataRow("//spherical", "/position/spherical", true)]
    [DataRow("//spherical", "/spherical", true)]
    [DataRow("//spherical", "/position/unspherical", false)]
    [DataRow("/a//d", "/a/b/c/d", true)]
    [DataRow("/a//d", "/a/d", true)]
    [DataRow("/a//d", "/b/d", false)]
    [DataRow("/a", "/ab", false)]
    [DataRow("/ab", "/a", false)]
    public void IsMatch_FollowsTheSpecification(string pattern, string address, bool matches) =>
        Assert.AreEqual(matches, OscAddressPattern.Parse(pattern).IsMatch(address));

    // With backtracking this takes longer than the age of the universe.
    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public void IsMatch_ManyRuns_TakesBoundedTime()
    {
        string pattern = "/" + string.Concat(Enumerable.Repeat("*a", 200)) + "b";

        Assert.IsFalse(OscAddressPattern.Parse(pattern).IsMatch("/" + new string('a', 1000)));
    }

    [TestMethod]
    [DataRow("a")]
    [DataRow("/[a")]
    [DataRow("/{a,b")]
    public void Parse_NoPattern_IsRefused(string pattern)
    {
        Assert.IsFalse(OscAddressPattern.TryParse(pattern, out _));
        _ = Assert.ThrowsExactly<FormatException>(() => OscAddressPattern.Parse(pattern));
    }
}
