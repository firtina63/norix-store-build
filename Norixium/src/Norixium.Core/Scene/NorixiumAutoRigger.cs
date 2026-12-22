using System.Numerics;
using Norixium.Core.Assets;
using Norixium.Core.Numerics;

namespace Norixium.Core.Scene;

public sealed record NorixiumRiggedMeshResult(
    NorixiumMeshData RiggedMesh,
    NorixiumSkeleton Skeleton,
    BoneDef[] Bones);

/// <summary>
/// Norixium v1.2 Otomatik Insansi Iskelet ve Agirlik Motoru (Auto-Rig):
/// Herhangi bir 3D karakter mesh'inin sinir kutusuna 22 kemikli standart Humanoid iskeleti oturtur,
/// her tepe noktasi icin en yakin 4 kemik kapsulune gore yumusak skinning agirliklari (JOINTS_0, WEIGHTS_0)
/// hesaplar ve dogrudan glTF 2.0 (.glb) disa aktarmaya hazir NorixiumMeshData + NorixiumSkeleton dondurur.
/// </summary>
public static class NorixiumAutoRigger
{
    private readonly record struct JointSpec(string Name, int Parent, float Rx, float Ry, float Rz);

    // 22-Bone Standard Humanoid Rig (normalized to mesh height & width)
    private static readonly JointSpec[] HumanoidTemplate =
    {
        new("Hips",          -1,  0.00f, 0.52f,  0.00f), // 0
        new("Spine",          0,  0.00f, 0.60f,  0.00f), // 1
        new("Chest",          1,  0.00f, 0.70f,  0.00f), // 2
        new("UpperChest",     2,  0.00f, 0.78f,  0.00f), // 3
        new("Neck",           3,  0.00f, 0.84f,  0.00f), // 4
        new("Head",           4,  0.00f, 0.91f,  0.00f), // 5
        new("LeftShoulder",   3, -0.10f, 0.80f,  0.00f), // 6
        new("LeftUpperArm",   6, -0.22f, 0.79f,  0.00f), // 7
        new("LeftLowerArm",   7, -0.34f, 0.65f,  0.00f), // 8
        new("LeftHand",       8, -0.44f, 0.52f,  0.00f), // 9
        new("RightShoulder",  3,  0.10f, 0.80f,  0.00f), // 10
        new("RightUpperArm", 10,  0.22f, 0.79f,  0.00f), // 11
        new("RightLowerArm", 11,  0.34f, 0.65f,  0.00f), // 12
        new("RightHand",     12,  0.44f, 0.52f,  0.00f), // 13
        new("LeftUpperLeg",   0, -0.11f, 0.50f,  0.00f), // 14
        new("LeftLowerLeg",  14, -0.11f, 0.27f,  0.00f), // 15
        new("LeftFoot",      15, -0.11f, 0.05f,  0.02f), // 16
        new("LeftToe",       16, -0.11f, 0.01f,  0.10f), // 17
        new("RightUpperLeg",  0,  0.11f, 0.50f,  0.00f), // 18
        new("RightLowerLeg", 18,  0.11f, 0.27f,  0.00f), // 19
        new("RightFoot",     19,  0.11f, 0.05f,  0.02f), // 20
        new("RightToe",      20,  0.11f, 0.01f,  0.10f)  // 21
    };

    public static NorixiumRiggedMeshResult AutoRigHumanoid(NorixiumMeshData mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.Positions.Length == 0)
            throw new ArgumentException("Cannot auto-rig an empty mesh.", nameof(mesh));

        Vector3 minP = new(float.MaxValue), maxP = new(float.MinValue);
        for (int i = 0; i < mesh.Positions.Length; i++)
        {
            minP = Vector3.Min(minP, mesh.Positions[i]);
            maxP = Vector3.Max(maxP, mesh.Positions[i]);
        }

        Vector3 size = maxP - minP;
        float h = MathF.Max(size.Y, 0.1f);
        float w = MathF.Max(size.X, h * 0.35f);
        float d = MathF.Max(size.Z, h * 0.18f);
        float cx = (minP.X + maxP.X) * 0.5f;
        float cz = (minP.Z + maxP.Z) * 0.5f;

        int bCount = HumanoidTemplate.Length;
        var worldPos = new Vector3[bCount];
        var bones = new BoneDef[bCount];

