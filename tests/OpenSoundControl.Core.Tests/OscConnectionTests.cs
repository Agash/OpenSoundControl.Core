namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscConnectionTests(TestContext testContext)
{
    // The integers hold SLIP's END and ESC, alone and beside each other.
    private static readonly OscMessage[] _messages =
    [
        new("/plain", "text"),
        new("/special", unchecked((int)0xC0DB_DCDD), unchecked((int)0xDBDB_C0C0)),
        new("/end"),
    ];

    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [DataRow(OscStreamFraming.Slip)]
    [DataRow(OscStreamFraming.LengthPrefix)]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task ReadAllAsync_OverTcp_ReceivesWhatWasSentAsync(OscStreamFraming framing)
    {
        using OscTcpListener listener = new(0, framing: framing);
        await using OscConnection client = await OscConnection.ConnectTcpAsync(
            "127.0.0.1",
            listener.Port,
            framing,
            Ct
        );
        await using OscConnection server = await listener.AcceptAllAsync(Ct).FirstAsync(Ct);

        foreach (OscMessage message in _messages)
        {
            await client.SendAsync(message, Ct);
        }

        await client.SendAsync(new SmileMessage(1), Ct);

        List<OscPacket> read = await server
            .ReadAllAsync(Ct)
            .Take(_messages.Length + 1)
            .ToListAsync(Ct);
        Assert.AreSequenceEqual([.. _messages, new SmileMessage(1).ToOsc()], read);
    }

    [TestMethod]
    [DataRow(OscStreamFraming.Slip)]
    [DataRow(OscStreamFraming.LengthPrefix)]
    public async Task ReadAllAsync_FromAFile_EndsWithItAsync(OscStreamFraming framing)
    {
        MemoryStream written = new();
        await using (OscConnection writer = new(written, framing))
        {
            foreach (OscMessage message in _messages)
            {
                await writer.SendAsync(message, Ct);
            }
        }

        await using OscConnection reader = new(new MemoryStream(written.ToArray()), framing);

        Assert.AreSequenceEqual(_messages, await reader.ReadAllAsync(Ct).ToListAsync(Ct));
    }

    [TestMethod]
    public async Task SendAsync_Slip_FramesAsRfc1055WithDoubleEndAsync()
    {
        MemoryStream written = new();
        await using OscConnection stream = new(written);

        await stream.SendAsync(new OscMessage("/a", unchecked((int)0xC0DB_0001)), Ct);

        byte[] frame = [0xC0, .. "/a\0\0,i\0\0"u8, 0xDB, 0xDC, 0xDB, 0xDD, 0, 1, 0xC0];
        Assert.AreSequenceEqual(frame, written.ToArray());
    }

    [TestMethod]
    public async Task ReadAllAsync_PacketAboveTheLimit_ThrowsAsync()
    {
        await using OscConnection sized = new(
            new MemoryStream([0x7F, 0xFF, 0xFF, 0xFF]),
            OscStreamFraming.LengthPrefix
        );
        await using OscConnection endless = new(
            new MemoryStream(new byte[100]),
            maxPacketBytes: 16
        );

        _ = await Assert.ThrowsExactlyAsync<InvalidDataException>(async () =>
            await sized.ReadAllAsync(Ct).ToListAsync(Ct)
        );
        _ = await Assert.ThrowsExactlyAsync<InvalidDataException>(async () =>
            await endless.ReadAllAsync(Ct).ToListAsync(Ct)
        );
    }
}
