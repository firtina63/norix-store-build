using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Norixium.Core.Scene;

namespace Norixium.Core.Assets;

public sealed class NorixiumMeshData
{
    public string Name { get; init; } = "NorixiumMesh";
    public required Vector3[] Positions { get; init; }
    public Vector3[]? Normals { get; init; }
    public Vector2[]? Uvs { get; init; }
    public Vector3[]? VertexColorsLinear { get; init; }
    public required uint[] Indices { get; init; }
    public Vector4 BaseColorFactor { get; init; } = new(0.84f, 0.86f, 0.90f, 1.0f);
    public float RoughnessFactor { get; init; } = 0.80f;
    public float MetallicFactor { get; init; } = 0.04f;

    // v1.2 PBR Embedded Textures (optional)
    public byte[]? BaseColorPngBytes { get; init; }
    public byte[]? NormalPngBytes { get; init; }
    public byte[]? OcclusionPngBytes { get; init; }

    // v1.2 Optional glTF 2.0 Skeletal Skinning (4 joints & 4 weights per vertex)
    public ushort[]? JointIndices4 { get; init; }
    public float[]? JointWeights4 { get; init; }
    public BoneDef[]? SkeletonBones { get; init; }
}

/// <summary>
/// Sifir harici paketli saf C# v1.2 3D disa aktarici:
/// Binary glTF 2.0 (.glb — PBR gomulu PNG dokular, lineer COLOR_0 AO ve 22-kemikli Skinning destekli),
/// Wavefront (.obj) ve Binary (.stl) uretir.
/// Uretilen .glb dosyalari Norixium.Core.Assets.GlbContainer.Parse ile %100 uyumludur.
/// </summary>
public static class NorixiumMeshExporter
{
    public static byte[] ExportGlbBytes(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.Positions.Length == 0 || mesh.Indices.Length < 3 || mesh.Indices.Length % 3 != 0)
            throw new ArgumentException("Mesh must contain at least one valid triangle.", nameof(mesh));

        Vector3[] normals = mesh.Normals is not null && mesh.Normals.Length == mesh.Positions.Length
            ? mesh.Normals
            : ComputeSmoothNormals(mesh.Positions, mesh.Indices);

        using var binStream = new MemoryStream(mesh.Positions.Length * 64);
        var bufferViews = new List<object>();
        var accessors = new List<object>();
        var attrs = new Dictionary<string, int>();

