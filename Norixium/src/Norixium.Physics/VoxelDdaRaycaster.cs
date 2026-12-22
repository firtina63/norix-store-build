using System.Numerics;
using Norixium.Abstractions.Systems;

namespace Norixium.Physics;

public readonly record struct VoxelRayHit(
    bool Hit,
    int BlockX,
    int BlockY,
    int BlockZ,
    int NormalX,
    int NormalY,
    int NormalZ,
    float Distance,
    Vector3 HitPoint);

/// <summary>
/// Amanatides &amp; Woo exact 3D Digital Differential Analyzer (DDA) voxel raycaster.
/// </summary>
public static class VoxelDdaRaycaster
{
    public static VoxelRayHit Cast(Vector3 origin, Vector3 direction, float maxDistance, IVoxelColliderSource source)
    {
        float lenSq = direction.LengthSquared();
        if (lenSq < 1e-10f || maxDistance <= 0f) return default;
        Vector3 dir = direction / MathF.Sqrt(lenSq);

        int x = (int)MathF.Floor(origin.X);
        int y = (int)MathF.Floor(origin.Y);
        int z = (int)MathF.Floor(origin.Z);

        if (source.IsSolidAt(x, y, z))
            return new VoxelRayHit(true, x, y, z, 0, 0, 0, 0f, origin);

        int stepX = dir.X > 0 ? 1 : (dir.X < 0 ? -1 : 0);
        int stepY = dir.Y > 0 ? 1 : (dir.Y < 0 ? -1 : 0);
        int stepZ = dir.Z > 0 ? 1 : (dir.Z < 0 ? -1 : 0);

        float tDeltaX = stepX != 0 ? MathF.Abs(1f / dir.X) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? MathF.Abs(1f / dir.Y) : float.PositiveInfinity;
        float tDeltaZ = stepZ != 0 ? MathF.Abs(1f / dir.Z) : float.PositiveInfinity;

        float tMaxX = stepX > 0 ? ((x + 1 - origin.X) * tDeltaX) : (stepX < 0 ? ((origin.X - x) * tDeltaX) : float.PositiveInfinity);
        float tMaxY = stepY > 0 ? ((y + 1 - origin.Y) * tDeltaY) : (stepY < 0 ? ((origin.Y - y) * tDeltaY) : float.PositiveInfinity);
        float tMaxZ = stepZ > 0 ? ((z + 1 - origin.Z) * tDeltaZ) : (stepZ < 0 ? ((origin.Z - z) * tDeltaZ) : float.PositiveInfinity);

        int nx = 0, ny = 0, nz = 0;
        float t = 0f;

        while (t <= maxDistance)
        {
            if (tMaxX < tMaxY)
            {
                if (tMaxX < tMaxZ) { t = tMaxX; tMaxX += tDeltaX; x += stepX; nx = -stepX; ny = 0; nz = 0; }
                else { t = tMaxZ; tMaxZ += tDeltaZ; z += stepZ; nx = 0; ny = 0; nz = -stepZ; }
            }
            else
            {
                if (tMaxY < tMaxZ) { t = tMaxY; tMaxY += tDeltaY; y += stepY; nx = 0; ny = -stepY; nz = 0; }
                else { t = tMaxZ; tMaxZ += tDeltaZ; z += stepZ; nx = 0; ny = 0; nz = -stepZ; }
            }

            if (t > maxDistance) break;
            if (source.IsSolidAt(x, y, z))
                return new VoxelRayHit(true, x, y, z, nx, ny, nz, t, origin + dir * t);
        }

        return default;
    }
}
