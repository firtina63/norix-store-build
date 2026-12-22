using System.Numerics;
using Norixium.Abstractions.Handles;
using Norixium.Abstractions.Systems;
using Norixium.Core.Numerics;

namespace Norixium.Physics;

public enum BodyMotionType : byte { Static = 0, Kinematic = 1, Dynamic = 2 }

public sealed class PhysicsBody
{
    public PhysicsBodyHandle Handle { get; internal set; }
    public BodyMotionType MotionType { get; set; } = BodyMotionType.Dynamic;
    public Vector3 Position { get; set; }
    public Vector3 Velocity { get; set; }
    public Vector3 HalfExtents { get; set; } = new(0.3f, 0.9f, 0.3f);
    public float GravityScale { get; set; } = 1.0f;
    public float LinearDrag { get; set; } = 0.05f;
    public float Restitution { get; set; } = 0.0f;
    public float StepHeight { get; set; } = 0.0f;
    public uint CollisionLayer { get; set; } = 1;
    public uint CollisionMask { get; set; } = 0xFFFFFFFFu;
    public int UserTag { get; set; }
    public bool IsGrounded { get; internal set; }
    public bool HitCeiling { get; internal set; }
    public bool HitWall { get; internal set; }

    public BoundingBox3D WorldBounds => BoundingBox3D.FromCenterExtents(Position, HalfExtents);
}

public sealed class NorixiumPhysicsWorld
{
    private readonly GenerationalPool<PhysicsBody> _bodies = new(128, 0xB1, "PhysicsBodies");
    private readonly SpatialHashGrid3D<PhysicsBodyHandle> _broadphase = new(8f);
    private readonly HashSet<PhysicsBodyHandle> _queryScratch = new();
    private readonly List<BoundingBox3D> _colliderScratch = new(64);

    public Vector3 Gravity { get; set; } = new(0f, -24.0f, 0f);
    public IVoxelColliderSource? VoxelSource { get; set; }
    public int BodyCount => _bodies.ActiveCount;

    public PhysicsBodyHandle CreateBody(PhysicsBody body)
    {
        var handle = new PhysicsBodyHandle(_bodies.Allocate(body));
        body.Handle = handle;
        _broadphase.Insert(handle, body.WorldBounds);
        return handle;
    }

    public bool TryGetBody(PhysicsBodyHandle handle, out PhysicsBody body) => _bodies.TryGet(handle.Handle, out body);

    public void DestroyBody(PhysicsBodyHandle handle)
    {
        if (_bodies.Free(handle.Handle, out _)) _broadphase.Remove(handle);
    }

    public void Step(float dt)
    {
        if (dt <= 0f) return;
        dt = MathF.Min(dt, 0.05f);

        _bodies.ForEach((_, body) =>
        {
            if (body.MotionType == BodyMotionType.Static) return;

            if (body.MotionType == BodyMotionType.Dynamic)
            {
                body.Velocity += Gravity * body.GravityScale * dt;
                float drag = MathF.Max(0f, 1f - body.LinearDrag * dt);
                body.Velocity = new Vector3(body.Velocity.X * drag, body.Velocity.Y, body.Velocity.Z * drag);
            }

            MoveAndSlide(body, body.Velocity * dt);
            _broadphase.Insert(body.Handle, body.WorldBounds);
        });
    }

