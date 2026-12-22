using System.Collections.Concurrent;
using System.Numerics;
using Norixium.Abstractions.Jobs;
using Norixium.Abstractions.Systems;
using Norixium.Core.Numerics;
using Norixium.Core.Storage;
using Norixium.NativeBridge;

namespace Norixium.Voxel;

public sealed record PlayerSaveState(float X, float Y, float Z, float Yaw, float Pitch, int SelectedSlot, bool FlightMode);

public sealed class VoxelWorld : IVoxelColliderSource
{
    public const int WaterLevel = 22;
    public const int MaxWaterSpread = 5;
    private const ushort SectorSchema = 1;
    private static readonly (int Dx, int Dz)[] CardinalDirs = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly ConcurrentDictionary<(int Cx, int Cz), VoxelChunk> _chunks = new();
    private readonly ConcurrentDictionary<(int Cx, int Cz), byte> _generating = new();
    private readonly Dictionary<(int X, int Y, int Z), byte> _waterFlowDepth = new();
    private float _waterTickTimer;
    private readonly NorixiumNoise _terrainNoise;
    private readonly NorixiumNoise _caveNoise;
    private readonly NorixiumNoise _biomeNoise;
    private readonly NorixiumRegionArchive? _regions;
    private readonly INorixiumJobScheduler? _jobs;
    private readonly string _worldId;
    private readonly bool _useNativeAccelerator;

    public long Seed { get; }
    public int LoadedChunkCount => _chunks.Count;
    public bool UsingNativeCppAccelerator => _useNativeAccelerator && NorixiumNativeBridge.IsNativeAvailable;
    public string GeneratorBackendName => UsingNativeCppAccelerator ? NorixiumNativeBridge.BackendName : "C# Managed (NorixiumNoise)";
    public event Action<(int Cx, int Cz)>? ChunkUnloaded;

    public VoxelWorld(
        long seed,
        NorixiumRegionArchive? regions = null,
        INorixiumJobScheduler? jobs = null,
        string worldId = "nori_world",
        bool useNativeAccelerator = true)
    {
        Seed = seed;
        _regions = regions;
        _jobs = jobs;
        _worldId = worldId;
        _useNativeAccelerator = useNativeAccelerator;
        _terrainNoise = new NorixiumNoise(seed);
        _caveNoise = new NorixiumNoise(seed ^ 0x517CC1B727220A95L);
        _biomeNoise = new NorixiumNoise(seed ^ 0x2545F4914F6CDD1DL);
    }

    public bool IsSolidAt(int x, int y, int z) => VoxelBlockRegistry.IsSolid(GetBlock(x, y, z));

    public VoxelBlockType GetBlock(int wx, int wy, int wz)
    {
        if (wy < 0 || wy >= VoxelChunk.SizeY) return VoxelBlockType.Air;
        int cx = FloorDiv(wx, VoxelChunk.SizeX);
        int cz = FloorDiv(wz, VoxelChunk.SizeZ);
        if (!_chunks.TryGetValue((cx, cz), out var chunk)) return VoxelBlockType.Air;
        return chunk.GetLocal(wx - cx * VoxelChunk.SizeX, wy, wz - cz * VoxelChunk.SizeZ);
    }

    public bool SetBlock(int wx, int wy, int wz, VoxelBlockType type, bool markPlayerModified = true)
    {
        if (wy < 0 || wy >= VoxelChunk.SizeY) return false;
        int cx = FloorDiv(wx, VoxelChunk.SizeX);
        int cz = FloorDiv(wz, VoxelChunk.SizeZ);
        if (!_chunks.TryGetValue((cx, cz), out var chunk)) return false;

        int lx = wx - cx * VoxelChunk.SizeX;
        int lz = wz - cz * VoxelChunk.SizeZ;
        chunk.SetLocal(lx, wy, lz, type);
        if (markPlayerModified) chunk.ModifiedByPlayer = true;

        int sy = wy >> 4;
        int lyMod = wy & 15;
        if (lx == 0) MarkSectionDirty(cx - 1, cz, sy, lyMod);
        if (lx == VoxelChunk.SizeX - 1) MarkSectionDirty(cx + 1, cz, sy, lyMod);
        if (lz == 0) MarkSectionDirty(cx, cz - 1, sy, lyMod);
        if (lz == VoxelChunk.SizeZ - 1) MarkSectionDirty(cx, cz + 1, sy, lyMod);
        return true;
    }

