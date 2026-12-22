using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Handles;
using Norixium.Abstractions.Systems;
using Norixium.Core.Hashing;

namespace Norixium.Core.Assets;

public sealed class NorixiumAssetManager : IDisposable
{
    private interface IBucket : IDisposable { void Reload(string path, IVirtualFileSystem vfs); string Report(); }

    private sealed class Bucket<T>(IAssetLoader<T> loader) : IBucket
    {
        private sealed class Entry(string path, T asset) { public string Path = path; public T Asset = asset; public int Refs = 1; }
        private readonly GenerationalPool<Entry> _pool = new(64, 0xA2, $"Asset<{typeof(T).Name}>");
        private readonly Dictionary<ulong, GenerationalHandle> _map = new();
        private readonly object _lock = new();

        public AssetHandle<T> Load(string path, IVirtualFileSystem vfs)
        {
            string norm = path.Replace('\\', '/').TrimStart('/');
            ulong id = XxHash64.Compute(norm);
            lock (_lock)
            {
                if (_map.TryGetValue(id, out var existing) && _pool.IsAlive(existing))
                {
                    _pool.GetRef(existing).Refs++;
                    return new AssetHandle<T>(existing);
                }
            }
            byte[] raw = vfs.ReadBytes(norm) ?? throw new FileNotFoundException($"Asset not found: {norm}");
            T loaded = loader.Load(norm, raw);
            lock (_lock)
            {
                var h = _pool.Allocate(new Entry(norm, loaded));
                _map[id] = h;
                return new AssetHandle<T>(h);
            }
        }

        public bool TryGet(AssetHandle<T> h, out T asset)
        {
            lock (_lock)
            {
                if (_pool.TryGet(h.Handle, out var e)) { asset = e.Asset; return true; }
            }
            asset = default!; return false;
        }

        public void Release(AssetHandle<T> h)
        {
            lock (_lock)
            {
                if (!_pool.IsAlive(h.Handle)) return;
                ref var e = ref _pool.GetRef(h.Handle);
                if (--e.Refs <= 0 && _pool.Free(h.Handle, out var rem))
                {
                    _map.Remove(XxHash64.Compute(rem.Path));
                    loader.Unload(rem.Asset);
                }
            }
        }

        public void Reload(string path, IVirtualFileSystem vfs)
        {
            string norm = path.Replace('\\', '/').TrimStart('/');
            ulong id = XxHash64.Compute(norm);
            lock (_lock)
            {
                if (!_map.TryGetValue(id, out var h) || !_pool.IsAlive(h)) return;
                byte[]? bytes = vfs.ReadBytes(norm);
                if (bytes is null) return;
                ref var e = ref _pool.GetRef(h);
                var old = e.Asset;
                e.Asset = loader.Load(norm, bytes);
                loader.Unload(old);
            }
        }

        public string Report() { lock (_lock) return _pool.FormatLeakReport(); }

        public void Dispose()
        {
            lock (_lock) { _pool.ForEach((_, e) => loader.Unload(e.Asset)); _map.Clear(); }
        }
    }

    private readonly IVirtualFileSystem _vfs;
    private readonly ConcurrentDictionary<Type, IBucket> _buckets = new();

    public NorixiumAssetManager(IVirtualFileSystem vfs)
    {
        _vfs = vfs;
        _vfs.FileChanged += p => { foreach (var b in _buckets.Values) b.Reload(p, _vfs); };
    }

    public void RegisterLoader<T>(IAssetLoader<T> loader) => _buckets[typeof(T)] = new Bucket<T>(loader);

    public AssetHandle<T> Load<T>(string path)
        => _buckets.TryGetValue(typeof(T), out var b) ? ((Bucket<T>)b).Load(path, _vfs) : throw new InvalidOperationException($"No loader for {typeof(T).Name}.");

    public bool TryGet<T>(AssetHandle<T> h, out T asset)
    {
        if (_buckets.TryGetValue(typeof(T), out var b)) return ((Bucket<T>)b).TryGet(h, out asset);
        asset = default!; return false;
    }

    public void Release<T>(AssetHandle<T> h) { if (_buckets.TryGetValue(typeof(T), out var b)) ((Bucket<T>)b).Release(h); }
    public IReadOnlyList<string> GetLeakAudit() => _buckets.Values.Select(b => b.Report()).ToArray();
    public void Dispose() { foreach (var b in _buckets.Values) b.Dispose(); _buckets.Clear(); }
}

public sealed class GlbContainer
{
    public uint Version { get; }
    public JsonDocument Metadata { get; }
    public byte[] BinaryBuffer { get; }

    private GlbContainer(uint version, JsonDocument metadata, byte[] bin) { Version = version; Metadata = metadata; BinaryBuffer = bin; }

    public static GlbContainer Parse(ReadOnlySpan<byte> glb)
    {
        if (glb.Length < 12 || BinaryPrimitives.ReadUInt32LittleEndian(glb[..4]) != 0x46546C67u)
            throw new InvalidDataException("Invalid GLB magic.");
        uint ver = BinaryPrimitives.ReadUInt32LittleEndian(glb.Slice(4, 4));
        uint total = BinaryPrimitives.ReadUInt32LittleEndian(glb.Slice(8, 4));
        int off = 12;
        JsonDocument? doc = null;
        byte[] bin = Array.Empty<byte>();
        while (off + 8 <= total && off + 8 <= glb.Length)
        {
            uint len = BinaryPrimitives.ReadUInt32LittleEndian(glb.Slice(off, 4));
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(glb.Slice(off + 4, 4));
            off += 8;
            if (off + len > glb.Length) break;
            var slice = glb.Slice(off, (int)len);
            if (type == 0x4E4F534Au) doc = JsonDocument.Parse(Encoding.UTF8.GetString(slice));
            else if (type == 0x004E4942u) bin = slice.ToArray();
            off += (int)len;
        }
        return doc is null ? throw new InvalidDataException("GLB missing JSON chunk.") : new GlbContainer(ver, doc, bin);
    }
}
