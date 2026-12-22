using System.Numerics;

namespace Norixium.Core.Numerics;

public struct Transform3D
{
    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;

    public static readonly Transform3D Identity = new() { Position = Vector3.Zero, Rotation = Quaternion.Identity, Scale = Vector3.One };

    public readonly Matrix4x4 ToMatrix()
        => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Position);

    public static Transform3D Lerp(in Transform3D a, in Transform3D b, float t) => new()
    {
        Position = Vector3.Lerp(a.Position, b.Position, t),
        Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t),
        Scale = Vector3.Lerp(a.Scale, b.Scale, t)
    };
}

public readonly record struct BoundingBox3D(Vector3 Min, Vector3 Max)
{
    public Vector3 Center => (Min + Max) * 0.5f;
    public Vector3 Extents => (Max - Min) * 0.5f;
    public Vector3 Size => Max - Min;

    public static BoundingBox3D FromCenterExtents(Vector3 center, Vector3 extents) => new(center - extents, center + extents);

    public bool Intersects(in BoundingBox3D o)
        => Min.X <= o.Max.X && Max.X >= o.Min.X &&
           Min.Y <= o.Max.Y && Max.Y >= o.Min.Y &&
           Min.Z <= o.Max.Z && Max.Z >= o.Min.Z;

    public bool Contains(Vector3 p)
        => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y && p.Z >= Min.Z && p.Z <= Max.Z;

    public BoundingBox3D Translate(Vector3 d) => new(Min + d, Max + d);
    public BoundingBox3D Expand(float margin) => new(Min - new Vector3(margin), Max + new Vector3(margin));
    public BoundingBox3D Union(in BoundingBox3D o) => new(Vector3.Min(Min, o.Min), Vector3.Max(Max, o.Max));
}

public readonly record struct Ray3D(Vector3 Origin, Vector3 Direction)
{
    public Vector3 PointAt(float t) => Origin + Direction * t;

    public bool Intersects(in BoundingBox3D box, out float hitDistance, out Vector3 hitNormal)
    {
        hitDistance = 0f;
        hitNormal = Vector3.Zero;
        float tmin = float.NegativeInfinity, tmax = float.PositiveInfinity;
        int hitAxis = -1;
        float hitSign = 0f;

        if (!Slab(Origin.X, Direction.X, box.Min.X, box.Max.X, 0, ref tmin, ref tmax, ref hitAxis, ref hitSign)) return false;
        if (!Slab(Origin.Y, Direction.Y, box.Min.Y, box.Max.Y, 1, ref tmin, ref tmax, ref hitAxis, ref hitSign)) return false;
        if (!Slab(Origin.Z, Direction.Z, box.Min.Z, box.Max.Z, 2, ref tmin, ref tmax, ref hitAxis, ref hitSign)) return false;
        if (tmax < 0f) return false;

        hitDistance = tmin >= 0f ? tmin : tmax;
        hitNormal = hitAxis switch
        {
            0 => new Vector3(hitSign, 0, 0),
            1 => new Vector3(0, hitSign, 0),
            2 => new Vector3(0, 0, hitSign),
            _ => Vector3.UnitY
        };
        return true;
    }

    private static bool Slab(float o, float d, float min, float max, int axis, ref float tmin, ref float tmax, ref int hitAxis, ref float hitSign)
    {
        if (MathF.Abs(d) < 1e-7f) return o >= min && o <= max;
        float inv = 1f / d;
        float t1 = (min - o) * inv;
        float t2 = (max - o) * inv;
        float sign = -1f;
        if (t1 > t2) { (t1, t2) = (t2, t1); sign = 1f; }
        if (t1 > tmin) { tmin = t1; hitAxis = axis; hitSign = sign; }
        tmax = MathF.Min(tmax, t2);
        return tmin <= tmax;
    }
}

