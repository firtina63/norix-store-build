using System.Runtime.InteropServices;

namespace Norixium.Voxel;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct VoxelVertex(
    float X, float Y, float Z,
    float U, float V,
    float Layer,
    float Shade);

public sealed record VoxelChunkMeshData(
    VoxelVertex[] OpaqueVertices,
    uint[] OpaqueIndices,
    VoxelVertex[] TranslucentVertices,
    uint[] TranslucentIndices)
{
    public static readonly VoxelChunkMeshData Empty = new([], [], [], []);
    public bool IsEmpty => OpaqueIndices.Length == 0 && TranslucentIndices.Length == 0;
}

public sealed class VoxelChunk
{
    public const int SizeX = 16;
    public const int SizeY = 128;
    public const int SizeZ = 16;
    public const int SectionSizeY = 16;
    public const int SectionCount = SizeY / SectionSizeY; // 8 vertical 16x16x16 sub-chunks
    public const int Volume = SizeX * SizeY * SizeZ;
    private const int AllSectionsMask = (1 << SectionCount) - 1;

    private readonly byte[] _blocks = new byte[Volume];
    private int _dirtySectionMask = AllSectionsMask;

    public int ChunkX { get; }
    public int ChunkZ { get; }
    public bool ModifiedByPlayer { get; set; }

    public int DirtySectionMask => Volatile.Read(ref _dirtySectionMask);

    public bool IsDirty
    {
        get => Volatile.Read(ref _dirtySectionMask) != 0;
        set => Volatile.Write(ref _dirtySectionMask, value ? AllSectionsMask : 0);
    }

    private static readonly (int Dx, int Dy, int Dz)[] FaceNormals =
    [
        ( 1,  0,  0), (-1,  0,  0),
        ( 0,  1,  0), ( 0, -1,  0),
        ( 0,  0,  1), ( 0,  0, -1)
    ];

    private static readonly float[] FaceShades = [0.84f, 0.80f, 1.00f, 0.54f, 0.78f, 0.74f];
    private static readonly float[] QuadUs = [0f, 1f, 1f, 0f];
    private static readonly float[] QuadVsTop = [1f, 1f, 0f, 0f];
    private static readonly float[] QuadVsSide = [0f, 0f, 1f, 1f];

