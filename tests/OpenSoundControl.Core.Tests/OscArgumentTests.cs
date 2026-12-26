using System.Collections.Immutable;

namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscArgumentTests
{
    [TestMethod]
    public void TryGet_Numbers_ConvertBetweenTypes()
    {
        Assert.IsTrue(((OscArgument)3).TryGetSingle(out float widened));
        Assert.AreEqual(3f, widened);
        Assert.IsTrue(((OscArgument)3L).TryGetInt32(out int narrowed));
        Assert.AreEqual(3, narrowed);
        Assert.IsFalse(((OscArgument)long.MaxValue).TryGetInt32(out _));
        Assert.IsFalse(((OscArgument)0.5f).TryGetInt32(out _));
        Assert.IsTrue(((OscArgument)true).TryGetInt32(out int one));
        Assert.AreEqual(1, one);
        Assert.IsTrue(((OscArgument)2).TryGetBoolean(out bool isSet));
        Assert.IsTrue(isSet);
    }

    [TestMethod]
    public void TryGet_OtherType_IsRefused()
    {
        OscArgument number = 1;

        Assert.IsFalse(number.TryGetString(out _));
        Assert.IsFalse(number.TryGetTimeTag(out _));
        Assert.IsFalse(number.TryGetCharacter(out _));
        Assert.IsFalse(number.TryGetColor(out _));
        Assert.IsFalse(number.TryGetMidi(out _));
        Assert.IsFalse(number.TryGetBlob(out ImmutableArray<byte> blob));
        Assert.IsEmpty(blob);
        Assert.IsFalse(number.TryGetArray(out ImmutableArray<OscArgument> items));
        Assert.IsEmpty(items);
        Assert.IsFalse(((OscArgument)"text").TryGetDouble(out _));
    }

    [TestMethod]
    public void TryGet_OwnType_GivesTheValue()
    {
        Assert.IsTrue(OscArgument.FromCharacter('x').TryGetCharacter(out char character));
        Assert.AreEqual('x', character);
        Assert.IsTrue(((OscArgument)new OscColor(255, 0, 9)).TryGetColor(out OscColor color));
        Assert.AreEqual(new OscColor(255, 0, 9, 255), color);
        Assert.IsTrue(
            ((OscArgument)new OscMidiMessage(1, 0x90, 60, 127)).TryGetMidi(out OscMidiMessage midi)
        );
        Assert.AreEqual(new OscMidiMessage(1, 0x90, 60, 127), midi);
        Assert.IsTrue(
            OscArgument.FromArray(1, "two").TryGetArray(out ImmutableArray<OscArgument> items)
        );
        Assert.AreSequenceEqual([1, "two"], items);
    }

    [TestMethod]
    public void Default_IsNil() => Assert.AreEqual(OscArgument.Nil, default);

    [TestMethod]
    public void ToString_EveryType_IsReadable() =>
        Assert.AreEqual(
            "/m -7 0.1 text blob[2] true nil impulse #FF000980 [1, x]",
            new OscMessage(
                "/m",
                -7,
                0.1f,
                "text",
                OscArgument.FromBlob([1, 2]),
                true,
                OscArgument.Nil,
                OscArgument.Impulse,
                new OscColor(255, 0, 9, 128),
                OscArgument.FromArray(1, OscArgument.FromCharacter('x'))
            ).ToString()
        );
}
