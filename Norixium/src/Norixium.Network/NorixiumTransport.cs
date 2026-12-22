using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Norixium.Core.Hashing;

namespace Norixium.Network;

public readonly record struct NetFrame(ushort ChannelId, uint Sequence, byte[] Payload)
{
    public const int MaxPayloadBytes = 4 * 1024 * 1024;

    public byte[] Serialize()
    {
        byte[] buf = new byte[14 + Payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), 10 + Payload.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(4, 2), ChannelId);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(6, 4), Sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(10, 4), Crc32.Compute(Payload));
        Payload.CopyTo(buf, 14);
        return buf;
    }

    public static async Task<NetFrame?> ReadAsync(Stream s, CancellationToken ct)
    {
        byte[] lenBuf = new byte[4];
        if (!await ReadExactAsync(s, lenBuf, ct)) return null;
        int bodyLen = BinaryPrimitives.ReadInt32LittleEndian(lenBuf);
        if (bodyLen < 10 || bodyLen > MaxPayloadBytes + 10) return null;

        byte[] body = new byte[bodyLen];
        if (!await ReadExactAsync(s, body, ct)) return null;

        ushort ch = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(0, 2));
        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(2, 4));
        uint crc = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(6, 4));
        byte[] payload = bodyLen > 10 ? body[10..] : Array.Empty<byte>();
        if (Crc32.Compute(payload) != crc) return null;
        return new NetFrame(ch, seq, payload);
    }

    private static async Task<bool> ReadExactAsync(Stream s, byte[] buf, CancellationToken ct)
    {
        int off = 0;
        while (off < buf.Length) { int n = await s.ReadAsync(buf.AsMemory(off, buf.Length - off), ct); if (n == 0) return false; off += n; }
        return true;
    }
}

public enum NetEventType : byte { PeerConnected, PeerDisconnected, DataReceived }
public readonly record struct NetEvent(NetEventType Type, int PeerId, NetFrame Frame);
public readonly record struct NetTelemetry(long BytesSent, long BytesReceived, long FramesSent, long FramesReceived, long DroppedBackpressure);

public sealed class NorixiumNetServer : IDisposable
{
    private const int MaxInboundQueue = 4096;
    private readonly ConcurrentDictionary<int, TcpClient> _peers = new();
    private readonly ConcurrentQueue<NetEvent> _events = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private int _nextPeerId;
    private long _bytesSent, _bytesRecv, _framesSent, _framesRecv, _dropped;

    public int MaxPeers { get; }
    public int ConnectedCount => _peers.Count;
    public int ListeningPort { get; private set; }
    public bool IsRunning { get; private set; }

    public NorixiumNetServer(int maxPeers = 16) => MaxPeers = Math.Max(1, maxPeers);

    public NetTelemetry GetTelemetry() => new(
        Interlocked.Read(ref _bytesSent), Interlocked.Read(ref _bytesRecv),
        Interlocked.Read(ref _framesSent), Interlocked.Read(ref _framesRecv),
        Interlocked.Read(ref _dropped));

    public void Start(int port)
    {
        Stop();
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        ListeningPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
        IsRunning = true;
        _ = AcceptLoopAsync(_cts.Token);
    }

    public int PollEvents(Action<NetEvent> handler)
    {
        int n = 0;
        while (_events.TryDequeue(out var ev)) { handler(ev); n++; }
        return n;
    }

    public async Task SendToAsync(int peerId, NetFrame frame)
    {
        if (!_peers.TryGetValue(peerId, out var c) || !c.Connected) return;
        byte[] raw = frame.Serialize();
        try { await c.GetStream().WriteAsync(raw); Interlocked.Add(ref _bytesSent, raw.Length); Interlocked.Increment(ref _framesSent); } catch { }
    }

    public async Task BroadcastAsync(NetFrame frame, int? excludePeerId = null)
    {
        byte[] raw = frame.Serialize();
        foreach (var kv in _peers)
        {
            if (excludePeerId.HasValue && kv.Key == excludePeerId.Value) continue;
            try { await kv.Value.GetStream().WriteAsync(raw); Interlocked.Add(ref _bytesSent, raw.Length); Interlocked.Increment(ref _framesSent); } catch { }
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            try
            {
                var c = await _listener.AcceptTcpClientAsync(ct);
                c.NoDelay = true;
                if (_peers.Count >= MaxPeers) { c.Close(); continue; }
                int id = Interlocked.Increment(ref _nextPeerId);
                _peers[id] = c;
                _events.Enqueue(new NetEvent(NetEventType.PeerConnected, id, default));
                _ = ReadLoopAsync(id, c, ct);
            }
            catch { if (ct.IsCancellationRequested) break; }
        }
    }

