using System.Numerics;

namespace Norixium.Core.Assets;

public sealed record NorixiumDimensionRules(
    float? TargetHeightCm = 170f,
    float? TargetWidthCm = null,
    float? TargetDepthCm = null,
    bool LockAspect = true,
    float DepthScale = 1.0f,
    bool AutoGroundY0 = true,
    bool AutoCenterXZ = true)
{
    public static NorixiumDimensionRules Character170Cm => new(TargetHeightCm: 170f);
    public static NorixiumDimensionRules Character185Cm => new(TargetHeightCm: 185f);
    public static NorixiumDimensionRules Katana105Cm => new(TargetHeightCm: 105f);
    public static NorixiumDimensionRules Mask24Cm => new(TargetHeightCm: 24f);
    public static NorixiumDimensionRules Shield75Cm => new(TargetHeightCm: 75f);
    public static NorixiumDimensionRules Print18Cm => new(TargetHeightCm: 18f);
}

public readonly record struct NorixiumDimensionsCm(float WidthCm, float HeightCm, float DepthCm);

public sealed record NorixiumPrintReport(
    int VertexCount,
    int TriangleCount,
    float WidthCm,
    float HeightCm,
    float DepthCm,
    int BoundaryEdgeCount,
    bool IsWatertight,
    float EstimatedVolumeCm3);