    public VoxelBiome SampleBiome(int wx, int wz)
    {
        var (_, cell) = _biomeNoise.Voronoi2D(wx * 0.008f, wz * 0.008f);
        float elev = _terrainNoise.Ridged2D(wx * 0.0045f, wz * 0.0045f, octaves: 3);
        if (elev > 0.78f) return VoxelBiome.SnowPeaks;
        if (elev > 0.62f) return VoxelBiome.Mountains;
        return (VoxelBiome)(cell % 3UL);
    }

    public int SampleSurfaceHeight(int wx, int wz, out VoxelBiome biome)
    {
        biome = SampleBiome(wx, wz);
        float baseFbm = _terrainNoise.Fbm2D(wx * 0.011f, wz * 0.011f, octaves: 4);
        float detail = _terrainNoise.Perlin2D(wx * 0.045f, wz * 0.045f) * 3.5f;
        float ridge = _terrainNoise.Ridged2D(wx * 0.008f, wz * 0.008f, octaves: 3);

        float h = biome switch
        {
            VoxelBiome.Desert => 25f + baseFbm * 7f + detail * 0.6f,
            VoxelBiome.Mountains => 30f + ridge * 34f + detail,
            VoxelBiome.SnowPeaks => 40f + ridge * 46f + detail,
            VoxelBiome.Forest => 27f + baseFbm * 13f + detail,
            _ => 26f + baseFbm * 10f + detail
        };

        return Math.Clamp((int)MathF.Round(h), 6, VoxelChunk.SizeY - 16);
    }

    public VoxelChunk EnsureChunkSync(int cx, int cz)
    {
        if (_chunks.TryGetValue((cx, cz), out var existing)) return existing;
        var chunk = CreateOrLoadChunk(cx, cz);
        _chunks[(cx, cz)] = chunk;
        MarkNeighborsDirty(cx, cz);
        return chunk;
    }

    public void UpdateStreaming(Vector3 playerPos, int radius, int maxNewPerFrame = 4)
    {
        int pcx = FloorDiv((int)MathF.Floor(playerPos.X), VoxelChunk.SizeX);
        int pcz = FloorDiv((int)MathF.Floor(playerPos.Z), VoxelChunk.SizeZ);

        int scheduled = 0;
        for (int r = 0; r <= radius && scheduled < maxNewPerFrame; r++)
        {
            for (int dx = -r; dx <= r && scheduled < maxNewPerFrame; dx++)
            {
                for (int dz = -r; dz <= r && scheduled < maxNewPerFrame; dz++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                    var key = (pcx + dx, pcz + dz);
                    if (_chunks.ContainsKey(key) || !_generating.TryAdd(key, 1)) continue;

                    scheduled++;
                    if (_jobs is not null)
                    {
                        _jobs.Schedule(() =>
                        {
                            try
                            {
                                var chunk = CreateOrLoadChunk(key.Item1, key.Item2);
                                _chunks[key] = chunk;
                                MarkNeighborsDirty(key.Item1, key.Item2);
                            }
                            finally { _generating.TryRemove(key, out _); }
                        }, priority: r <= 1 ? JobPriority.High : JobPriority.Normal);
                    }
                    else
                    {
                        var chunk = CreateOrLoadChunk(key.Item1, key.Item2);
                        _chunks[key] = chunk;
                        MarkNeighborsDirty(key.Item1, key.Item2);
                        _generating.TryRemove(key, out _);
                    }
                }
            }
        }

        int unloadDist = radius + 2;
        foreach (var kv in _chunks)
        {
            if (Math.Abs(kv.Key.Cx - pcx) > unloadDist || Math.Abs(kv.Key.Cz - pcz) > unloadDist)
            {
                if (_chunks.TryRemove(kv.Key, out var removed))
                {
                    if (removed.ModifiedByPlayer) SaveChunk(removed);
                    ChunkUnloaded?.Invoke(kv.Key);
                }
            }
        }
    }

    public IEnumerable<VoxelChunk> GetLoadedChunks() => _chunks.Values;

    public bool TryGetChunk(int cx, int cz, out VoxelChunk? chunk)
        => _chunks.TryGetValue((cx, cz), out chunk);

    public void MarkAllLoadedChunksDirty()
    {
        foreach (var ch in _chunks.Values)
            ch.MarkAllSectionsDirty();
    }

    public int ActiveWaterFlowCount
    {
        get { lock (_waterFlowDepth) return _waterFlowDepth.Count; }
    }