public readonly struct Frustum3D
{
    private readonly Plane _l, _r, _b, _t, _n, _f;

    public Frustum3D(in Matrix4x4 vp)
    {
        _l = Norm(vp.M14 + vp.M11, vp.M24 + vp.M21, vp.M34 + vp.M31, vp.M44 + vp.M41);
        _r = Norm(vp.M14 - vp.M11, vp.M24 - vp.M21, vp.M34 - vp.M31, vp.M44 - vp.M41);
        _b = Norm(vp.M14 + vp.M12, vp.M24 + vp.M22, vp.M34 + vp.M32, vp.M44 + vp.M42);
        _t = Norm(vp.M14 - vp.M12, vp.M24 - vp.M22, vp.M34 - vp.M32, vp.M44 - vp.M42);
        _n = Norm(vp.M14 + vp.M13, vp.M24 + vp.M23, vp.M34 + vp.M33, vp.M44 + vp.M43);
        _f = Norm(vp.M14 - vp.M13, vp.M24 - vp.M23, vp.M34 - vp.M33, vp.M44 - vp.M43);
    }

    public bool Intersects(in BoundingBox3D box)
        => Test(_l, box) && Test(_r, box) && Test(_b, box) && Test(_t, box) && Test(_n, box) && Test(_f, box);

    private static bool Test(in Plane p, in BoundingBox3D b)
        => p.Normal.X * (p.Normal.X >= 0 ? b.Max.X : b.Min.X) +
           p.Normal.Y * (p.Normal.Y >= 0 ? b.Max.Y : b.Min.Y) +
           p.Normal.Z * (p.Normal.Z >= 0 ? b.Max.Z : b.Min.Z) + p.D >= 0f;

    private static Plane Norm(float a, float b, float c, float d)
    {
        float len = MathF.Sqrt(a * a + b * b + c * c);
        return len < 1e-7f ? new Plane(Vector3.UnitY, 0f) : new Plane(a / len, b / len, c / len, d / len);
    }
}

/// <summary>
/// O(1) 3D Spatial Hash Grid for high-throughput broadphase collision, AI proximity, and entity queries.
/// </summary>
public sealed class SpatialHashGrid3D<T> where T : notnull
{
    private readonly float _invCellSize;
    private readonly Dictionary<(int, int, int), List<T>> _cells = new();
    private readonly Dictionary<T, BoundingBox3D> _bounds = new();

    public int ItemCount => _bounds.Count;

    public SpatialHashGrid3D(float cellSize = 8f) => _invCellSize = 1f / Math.Max(0.1f, cellSize);

    public void Insert(T item, in BoundingBox3D box)
    {
        Remove(item);
        _bounds[item] = box;
        var (minX, minY, minZ) = ToCell(box.Min);
        var (maxX, maxY, maxZ) = ToCell(box.Max);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var key = (x, y, z);
                    if (!_cells.TryGetValue(key, out var list)) { list = new List<T>(4); _cells[key] = list; }
                    list.Add(item);
                }
    }

    public bool Remove(T item)
    {
        if (!_bounds.Remove(item, out var box)) return false;
        var (minX, minY, minZ) = ToCell(box.Min);
        var (maxX, maxY, maxZ) = ToCell(box.Max);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var key = (x, y, z);
                    if (_cells.TryGetValue(key, out var list))
                    {
                        list.Remove(item);
                        if (list.Count == 0) _cells.Remove(key);
                    }
                }
        return true;
    }

    public void Query(in BoundingBox3D region, HashSet<T> results)
    {
        var (minX, minY, minZ) = ToCell(region.Min);
        var (maxX, maxY, maxZ) = ToCell(region.Max);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (_cells.TryGetValue((x, y, z), out var list))
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            var item = list[i];
                            if (_bounds.TryGetValue(item, out var b) && b.Intersects(in region))
                                results.Add(item);
                        }
                    }
                }
    }

    public void Clear() { _cells.Clear(); _bounds.Clear(); }

    private (int X, int Y, int Z) ToCell(Vector3 p)
        => ((int)MathF.Floor(p.X * _invCellSize), (int)MathF.Floor(p.Y * _invCellSize), (int)MathF.Floor(p.Z * _invCellSize));
}

/// <summary>
/// Adaptive 3D Octree for large-scale frustum culling and ray queries.
/// </summary>
public sealed class Octree3D<T>
{
    private sealed class Node(BoundingBox3D bounds, int depth)
    {
        public readonly BoundingBox3D Bounds = bounds;
        public readonly int Depth = depth;
        public readonly List<(T Item, BoundingBox3D Box)> Items = new();
        public Node[]? Children;
    }

