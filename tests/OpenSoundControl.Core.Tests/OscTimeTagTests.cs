namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscTimeTagTests
{
    // The NTP seconds wrap on 2036-02-07 06:28:16.
    [TestMethod]
    [DataRow("1970-01-01T00:00:00.0000000+00:00", 0x83AA_7E80_0000_0000)]
    [DataRow("2026-12-26T12:34:56.1234567+00:00", null)]
    [DataRow("2036-02-07T06:28:15.9999999+00:00", null)]
    [DataRow("2036-02-07T06:28:17.0000000+00:00", 0x0000_0001_0000_0000UL)]
    [DataRow("2050-06-01T00:00:00.0000001+00:00", null)]
    public void FromDateTimeOffset_Instant_ReadsBackExactly(string instant, ulong? value)
    {
        var time = DateTimeOffset.Parse(instant, System.Globalization.CultureInfo.InvariantCulture);

        var tag = OscTimeTag.FromDateTimeOffset(time);

        Assert.AreEqual(time, tag.ToDateTimeOffset());
        Assert.AreEqual(value ?? tag.Value, tag.Value);
    }

    [TestMethod]
    public void Immediately_HasNoInstant()
    {
        Assert.IsNull(OscTimeTag.Immediately.ToDateTimeOffset());
        Assert.AreEqual("immediately", OscTimeTag.Immediately.ToString());
    }
}