        int AppendBufferView(byte[] raw, int? target)
        {
            int offset = (int)binStream.Position;
            binStream.Write(raw, 0, raw.Length);
            while (binStream.Position % 4 != 0) binStream.WriteByte(0);
            int idx = bufferViews.Count;
            if (target.HasValue)
                bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = raw.Length, target = target.Value });
            else
                bufferViews.Add(new { buffer = 0, byteOffset = offset, byteLength = raw.Length });
            return idx;
        }

        // POSITION
        Vector3 minP = new(float.MaxValue), maxP = new(float.MinValue);
        byte[] posBytes = new byte[mesh.Positions.Length * 12];
        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            Vector3 p = mesh.Positions[i];
            minP = Vector3.Min(minP, p);
            maxP = Vector3.Max(maxP, p);
            WriteFloat3(posBytes, i * 12, p);
        }
        int bvPos = AppendBufferView(posBytes, 34962);
        attrs["POSITION"] = accessors.Count;
        accessors.Add(new
        {
            bufferView = bvPos,
            componentType = 5126,
            count = mesh.Positions.Length,
            type = "VEC3",
            min = new[] { minP.X, minP.Y, minP.Z },
            max = new[] { maxP.X, maxP.Y, maxP.Z }
        });

        // NORMAL
        byte[] nrmBytes = new byte[normals.Length * 12];
        for (int i = 0; i < normals.Length; i++) WriteFloat3(nrmBytes, i * 12, normals[i]);
        int bvNrm = AppendBufferView(nrmBytes, 34962);
        attrs["NORMAL"] = accessors.Count;
        accessors.Add(new { bufferView = bvNrm, componentType = 5126, count = normals.Length, type = "VEC3" });

        // Optional TEXCOORD_0
        if (mesh.Uvs is not null && mesh.Uvs.Length == mesh.Positions.Length)
        {
            byte[] uvBytes = new byte[mesh.Uvs.Length * 8];
            for (int i = 0; i < mesh.Uvs.Length; i++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(uvBytes.AsSpan(i * 8, 4), mesh.Uvs[i].X);
                BinaryPrimitives.WriteSingleLittleEndian(uvBytes.AsSpan(i * 8 + 4, 4), mesh.Uvs[i].Y);
            }
            int bvUv = AppendBufferView(uvBytes, 34962);
            attrs["TEXCOORD_0"] = accessors.Count;
            accessors.Add(new { bufferView = bvUv, componentType = 5126, count = mesh.Uvs.Length, type = "VEC2" });
        }

        // Optional COLOR_0
        if (mesh.VertexColorsLinear is not null && mesh.VertexColorsLinear.Length == mesh.Positions.Length)
        {
            byte[] colBytes = new byte[mesh.VertexColorsLinear.Length * 12];
            for (int i = 0; i < mesh.VertexColorsLinear.Length; i++) WriteFloat3(colBytes, i * 12, mesh.VertexColorsLinear[i]);
            int bvCol = AppendBufferView(colBytes, 34962);
            attrs["COLOR_0"] = accessors.Count;
            accessors.Add(new { bufferView = bvCol, componentType = 5126, count = mesh.VertexColorsLinear.Length, type = "VEC3" });
        }

        // Optional Skinning (JOINTS_0 & WEIGHTS_0)
        bool hasSkin = mesh.SkeletonBones is not null
            && mesh.SkeletonBones.Length > 0
            && mesh.JointIndices4 is not null
            && mesh.JointIndices4.Length == mesh.Positions.Length * 4
            && mesh.JointWeights4 is not null
            && mesh.JointWeights4.Length == mesh.Positions.Length * 4;

        int? accIbm = null;
        if (hasSkin)
        {
            byte[] jBytes = new byte[mesh.JointIndices4!.Length * 2];
            for (int i = 0; i < mesh.JointIndices4.Length; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(jBytes.AsSpan(i * 2, 2), mesh.JointIndices4[i]);
            int bvJoints = AppendBufferView(jBytes, 34962);
            attrs["JOINTS_0"] = accessors.Count;
            accessors.Add(new { bufferView = bvJoints, componentType = 5123, count = mesh.Positions.Length, type = "VEC4" });

            byte[] wBytes = new byte[mesh.JointWeights4!.Length * 4];
            for (int i = 0; i < mesh.JointWeights4.Length; i++)
                BinaryPrimitives.WriteSingleLittleEndian(wBytes.AsSpan(i * 4, 4), mesh.JointWeights4[i]);
            int bvWeights = AppendBufferView(wBytes, 34962);
            attrs["WEIGHTS_0"] = accessors.Count;
            accessors.Add(new { bufferView = bvWeights, componentType = 5126, count = mesh.Positions.Length, type = "VEC4" });

            byte[] ibmBytes = new byte[mesh.SkeletonBones!.Length * 64];
            for (int b = 0; b < mesh.SkeletonBones.Length; b++)
            {
                Matrix4x4 m = mesh.SkeletonBones[b].InverseBindMatrix;
                int o = b * 64;
                // glTF 2.0 column-major MAT4 (System.Numerics.Matrix4x4 row-vector M11..M44 maps directly in row storage!)
                WriteFloat(ibmBytes, o + 0, m.M11); WriteFloat(ibmBytes, o + 4, m.M12); WriteFloat(ibmBytes, o + 8, m.M13); WriteFloat(ibmBytes, o + 12, m.M14);
                WriteFloat(ibmBytes, o + 16, m.M21); WriteFloat(ibmBytes, o + 20, m.M22); WriteFloat(ibmBytes, o + 24, m.M23); WriteFloat(ibmBytes, o + 28, m.M24);
                WriteFloat(ibmBytes, o + 32, m.M31); WriteFloat(ibmBytes, o + 36, m.M32); WriteFloat(ibmBytes, o + 40, m.M33); WriteFloat(ibmBytes, o + 44, m.M34);
                WriteFloat(ibmBytes, o + 48, m.M41); WriteFloat(ibmBytes, o + 52, m.M42); WriteFloat(ibmBytes, o + 56, m.M43); WriteFloat(ibmBytes, o + 60, m.M44);
            }
            int bvIbm = AppendBufferView(ibmBytes, null);
            accIbm = accessors.Count;
            accessors.Add(new { bufferView = bvIbm, componentType = 5126, count = mesh.SkeletonBones.Length, type = "MAT4" });
        }

        // INDICES
        byte[] idxBytes = new byte[mesh.Indices.Length * 4];
        for (int i = 0; i < mesh.Indices.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(idxBytes.AsSpan(i * 4, 4), mesh.Indices[i]);
        int bvIdx = AppendBufferView(idxBytes, 34963);
        int accIdx = accessors.Count;
        accessors.Add(new { bufferView = bvIdx, componentType = 5125, count = mesh.Indices.Length, type = "SCALAR" });

        // Optional Embedded PBR PNG Textures
        var images = new List<object>();
        var textures = new List<object>();
        int? baseColorTexIdx = null;
        int? normalTexIdx = null;
        int? occTexIdx = null;

        int AddPngTexture(byte[] png)
        {
            int bv = AppendBufferView(png, null);
            int imgIdx = images.Count;
            images.Add(new { bufferView = bv, mimeType = "image/png" });
            int texIdx = textures.Count;
            textures.Add(new { sampler = 0, source = imgIdx });
            return texIdx;
        }

        if (mesh.BaseColorPngBytes is { Length: > 0 }) baseColorTexIdx = AddPngTexture(mesh.BaseColorPngBytes);
        if (mesh.NormalPngBytes is { Length: > 0 }) normalTexIdx = AddPngTexture(mesh.NormalPngBytes);
        if (mesh.OcclusionPngBytes is { Length: > 0 }) occTexIdx = AddPngTexture(mesh.OcclusionPngBytes);

        byte[] binChunk = binStream.ToArray();
        string safeName = string.IsNullOrWhiteSpace(mesh.Name) ? "NorixiumMesh" : mesh.Name;

        // Build glTF Material dictionary
        var pbrDict = new Dictionary<string, object>
        {
            ["baseColorFactor"] = baseColorTexIdx.HasValue
                ? new[] { 1.0f, 1.0f, 1.0f, 1.0f }
                : new[] { mesh.BaseColorFactor.X, mesh.BaseColorFactor.Y, mesh.BaseColorFactor.Z, mesh.BaseColorFactor.W },
            ["metallicFactor"] = mesh.MetallicFactor,
            ["roughnessFactor"] = mesh.RoughnessFactor
        };
        if (baseColorTexIdx.HasValue) pbrDict["baseColorTexture"] = new { index = baseColorTexIdx.Value };

        var matDict = new Dictionary<string, object>
        {
            ["name"] = safeName + "_Mat",
            ["doubleSided"] = true,
            ["pbrMetallicRoughness"] = pbrDict
        };
        if (normalTexIdx.HasValue) matDict["normalTexture"] = new { index = normalTexIdx.Value, scale = 1.0f };
        if (occTexIdx.HasValue) matDict["occlusionTexture"] = new { index = occTexIdx.Value, strength = 0.85f };

        // Build Nodes & Optional Skin
        var nodes = new List<Dictionary<string, object>>();
        var sceneRootNodes = new List<int> { 0 };
        var meshNode = new Dictionary<string, object> { ["mesh"] = 0, ["name"] = safeName };
        if (hasSkin) meshNode["skin"] = 0;
        nodes.Add(meshNode);

        List<object>? skins = null;
        if (hasSkin)
        {
            var bones = mesh.SkeletonBones!;
            var childrenMap = new List<int>[bones.Length];
            for (int i = 0; i < bones.Length; i++) childrenMap[i] = new List<int>();
            var jointNodeIndices = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                jointNodeIndices[i] = 1 + i;
                int p = bones[i].ParentIndex;
                if (p >= 0 && p < bones.Length) childrenMap[p].Add(1 + i);
                else sceneRootNodes.Add(1 + i);
            }
            for (int i = 0; i < bones.Length; i++)
            {
                var bp = bones[i].BindPose;
                var bn = new Dictionary<string, object>
                {
                    ["name"] = bones[i].Name,
                    ["translation"] = new[] { bp.Position.X, bp.Position.Y, bp.Position.Z },
                    ["rotation"] = new[] { bp.Rotation.X, bp.Rotation.Y, bp.Rotation.Z, bp.Rotation.W },
                    ["scale"] = new[] { bp.Scale.X, bp.Scale.Y, bp.Scale.Z }
                };
                if (childrenMap[i].Count > 0) bn["children"] = childrenMap[i];
                nodes.Add(bn);
            }
            skins = new List<object>
            {
                new
                {
                    name = safeName + "_Skeleton",
                    inverseBindMatrices = accIbm!.Value,
                    skeleton = jointNodeIndices[0],
                    joints = jointNodeIndices
                }
            };
        }

        var gltfDoc = new Dictionary<string, object>
        {
            ["asset"] = new { version = "2.0", generator = "Norixium-v1.2-ApexStudio-Exporter" },
            ["scene"] = 0,
            ["scenes"] = new[] { new { nodes = sceneRootNodes } },
            ["nodes"] = nodes,
            ["meshes"] = new[]
            {
                new
                {
                    name = safeName,
                    primitives = new[]
                    {
                        new { attributes = attrs, indices = accIdx, material = 0 }
                    }
                }
            },
            ["materials"] = new[] { matDict },
            ["buffers"] = new[] { new { byteLength = binChunk.Length } },
            ["bufferViews"] = bufferViews,
            ["accessors"] = accessors
        };

        if (images.Count > 0)
        {
            gltfDoc["images"] = images;
            gltfDoc["samplers"] = new[] { new { magFilter = 9729, minFilter = 9987, wrapS = 33071, wrapT = 33071 } };
            gltfDoc["textures"] = textures;
        }
        if (skins is not null) gltfDoc["skins"] = skins;

        byte[] jsonRaw = JsonSerializer.SerializeToUtf8Bytes(gltfDoc);
        int jsonPad = (4 - (jsonRaw.Length % 4)) % 4;
        byte[] jsonChunk = new byte[jsonRaw.Length + jsonPad];
        Buffer.BlockCopy(jsonRaw, 0, jsonChunk, 0, jsonRaw.Length);
        for (int i = jsonRaw.Length; i < jsonChunk.Length; i++) jsonChunk[i] = 0x20;

        int totalLen = 12 + 8 + jsonChunk.Length + 8 + binChunk.Length;
        byte[] outBytes = new byte[totalLen];
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(0, 4), 0x46546C67u);
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(4, 4), 2u);
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(8, 4), (uint)totalLen);

        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(12, 4), (uint)jsonChunk.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(16, 4), 0x4E4F534Au);
        Buffer.BlockCopy(jsonChunk, 0, outBytes, 20, jsonChunk.Length);

        int binHeaderOff = 20 + jsonChunk.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(binHeaderOff, 4), (uint)binChunk.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(binHeaderOff + 4, 4), 0x004E4942u);
        Buffer.BlockCopy(binChunk, 0, outBytes, binHeaderOff + 8, binChunk.Length);

        return outBytes;
    }

    public static string ExportObjText(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder(mesh.Positions.Length * 42);
        sb.AppendLine("# Norixium v1.2 ApexStudio Wavefront OBJ Export");
        sb.Append("o ").AppendLine(string.IsNullOrWhiteSpace(mesh.Name) ? "NorixiumMesh" : mesh.Name);

        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            Vector3 p = mesh.Positions[i];
            sb.Append("v ").Append(p.X.ToString("F6", inv)).Append(' ')
              .Append(p.Y.ToString("F6", inv)).Append(' ')
              .AppendLine(p.Z.ToString("F6", inv));
        }

        bool hasUv = mesh.Uvs is not null && mesh.Uvs.Length == mesh.Positions.Length;
        if (hasUv)
        {
            for (int i = 0; i < mesh.Uvs!.Length; i++)
            {
                Vector2 u = mesh.Uvs[i];
                sb.Append("vt ").Append(u.X.ToString("F6", inv)).Append(' ')
                  .AppendLine((1.0f - u.Y).ToString("F6", inv));
            }
        }

        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            uint a = mesh.Indices[i] + 1;
            uint b = mesh.Indices[i + 1] + 1;
            uint c = mesh.Indices[i + 2] + 1;
            if (hasUv)
                sb.Append("f ").Append(a).Append('/').Append(a).Append(' ')
                  .Append(b).Append('/').Append(b).Append(' ')
                  .Append(c).Append('/').AppendLine(c.ToString(inv));
            else
                sb.Append("f ").Append(a).Append(' ').Append(b).Append(' ').AppendLine(c.ToString(inv));
        }

        return sb.ToString();
    }

    public static byte[] ExportBinaryStlBytes(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        int triCount = mesh.Indices.Length / 3;
        byte[] stl = new byte[84 + triCount * 50];
        byte[] hdr = Encoding.ASCII.GetBytes("Norixium v1.2 ApexStudio Binary STL Export");
        Buffer.BlockCopy(hdr, 0, stl, 0, Math.Min(hdr.Length, 80));
        BinaryPrimitives.WriteUInt32LittleEndian(stl.AsSpan(80, 4), (uint)triCount);

        int off = 84;
        for (int t = 0; t < triCount; t++)
        {
            Vector3 v0 = mesh.Positions[mesh.Indices[t * 3]];
            Vector3 v1 = mesh.Positions[mesh.Indices[t * 3 + 1]];
            Vector3 v2 = mesh.Positions[mesh.Indices[t * 3 + 2]];
            Vector3 fn = Vector3.Cross(v1 - v0, v2 - v0);
            float len = fn.Length();
            if (len > 1e-7f) fn /= len;

            WriteFloat3(stl, off, fn);
            WriteFloat3(stl, off + 12, v0);
            WriteFloat3(stl, off + 24, v1);
            WriteFloat3(stl, off + 36, v2);
            BinaryPrimitives.WriteUInt16LittleEndian(stl.AsSpan(off + 48, 2), 0);
            off += 50;
        }
        return stl;
    }

    public static Vector3[] ComputeSmoothNormals(Vector3[] positions, uint[] indices)
    {
        var nrms = new Vector3[positions.Length];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            uint i0 = indices[i], i1 = indices[i + 1], i2 = indices[i + 2];
            Vector3 fn = Vector3.Cross(positions[i1] - positions[i0], positions[i2] - positions[i0]);
            nrms[i0] += fn;
            nrms[i1] += fn;
            nrms[i2] += fn;
        }
        for (int i = 0; i < nrms.Length; i++)
        {
            float len = nrms[i].Length();
            nrms[i] = len > 1e-6f ? nrms[i] / len : Vector3.UnitY;
        }
        return nrms;
    }


    /// <summary>
    /// OpenGL CCW ucgen indekslerini Godot 4 / sol-elli CW sarimina cevirir.
    /// </summary>
    public static uint[] FlipWindingToClockwise(uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(indices);
        var flipped = new uint[indices.Length];
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            flipped[i] = indices[i];
            flipped[i + 1] = indices[i + 2];
            flipped[i + 2] = indices[i + 1];
        }
        return flipped;
    }

    private static void WriteFloat(byte[] dst, int offset, float val)
        => BinaryPrimitives.WriteSingleLittleEndian(dst.AsSpan(offset, 4), val);

    private static void WriteFloat3(byte[] dst, int offset, Vector3 v)
    {
        BinaryPrimitives.WriteSingleLittleEndian(dst.AsSpan(offset, 4), v.X);
        BinaryPrimitives.WriteSingleLittleEndian(dst.AsSpan(offset + 4, 4), v.Y);
        BinaryPrimitives.WriteSingleLittleEndian(dst.AsSpan(offset + 8, 4), v.Z);
    }
}
