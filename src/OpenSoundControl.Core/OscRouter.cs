using System.Collections.Frozen;
using System.Collections.Immutable;

namespace OpenSoundControl.Core;

/// <summary>
/// Calls handlers for incoming messages. A handler is registered for an address, or for every address a pattern
/// matches (such as <c>/avatar/parameters/*</c>). A message whose own address is a pattern reaches every address it
/// matches, as OSC 1.0 asks. Several handlers may share an address; each is called.
/// </summary>
public sealed class OscRouter
{
    private readonly Lock _gate = new();
    private volatile Routes _routes = new([]);

    /// <summary>Calls a handler for every message on an address or matching a pattern.</summary>
    /// <param name="addressOrPattern">An address, or an OSC address pattern.</param>
    /// <param name="handler">The handler.</param>
    /// <returns>Removes the handler when disposed.</returns>
    public IDisposable On(string addressOrPattern, Action<OscMessage> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(addressOrPattern);
        ArgumentNullException.ThrowIfNull(handler);
        Route route = new(
            this,
            OscText.CheckedAddress(addressOrPattern),
            OscAddressPattern.IsPattern(addressOrPattern)
                ? OscAddressPattern.Parse(addressOrPattern)
                : null,
            handler
        );
        lock (_gate)
        {
            _routes = new Routes(_routes.All.Add(route));
        }

        return route;
    }

    /// <summary>Calls a handler with each message on a typed protocol message's address that reads as one.</summary>
    /// <typeparam name="TMessage">The typed message.</typeparam>
    /// <param name="handler">The handler.</param>
    /// <returns>Removes the handler when disposed.</returns>
    public IDisposable On<TMessage>(Action<TMessage> handler)
        where TMessage : IOscMessage<TMessage>
    {
        ArgumentNullException.ThrowIfNull(handler);
        return On(TMessage.Address, message =>
        {
            if (TMessage.TryRead(message, out TMessage? typed))
            {
                handler(typed);
            }
        });
    }

    /// <summary>Calls every handler a packet's messages match, in the order the packet has them.</summary>
    /// <param name="packet">The message or bundle.</param>
    /// <returns>How many handlers were called.</returns>
    public int Dispatch(OscPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        Routes routes = _routes;
        return packet is OscMessage single
            ? routes.Dispatch(single)
            : packet.Flatten().Sum(routes.Dispatch);
    }

    private void Remove(Route route)
    {
        lock (_gate)
        {
            _routes = new Routes(_routes.All.Remove(route));
        }
    }

    /// <summary>One state of the registrations, replaced as a whole, so a message never sees half of a change.</summary>
    private sealed class Routes(ImmutableArray<Route> all)
    {
        private readonly FrozenDictionary<string, ImmutableArray<Route>> _byAddress = all.Where(
                static route => route.Pattern is null
            )
            .GroupBy(static route => route.Address, StringComparer.Ordinal)
            .ToFrozenDictionary(
                static group => group.Key,
                static group => group.ToImmutableArray(),
                StringComparer.Ordinal
            );

        private readonly ImmutableArray<Route> _byPattern =
        [
            .. all.Where(static route => route.Pattern is not null),
        ];

        public ImmutableArray<Route> All { get; } = all;

        public int Dispatch(OscMessage message)
        {
            int called = 0;
            if (_byAddress.TryGetValue(message.Address, out ImmutableArray<Route> exact))
            {
                called += Call(exact, message);
            }
            else if (
                OscAddressPattern.IsPattern(message.Address)
                && OscAddressPattern.TryParse(message.Address, out OscAddressPattern? pattern)
            )
            {
                foreach ((string address, ImmutableArray<Route> matched) in _byAddress)
                {
                    called += pattern.IsMatch(address) ? Call(matched, message) : 0;
                }
            }

            foreach (Route route in _byPattern)
            {
                if (route.Pattern?.IsMatch(message.Address) == true)
                {
                    route.Handler(message);
                    called++;
                }
            }

            return called;
        }

        private static int Call(ImmutableArray<Route> routes, OscMessage message)
        {
            foreach (Route route in routes)
            {
                route.Handler(message);
            }

            return routes.Length;
        }
    }

    private sealed class Route(
        OscRouter router,
        string address,
        OscAddressPattern? pattern,
        Action<OscMessage> handler
    ) : IDisposable
    {
        private int _disposed;

        public string Address { get; } = address;

        public OscAddressPattern? Pattern { get; } = pattern;

        public Action<OscMessage> Handler { get; } = handler;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                router.Remove(this);
            }
        }
    }
}
