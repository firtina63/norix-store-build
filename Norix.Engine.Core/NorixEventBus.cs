using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Norix.Engine.Core
{
    public sealed class NorixIpcPacket
    {
        public string Id { get; init; } = "ipc_" + Guid.NewGuid().ToString("N")[..10];
        public string Channel { get; init; } = string.Empty;
        public string Sender { get; init; } = "norix.kernel";
        public DateTime Timestamp { get; init; } = DateTime.Now;
        public object Payload { get; init; }
    }

    public sealed class NorixEventBus
    {
        private readonly ConcurrentDictionary<string, List<Action<NorixIpcPacket>>> _subs = new();
        private readonly ConcurrentDictionary<string, Func<object, Task<object>>> _rpc = new();
        private readonly LinkedList<NorixIpcPacket> _history = new();
        private readonly object _lock = new();

        public IDisposable Subscribe(string channel, Action<NorixIpcPacket> handler)
        {
            var list = _subs.GetOrAdd(channel, _ => new List<Action<NorixIpcPacket>>());
            lock (list) { list.Add(handler); }
            return new Unsubscriber(list, handler);
        }

        public string Emit(string channel, object payload = null, string sender = "norix.kernel")
        {
            var packet = new NorixIpcPacket { Channel = channel, Sender = sender, Payload = payload, Timestamp = DateTime.Now };
            lock (_lock)
            {
                _history.AddFirst(packet);
                while (_history.Count > 250) _history.RemoveLast();
            }
            Dispatch(channel, packet);
            int colon = channel.IndexOf(':');
            if (colon > 0) Dispatch(channel[..colon] + ":*", packet);
            Dispatch("*", packet);
            return packet.Id;
        }

        private void Dispatch(string key, NorixIpcPacket packet)
        {
            if (!_subs.TryGetValue(key, out var list)) return;
            Action<NorixIpcPacket>[] copy;
            lock (list) { copy = list.ToArray(); }
            foreach (var fn in copy) { try { fn(packet); } catch { } }
        }

        public void RegisterRpc(string method, Func<object, Task<object>> handler) => _rpc[method] = handler;

        public async Task<object> InvokeRpcAsync(string method, object args = null)
        {
            if (!_rpc.TryGetValue(method, out var fn))
                throw new InvalidOperationException($"Norix RPC metodu kayıtlı değil: {method}");
            return await fn(args);
        }

        public IReadOnlyList<NorixIpcPacket> GetHistory(int limit = 50)
        {
            lock (_lock) { return _history.Take(limit).ToList(); }
        }

        private sealed class Unsubscriber : IDisposable
        {
            private readonly List<Action<NorixIpcPacket>> _list;
            private readonly Action<NorixIpcPacket> _handler;
            public Unsubscriber(List<Action<NorixIpcPacket>> list, Action<NorixIpcPacket> handler) { _list = list; _handler = handler; }
            public void Dispose() { lock (_list) { _list.Remove(_handler); } }
        }
    }
}