    private async Task ReadLoopAsync(int id, TcpClient c, CancellationToken ct)
    {
        try
        {
            var s = c.GetStream();
            while (!ct.IsCancellationRequested)
            {
                var f = await NetFrame.ReadAsync(s, ct);
                if (f is null) break;
                Interlocked.Add(ref _bytesRecv, 14 + f.Value.Payload.Length);
                Interlocked.Increment(ref _framesRecv);
                if (_events.Count >= MaxInboundQueue) Interlocked.Increment(ref _dropped);
                else _events.Enqueue(new NetEvent(NetEventType.DataReceived, id, f.Value));
            }
        }
        catch { }
        finally
        {
            _peers.TryRemove(id, out _);
            c.Dispose();
            _events.Enqueue(new NetEvent(NetEventType.PeerDisconnected, id, default));
        }
    }

    public void Stop()
    {
        IsRunning = false;
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }
        foreach (var kv in _peers) kv.Value.Dispose();
        _peers.Clear();
    }

    public void Dispose() => Stop();
}

public sealed class NorixiumNetClient : IDisposable
{
    private readonly ConcurrentQueue<NetFrame> _inbound = new();
    private TcpClient? _client;
    private CancellationTokenSource? _cts;
    private uint _nextSeq;

    public bool IsConnected => _client?.Connected == true;
    public event Action? Disconnected;

    public async Task ConnectAsync(string host, int port, CancellationToken ct = default)
    {
        Disconnect();
        _cts = new CancellationTokenSource();
        _client = new TcpClient { NoDelay = true };
        await _client.ConnectAsync(host, port, ct);
        _ = ReadLoopAsync(_cts.Token);
    }

    public async Task SendAsync(ushort channelId, byte[] payload)
    {
        if (_client is null || !_client.Connected) return;
        var f = new NetFrame(channelId, Interlocked.Increment(ref _nextSeq), payload);
        await _client.GetStream().WriteAsync(f.Serialize());
    }

    public int PollFrames(Action<NetFrame> handler)
    {
        int n = 0;
        while (_inbound.TryDequeue(out var f)) { handler(f); n++; }
        return n;
    }

    private async Task ReadLoopAsync(CancellationToken ct)
    {
        if (_client is null) return;
        try
        {
            var s = _client.GetStream();
            while (!ct.IsCancellationRequested)
            {
                var f = await NetFrame.ReadAsync(s, ct);
                if (f is null) break;
                _inbound.Enqueue(f.Value);
            }
        }
        catch { }
        finally { Disconnected?.Invoke(); }
    }

    public void Disconnect() { _cts?.Cancel(); _client?.Dispose(); _client = null; }
    public void Dispose() => Disconnect();
}

public sealed record LanSessionBeacon(string SessionId, string Title, string HostAddress, int TcpPort, int CurrentPeers, int MaxPeers, string Metadata);

public sealed class NorixiumLanDiscovery : IDisposable
{
    public const int DefaultPort = 46460;
    private readonly ConcurrentDictionary<string, (LanSessionBeacon Beacon, long LastSeenMs)> _discovered = new();
    private CancellationTokenSource? _cts;

    public event Action<LanSessionBeacon>? BeaconReceived;

    public IReadOnlyList<LanSessionBeacon> GetActiveSessions(int ttlMs = 5000)
    {
        long now = Environment.TickCount64;
        var list = new List<LanSessionBeacon>();
        foreach (var kv in _discovered)
        {
            if (now - kv.Value.LastSeenMs <= ttlMs) list.Add(kv.Value.Beacon);
            else _discovered.TryRemove(kv.Key, out _);
        }
        return list;
    }

    public void StartAdvertising(Func<LanSessionBeacon> provider, int port = DefaultPort, int intervalMs = 1200)
    {
        Stop();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            using var udp = new UdpClient { EnableBroadcast = true };
            var ep = new IPEndPoint(IPAddress.Broadcast, port);
            while (!ct.IsCancellationRequested)
            {
                try { byte[] b = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(provider())); await udp.SendAsync(b, b.Length, ep); } catch { }
                try { await Task.Delay(intervalMs, ct); } catch { break; }
            }
        }, ct);
    }

    public void StartListening(int port = DefaultPort)
    {
        Stop();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            using var udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var r = await udp.ReceiveAsync(ct);
                    var b = JsonSerializer.Deserialize<LanSessionBeacon>(Encoding.UTF8.GetString(r.Buffer));
                    if (b is not null)
                    {
                        var resolved = b with { HostAddress = r.RemoteEndPoint.Address.ToString() };
                        _discovered[resolved.SessionId] = (resolved, Environment.TickCount64);
                        BeaconReceived?.Invoke(resolved);
                    }
                }
                catch { if (ct.IsCancellationRequested) break; }
            }
        }, ct);
    }

    public void Stop() { _cts?.Cancel(); _cts?.Dispose(); _cts = null; }
    public void Dispose() => Stop();
}
