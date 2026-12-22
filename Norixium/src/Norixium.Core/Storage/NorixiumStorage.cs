using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Systems;
using Norixium.Core.Serialization;

namespace Norixium.Core.Storage;

/// <summary>
/// Atomic, crash-safe, CRC32-verified USB-portable KV store with automatic .bak failover.
/// </summary>
public sealed class NorixiumVault
{
    private readonly string _root;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private readonly object _lock = new();

    public string RootPath => _root;

    public NorixiumVault(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    public void Set<T>(string ns, string key, T value)
        => AtomicWrite(Resolve(ns, key, ".json"), Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, _json)));

    public T? Get<T>(string ns, string key, T? fallback = default)
    {
        string path = Resolve(ns, key, ".json");
        lock (_lock)
        {
            if (TryReadJson<T>(path, out var v)) return v;
            if (TryReadJson<T>(path + ".bak", out var b)) return b;
            return fallback;
        }
    }

    public void SetBinary(string ns, string key, ushort schemaVersion, ReadOnlySpan<byte> data, bool compress = true)
        => AtomicWrite(Resolve(ns, key, ".nrxm"), BinaryEnvelope.Pack(schemaVersion, data, compress));

    public bool TryGetBinary(string ns, string key, out ushort schemaVersion, out byte[] payload)
    {
        schemaVersion = 0;
        payload = Array.Empty<byte>();
        string path = Resolve(ns, key, ".nrxm");
        lock (_lock)
        {
            if (TryReadBin(path, out schemaVersion, out payload)) return true;
            if (TryReadBin(path + ".bak", out schemaVersion, out payload)) return true;
            return false;
        }
    }

    private void AtomicWrite(string path, byte[] bytes)
    {
        string tmp = path + ".tmp";
        string bak = path + ".bak";
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Replace(tmp, path, bak, ignoreMetadataErrors: true);
            else File.Move(tmp, path);
        }
    }

    private bool TryReadJson<T>(string path, out T? value)
    {
        value = default;
        if (!File.Exists(path)) return false;
        try { value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), _json); return true; }
        catch { return false; }
    }

    private static bool TryReadBin(string path, out ushort ver, out byte[] payload)
    {
        ver = 0; payload = Array.Empty<byte>();
        if (!File.Exists(path)) return false;
        try { return BinaryEnvelope.TryUnpack(File.ReadAllBytes(path), out ver, out payload); }
        catch { return false; }
    }

    private string Resolve(string ns, string key, string ext)
        => Path.Combine(_root, Sanitize(ns), Sanitize(key) + ext);

    private static string Sanitize(string s)
    {
        var inv = Path.GetInvalidFileNameChars();
        return new string(s.Select(c => inv.Contains(c) ? '_' : c).ToArray());
    }
}

/// <summary>
/// Region-grouped ZLib+CRC32 sector store with bounded in-memory LRU cache and dirty writeback flushing.
/// </summary>
public sealed class NorixiumRegionArchive
{
    private readonly record struct SectorKey(string Store, string Layer, int X, int Z);
    private sealed class CachedSector(SectorKey key, ushort schema, byte[] data, bool dirty)
    {
        public SectorKey Key = key;
        public ushort Schema = schema;
        public byte[] Data = data;
        public bool Dirty = dirty;
    }

    private readonly string _root;
    private readonly int _maxCachedSectors;
    private readonly Dictionary<SectorKey, LinkedListNode<CachedSector>> _cacheMap = new();
    private readonly LinkedList<CachedSector> _lruList = new();
    private readonly object _lock = new();

    public NorixiumRegionArchive(string root, int maxCachedSectors = 256)
    {
        _root = root;
        _maxCachedSectors = Math.Max(16, maxCachedSectors);
        Directory.CreateDirectory(_root);
    }

    public void WriteSector(string storeId, string layer, int sx, int sz, ushort schemaVersion, ReadOnlySpan<byte> rawData, bool immediateFlush = false)
    {
        var key = new SectorKey(storeId, layer, sx, sz);
        byte[] copy = rawData.ToArray();
        lock (_lock)
        {
            if (_cacheMap.TryGetValue(key, out var node))
            {
                node.Value.Schema = schemaVersion;
                node.Value.Data = copy;
                node.Value.Dirty = !immediateFlush;
                _lruList.Remove(node);
                _lruList.AddFirst(node);
            }
            else
            {
                var n = new LinkedListNode<CachedSector>(new CachedSector(key, schemaVersion, copy, !immediateFlush));
                _lruList.AddFirst(n);
                _cacheMap[key] = n;
                EvictIfNeeded();
            }

            if (immediateFlush) PersistToDisk(key, schemaVersion, copy);
        }
    }

    public bool TryReadSector(string storeId, string layer, int sx, int sz, out ushort schemaVersion, out byte[] rawData)
    {
        var key = new SectorKey(storeId, layer, sx, sz);
        lock (_lock)
        {
            if (_cacheMap.TryGetValue(key, out var node))
            {
                _lruList.Remove(node);
                _lruList.AddFirst(node);
                schemaVersion = node.Value.Schema;
                rawData = node.Value.Data.ToArray();
                return true;
            }

            string path = ResolvePath(key);
            if (!File.Exists(path)) { schemaVersion = 0; rawData = Array.Empty<byte>(); return false; }

            if (!BinaryEnvelope.TryUnpack(File.ReadAllBytes(path), out schemaVersion, out rawData))
                return false;

            var n = new LinkedListNode<CachedSector>(new CachedSector(key, schemaVersion, rawData.ToArray(), false));
            _lruList.AddFirst(n);
            _cacheMap[key] = n;
            EvictIfNeeded();
            return true;
        }
    }

