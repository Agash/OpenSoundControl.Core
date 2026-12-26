using System.Net;
using System.Net.Sockets;

namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscUdpTests(TestContext testContext)
{
    private CancellationToken Ct => testContext.CancellationToken;

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task SendBundleAsync_MoreThanADatagram_ArrivesInOrderWithinTheLimitAsync()
    {
        using OscUdpReceiver receiver = new(0);
        using OscUdpSender sender = new(
            new IPEndPoint(IPAddress.Loopback, receiver.Port),
            maxDatagramBytes: 200
        );
        OscMessage[] messages =
        [
            .. Enumerable.Range(0, 20).Select(static n => new OscMessage("/n", n)),
        ];

        await sender.SendBundleAsync(messages, new OscTimeTag(7), Ct);

        List<OscMessage> read = [];
        await foreach (OscReceived received in receiver.ReadAllAsync(Ct))
        {
            Assert.IsLessThanOrEqualTo(200, OscCodec.GetSize(received.Packet));
            Assert.AreEqual(
                new OscTimeTag(7),
                Assert.IsInstanceOfType<OscBundle>(received.Packet).TimeTag
            );
            read.AddRange(received.Packet.Flatten());
            if (read.Count == messages.Length)
            {
                break;
            }
        }

        Assert.AreSequenceEqual(messages, read);
    }

    // The name is looked up on the first send, and 127.0.0.1 is where OSC applications listen.
    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task SendAsync_TypedMessageToLocalhost_ArrivesOnIpv4Async()
    {
        using OscUdpReceiver receiver = new(0);
        using var sender = OscUdpSender.Create("localhost", receiver.Port);

        await sender.SendAsync(new SmileMessage(0.5f), Ct);

        OscReceived received = await receiver.ReadAllAsync(Ct).FirstAsync(Ct);
        Assert.AreEqual(new SmileMessage(0.5f).ToOsc(), received.Packet);
        Assert.AreEqual(IPAddress.Loopback, received.Sender.Address);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task SendAsync_NobodyListens_KeepsWorkingAsync()
    {
        int port;
        using (OscUdpReceiver closed = new(0))
        {
            port = closed.Port;
        }

        using var sender = OscUdpSender.Create("127.0.0.1", port);
        await sender.SendAsync(new OscMessage("/lost"), Ct);
        await sender.SendAsync(new OscMessage("/lost"), Ct);
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task RunAsync_UnreadableDatagramAndFailingHandler_KeepsReadingAsync()
    {
        using OscUdpReceiver receiver = new(0);
        using UdpClient raw = new();
        raw.Connect(IPAddress.Loopback, receiver.Port);
        OscRouter router = new();
        TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable failing = router.On("/fail", static _ =>
            throw new InvalidOperationException("The handler failed.")
        );
        using IDisposable ok = router.On("/ok", _ => arrived.TrySetResult());
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        Task run = receiver.RunAsync(router, stop.Token);

        _ = await raw.SendAsync("garbage"u8.ToArray(), Ct);
        _ = await raw.SendAsync(OscCodec.Encode(new OscMessage("/fail")), Ct);
        _ = await raw.SendAsync(OscCodec.Encode(new OscMessage("/ok")), Ct);

        await arrived.Task.WaitAsync(Ct);
        await stop.CancelAsync();
        await run;
    }

    [TestMethod]
    [Timeout(10_000, CooperativeCancellation = true)]
    public async Task Dispose_WhileReading_EndsTheReadingAsync()
    {
        OscUdpReceiver receiver = new(0);
        Task run = receiver.RunAsync(new OscRouter(), Ct);

        receiver.Dispose();

        await run.WaitAsync(Ct);
    }
}