    public int StepWaterSimulation(float dt, int centerCx, int centerCz, int maxChunkRadius = 5, int maxUpdatesPerStep = 96)
    {
        _waterTickTimer += dt;
        const float stepInterval = 0.16f;
        if (_waterTickTimer < stepInterval) return 0;
        _waterTickTimer = 0f;

        var candidates = new List<(int X, int Y, int Z)>();
        foreach (var kv in _chunks)
        {
            if (Math.Abs(kv.Key.Cx - centerCx) > maxChunkRadius || Math.Abs(kv.Key.Cz - centerCz) > maxChunkRadius)
                continue;

            var chunk = kv.Value;
            int ox = chunk.ChunkX * VoxelChunk.SizeX;
            int oz = chunk.ChunkZ * VoxelChunk.SizeZ;
            int maxScanY = Math.Min(VoxelChunk.SizeY - 2, WaterLevel + 24);

            for (int y = maxScanY; y >= 1; y--)
            {
                for (int lz = 0; lz < VoxelChunk.SizeZ; lz++)
                {
                    for (int lx = 0; lx < VoxelChunk.SizeX; lx++)
                    {
                        if (chunk.GetLocal(lx, y, lz) == VoxelBlockType.Water)
                            candidates.Add((ox + lx, y, oz + lz));
                    }
                }
            }
        }

        int updates = 0;
        lock (_waterFlowDepth)
        {
            for (int i = 0; i < candidates.Count && updates < maxUpdatesPerStep; i++)
            {
                var (x, y, z) = candidates[i];
                if (GetBlock(x, y, z) != VoxelBlockType.Water)
                {
                    _waterFlowDepth.Remove((x, y, z));
                    continue;
                }

                byte depth = _waterFlowDepth.TryGetValue((x, y, z), out byte d) ? d : (byte)0;

                if (GetBlock(x, y - 1, z) == VoxelBlockType.Air)
                {
                    if (SetBlock(x, y - 1, z, VoxelBlockType.Water, markPlayerModified: true))
                    {
                        _waterFlowDepth[(x, y - 1, z)] = depth;
                        updates++;
                    }
                    continue;
                }

                if (depth >= MaxWaterSpread) continue;

                foreach (var (dx, dz) in CardinalDirs)
                {
                    if (updates >= maxUpdatesPerStep) break;
                    int nx = x + dx;
                    int nz = z + dz;
                    if (GetBlock(nx, y, nz) != VoxelBlockType.Air) continue;

                    bool hasDrop = GetBlock(nx, y - 1, nz) == VoxelBlockType.Air;
                    if (!hasDrop && y > WaterLevel + 1 && depth >= 2) continue;

                    if (SetBlock(nx, y, nz, VoxelBlockType.Water, markPlayerModified: true))
                    {
                        _waterFlowDepth[(nx, y, nz)] = (byte)(depth + 1);
                        updates++;
                    }
                }
            }
        }

        return updates;
    }

    public int SaveDirtyChunks()
    {
        if (_regions is null) return 0;
        int saved = 0;
        foreach (var chunk in _chunks.Values)
        {
            if (!chunk.ModifiedByPlayer) continue;
            SaveChunk(chunk);
            chunk.ModifiedByPlayer = false;
            saved++;
        }
        _regions.FlushAll();
        return saved;
    }

    public void SavePlayerState(NorixiumVault vault, PlayerSaveState state) => vault.Set(_worldId, "player", state);
    public PlayerSaveState? LoadPlayerState(NorixiumVault vault) => vault.Get<PlayerSaveState>(_worldId, "player");

    private void SaveChunk(VoxelChunk chunk)
    {
        if (_regions is null) return;
        _regions.WriteSector(_worldId, "chunks", chunk.ChunkX, chunk.ChunkZ, SectorSchema, chunk.SerializeRle());
    }

    private VoxelChunk CreateOrLoadChunk(int cx, int cz)
    {
        var chunk = new VoxelChunk(cx, cz);
        if (_regions is not null &&
            _regions.TryReadSector(_worldId, "chunks", cx, cz, out ushort schema, out byte[] raw) &&
            schema == SectorSchema &&
            chunk.DeserializeRle(raw))
        {
            return chunk;
        }

        if (_useNativeAccelerator && NorixiumNativeBridge.TryGenerateChunk(Seed, cx, cz, chunk.GetRawBlockSpan()))
        {
            chunk.IsDirty = true;
            return chunk;
        }

        GenerateTerrain(chunk);
        return chunk;
    }

