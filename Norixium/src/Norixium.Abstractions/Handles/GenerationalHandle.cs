namespace Norixium.Abstractions.Handles;

/// <summary>
/// 64-bit generational resource handle protecting GPU, Physics, Asset, and Audio pools against use-after-free bugs.
/// Bit layout: [32-bit Slot Index][24-bit Generation][8-bit Pool Tag].
/// </summary>
public readonly record struct GenerationalHandle(ulong RawValue)
{
    public static readonly GenerationalHandle Invalid = new(0);

    public uint Index => (uint)(RawValue & 0xFFFFFFFFUL);
    public uint Generation => (uint)((RawValue >> 32) & 0x00FFFFFFUL);
    public byte Tag => (byte)(RawValue >> 56);
    public bool IsValid => RawValue != 0 && Generation != 0;

    public static GenerationalHandle Create(uint index, uint generation, byte tag = 0)
        => new(((ulong)tag << 56) | (((ulong)generation & 0x00FFFFFFUL) << 32) | index);
}

/// <summary>
/// O(1) contiguous generational slot pool with allocation statistics, leak reporting, and deterministic slot recycling.
/// </summary>
public sealed class GenerationalPool<T>
{
    private struct Slot
    {
        public T Value;
        public uint Generation;
        public bool Occupied;
    }

    private Slot[] _slots;
    private readonly Stack<uint> _freeList = new();
    private readonly byte _tag;

    public string PoolName { get; }
    public int ActiveCount { get; private set; }
    public int PeakCount { get; private set; }
    public long TotalAllocations { get; private set; }
    public long TotalFrees { get; private set; }
    public int Capacity => _slots.Length;

    public GenerationalPool(int initialCapacity = 64, byte tag = 0, string poolName = "Pool")
    {
        _slots = new Slot[Math.Max(8, initialCapacity)];
        _tag = tag;
        PoolName = poolName;
        for (int i = _slots.Length - 1; i >= 0; i--)
            _freeList.Push((uint)i);
    }

    public GenerationalHandle Allocate(in T value)
    {
        if (_freeList.Count == 0) Grow();
        uint idx = _freeList.Pop();
        ref var slot = ref _slots[idx];
        uint gen = slot.Generation == 0 ? 1u : slot.Generation;
        slot.Generation = gen;
        slot.Value = value;
        slot.Occupied = true;
        ActiveCount++;
        TotalAllocations++;
        if (ActiveCount > PeakCount) PeakCount = ActiveCount;
        return GenerationalHandle.Create(idx, gen, _tag);
    }

    public bool IsAlive(GenerationalHandle handle)
    {
        if (!handle.IsValid || handle.Tag != _tag) return false;
        uint idx = handle.Index;
        if (idx >= (uint)_slots.Length) return false;
        ref readonly var slot = ref _slots[idx];
        return slot.Occupied && slot.Generation == handle.Generation;
    }

    public ref T GetRef(GenerationalHandle handle)
    {
        if (!IsAlive(handle))
            throw new InvalidOperationException($"[{PoolName}] Stale or invalid handle (Idx={handle.Index}, Gen={handle.Generation}, Tag={handle.Tag}).");
        return ref _slots[handle.Index].Value;
    }

    public bool TryGet(GenerationalHandle handle, out T value)
    {
        if (IsAlive(handle))
        {
            value = _slots[handle.Index].Value;
            return true;
        }
        value = default!;
        return false;
    }

    public bool Free(GenerationalHandle handle, out T removed)
    {
        if (!IsAlive(handle))
        {
            removed = default!;
            return false;
        }
        ref var slot = ref _slots[handle.Index];
        removed = slot.Value;
        slot.Value = default!;
        slot.Occupied = false;
        slot.Generation = (slot.Generation + 1) & 0x00FFFFFFu;
        if (slot.Generation == 0) slot.Generation = 1;
        _freeList.Push(handle.Index);
        ActiveCount--;
        TotalFrees++;
        return true;
    }

    public void ForEach(Action<GenerationalHandle, T> visitor)
    {
        for (uint i = 0; i < (uint)_slots.Length; i++)
        {
            if (_slots[i].Occupied)
                visitor(GenerationalHandle.Create(i, _slots[i].Generation, _tag), _slots[i].Value);
        }
    }

    public string FormatLeakReport()
        => $"[{PoolName}] Active={ActiveCount} Peak={PeakCount} Allocs={TotalAllocations} Frees={TotalFrees}";

    private void Grow()
    {
        int oldLen = _slots.Length;
        int newLen = oldLen * 2;
        Array.Resize(ref _slots, newLen);
        for (int i = newLen - 1; i >= oldLen; i--)
            _freeList.Push((uint)i);
    }
}
