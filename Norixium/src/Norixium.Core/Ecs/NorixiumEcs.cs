using Norixium.Abstractions.Systems;

namespace Norixium.Core.Ecs;

public readonly record struct Entity(int Id, int Generation)
{
    public static readonly Entity Null = new(-1, 0);
    public bool IsNull => Id < 0;
}

/// <summary>
/// Deferred structural mutation buffer enabling safe entity spawning, destruction, and component changes during active ECS queries.
/// </summary>
public sealed class EcsCommandBuffer
{
    private readonly List<Action<NorixiumEcsWorld>> _ops = new(64);
    public int PendingCount => _ops.Count;

    public void DestroyEntity(Entity e) => _ops.Add(w => w.DestroyEntity(e));
    public void SetComponent<T>(Entity e, T component) => _ops.Add(w => { if (w.IsAlive(e)) w.Set(e, in component); });
    public void RemoveComponent<T>(Entity e) => _ops.Add(w => w.Remove<T>(e));
    public void Spawn(Action<NorixiumEcsWorld, Entity> init) => _ops.Add(w => init(w, w.CreateEntity()));

    public void Playback(NorixiumEcsWorld world)
    {
        for (int i = 0; i < _ops.Count; i++) _ops[i](world);
        _ops.Clear();
    }

    public void Clear() => _ops.Clear();
}

/// <summary>
/// Data-Oriented SparseSet ECS using static compile-time ComponentTypeId&lt;T&gt; arrays (zero dictionary lookups)
/// with support for 1-to-4 component queries and deferred CommandBuffer playback.
/// </summary>
public sealed class NorixiumEcsWorld
{
    private static int _nextTypeId;
    private static class ComponentTypeId<T>
    {
        public static readonly int Id = Interlocked.Increment(ref _nextTypeId) - 1;
    }

    private interface ISparsePool { void Remove(int entityId); }

    private sealed class SparsePool<T> : ISparsePool
    {
        private int[] _sparse = new int[256];
        private int[] _denseEntities = new int[64];
        private T[] _denseData = new T[64];
        public int Count { get; private set; }

        public SparsePool() => Array.Fill(_sparse, -1);

        public void Set(int entityId, in T value)
        {
            if (entityId >= _sparse.Length)
            {
                int old = _sparse.Length;
                int next = Math.Max(old * 2, entityId + 1);
                Array.Resize(ref _sparse, next);
                Array.Fill(_sparse, -1, old, next - old);
            }
            int idx = _sparse[entityId];
            if (idx >= 0) { _denseData[idx] = value; return; }
            if (Count == _denseEntities.Length)
            {
                Array.Resize(ref _denseEntities, _denseEntities.Length * 2);
                Array.Resize(ref _denseData, _denseData.Length * 2);
            }
            _sparse[entityId] = Count;
            _denseEntities[Count] = entityId;
            _denseData[Count] = value;
            Count++;
        }

        public bool Has(int entityId) => (uint)entityId < (uint)_sparse.Length && _sparse[entityId] >= 0;

        public ref T GetRef(int entityId)
        {
            int idx = _sparse[entityId];
            if (idx < 0) throw new KeyNotFoundException($"Entity {entityId} missing component {typeof(T).Name}.");
            return ref _denseData[idx];
        }

        public void Remove(int entityId)
        {
            if ((uint)entityId >= (uint)_sparse.Length) return;
            int idx = _sparse[entityId];
            if (idx < 0) return;

            int last = Count - 1;
            if (idx != last)
            {
                int moved = _denseEntities[last];
                _denseEntities[idx] = moved;
                _denseData[idx] = _denseData[last];
                _sparse[moved] = idx;
            }
            _denseData[last] = default!;
            _sparse[entityId] = -1;
            Count--;
        }

        public ReadOnlySpan<int> Entities => _denseEntities.AsSpan(0, Count);
        public Span<T> Data => _denseData.AsSpan(0, Count);
    }

    private readonly List<int> _generations = new(256);
    private readonly Stack<int> _freeIds = new();
    private ISparsePool?[] _pools = new ISparsePool?[64];

    public int AliveCount { get; private set; }
    public EcsCommandBuffer Commands { get; } = new();

    public Entity CreateEntity()
    {
        AliveCount++;
        if (_freeIds.Count > 0)
        {
            int id = _freeIds.Pop();
            return new Entity(id, _generations[id]);
        }
        int next = _generations.Count;
        _generations.Add(1);
        return new Entity(next, 1);
    }

    public bool IsAlive(Entity e) => (uint)e.Id < (uint)_generations.Count && _generations[e.Id] == e.Generation;

    public void DestroyEntity(Entity e)
    {
        if (!IsAlive(e)) return;
        for (int i = 0; i < _pools.Length; i++) _pools[i]?.Remove(e.Id);
        _generations[e.Id]++;
        _freeIds.Push(e.Id);
        AliveCount--;
    }