    private readonly Node _root;
    private readonly int _maxDepth;
    private readonly int _splitThreshold;

    public Octree3D(BoundingBox3D worldBounds, int maxDepth = 6, int splitThreshold = 8)
    {
        _root = new Node(worldBounds, 0);
        _maxDepth = Math.Clamp(maxDepth, 1, 10);
        _splitThreshold = Math.Max(2, splitThreshold);
    }

    public void Insert(T item, in BoundingBox3D box) => InsertNode(_root, item, in box);
    public void QueryFrustum(in Frustum3D frustum, List<T> results) => QueryFrustumNode(_root, in frustum, results);
    public void QueryBox(in BoundingBox3D region, List<T> results) => QueryBoxNode(_root, in region, results);

    private void InsertNode(Node node, T item, in BoundingBox3D box)
    {
        if (node.Children is not null)
        {
            int childIdx = FindContainingChild(node, in box);
            if (childIdx >= 0) { InsertNode(node.Children[childIdx], item, in box); return; }
        }
        node.Items.Add((item, box));
        if (node.Children is null && node.Depth < _maxDepth && node.Items.Count > _splitThreshold)
            Subdivide(node);
    }

    private void Subdivide(Node node)
    {
        Vector3 min = node.Bounds.Min, max = node.Bounds.Max, mid = node.Bounds.Center;
        node.Children = new Node[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 cMin = new((i & 1) == 0 ? min.X : mid.X, (i & 2) == 0 ? min.Y : mid.Y, (i & 4) == 0 ? min.Z : mid.Z);
            Vector3 cMax = new((i & 1) == 0 ? mid.X : max.X, (i & 2) == 0 ? mid.Y : max.Y, (i & 4) == 0 ? mid.Z : max.Z);
            node.Children[i] = new Node(new BoundingBox3D(cMin, cMax), node.Depth + 1);
        }

        for (int i = node.Items.Count - 1; i >= 0; i--)
        {
            var entry = node.Items[i];
            int idx = FindContainingChild(node, in entry.Box);
            if (idx >= 0)
            {
                node.Items.RemoveAt(i);
                InsertNode(node.Children[idx], entry.Item, in entry.Box);
            }
        }
    }

    private static int FindContainingChild(Node node, in BoundingBox3D box)
    {
        for (int i = 0; i < 8; i++)
        {
            var cb = node.Children![i].Bounds;
            if (box.Min.X >= cb.Min.X && box.Max.X <= cb.Max.X &&
                box.Min.Y >= cb.Min.Y && box.Max.Y <= cb.Max.Y &&
                box.Min.Z >= cb.Min.Z && box.Max.Z <= cb.Max.Z)
                return i;
        }
        return -1;
    }

    private static void QueryFrustumNode(Node node, in Frustum3D frustum, List<T> results)
    {
        if (!frustum.Intersects(in node.Bounds)) return;
        for (int i = 0; i < node.Items.Count; i++)
            { var entry = node.Items[i]; if (frustum.Intersects(in entry.Box)) results.Add(entry.Item); }
        if (node.Children is not null)
            for (int c = 0; c < 8; c++) QueryFrustumNode(node.Children[c], in frustum, results);
    }

    private static void QueryBoxNode(Node node, in BoundingBox3D region, List<T> results)
    {
        if (!node.Bounds.Intersects(in region)) return;
        for (int i = 0; i < node.Items.Count; i++)
            if (node.Items[i].Box.Intersects(in region)) results.Add(node.Items[i].Item);
        if (node.Children is not null)
            for (int c = 0; c < 8; c++) QueryBoxNode(node.Children[c], in region, results);
    }
}

public static class NorixiumMathUtil
{
    public const float DegToRad = MathF.PI / 180f;
    public const float RadToDeg = 180f / MathF.PI;
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static int FloorDiv(int a, int b) => (a / b) - ((a % b != 0 && (a % b < 0) != (b < 0)) ? 1 : 0);
    public static int FloorMod(int a, int b) { int r = a % b; return r < 0 ? r + Math.Abs(b) : r; }
}
