using OpenSoundControl.Core;

// Sends a value to itself over UDP and routes it to a handler.
using CancellationTokenSource stop = new(TimeSpan.FromSeconds(5), TimeProvider.System);
using OscUdpReceiver receiver = new(port: 0);
using var sender = OscUdpSender.Create("127.0.0.1", receiver.Port);

TaskCompletionSource<OscMessage> received = new();
OscRouter router = new();
using IDisposable route = router.On("/sample/*", message => received.TrySetResult(message));
Task listening = receiver.RunAsync(router, stop.Token);

await sender.SendAsync(new OscMessage("/sample/value", 0.5f, "half"), stop.Token);
Console.WriteLine($"Received {await received.Task.WaitAsync(stop.Token)}");

await stop.CancelAsync();
await listening;