    public void MoveAndSlide(PhysicsBody body, Vector3 delta)
    {
        body.IsGrounded = false;
        body.HitCeiling = false;
        body.HitWall = false;

        float maxDisp = MathF.Max(MathF.Abs(delta.X), MathF.Max(MathF.Abs(delta.Y), MathF.Abs(delta.Z)));
        float minExtent = MathF.Max(0.15f, MathF.Min(body.HalfExtents.X, MathF.Min(body.HalfExtents.Y, body.HalfExtents.Z)));
        int subSteps = Math.Clamp((int)MathF.Ceiling(maxDisp / minExtent), 1, 16);
        Vector3 stepDelta = delta / subSteps;

        for (int s = 0; s < subSteps; s++)
        {
            BoundingBox3D sweepRegion = body.WorldBounds.Union(body.WorldBounds.Translate(stepDelta)).Expand(MathF.Max(0.5f, body.StepHeight + 0.25f));
            GatherColliders(body, in sweepRegion, _colliderScratch);

            float dy = ResolveAxisY(body.WorldBounds, stepDelta.Y, _colliderScratch);
            if (MathF.Abs(dy - stepDelta.Y) > 1e-5f)
            {
                if (stepDelta.Y < 0f) body.IsGrounded = true;
                else if (stepDelta.Y > 0f) body.HitCeiling = true;
                body.Velocity = new Vector3(body.Velocity.X, -body.Velocity.Y * body.Restitution, body.Velocity.Z);
            }
            body.Position += new Vector3(0f, dy, 0f);

            Vector3 preHorizPos = body.Position;
            float dx = ResolveAxisX(body.WorldBounds, stepDelta.X, _colliderScratch);
            body.Position += new Vector3(dx, 0f, 0f);
            float dz = ResolveAxisZ(body.WorldBounds, stepDelta.Z, _colliderScratch);
            body.Position += new Vector3(0f, 0f, dz);

            bool blockedX = MathF.Abs(dx - stepDelta.X) > 1e-5f;
            bool blockedZ = MathF.Abs(dz - stepDelta.Z) > 1e-5f;

            if ((blockedX || blockedZ) && body.StepHeight > 0.01f && body.IsGrounded)
            {
                var elevatedBox = BoundingBox3D.FromCenterExtents(preHorizPos, body.HalfExtents);
                float upY = ResolveAxisY(elevatedBox, body.StepHeight, _colliderScratch);
                if (upY > 0.01f)
                {
                    Vector3 steppedPos = preHorizPos + new Vector3(0f, upY, 0f);
                    float sdx = ResolveAxisX(BoundingBox3D.FromCenterExtents(steppedPos, body.HalfExtents), stepDelta.X, _colliderScratch);
                    steppedPos += new Vector3(sdx, 0f, 0f);
                    float sdz = ResolveAxisZ(BoundingBox3D.FromCenterExtents(steppedPos, body.HalfExtents), stepDelta.Z, _colliderScratch);
                    steppedPos += new Vector3(0f, 0f, sdz);

                    if ((sdx * sdx + sdz * sdz) > (dx * dx + dz * dz) + 1e-4f)
                    {
                        float downY = ResolveAxisY(BoundingBox3D.FromCenterExtents(steppedPos, body.HalfExtents), -upY, _colliderScratch);
                        body.Position = steppedPos + new Vector3(0f, downY, 0f);
                        blockedX = MathF.Abs(sdx - stepDelta.X) > 1e-5f;
                        blockedZ = MathF.Abs(sdz - stepDelta.Z) > 1e-5f;
                    }
                }
            }

            if (blockedX) { body.HitWall = true; body.Velocity = new Vector3(-body.Velocity.X * body.Restitution, body.Velocity.Y, body.Velocity.Z); }
            if (blockedZ) { body.HitWall = true; body.Velocity = new Vector3(body.Velocity.X, body.Velocity.Y, -body.Velocity.Z * body.Restitution); }
        }
    }

    public RaycastHit Raycast(Vector3 origin, Vector3 direction, float maxDistance, uint layerMask = 0xFFFFFFFFu)
    {
        float lenSq = direction.LengthSquared();
        if (lenSq < 1e-10f || maxDistance <= 0f) return default;
        Vector3 dir = direction / MathF.Sqrt(lenSq);
        var ray = new Ray3D(origin, dir);
        RaycastHit best = new(false, Vector3.Zero, Vector3.Zero, maxDistance, PhysicsBodyHandle.Invalid, 0);

        if (VoxelSource is not null)
        {
            var vhit = VoxelDdaRaycaster.Cast(origin, dir, maxDistance, VoxelSource);
            if (vhit.Hit && vhit.Distance <= best.Distance)
                best = new RaycastHit(true, vhit.HitPoint, new Vector3(vhit.NormalX, vhit.NormalY, vhit.NormalZ), vhit.Distance, PhysicsBodyHandle.Invalid, 0);
        }

        Vector3 end = origin + dir * maxDistance;
        var rayBounds = new BoundingBox3D(Vector3.Min(origin, end), Vector3.Max(origin, end)).Expand(0.1f);
        _queryScratch.Clear();
        _broadphase.Query(in rayBounds, _queryScratch);

        foreach (var h in _queryScratch)
        {
            if (!_bodies.TryGet(h.Handle, out var b) || (b.CollisionLayer & layerMask) == 0) continue;
            if (ray.Intersects(b.WorldBounds, out float dist, out var normal) && dist <= best.Distance)
                best = new RaycastHit(true, origin + dir * dist, normal, dist, h, b.UserTag);
        }
        return best;
    }