        for (int i = 0; i < bCount; i++)
        {
            var spec = HumanoidTemplate[i];
            worldPos[i] = new Vector3(
                cx + spec.Rx * w,
                minP.Y + spec.Ry * h,
                cz + spec.Rz * d);
        }

        for (int i = 0; i < bCount; i++)
        {
            var spec = HumanoidTemplate[i];
            Vector3 localPos = spec.Parent >= 0 ? (worldPos[i] - worldPos[spec.Parent]) : worldPos[i];
            var bind = new Transform3D { Position = localPos, Rotation = Quaternion.Identity, Scale = Vector3.One };
            Matrix4x4 worldMat = Matrix4x4.CreateTranslation(worldPos[i]);
            Matrix4x4.Invert(worldMat, out Matrix4x4 invBind);
            bones[i] = new BoneDef(spec.Name, spec.Parent, bind, invBind);
        }

        // Compute smooth top-4 bone-segment capsule weights for every vertex
        int vCount = mesh.Positions.Length;
        var joints = new ushort[vCount * 4];
        var weights = new float[vCount * 4];
        float falloffSq = MathF.Pow(h * 0.085f, 2f);

        Span<int> topJ = stackalloc int[4];
        Span<float> topW = stackalloc float[4];

        for (int vi = 0; vi < vCount; vi++)
        {
            Vector3 p = mesh.Positions[vi];
            for (int k = 0; k < 4; k++) { topJ[k] = 0; topW[k] = -1f; }

            for (int bi = 0; bi < bCount; bi++)
            {
                int parent = HumanoidTemplate[bi].Parent;
                Vector3 a = parent >= 0 ? worldPos[parent] : worldPos[bi];
                Vector3 b = worldPos[bi];
                float distSq = PointToSegmentDistSq(p, a, b);

                // Penalize cross-side limb bleeding (left arm/leg vs right arm/leg)
                float sideBias = HumanoidTemplate[bi].Rx;
                if (sideBias < -0.05f && (p.X - cx) > w * 0.06f) distSq += h * h * 0.35f;
                else if (sideBias > 0.05f && (p.X - cx) < -w * 0.06f) distSq += h * h * 0.35f;

                float weight = 1.0f / (MathF.Pow(distSq + falloffSq, 2.0f));
                // Insert into top 4
                int minSlot = 0;
                for (int k = 1; k < 4; k++)
                    if (topW[k] < topW[minSlot]) minSlot = k;
                if (weight > topW[minSlot])
                {
                    topW[minSlot] = weight;
                    topJ[minSlot] = bi;
                }
            }

            float sumW = 0f;
            for (int k = 0; k < 4; k++)
            {
                if (topW[k] < 0f) topW[k] = 0f;
                sumW += topW[k];
            }
            if (sumW < 1e-8f) { topJ[0] = 0; topW[0] = 1f; sumW = 1f; }

            int baseOff = vi * 4;
            for (int k = 0; k < 4; k++)
            {
                joints[baseOff + k] = (ushort)topJ[k];
                weights[baseOff + k] = topW[k] / sumW;
            }
        }

        var riggedMesh = new NorixiumMeshData
        {
            Name = mesh.Name + "_Rigged",
            Positions = mesh.Positions,
            Normals = mesh.Normals ?? NorixiumMeshExporter.ComputeSmoothNormals(mesh.Positions, mesh.Indices),
            Uvs = mesh.Uvs,
            VertexColorsLinear = mesh.VertexColorsLinear,
            Indices = mesh.Indices,
            BaseColorFactor = mesh.BaseColorFactor,
            RoughnessFactor = mesh.RoughnessFactor,
            MetallicFactor = mesh.MetallicFactor,
            BaseColorPngBytes = mesh.BaseColorPngBytes,
            NormalPngBytes = mesh.NormalPngBytes,
            OcclusionPngBytes = mesh.OcclusionPngBytes,
            JointIndices4 = joints,
            JointWeights4 = weights,
            SkeletonBones = bones
        };

        return new NorixiumRiggedMeshResult(riggedMesh, new NorixiumSkeleton(bones), bones);
    }

    private static float PointToSegmentDistSq(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 1e-7f) return Vector3.DistanceSquared(p, a);
        float t = Math.Clamp(Vector3.Dot(p - a, ab) / lenSq, 0f, 1f);
        Vector3 proj = a + ab * t;
        return Vector3.DistanceSquared(p, proj);
    }
}