    public int FlushAll()
    {
        int flushed = 0;
        lock (_lock)
        {
            foreach (var item in _lruList)
            {
                if (item.Dirty)
                {
                    PersistToDisk(item.Key, item.Schema, item.Data);
                    item.Dirty = false;
                    flushed++;
                }
            }
        }
        return flushed;
    }

    private void EvictIfNeeded()
    {
        while (_lruList.Count > _maxCachedSectors)
        {
            var last = _lruList.Last!;
            if (last.Value.Dirty) PersistToDisk(last.Value.Key, last.Value.Schema, last.Value.Data);
            _cacheMap.Remove(last.Value.Key);
            _lruList.RemoveLast();
        }
    }

    private void PersistToDisk(SectorKey key, ushort schema, byte[] data)
    {
        string path = ResolvePath(key);
        string tmp = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(tmp, BinaryEnvelope.Pack(schema, data, compress: true));
        File.Move(tmp, path, overwrite: true);
    }

    private string ResolvePath(SectorKey k)
        => Path.Combine(_root, Sanitize(k.Store), Sanitize(k.Layer), $"r.{k.X >> 4}.{k.Z >> 4}", $"s.{k.X}.{k.Z}.nrxsec");

    private static string Sanitize(string s)
    {
        var inv = Path.GetInvalidFileNameChars();
        return new string(s.Select(c => inv.Contains(c) ? '_' : c).ToArray());
    }
}

/// <summary>
/// Priority-layered Virtual File System with debounced hot-reload FileSystemWatcher and .zip/.nrxpak archive mounts.
/// </summary>
public sealed class NorixiumVfs : IVirtualFileSystem
{
    private abstract class Mount(int priority) : IDisposable
    {
        public int Priority { get; } = priority;
        public abstract bool Exists(string normPath);
        public abstract byte[]? ReadBytes(string normPath);
        public virtual void Dispose() { }
    }

    private sealed class DirMount : Mount
    {
        private readonly string _root;
        private readonly FileSystemWatcher? _watcher;
        private readonly Dictionary<string, long> _lastEmitTick = new(StringComparer.OrdinalIgnoreCase);

        public DirMount(string root, int priority, Action<string>? onChange) : base(priority)
        {
            _root = Path.GetFullPath(root);
            if (onChange is not null)
            {
                _watcher = new FileSystemWatcher(_root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                    EnableRaisingEvents = true
                };
                _watcher.Changed += (_, e) => DebouncedEmit(e.FullPath, onChange);
                _watcher.Created += (_, e) => DebouncedEmit(e.FullPath, onChange);
                _watcher.Renamed += (_, e) => DebouncedEmit(e.FullPath, onChange);
            }
        }

        private void DebouncedEmit(string fullPath, Action<string> cb)
        {
            string rel = Path.GetRelativePath(_root, fullPath).Replace('\\', '/');
            long now = Environment.TickCount64;
            lock (_lastEmitTick)
            {
                if (_lastEmitTick.TryGetValue(rel, out long prev) && now - prev < 150) return;
                _lastEmitTick[rel] = now;
            }
            cb(rel);
        }

        public override bool Exists(string normPath)
            => File.Exists(Path.Combine(_root, normPath.Replace('/', Path.DirectorySeparatorChar)));

        public override byte[]? ReadBytes(string normPath)
        {
            string full = Path.Combine(_root, normPath.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(full) ? File.ReadAllBytes(full) : null;
        }

        public override void Dispose() => _watcher?.Dispose();
    }

    private sealed class ArchiveMount : Mount
    {
        private readonly ZipArchive _zip;
        private readonly object _lock = new();
        public ArchiveMount(string path, int priority) : base(priority) => _zip = ZipFile.OpenRead(path);

        public override bool Exists(string normPath) { lock (_lock) return _zip.GetEntry(normPath) is not null; }
        public override byte[]? ReadBytes(string normPath)
        {
            lock (_lock)
            {
                var entry = _zip.GetEntry(normPath);
                if (entry is null) return null;
                using var s = entry.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
        public override void Dispose() => _zip.Dispose();
    }

    private readonly List<Mount> _mounts = new();
    private readonly object _lock = new();
    public event Action<string>? FileChanged;

    public void MountDirectory(string directoryPath, int priority = 0, bool watchForChanges = false)
    {
        if (!Directory.Exists(directoryPath)) return;
        lock (_lock)
        {
            _mounts.Add(new DirMount(directoryPath, priority, watchForChanges ? p => FileChanged?.Invoke(p) : null));
            _mounts.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }
    }

    public void MountArchive(string archivePath, int priority = 10)
    {
        if (!File.Exists(archivePath)) return;
        lock (_lock)
        {
            _mounts.Add(new ArchiveMount(archivePath, priority));
            _mounts.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }
    }

    public bool Exists(string virtualPath)
    {
        string norm = Normalize(virtualPath);
        lock (_lock) { foreach (var m in _mounts) if (m.Exists(norm)) return true; return false; }
    }

    public byte[]? ReadBytes(string virtualPath)
    {
        string norm = Normalize(virtualPath);
        lock (_lock) { foreach (var m in _mounts) { var b = m.ReadBytes(norm); if (b is not null) return b; } return null; }
    }

    public string? ReadText(string virtualPath)
    {
        var b = ReadBytes(virtualPath);
        return b is null ? null : Encoding.UTF8.GetString(b);
    }

    private static string Normalize(string p) => p.Replace('\\', '/').TrimStart('/');

    public void Dispose()
    {
        lock (_lock) { foreach (var m in _mounts) m.Dispose(); _mounts.Clear(); }
    }
}
