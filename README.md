# OpenSoundControl.Core

Open Sound Control (OSC) for .NET 11 and .NET 10. No reflection, Native AOT compatible.

```bash
dotnet add package OpenSoundControl.Core --prerelease
```

## Send and receive over UDP

```csharp
using OpenSoundControl.Core;

using OscUdpSender sender = OscUdpSender.Create("127.0.0.1", 9000);
await sender.SendAsync(new OscMessage("/avatar/parameters/Smile", 1f), ct);

using OscUdpReceiver receiver = new(9001);
OscRouter router = new();
using IDisposable route = router.On("/avatar/parameters/*", message => Console.WriteLine(message));
await receiver.RunAsync(router, ct);
```

Numbers, strings, booleans, time tags, colors and MIDI messages convert to an `OscArgument` by themselves; `OscArgument.From...`
makes the rest (blobs, symbols, characters, arrays, nil, impulse). `TryGet...` reads one, and converts between the number
types.

- `OscUdpReceiver` listens on loopback. Pass another address to listen beyond this machine, and call
  `JoinMulticastGroup` for multicast.
- `RunAsync` logs a handler that throws and goes on. `ReadAllAsync` gives each packet with its sender, for a loop of
  your own.
- `OscUdpSender` looks a host name up when it sends first, may send to broadcast addresses, and is safe to use from
  several threads. `SendBundleAsync` packs messages into as few datagrams as fit an Ethernet frame.

## Route by address

`OscRouter.On` takes an address or a pattern. The patterns are those of OSC 1.0, and the `//` of OSC 1.1:

| Pattern | Matches |
|---|---|
| `?` | one character |
| `*` | any characters within one part of the address |
| `[abc]`, `[a-z]`, `[!a-z]` | one character in the set, or not in it |
| `{foo,bar}` | one of the texts |
| `//` | any number of parts |

A message may be sent to a pattern as well, `/mixer/*/mute` for example. It reaches the handler of every address it matches.
Matching takes no longer than the pattern's length times the address's, whatever arrives.

## Typed messages

A protocol on OSC declares its messages once, and sends and routes them typed:

```csharp
public sealed record Smile(float Value) : IOscMessage<Smile>
{
    public static string Address => "/avatar/parameters/Smile";

    public static bool TryRead(OscMessage message, [NotNullWhen(true)] out Smile? value)
    {
        value = message.Arguments is [var first] && first.TryGetSingle(out float smile) ? new(smile) : null;
        return value is not null;
    }

    public OscMessage ToOsc() => new(Address, Value);
}

using IDisposable smiles = router.On<Smile>(smile => Console.WriteLine(smile.Value));
await sender.SendAsync(new Smile(0.5f), ct);
```

[`Vmc.Client`](https://github.com/Agash/Vmc.Client) (the VMC protocol) is built this way.

## TCP, serial ports and files

A stream needs a mark between packets. `OscConnection` writes and reads SLIP, which OSC 1.1 requires, or the length before
each packet, as OSC 1.0 describes:

```csharp
await using OscConnection console = await OscConnection.ConnectTcpAsync("192.168.1.20", 53000, OscStreamFraming.Slip, ct);
await console.SendAsync(new OscMessage("/cue/1/start"), ct);
await foreach (OscPacket packet in console.ReadAllAsync(ct))
{
    foreach (OscMessage message in packet.Flatten())
    {
        Console.WriteLine(message);
    }
}
```

`OscTcpListener` accepts such connections, and the constructor of `OscConnection` takes any `Stream`.

## Packets and time tags

`OscPacket` is an `OscMessage` or an `OscBundle`, and nothing else, so a `switch` over the two is complete. `OscCodec` turns
packets into bytes and back, for transports of your own.

A bundle keeps its time tag. The library does not wait for it: OSC 1.0 asks receivers to, OSC 1.1 leaves the meaning to the
two sides, and many senders set it to when they measured. `OscTimeTag` converts from and to `DateTimeOffset` between 1968 and
2104.

A message that cannot be read, or uses a type tag OSC does not define, is discarded, and the rest of its bundle is kept.

## Specifications

- [OSC 1.0](https://opensoundcontrol.stanford.edu/spec-1_0.html), with all its optional argument types
- [Features and Future of Open Sound Control version 1.1](https://opensoundcontrol.stanford.edu/files/2009-NIME-OSC-1.1.pdf)

## License

MIT