    private void GatherColliders(PhysicsBody mover, in BoundingBox3D region, List<BoundingBox3D> output)
    {
        output.Clear();
        _queryScratch.Clear();
        _broadphase.Query(in region, _queryScratch);
        foreach (var h in _queryScratch)
        {
            if (h == mover.Handle) continue;
            if (_bodies.TryGet(h.Handle, out var other) && (other.CollisionLayer & mover.CollisionMask) != 0)
                output.Add(other.WorldBounds);
        }
        if (VoxelSource is not null)
        {
            int minX = (int)MathF.Floor(region.Min.X), maxX = (int)MathF.Floor(region.Max.X);
            int minY = (int)MathF.Floor(region.Min.Y), maxY = (int)MathF.Floor(region.Max.Y);
            int minZ = (int)MathF.Floor(region.Min.Z), maxZ = (int)MathF.Floor(region.Max.Z);
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    for (int z = minZ; z <= maxZ; z++)
                        if (VoxelSource.IsSolidAt(x, y, z))
                            output.Add(new BoundingBox3D(new Vector3(x, y, z), new Vector3(x + 1, y + 1, z + 1)));
        }
    }

    private const float Skin = 1e-4f;

    private static float ResolveAxisY(in BoundingBox3D box, float dy, List<BoundingBox3D> colliders)
    {
        if (MathF.Abs(dy) < 1e-7f) return 0f;
        for (int i = 0; i < colliders.Count; i++)
        {
            var c = colliders[i];
            if (box.Max.X <= c.Min.X + Skin || box.Min.X >= c.Max.X - Skin || box.Max.Z <= c.Min.Z + Skin || box.Min.Z >= c.Max.Z - Skin) continue;
            if (dy > 0f && box.Max.Y <= c.Min.Y + Skin) dy = MathF.Min(dy, c.Min.Y - box.Max.Y - Skin);
            else if (dy < 0f && box.Min.Y >= c.Max.Y - Skin) dy = MathF.Max(dy, c.Max.Y - box.Min.Y + Skin);
        }
        return dy;
    }

    private static float ResolveAxisX(in BoundingBox3D box, float dx, List<BoundingBox3D> colliders)
    {
        if (MathF.Abs(dx) < 1e-7f) return 0f;
        for (int i = 0; i < colliders.Count; i++)
        {
            var c = colliders[i];
            if (box.Max.Y <= c.Min.Y + Skin || box.Min.Y >= c.Max.Y - Skin || box.Max.Z <= c.Min.Z + Skin || box.Min.Z >= c.Max.Z - Skin) continue;
            if (dx > 0f && box.Max.X <= c.Min.X + Skin) dx = MathF.Min(dx, c.Min.X - box.Max.X - Skin);
            else if (dx < 0f && box.Min.X >= c.Max.X - Skin) dx = MathF.Max(dx, c.Max.X - box.Min.X + Skin);
        }
        return dx;
    }

    private static float ResolveAxisZ(in BoundingBox3D box, float dz, List<BoundingBox3D> colliders)
    {
        if (MathF.Abs(dz) < 1e-7f) return 0f;
        for (int i = 0; i < colliders.Count; i++)
        {
            var c = colliders[i];
            if (box.Max.X <= c.Min.X + Skin || box.Min.X >= c.Max.X - Skin || box.Max.Y <= c.Min.Y + Skin || box.Min.Y >= c.Max.Y - Skin) continue;
            if (dz > 0f && box.Max.Z <= c.Min.Z + Skin) dz = MathF.Min(dz, c.Min.Z - box.Max.Z - Skin);
            else if (dz < 0f && box.Min.Z >= c.Max.Z - Skin) dz = MathF.Max(dz, c.Max.Z - box.Min.Z + Skin);
        }
        return dz;
    }
}