    private static readonly int[][][] FaceCorners =
    [
        [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], // +X
        [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]], // -X
        [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], // +Y
        [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]], // -Y
        [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]], // +Z
        [[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]]  // -Z
    ];

    private struct GreedyCell
    {
        public byte Block;
        public byte Layer;
        public byte Flags; // bit 0: occupied, bit 1: translucent, bit 2: lowerWaterTop, bit 3: uniformAo
        public float Shade;
        public float Ao0, Ao1, Ao2, Ao3;

        public readonly bool Occupied => (Flags & 1) != 0;
        public readonly bool Translucent => (Flags & 2) != 0;
        public readonly bool LowerWaterTop => (Flags & 4) != 0;
        public readonly bool CanMerge => (Flags & 8) != 0;

        public readonly bool MatchesForMerge(in GreedyCell other)
            => Occupied && other.Occupied &&
               CanMerge && other.CanMerge &&
               Block == other.Block &&
               Layer == other.Layer &&
               Flags == other.Flags &&
               MathF.Abs(Shade - other.Shade) < 1e-4f &&
               MathF.Abs(Ao0 - other.Ao0) < 1e-4f;
    }

    public VoxelChunk(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
    }

    private static int Index(int lx, int ly, int lz) => (ly * SizeZ + lz) * SizeX + lx;

    public bool IsSectionDirty(int sy)
        => (uint)sy < SectionCount && (Volatile.Read(ref _dirtySectionMask) & (1 << sy)) != 0;

    public void MarkSectionDirty(int sy)
    {
        if ((uint)sy < SectionCount)
            Interlocked.Or(ref _dirtySectionMask, 1 << sy);
    }

    public void MarkAllSectionsDirty()
        => Volatile.Write(ref _dirtySectionMask, AllSectionsMask);

    public void ClearSectionDirty(int sy)
    {
        if ((uint)sy < SectionCount)
            Interlocked.And(ref _dirtySectionMask, ~(1 << sy));
    }

    public VoxelBlockType GetLocal(int lx, int ly, int lz)
    {
        if ((uint)lx >= SizeX || (uint)ly >= SizeY || (uint)lz >= SizeZ)
            return VoxelBlockType.Air;
        return (VoxelBlockType)_blocks[Index(lx, ly, lz)];
    }

    public void SetLocal(int lx, int ly, int lz, VoxelBlockType type)
    {
        if ((uint)lx >= SizeX || (uint)ly >= SizeY || (uint)lz >= SizeZ)
            return;
        _blocks[Index(lx, ly, lz)] = (byte)type;

        int sy = ly >> 4;
        int mask = 1 << sy;
        int localY = ly & 15;
        if (localY == 0 && sy > 0) mask |= 1 << (sy - 1);
        else if (localY == 15 && sy + 1 < SectionCount) mask |= 1 << (sy + 1);
        Interlocked.Or(ref _dirtySectionMask, mask);
    }

    public Span<byte> GetRawBlockSpan() => _blocks.AsSpan();

    /// <summary>
    /// Tek bir 16x16x16 dikey alt-bolum (sub-chunk) icin mesh uretir.
    /// OpenTK / Texture2DArray icin Greedy Meshing varsayilan olarak aciktir.
    /// </summary>
    public VoxelChunkMeshData BuildSectionMesh(
        int sectionY,
        Func<int, int, int, VoxelBlockType> getWorldBlock,
        bool useGreedyMeshing = true)
    {
        if ((uint)sectionY >= SectionCount)
            return VoxelChunkMeshData.Empty;

        int yStart = sectionY * SectionSizeY;
        int yEnd = yStart + SectionSizeY;

        // Bos alt-bolum hizli elemesi (gokyuzu / tamamen bos bolumler ~1 mikrosaniyede atlanir)
        int startIdx = yStart * SizeZ * SizeX;
        int endIdx = yEnd * SizeZ * SizeX;
        bool hasAnyBlock = false;
        for (int i = startIdx; i < endIdx; i++)
        {
            if (_blocks[i] != 0) { hasAnyBlock = true; break; }
        }

        if (!hasAnyBlock)
        {
            ClearSectionDirty(sectionY);
            return VoxelChunkMeshData.Empty;
        }

        var opaqueV = new List<VoxelVertex>(1024);
        var opaqueI = new List<uint>(1536);
        var transV = new List<VoxelVertex>(128);
        var transI = new List<uint>(192);

        if (useGreedyMeshing)
            AppendSectionGreedy(yStart, yEnd, getWorldBlock, opaqueV, opaqueI, transV, transI);
        else
            AppendSectionNaive(yStart, yEnd, getWorldBlock, opaqueV, opaqueI, transV, transI);

        ClearSectionDirty(sectionY);
        return new VoxelChunkMeshData(opaqueV.ToArray(), opaqueI.ToArray(), transV.ToArray(), transI.ToArray());
    }

    /// <summary>
    /// Tum 16x128x16 sutun icin tam mesh uretir (Godot 4 duz 5x4 atlas uyumlulugu icin varsayilan useGreedyMeshing=false).
    /// </summary>
    public VoxelChunkMeshData BuildMesh(
        Func<int, int, int, VoxelBlockType> getWorldBlock,
        bool useGreedyMeshing = false)
    {
        var opaqueV = new List<VoxelVertex>(4096);
        var opaqueI = new List<uint>(6144);
        var transV = new List<VoxelVertex>(512);
        var transI = new List<uint>(768);

        for (int sy = 0; sy < SectionCount; sy++)
        {
            int yStart = sy * SectionSizeY;
            int yEnd = yStart + SectionSizeY;
            int startIdx = yStart * SizeZ * SizeX;
            int endIdx = yEnd * SizeZ * SizeX;
            bool hasAny = false;
            for (int i = startIdx; i < endIdx; i++)
            {
                if (_blocks[i] != 0) { hasAny = true; break; }
            }
            if (!hasAny) continue;

            if (useGreedyMeshing)
                AppendSectionGreedy(yStart, yEnd, getWorldBlock, opaqueV, opaqueI, transV, transI);
            else
                AppendSectionNaive(yStart, yEnd, getWorldBlock, opaqueV, opaqueI, transV, transI);
        }

        IsDirty = false;
        return new VoxelChunkMeshData(opaqueV.ToArray(), opaqueI.ToArray(), transV.ToArray(), transI.ToArray());
    }

    private void AppendSectionGreedy(
        int yStart,
        int yEnd,
        Func<int, int, int, VoxelBlockType> getWorldBlock,
        List<VoxelVertex> opaqueV,
        List<uint> opaqueI,
        List<VoxelVertex> transV,
        List<uint> transI)
    {
        int originX = ChunkX * SizeX;
        int originZ = ChunkZ * SizeZ;
        var mask = new GreedyCell[16 * 16];

        // 6 yuz yonu: 0=+X, 1=-X, 2=+Y, 3=-Y, 4=+Z, 5=-Z
        for (int f = 0; f < 6; f++)
        {
            var (nx, ny, nz) = FaceNormals[f];
            float faceShade = FaceShades[f];
            int[][] corners = FaceCorners[f];

            for (int d = 0; d < 16; d++)
            {
                Array.Clear(mask);
                bool sliceHasFace = false;

                for (int iv = 0; iv < 16; iv++)
                {
                    for (int iu = 0; iu < 16; iu++)
                    {
                        int lx, ly, lz;
                        if (f is 0 or 1)      { lx = d;  lz = iu; ly = yStart + iv; }
                        else if (f is 2 or 3) { lx = iu; ly = yStart + d; lz = iv;  }
                        else                  { lx = iu; ly = yStart + iv; lz = d;  }

                        var block = (VoxelBlockType)_blocks[Index(lx, ly, lz)];
                        if (block == VoxelBlockType.Air) continue;

                        bool translucent = VoxelBlockRegistry.IsTranslucent(block);
                        int wx = originX + lx;
                        int wz = originZ + lz;
                        var neighbor = getWorldBlock(wx + nx, ly + ny, wz + nz);

                        if (translucent)
                        {
                            if (neighbor == block || VoxelBlockRegistry.IsOpaque(neighbor))
                                continue;
                        }
                        else if (VoxelBlockRegistry.IsOpaque(neighbor))
                        {
                            continue;
                        }

                        float emit = VoxelBlockRegistry.GetEmission(block);
                        float baseShade = emit > 0f ? emit : faceShade;
                        bool lowerWater = block == VoxelBlockType.Water &&
                                          getWorldBlock(wx, ly + 1, wz) != VoxelBlockType.Water;

                        float ao0 = 1f, ao1 = 1f, ao2 = 1f, ao3 = 1f;
                        bool uniformAo = true;
                        if (!translucent && emit <= 0f)
                        {
                            ao0 = ComputeCornerAo(wx, ly, wz, f, corners[0], getWorldBlock);
                            ao1 = ComputeCornerAo(wx, ly, wz, f, corners[1], getWorldBlock);
                            ao2 = ComputeCornerAo(wx, ly, wz, f, corners[2], getWorldBlock);
                            ao3 = ComputeCornerAo(wx, ly, wz, f, corners[3], getWorldBlock);
                            uniformAo = MathF.Abs(ao0 - ao1) < 1e-4f &&
                                        MathF.Abs(ao1 - ao2) < 1e-4f &&
                                        MathF.Abs(ao2 - ao3) < 1e-4f;
                        }

                        byte flags = 1;
                        if (translucent) flags |= 2;
                        if (lowerWater) flags |= 4;
                        if (uniformAo) flags |= 8;

                        mask[iv * 16 + iu] = new GreedyCell
                        {
                            Block = (byte)block,
                            Layer = (byte)VoxelBlockRegistry.GetTextureLayer(block, f),
                            Flags = flags,
                            Shade = baseShade,
                            Ao0 = ao0,
                            Ao1 = ao1,
                            Ao2 = ao2,
                            Ao3 = ao3
                        };
                        sliceHasFace = true;
                    }
                }

                if (!sliceHasFace) continue;

                // 2D Greedy Rectangle Expansion
                for (int iv = 0; iv < 16; iv++)
                {
                    for (int iu = 0; iu < 16;)
                    {
                        ref var cell = ref mask[iv * 16 + iu];
                        if (!cell.Occupied)
                        {
                            iu++;
                            continue;
                        }

                        int w = 1;
                        int h = 1;

                        if (cell.CanMerge)
                        {
                            while (iu + w < 16 && cell.MatchesForMerge(in mask[iv * 16 + iu + w]))
                                w++;

                            bool canGrowH = true;
                            while (iv + h < 16 && canGrowH)
                            {
                                int rowOff = (iv + h) * 16;
                                for (int k = 0; k < w; k++)
                                {
                                    if (!cell.MatchesForMerge(in mask[rowOff + iu + k]))
                                    {
                                        canGrowH = false;
                                        break;
                                    }
                                }
                                if (canGrowH) h++;
                            }
                        }

                        var vList = cell.Translucent ? transV : opaqueV;
                        var iList = cell.Translucent ? transI : opaqueI;

                        EmitGreedyQuad(
                            f, originX, yStart, originZ, d, iu, iv, w, h,
                            in cell, vList, iList);

                        // Clear consumed cells
                        for (int dy = 0; dy < h; dy++)
                            for (int dx = 0; dx < w; dx++)
                                mask[(iv + dy) * 16 + iu + dx].Flags = 0;

                        iu += w;
                    }
                }
            }
        }
    }

    private static void EmitGreedyQuad(
        int f,
        int originX,
        int yStart,
        int originZ,
        int d,
        int iu,
        int iv,
        int w,
        int h,
        in GreedyCell cell,
        List<VoxelVertex> vList,
        List<uint> iList)
    {
        uint baseIdx = (uint)vList.Count;
        float layer = cell.Layer;
        float s0 = cell.Shade * cell.Ao0;
        float s1 = cell.Shade * cell.Ao1;
        float s2 = cell.Shade * cell.Ao2;
        float s3 = cell.Shade * cell.Ao3;

        float x0, y0, z0, x1, y1, z1, x2, y2, z2, x3, y3, z3;
        float u0 = 0f, v0 = 0f, u1 = w, v1 = 0f, u2 = w, v2 = h, u3 = 0f, v3 = h;
        float waterDrop = cell.LowerWaterTop ? 0.12f : 0f;

        switch (f)
        {
            case 0: // +X (plane x = originX + d + 1, u = Z, v = Y)
            {
                float px = originX + d + 1;
                float py0 = yStart + iv;
                float py1 = yStart + iv + h - waterDrop;
                float pz0 = originZ + iu;
                float pz1 = originZ + iu + w;
                x0 = px; y0 = py0; z0 = pz1;
                x1 = px; y1 = py0; z1 = pz0;
                x2 = px; y2 = py1; z2 = pz0;
                x3 = px; y3 = py1; z3 = pz1;
                break;
            }
            case 1: // -X (plane x = originX + d, u = Z, v = Y)
            {
                float px = originX + d;
                float py0 = yStart + iv;
                float py1 = yStart + iv + h - waterDrop;
                float pz0 = originZ + iu;
                float pz1 = originZ + iu + w;
                x0 = px; y0 = py0; z0 = pz0;
                x1 = px; y1 = py0; z1 = pz1;
                x2 = px; y2 = py1; z2 = pz1;
                x3 = px; y3 = py1; z3 = pz0;
                break;
            }
            case 2: // +Y (plane y = yStart + d + 1, u = X, v = Z)
            {
                float px0 = originX + iu;
                float px1 = originX + iu + w;
                float py = yStart + d + 1 - waterDrop;
                float pz0 = originZ + iv;
                float pz1 = originZ + iv + h;
                x0 = px0; y0 = py; z0 = pz1;
                x1 = px1; y1 = py; z1 = pz1;
                x2 = px1; y2 = py; z2 = pz0;
                x3 = px0; y3 = py; z3 = pz0;
                u0 = 0f; v0 = h; u1 = w; v1 = h; u2 = w; v2 = 0f; u3 = 0f; v3 = 0f;
                break;
            }
            case 3: // -Y (plane y = yStart + d, u = X, v = Z)
            {
                float px0 = originX + iu;
                float px1 = originX + iu + w;
                float py = yStart + d;
                float pz0 = originZ + iv;
                float pz1 = originZ + iv + h;
                x0 = px0; y0 = py; z0 = pz0;
                x1 = px1; y1 = py; z1 = pz0;
                x2 = px1; y2 = py; z2 = pz1;
                x3 = px0; y3 = py; z3 = pz1;
                break;
            }
            case 4: // +Z (plane z = originZ + d + 1, u = X, v = Y)
            {
                float px0 = originX + iu;
                float px1 = originX + iu + w;
                float py0 = yStart + iv;
                float py1 = yStart + iv + h - waterDrop;
                float pz = originZ + d + 1;
                x0 = px0; y0 = py0; z0 = pz;
                x1 = px1; y1 = py0; z1 = pz;
                x2 = px1; y2 = py1; z2 = pz;
                x3 = px0; y3 = py1; z3 = pz;
                break;
            }
            default: // -Z (plane z = originZ + d, u = X, v = Y)
            {
                float px0 = originX + iu;
                float px1 = originX + iu + w;
                float py0 = yStart + iv;
                float py1 = yStart + iv + h - waterDrop;
                float pz = originZ + d;
                x0 = px1; y0 = py0; z0 = pz;
                x1 = px0; y1 = py0; z1 = pz;
                x2 = px0; y2 = py1; z2 = pz;
                x3 = px1; y3 = py1; z3 = pz;
                break;
            }
        }

        vList.Add(new VoxelVertex(x0, y0, z0, u0, v0, layer, s0));
        vList.Add(new VoxelVertex(x1, y1, z1, u1, v1, layer, s1));
        vList.Add(new VoxelVertex(x2, y2, z2, u2, v2, layer, s2));
        vList.Add(new VoxelVertex(x3, y3, z3, u3, v3, layer, s3));

        if (cell.Ao0 + cell.Ao2 < cell.Ao1 + cell.Ao3)
        {
            iList.Add(baseIdx + 1); iList.Add(baseIdx + 2); iList.Add(baseIdx + 3);
            iList.Add(baseIdx + 1); iList.Add(baseIdx + 3); iList.Add(baseIdx + 0);
        }
        else
        {
            iList.Add(baseIdx + 0); iList.Add(baseIdx + 1); iList.Add(baseIdx + 2);
            iList.Add(baseIdx + 0); iList.Add(baseIdx + 2); iList.Add(baseIdx + 3);
        }
    }

    private void AppendSectionNaive(
        int yStart,
        int yEnd,
        Func<int, int, int, VoxelBlockType> getWorldBlock,
        List<VoxelVertex> opaqueV,
        List<uint> opaqueI,
        List<VoxelVertex> transV,
        List<uint> transI)
    {
        int originX = ChunkX * SizeX;
        int originZ = ChunkZ * SizeZ;
        Span<float> ao = stackalloc float[4];

        for (int ly = yStart; ly < yEnd; ly++)
        {
            for (int lz = 0; lz < SizeZ; lz++)
            {
                for (int lx = 0; lx < SizeX; lx++)
                {
                    var block = (VoxelBlockType)_blocks[Index(lx, ly, lz)];
                    if (block == VoxelBlockType.Air) continue;

                    bool translucent = VoxelBlockRegistry.IsTranslucent(block);
                    var vList = translucent ? transV : opaqueV;
                    var iList = translucent ? transI : opaqueI;

                    int wx = originX + lx;
                    int wz = originZ + lz;
                    float emit = VoxelBlockRegistry.GetEmission(block);

                    for (int f = 0; f < 6; f++)
                    {
                        var (nx, ny, nz) = FaceNormals[f];
                        var neighbor = getWorldBlock(wx + nx, ly + ny, wz + nz);

                        if (translucent)
                        {
                            if (neighbor == block || VoxelBlockRegistry.IsOpaque(neighbor))
                                continue;
                        }
                        else if (VoxelBlockRegistry.IsOpaque(neighbor))
                        {
                            continue;
                        }

                        float layer = VoxelBlockRegistry.GetTextureLayer(block, f);
                        float baseShade = emit > 0f ? emit : FaceShades[f];
                        int[][] corners = FaceCorners[f];
                        uint baseIdx = (uint)vList.Count;

                        for (int c = 0; c < 4; c++)
                        {
                            ao[c] = translucent || emit > 0f
                                ? 1.0f
                                : ComputeCornerAo(wx, ly, wz, f, corners[c], getWorldBlock);
                        }

                        float[] us = QuadUs;
                        float[] vs = f == 2 ? QuadVsTop : QuadVsSide;

                        for (int c = 0; c < 4; c++)
                        {
                            float yOff = (block == VoxelBlockType.Water && corners[c][1] == 1 &&
                                          getWorldBlock(wx, ly + 1, wz) != VoxelBlockType.Water)
                                ? 0.88f
                                : corners[c][1];

                            vList.Add(new VoxelVertex(
                                wx + corners[c][0],
                                ly + yOff,
                                wz + corners[c][2],
                                us[c], vs[c], layer,
                                baseShade * ao[c]));
                        }

                        if (ao[0] + ao[2] < ao[1] + ao[3])
                        {
                            iList.Add(baseIdx + 1); iList.Add(baseIdx + 2); iList.Add(baseIdx + 3);
                            iList.Add(baseIdx + 1); iList.Add(baseIdx + 3); iList.Add(baseIdx + 0);
                        }
                        else
                        {
                            iList.Add(baseIdx + 0); iList.Add(baseIdx + 1); iList.Add(baseIdx + 2);
                            iList.Add(baseIdx + 0); iList.Add(baseIdx + 2); iList.Add(baseIdx + 3);
                        }
                    }
                }
            }
        }
    }

    private static float ComputeCornerAo(
        int wx, int wy, int wz, int face, int[] corner,
        Func<int, int, int, VoxelBlockType> getBlock)
    {
        var (nx, ny, nz) = FaceNormals[face];
        int bx = wx + nx, by = wy + ny, bz = wz + nz;

        int sx = corner[0] == 1 ? 1 : -1;
        int sy = corner[1] == 1 ? 1 : -1;
        int sz = corner[2] == 1 ? 1 : -1;

        bool s1, s2, cn;
        if (nx != 0)
        {
            s1 = VoxelBlockRegistry.IsOpaque(getBlock(bx, by + sy, bz));
            s2 = VoxelBlockRegistry.IsOpaque(getBlock(bx, by, bz + sz));
            cn = VoxelBlockRegistry.IsOpaque(getBlock(bx, by + sy, bz + sz));
        }
        else if (ny != 0)
        {
            s1 = VoxelBlockRegistry.IsOpaque(getBlock(bx + sx, by, bz));
            s2 = VoxelBlockRegistry.IsOpaque(getBlock(bx, by, bz + sz));
            cn = VoxelBlockRegistry.IsOpaque(getBlock(bx + sx, by, bz + sz));
        }
        else
        {
            s1 = VoxelBlockRegistry.IsOpaque(getBlock(bx + sx, by, bz));
            s2 = VoxelBlockRegistry.IsOpaque(getBlock(bx, by + sy, bz));
            cn = VoxelBlockRegistry.IsOpaque(getBlock(bx + sx, by + sy, bz));
        }

        int occ = (s1 && s2) ? 3 : ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (cn ? 1 : 0));
        return occ switch { 0 => 1.00f, 1 => 0.84f, 2 => 0.68f, _ => 0.52f };
    }

    public byte[] SerializeRle()
    {
        using var ms = new MemoryStream(2048);
        using var bw = new BinaryWriter(ms);
        int i = 0;
        while (i < Volume)
        {
            byte val = _blocks[i];
            ushort run = 1;
            while (i + run < Volume && _blocks[i + run] == val && run < ushort.MaxValue)
                run++;
            bw.Write(val);
            bw.Write(run);
            i += run;
        }
        return ms.ToArray();
    }

    public bool DeserializeRle(ReadOnlySpan<byte> data)
    {
        int writePos = 0, readPos = 0;
        while (readPos + 3 <= data.Length && writePos < Volume)
        {
            byte val = data[readPos];
            ushort run = (ushort)(data[readPos + 1] | (data[readPos + 2] << 8));
            readPos += 3;
            int count = Math.Min(run, Volume - writePos);
            Array.Fill(_blocks, val, writePos, count);
            writePos += count;
        }
        MarkAllSectionsDirty();
        return writePos == Volume;
    }
}