    public void Set<T>(Entity e, in T component)
    {
        if (!IsAlive(e)) throw new InvalidOperationException("Cannot attach component to dead entity.");
        GetOrCreatePool<T>().Set(e.Id, in component);
    }

    public bool Has<T>(Entity e) => IsAlive(e) && TryGetPool<T>(out var p) && p!.Has(e.Id);
    public ref T Get<T>(Entity e)
    {
        if (!IsAlive(e)) throw new InvalidOperationException("Entity is dead.");
        return ref GetOrCreatePool<T>().GetRef(e.Id);
    }

    public void Remove<T>(Entity e) { if (IsAlive(e) && TryGetPool<T>(out var p)) p!.Remove(e.Id); }
    public void FlushCommands() => Commands.Playback(this);

    public delegate void Q1<T1>(Entity e, ref T1 c1);
    public delegate void Q2<T1, T2>(Entity e, ref T1 c1, ref T2 c2);
    public delegate void Q3<T1, T2, T3>(Entity e, ref T1 c1, ref T2 c2, ref T3 c3);
    public delegate void Q4<T1, T2, T3, T4>(Entity e, ref T1 c1, ref T2 c2, ref T3 c3, ref T4 c4);

    public void Query<T1>(Q1<T1> fn)
    {
        if (!TryGetPool<T1>(out var p1)) return;
        var ents = p1!.Entities; var d1 = p1.Data;
        for (int i = 0; i < ents.Length; i++) fn(new Entity(ents[i], _generations[ents[i]]), ref d1[i]);
    }

    public void Query<T1, T2>(Q2<T1, T2> fn)
    {
        if (!TryGetPool<T1>(out var p1) || !TryGetPool<T2>(out var p2)) return;
        var ents = p1!.Entities; var d1 = p1.Data;
        for (int i = 0; i < ents.Length; i++)
        {
            int id = ents[i];
            if (p2!.Has(id)) fn(new Entity(id, _generations[id]), ref d1[i], ref p2.GetRef(id));
        }
    }

    public void Query<T1, T2, T3>(Q3<T1, T2, T3> fn)
    {
        if (!TryGetPool<T1>(out var p1) || !TryGetPool<T2>(out var p2) || !TryGetPool<T3>(out var p3)) return;
        var ents = p1!.Entities; var d1 = p1.Data;
        for (int i = 0; i < ents.Length; i++)
        {
            int id = ents[i];
            if (p2!.Has(id) && p3!.Has(id)) fn(new Entity(id, _generations[id]), ref d1[i], ref p2.GetRef(id), ref p3.GetRef(id));
        }
    }

    public void Query<T1, T2, T3, T4>(Q4<T1, T2, T3, T4> fn)
    {
        if (!TryGetPool<T1>(out var p1) || !TryGetPool<T2>(out var p2) || !TryGetPool<T3>(out var p3) || !TryGetPool<T4>(out var p4)) return;
        var ents = p1!.Entities; var d1 = p1.Data;
        for (int i = 0; i < ents.Length; i++)
        {
            int id = ents[i];
            if (p2!.Has(id) && p3!.Has(id) && p4!.Has(id))
                fn(new Entity(id, _generations[id]), ref d1[i], ref p2.GetRef(id), ref p3.GetRef(id), ref p4.GetRef(id));
        }
    }

    private bool TryGetPool<T>(out SparsePool<T>? pool)
    {
        int tid = ComponentTypeId<T>.Id;
        if (tid < _pools.Length && _pools[tid] is SparsePool<T> f) { pool = f; return true; }
        pool = null; return false;
    }

    private SparsePool<T> GetOrCreatePool<T>()
    {
        int tid = ComponentTypeId<T>.Id;
        if (tid >= _pools.Length) Array.Resize(ref _pools, Math.Max(_pools.Length * 2, tid + 1));
        if (_pools[tid] is not SparsePool<T> pool) { pool = new SparsePool<T>(); _pools[tid] = pool; }
        return pool;
    }
}

public interface INorixiumSystem
{
    string Name => GetType().Name;
    NorixiumUpdatePhase Phase { get; }
    int Priority => 0;
    void Execute(NorixiumEcsWorld world, double deltaSeconds);
}

public sealed class NorixiumSystemScheduler(INorixiumProfiler? profiler = null)
{
    private readonly List<INorixiumSystem>[] _phases =
        Enumerable.Range(0, 6).Select(_ => new List<INorixiumSystem>()).ToArray();

    public void Register(INorixiumSystem system)
    {
        var list = _phases[(int)system.Phase];
        list.Add(system);
        list.Sort((a, b) => a.Priority.CompareTo(b.Priority));
    }

    public void RunPhase(NorixiumUpdatePhase phase, NorixiumEcsWorld world, double deltaSeconds)
    {
        var list = _phases[(int)phase];
        for (int i = 0; i < list.Count; i++)
        {
            using var _ = profiler?.BeginScope(list[i].Name);
            list[i].Execute(world, deltaSeconds);
            world.FlushCommands();
        }
    }
}