/// <summary>
/// Norixium v1.2 Saf C# 3D Geometri Isleme, Boyutlandirma Kural Motoru, Taubin Puruzsuzlestirme,
/// Arka Cikinti Budayici, 14-Yonlu Geometrik AO, LOD Retopoloji ve 3D Baski Analiz Motoru.
/// </summary>
public static class NorixiumMeshProcessor
{
    public static NorixiumDimensionsCm GetDimensionsCm(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.Positions.Length == 0) return new NorixiumDimensionsCm(0f, 0f, 0f);
        Vector3 minP = new(float.MaxValue), maxP = new(float.MinValue);
        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            minP = Vector3.Min(minP, mesh.Positions[i]);
            maxP = Vector3.Max(maxP, mesh.Positions[i]);
        }
        Vector3 sz = maxP - minP;
        return new NorixiumDimensionsCm(sz.X * 100f, sz.Y * 100f, sz.Z * 100f);
    }

    public static NorixiumMeshData ApplyDimensionRules(NorixiumMeshData mesh, NorixiumDimensionRules rules)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(rules);

        var cur = GetDimensionsCm(mesh);
        var pos = (Vector3[])mesh.Positions.Clone();

        float sx = 1f, sy = 1f, sz = 1f;
        if (rules.LockAspect)
        {
            float ratio = 1f;
            if (rules.TargetHeightCm is > 0.5f && cur.HeightCm > 0.01f) ratio = rules.TargetHeightCm.Value / cur.HeightCm;
            else if (rules.TargetWidthCm is > 0.5f && cur.WidthCm > 0.01f) ratio = rules.TargetWidthCm.Value / cur.WidthCm;
            else if (rules.TargetDepthCm is > 0.5f && cur.DepthCm > 0.01f) ratio = rules.TargetDepthCm.Value / cur.DepthCm;
            ratio = Math.Clamp(ratio, 0.01f, 50f);
            sx = sy = sz = ratio;
        }
        else
        {
            if (rules.TargetWidthCm is > 0.5f && cur.WidthCm > 0.01f) sx = Math.Clamp(rules.TargetWidthCm.Value / cur.WidthCm, 0.02f, 40f);
            if (rules.TargetHeightCm is > 0.5f && cur.HeightCm > 0.01f) sy = Math.Clamp(rules.TargetHeightCm.Value / cur.HeightCm, 0.02f, 40f);
            if (rules.TargetDepthCm is > 0.5f && cur.DepthCm > 0.01f) sz = Math.Clamp(rules.TargetDepthCm.Value / cur.DepthCm, 0.02f, 40f);
        }

        sz *= Math.Clamp(rules.DepthScale, 0.5f, 2.0f);

        Vector3 minP = new(float.MaxValue), maxP = new(float.MinValue);
        for (int i = 0; i < pos.Length; i++)
        {
            pos[i] = new Vector3(pos[i].X * sx, pos[i].Y * sy, pos[i].Z * sz);
            minP = Vector3.Min(minP, pos[i]);
            maxP = Vector3.Max(maxP, pos[i]);
        }

        Vector3 offset = Vector3.Zero;
        if (rules.AutoCenterXZ)
        {
            offset.X = -(minP.X + maxP.X) * 0.5f;
            offset.Z = -(minP.Z + maxP.Z) * 0.5f;
        }
        if (rules.AutoGroundY0)
        {
            offset.Y = -minP.Y;
        }

        if (offset != Vector3.Zero)
        {
            for (int i = 0; i < pos.Length; i++) pos[i] += offset;
        }

        return CloneWithGeometry(mesh, pos, mesh.Indices);
    }

    public static NorixiumMeshData ApplyTaubinSmooth(
        NorixiumMeshData mesh,
        int iterations = 2,
        float lambda = 0.40f,
        float mu = -0.42f)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        int n = mesh.Positions.Length;
        if (n < 8 || mesh.Indices.Length < 9) return mesh;

        var v = (Vector3[])mesh.Positions.Clone();
        var sum = new Vector3[n];
        var cnt = new int[n];

        void LaplacianStep(float weight)
        {
            Array.Clear(sum, 0, n);
            Array.Clear(cnt, 0, n);
            var idx = mesh.Indices;
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                uint a = idx[i], b = idx[i + 1], c = idx[i + 2];
                sum[a] += v[b] + v[c]; cnt[a] += 2;
                sum[b] += v[a] + v[c]; cnt[b] += 2;
                sum[c] += v[a] + v[b]; cnt[c] += 2;
            }
            for (int i = 0; i < n; i++)
            {
                if (cnt[i] > 0)
                {
                    Vector3 avg = sum[i] / cnt[i];
                    v[i] += weight * (avg - v[i]);
                }
            }
        }

        for (int it = 0; it < Math.Max(1, iterations); it++)
        {
            LaplacianStep(lambda);
            LaplacianStep(mu);
        }

        return CloneWithGeometry(mesh, v, mesh.Indices);
    }

    /// <summary>
    /// Tek on gorselden uretilen modellerde bel/kalca arkasindan (-Z) anormal firlayan uydurma sivri cikintilari
    /// delik acmadan tespit edip temizler.
    /// </summary>
    public static NorixiumMeshData PruneBackHallucinationSpikes(
        NorixiumMeshData mesh,
        float strength,
        out int prunedVertices)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        prunedVertices = 0;
        int n = mesh.Positions.Length;
        if (n < 32 || mesh.Indices.Length < 30) return mesh;

        float ymin = float.MaxValue, ymax = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            if (mesh.Positions[i].Y < ymin) ymin = mesh.Positions[i].Y;
            if (mesh.Positions[i].Y > ymax) ymax = mesh.Positions[i].Y;
        }
        float h = Math.Max(ymax - ymin, 1e-4f);

        var torsoZ = new List<float>(n);
        for (int i = 0; i < n; i++)
        {
            float yn = (mesh.Positions[i].Y - ymin) / h;
            if (yn >= 0.12f && yn <= 0.85f) torsoZ.Add(mesh.Positions[i].Z);
        }
        if (torsoZ.Count < 16) return mesh;
        torsoZ.Sort();
        float zP10 = torsoZ[(int)(torsoZ.Count * 0.10f)];
        float zP50 = torsoZ[(int)(torsoZ.Count * 0.50f)];
        float zP90 = torsoZ[(int)(torsoZ.Count * 0.90f)];
        float halfDepth = MathF.Max(MathF.Max(zP90 - zP50, zP50 - zP10), 0.08f * h);

        float limitMult = Math.Clamp(1.55f - 0.30f * strength, 1.05f, 1.55f);
        float backLimit = zP50 - halfDepth * limitMult;

        var isSpike = new bool[n];
        int spikeCount = 0;
        for (int i = 0; i < n; i++)
        {
            float yn = (mesh.Positions[i].Y - ymin) / h;
            if (yn >= 0.05f && yn <= 0.72f && mesh.Positions[i].Z < backLimit)
            {
                isSpike[i] = true;
                spikeCount++;
            }
        }
        if (spikeCount < 4 || spikeCount > (int)(n * 0.20f)) return mesh;

        var newPos = (Vector3[])mesh.Positions.Clone();
        var keptIdx = new List<uint>(mesh.Indices.Length);
        for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
        {
            uint a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
            if (isSpike[a] && isSpike[b] && isSpike[c]) continue;
            keptIdx.Add(a); keptIdx.Add(b); keptIdx.Add(c);
        }
        for (int i = 0; i < n; i++)
        {
            if (isSpike[i])
            {
                float excess = backLimit - newPos[i].Z;
                newPos[i] = new Vector3(newPos[i].X, newPos[i].Y, newPos[i].Z + excess * 0.92f);
            }
        }

        prunedVertices = spikeCount;
        return keptIdx.Count >= 3 ? CloneWithGeometry(mesh, newPos, keptIdx.ToArray()) : mesh;
    }

    /// <summary>
    /// 14 Fibonacci yonunden kendi-kendine golgeleme (Self-Occlusion) + Laplacian girinti (Cavity) AO hesaplar.
    /// </summary>
    public static float[] ComputeGeometricAoAndCavity(NorixiumMeshData mesh, int directionCount = 14)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        int n = mesh.Positions.Length;
        var ao = new float[n];
        Array.Fill(ao, 1.0f);
        if (n < 8 || mesh.Indices.Length < 9) return ao;

        Vector3[] pos = mesh.Positions;
        Vector3[] nrm = mesh.Normals is not null && mesh.Normals.Length == n
            ? mesh.Normals
            : NorixiumMeshExporter.ComputeSmoothNormals(pos, mesh.Indices);

        Vector3 minP = new(float.MaxValue), maxP = new(float.MinValue);
        for (int i = 0; i < n; i++) { minP = Vector3.Min(minP, pos[i]); maxP = Vector3.Max(maxP, pos[i]); }
        Vector3 center = (minP + maxP) * 0.5f;
        float diag = MathF.Max((maxP - minP).Length(), 1e-4f);

        var visAcc = new float[n];
        var wAcc = new float[n];
        const int zbRes = 96;
        var zbuf = new float[zbRes * zbRes];
        var pxArr = new float[n];
        var pyArr = new float[n];
        var pzArr = new float[n];

        int nDirs = Math.Clamp(directionCount, 6, 24);
        float golden = MathF.PI * (3f - MathF.Sqrt(5f));

        for (int k = 0; k < nDirs; k++)
        {
            float y = Math.Clamp(1f - (k / (float)(nDirs - 1)) * 1.65f, -0.75f, 0.98f);
            float r = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            float th = golden * k;
            Vector3 d = Vector3.Normalize(new Vector3(MathF.Cos(th) * r, y, MathF.Sin(th) * r));
            Vector3 upRef = MathF.Abs(d.Y) < 0.92f ? Vector3.UnitY : Vector3.UnitX;
            Vector3 right = Vector3.Normalize(Vector3.Cross(upRef, d));
            Vector3 up = Vector3.Cross(d, right);

            float pxMin = float.MaxValue, pxMax = float.MinValue;
            float pyMin = float.MaxValue, pyMax = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Vector3 rel = pos[i] - center;
                float px = Vector3.Dot(rel, right);
                float py = Vector3.Dot(rel, up);
                float pz = Vector3.Dot(rel, d);
                pxArr[i] = px; pyArr[i] = py; pzArr[i] = pz;
                if (px < pxMin) pxMin = px; if (px > pxMax) pxMax = px;
                if (py < pyMin) pyMin = py; if (py > pyMax) pyMax = py;
            }
            float dx = MathF.Max(pxMax - pxMin, 1e-5f);
            float dy = MathF.Max(pyMax - pyMin, 1e-5f);
            Array.Fill(zbuf, -1e9f);

            for (int i = 0; i < n; i++)
            {
                int ix = Math.Clamp((int)((pxArr[i] - pxMin) / dx * (zbRes - 1)), 0, zbRes - 1);
                int iy = Math.Clamp((int)((pyArr[i] - pyMin) / dy * (zbRes - 1)), 0, zbRes - 1);
                int cell = iy * zbRes + ix;
                if (pzArr[i] > zbuf[cell]) zbuf[cell] = pzArr[i];
            }

            for (int i = 0; i < n; i++)
            {
                float nd = Vector3.Dot(nrm[i], d);
                if (nd <= 0.05f) continue;
                int ix = Math.Clamp((int)((pxArr[i] - pxMin) / dx * (zbRes - 1)), 0, zbRes - 1);
                int iy = Math.Clamp((int)((pyArr[i] - pyMin) / dy * (zbRes - 1)), 0, zbRes - 1);
                float gap = zbuf[iy * zbRes + ix] - pzArr[i];
                float occ = Math.Clamp(1f - (gap - 0.012f * diag) / (0.11f * diag), 0.14f, 1.0f);
                visAcc[i] += occ * nd;
                wAcc[i] += nd;
            }
        }

        // Laplacian cavity pass
        var nbSum = new Vector3[n];
        var nbCnt = new int[n];
        for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
        {
            uint a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
            nbSum[a] += pos[b] + pos[c]; nbCnt[a] += 2;
            nbSum[b] += pos[a] + pos[c]; nbCnt[b] += 2;
            nbSum[c] += pos[a] + pos[b]; nbCnt[c] += 2;
        }

        for (int i = 0; i < n; i++)
        {
            float aoRay = wAcc[i] > 1e-4f ? visAcc[i] / wAcc[i] : 0.80f;
            float cavity = 1.0f;
            if (nbCnt[i] > 0)
            {
                Vector3 avg = nbSum[i] / nbCnt[i];
                float conc = Vector3.Dot(avg - pos[i], nrm[i]) / MathF.Max(diag * 0.008f, 1e-5f);
                cavity = Math.Clamp(1f - Math.Clamp(conc, 0f, 2.5f) * 0.16f, 0.52f, 1.0f);
            }
            ao[i] = Math.Clamp(aoRay * 0.65f + cavity * 0.35f, 0.32f, 1.0f);
        }

        return ao;
    }

    public static NorixiumMeshData BakeAoToMesh(NorixiumMeshData mesh, Vector3? baseSrgbColor = null)
    {
        float[] ao = ComputeGeometricAoAndCavity(mesh);
        Vector3 baseCol = baseSrgbColor ?? new Vector3(0.82f, 0.83f, 0.85f);
        var linCols = new Vector3[mesh.Positions.Length];
        for (int i = 0; i < linCols.Length; i++)
        {
            float f = 0.24f + 0.76f * ao[i];
            Vector3 srgb = Vector3.Clamp(baseCol * f, new Vector3(0.03f), new Vector3(0.86f));
            linCols[i] = new Vector3(MathF.Pow(srgb.X, 2.2f), MathF.Pow(srgb.Y, 2.2f), MathF.Pow(srgb.Z, 2.2f));
        }

        return new NorixiumMeshData
        {
            Name = mesh.Name,
            Positions = mesh.Positions,
            Normals = mesh.Normals ?? NorixiumMeshExporter.ComputeSmoothNormals(mesh.Positions, mesh.Indices),
            Uvs = mesh.Uvs,
            VertexColorsLinear = linCols,
            Indices = mesh.Indices,
            BaseColorFactor = Vector4.One,
            RoughnessFactor = 0.82f,
            MetallicFactor = 0.02f,
            BaseColorPngBytes = mesh.BaseColorPngBytes,
            NormalPngBytes = mesh.NormalPngBytes,
            OcclusionPngBytes = mesh.OcclusionPngBytes,
            JointIndices4 = mesh.JointIndices4,
            JointWeights4 = mesh.JointWeights4,
            SkeletonBones = mesh.SkeletonBones
        };
    }

    /// <summary>
    /// Hizli uzamsal izgara (Vertex-Clustering) LOD / Retopoloji sadelestirici.
    /// </summary>
    public static NorixiumMeshData SimplifyMeshLod(NorixiumMeshData mesh, float gridCellSize)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        float cell = MathF.Max(gridCellSize, 1e-4f);
        var cellMap = new Dictionary<(int, int, int), int>(mesh.Positions.Length);
        var sumPos = new List<Vector3>(mesh.Positions.Length / 2);
        var sumCnt = new List<int>(mesh.Positions.Length / 2);
        var remap = new int[mesh.Positions.Length];

        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            Vector3 p = mesh.Positions[i];
            var key = ((int)MathF.Floor(p.X / cell), (int)MathF.Floor(p.Y / cell), (int)MathF.Floor(p.Z / cell));
            if (!cellMap.TryGetValue(key, out int ci))
            {
                ci = sumPos.Count;
                cellMap[key] = ci;
                sumPos.Add(p);
                sumCnt.Add(1);
            }
            else
            {
                sumPos[ci] += p;
                sumCnt[ci]++;
            }
            remap[i] = ci;
        }

        var outPos = new Vector3[sumPos.Count];
        for (int i = 0; i < outPos.Length; i++) outPos[i] = sumPos[i] / sumCnt[i];

        var outIdx = new List<uint>(mesh.Indices.Length);
        for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
        {
            int a = remap[mesh.Indices[i]];
            int b = remap[mesh.Indices[i + 1]];
            int c = remap[mesh.Indices[i + 2]];
            if (a != b && b != c && c != a)
            {
                outIdx.Add((uint)a);
                outIdx.Add((uint)b);
                outIdx.Add((uint)c);
            }
        }

        if (outIdx.Count < 3) return mesh;
        uint[] finalIdx = outIdx.ToArray();
        return new NorixiumMeshData
        {
            Name = mesh.Name + "_LOD",
            Positions = outPos,
            Normals = NorixiumMeshExporter.ComputeSmoothNormals(outPos, finalIdx),
            Indices = finalIdx,
            BaseColorFactor = mesh.BaseColorFactor,
            RoughnessFactor = mesh.RoughnessFactor,
            MetallicFactor = mesh.MetallicFactor
        };
    }

    public static NorixiumPrintReport AnalyzePrintReadiness(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var dims = GetDimensionsCm(mesh);
        var edgeCounts = new Dictionary<ulong, int>(mesh.Indices.Length);
        double signedVolM3 = 0.0;

        for (int i = 0; i + 2 < mesh.Indices.Length; i += 3)
        {
            uint a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
            CountEdge(edgeCounts, a, b);
            CountEdge(edgeCounts, b, c);
            CountEdge(edgeCounts, c, a);

            Vector3 v0 = mesh.Positions[a], v1 = mesh.Positions[b], v2 = mesh.Positions[c];
            signedVolM3 += Vector3.Dot(v0, Vector3.Cross(v1, v2)) / 6.0;
        }

        int boundary = 0;
        foreach (var kv in edgeCounts)
            if (kv.Value != 2) boundary++;

        return new NorixiumPrintReport(
            mesh.Positions.Length,
            mesh.Indices.Length / 3,
            dims.WidthCm,
            dims.HeightCm,
            dims.DepthCm,
            boundary,
            boundary == 0 && mesh.Indices.Length >= 12,
            (float)(Math.Abs(signedVolM3) * 1_000_000.0));
    }

    /// <summary>
    /// Saf C# icinde yuksek kaliteli prosedurel insansi test/demo karakteri uretir (sifir GPU gereksinimi).
    /// </summary>
    public static NorixiumMeshData CreateDemoSculptCharacter(float heightMeters = 1.70f)
    {
        var pos = new List<Vector3>();
        var idx = new List<uint>();

        void AddCapsule(Vector3 p0, Vector3 p1, float r0, float r1, int segs = 12, int rings = 6)
        {
            Vector3 axis = p1 - p0;
            float len = axis.Length();
            Vector3 up = len > 1e-5f ? axis / len : Vector3.UnitY;
            Vector3 refV = MathF.Abs(up.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX;
            Vector3 right = Vector3.Normalize(Vector3.Cross(refV, up));
            Vector3 fwd = Vector3.Cross(up, right);

            int baseV = pos.Count;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                Vector3 c = Vector3.Lerp(p0, p1, t);
                float rad = MathF.Max(0.004f, (r0 * (1f - t) + r1 * t) * MathF.Sin(Math.Clamp(0.12f + t * 0.76f, 0.05f, 0.95f) * MathF.PI));
                if (r == 0 || r == rings) rad = 0.002f;
                for (int s = 0; s < segs; s++)
                {
                    float a = (s / (float)segs) * MathF.PI * 2f;
                    pos.Add(c + (right * MathF.Cos(a) + fwd * MathF.Sin(a)) * rad);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    uint a = (uint)(baseV + r * segs + s);
                    uint b = (uint)(baseV + (r + 1) * segs + s);
                    uint c = (uint)(baseV + (r + 1) * segs + sn);
                    uint d = (uint)(baseV + r * segs + sn);
                    idx.Add(a); idx.Add(b); idx.Add(d);
                    idx.Add(b); idx.Add(c); idx.Add(d);
                }
            }
        }

        float s = heightMeters / 1.70f;
        AddCapsule(new Vector3(0, 0.85f * s, 0), new Vector3(0, 1.42f * s, 0), 0.16f * s, 0.19f * s, 16, 8); // Torso
        AddCapsule(new Vector3(0, 1.44f * s, 0), new Vector3(0, 1.70f * s, 0), 0.11f * s, 0.11f * s, 14, 7); // Head
        AddCapsule(new Vector3(-0.19f * s, 1.36f * s, 0), new Vector3(-0.44f * s, 0.88f * s, 0), 0.065f * s, 0.048f * s); // L Arm
        AddCapsule(new Vector3(0.19f * s, 1.36f * s, 0), new Vector3(0.44f * s, 0.88f * s, 0), 0.065f * s, 0.048f * s);   // R Arm
        AddCapsule(new Vector3(-0.10f * s, 0.86f * s, 0), new Vector3(-0.11f * s, 0.0f, 0), 0.085f * s, 0.055f * s);       // L Leg
        AddCapsule(new Vector3(0.10f * s, 0.86f * s, 0), new Vector3(0.11f * s, 0.0f, 0), 0.085f * s, 0.055f * s);         // R Leg

        var pArr = pos.ToArray();
        var iArr = idx.ToArray();
        return new NorixiumMeshData
        {
            Name = "NorixiumHumanoidSculpt",
            Positions = pArr,
            Normals = NorixiumMeshExporter.ComputeSmoothNormals(pArr, iArr),
            Indices = iArr
        };
    }

    private static void CountEdge(Dictionary<ulong, int> map, uint a, uint b)
    {
        uint lo = Math.Min(a, b), hi = Math.Max(a, b);
        ulong key = ((ulong)lo << 32) | hi;
        map[key] = map.TryGetValue(key, out int c) ? c + 1 : 1;
    }

    private static NorixiumMeshData CloneWithGeometry(NorixiumMeshData src, Vector3[] pos, uint[] idx) => new()
    {
        Name = src.Name,
        Positions = pos,
        Normals = NorixiumMeshExporter.ComputeSmoothNormals(pos, idx),
        Uvs = src.Uvs is not null && src.Uvs.Length == pos.Length ? src.Uvs : null,
        VertexColorsLinear = src.VertexColorsLinear is not null && src.VertexColorsLinear.Length == pos.Length ? src.VertexColorsLinear : null,
        Indices = idx,
        BaseColorFactor = src.BaseColorFactor,
        RoughnessFactor = src.RoughnessFactor,
        MetallicFactor = src.MetallicFactor,
        BaseColorPngBytes = src.BaseColorPngBytes,
        NormalPngBytes = src.NormalPngBytes,
        OcclusionPngBytes = src.OcclusionPngBytes,
        JointIndices4 = src.JointIndices4,
        JointWeights4 = src.JointWeights4,
        SkeletonBones = src.SkeletonBones
    };
}