    private void GenerateTerrain(VoxelChunk chunk)
    {
        int originX = chunk.ChunkX * VoxelChunk.SizeX;
        int originZ = chunk.ChunkZ * VoxelChunk.SizeZ;

        for (int lx = 0; lx < VoxelChunk.SizeX; lx++)
        {
            for (int lz = 0; lz < VoxelChunk.SizeZ; lz++)
            {
                int wx = originX + lx;
                int wz = originZ + lz;
                int surface = SampleSurfaceHeight(wx, wz, out var biome);
                int topY = Math.Max(surface, WaterLevel);

                for (int y = 0; y <= topY; y++)
                {
                    if (y == 0)
                    {
                        chunk.SetLocal(lx, 0, lz, VoxelBlockType.Bedrock);
                        continue;
                    }

                    if (y > surface)
                    {
                        chunk.SetLocal(lx, y, lz, VoxelBlockType.Water);
                        continue;
                    }

                    if (y > 3 && y < surface - 3 && _caveNoise.Perlin3D(wx * 0.06f, y * 0.075f, wz * 0.06f) > 0.36f)
                        continue;

                    VoxelBlockType block;
                    if (y == surface)
                    {
                        block = biome switch
                        {
                            VoxelBiome.Desert => VoxelBlockType.Sand,
                            VoxelBiome.SnowPeaks => VoxelBlockType.Snow,
                            VoxelBiome.Mountains when y > 48 => VoxelBlockType.Snow,
                            VoxelBiome.Mountains => VoxelBlockType.Stone,
                            _ when y <= WaterLevel + 1 => VoxelBlockType.Sand,
                            _ => VoxelBlockType.Grass
                        };
                    }
                    else if (y >= surface - 3)
                    {
                        block = biome == VoxelBiome.Desert || surface <= WaterLevel + 1
                            ? VoxelBlockType.Sand
                            : (biome == VoxelBiome.Mountains ? VoxelBlockType.Stone : VoxelBlockType.Dirt);
                    }
                    else
                    {
                        float ore = _caveNoise.Perlin3D(wx * 0.19f + 41f, y * 0.19f, wz * 0.19f - 19f);
                        block = (y < 28 && ore > 0.48f)
                            ? VoxelBlockType.IronOre
                            : (ore > 0.44f ? VoxelBlockType.CoalOre : VoxelBlockType.Stone);
                    }

                    chunk.SetLocal(lx, y, lz, block);
                }
            }
        }

        for (int lx = 3; lx <= VoxelChunk.SizeX - 4; lx += 5)
        {
            for (int lz = 3; lz <= VoxelChunk.SizeZ - 4; lz += 5)
            {
                int wx = originX + lx;
                int wz = originZ + lz;
                int h = SampleSurfaceHeight(wx, wz, out var biome);
                if (h <= WaterLevel + 1 || biome is VoxelBiome.Desert or VoxelBiome.SnowPeaks) continue;

                int hash = Math.Abs(wx * 73856093 ^ wz * 19349663 ^ (int)Seed);
                int chance = biome == VoxelBiome.Forest ? 2 : 5;
                if (hash % chance != 0) continue;

                int trunkTop = Math.Min(VoxelChunk.SizeY - 4, h + 4 + (hash % 2));
                for (int y = h + 1; y <= trunkTop; y++)
                    chunk.SetLocal(lx, y, lz, VoxelBlockType.Wood);

                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        for (int dy = 0; dy <= 1; dy++)
                        {
                            if (Math.Abs(dx) == 2 && Math.Abs(dz) == 2) continue;
                            if (chunk.GetLocal(lx + dx, trunkTop + dy, lz + dz) == VoxelBlockType.Air)
                                chunk.SetLocal(lx + dx, trunkTop + dy, lz + dz, VoxelBlockType.Leaves);
                        }
                    }
                }
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (Math.Abs(dx) + Math.Abs(dz) <= 1)
                            chunk.SetLocal(lx + dx, trunkTop + 2, lz + dz, VoxelBlockType.Leaves);
            }
        }
    }

    private void MarkNeighborsDirty(int cx, int cz)
    {
        MarkDirty(cx - 1, cz); MarkDirty(cx + 1, cz);
        MarkDirty(cx, cz - 1); MarkDirty(cx, cz + 1);
    }

    private void MarkDirty(int cx, int cz)
    {
        if (_chunks.TryGetValue((cx, cz), out var c)) c.MarkAllSectionsDirty();
    }

    private void MarkSectionDirty(int cx, int cz, int sy, int lyMod)
    {
        if (!_chunks.TryGetValue((cx, cz), out var c)) return;
        c.MarkSectionDirty(sy);
        if (lyMod == 0 && sy > 0) c.MarkSectionDirty(sy - 1);
        else if (lyMod == 15 && sy + 1 < VoxelChunk.SectionCount) c.MarkSectionDirty(sy + 1);
    }

    public static int FloorDiv(int a, int b)
    {
        int q = a / b;
        if (a % b < 0) q--;
        return q;
    }
}
