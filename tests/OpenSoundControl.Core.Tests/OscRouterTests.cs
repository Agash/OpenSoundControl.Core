namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscRouterTests
{
    private readonly OscRouter _router = new();
    private readonly List<string> _seen = [];

    [TestMethod]
    public void Dispatch_ExactPatternAndTyped_AllReceiveUntilRemoved()
    {
        IDisposable exact = _router.On("/avatar/parameters/Smile", _ => _seen.Add("exact"));
        using IDisposable pattern = _router.On("/avatar/parameters/*", _ => _seen.Add("pattern"));
        using IDisposable typed = _router.On<SmileMessage>(smile =>
            _seen.Add(smile.ToOsc().Arguments[0].ToString())
        );

        int called = _router.Dispatch(new SmileMessage(1).ToOsc());
        exact.Dispose();
        exact.Dispose();
        int afterRemoval = _router.Dispatch(new SmileMessage(2).ToOsc());

        Assert.AreEqual(3, called);
        Assert.AreEqual(2, afterRemoval);
        Assert.AreSequenceEqual(["exact", "1", "pattern", "2", "pattern"], _seen);
    }

    [TestMethod]
    public void Dispatch_MessageToAPattern_ReachesEveryAddressItMatches()
    {
        using IDisposable one = _router.On("/mixer/1/mute", _ => _seen.Add("1"));
        using IDisposable two = _router.On("/mixer/2/mute", _ => _seen.Add("2"));
        using IDisposable other = _router.On("/mixer/2/level", _ => _seen.Add("level"));

        int called = _router.Dispatch(new OscMessage("/mixer/*/mute", true));

        Assert.AreEqual(2, called);
        Assert.AreSequenceEqual(["1", "2"], _seen, SequenceOrder.InAnyOrder);
    }

    // Applications name addresses freely; one that looks like a pattern still reaches who asked for it.
    [TestMethod]
    [DataRow("/avatar/parameters/What?")]
    [DataRow("/avatar/parameters/[open")]
    public void Dispatch_AddressWithPatternCharacters_ReachesPatternHandlers(string address)
    {
        using IDisposable all = _router.On("/avatar/parameters/*", m => _seen.Add(m.Address));

        Assert.AreEqual(1, _router.Dispatch(new OscMessage(address, true)));
        Assert.AreSequenceEqual([address], _seen);
    }

    [TestMethod]
    public void Dispatch_Bundle_CallsInTheOrderOfItsMessages()
    {
        using IDisposable all = _router.On("//*", m => _seen.Add(m.Address));

        int called = _router.Dispatch(
            new OscBundle(
                OscTimeTag.Immediately,
                new OscMessage("/b"),
                new OscBundle(OscTimeTag.Immediately, new OscMessage("/a/c")),
                new OscMessage("/a")
            )
        );

        Assert.AreEqual(3, called);
        Assert.AreSequenceEqual(["/b", "/a/c", "/a"], _seen);
    }
}
