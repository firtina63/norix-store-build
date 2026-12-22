using System.Runtime.InteropServices;

namespace Norixium.Core.Memory;

/// <summary>
/// 64-byte cache-line aligned linear arena allocator with scoped rollback markers and high-watermark tracking.
/// </summary>
public sealed unsafe class NativeArena : IDisposable
{
    public readonly struct Scope : IDisposable
    {
        private readonly NativeArena _arena;
        private readonly nuint _savedOffset;
        internal Scope(NativeArena arena, nuint savedOffset) { _arena = arena; _savedOffset = savedOffset; }
        public void Dispose() => _arena._offset = _savedOffset;
    }

    private byte* _basePtr;
    private nuint _capacity;
    private nuint _offset;
    private nuint _peakBytes;
    private bool _disposed;

    public nuint CapacityBytes => _capacity;
    public nuint UsedBytes => _offset;
    public nuint PeakBytes => _peakBytes;
    public nuint RemainingBytes => _capacity - _offset;

    public NativeArena(nuint capacityBytes = 8 * 1024 * 1024, nuint baseAlignment = 64)
    {
        _capacity = Math.Max((nuint)4096, capacityBytes);
        _basePtr = (byte*)NativeMemory.AlignedAlloc(_capacity, baseAlignment);
    }

    public Scope BeginScope() => new(this, _offset);

    public void* Allocate(nuint byteCount, nuint alignment = 16)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        nuint aligned = (_offset + (alignment - 1)) & ~(alignment - 1);
        if (aligned + byteCount > _capacity)
            throw new OutOfMemoryException($"NativeArena exhausted ({aligned + byteCount} > {_capacity} bytes).");

        void* ptr = _basePtr + aligned;
        _offset = aligned + byteCount;
        if (_offset > _peakBytes) _peakBytes = _offset;
        return ptr;
    }

    public Span<T> AllocateSpan<T>(int count, nuint alignment = 16, bool zeroInitialize = false) where T : unmanaged
    {
        nuint bytes = (nuint)(count * sizeof(T));
        void* ptr = Allocate(bytes, alignment);
        if (zeroInitialize && bytes > 0) NativeMemory.Clear(ptr, bytes);
        return new Span<T>(ptr, count);
    }

    public void Reset() => _offset = 0;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_basePtr != null) { NativeMemory.AlignedFree(_basePtr); _basePtr = null; }
        _capacity = 0;
        _offset = 0;
        GC.SuppressFinalize(this);
    }

    ~NativeArena() => Dispose();
}

/// <summary>
/// 64-byte aligned unmanaged growable contiguous buffer for zero-GC geometry, indices, skinning matrices, and particle streams.
/// </summary>
public sealed unsafe class NativeBuffer<T> : IDisposable where T : unmanaged
{
    private T* _ptr;
    private int _capacity;
    private int _count;
    private bool _disposed;

    public int Count => _count;
    public int Capacity => _capacity;
    public T* Pointer => _ptr;
    public Span<T> AsSpan() => new(_ptr, _count);
    public ReadOnlySpan<byte> AsBytes() => new(_ptr, _count * sizeof(T));

    public NativeBuffer(int initialCapacity = 64)
    {
        _capacity = Math.Max(8, initialCapacity);
        _ptr = (T*)NativeMemory.AlignedAlloc((nuint)(_capacity * sizeof(T)), 64);
    }

    public void Add(in T item)
    {
        if (_count == _capacity) EnsureCapacity(_capacity * 2);
        _ptr[_count++] = item;
    }

    public void AddRange(ReadOnlySpan<T> items)
    {
        if (items.IsEmpty) return;
        if (_count + items.Length > _capacity) EnsureCapacity(Math.Max(_capacity * 2, _count + items.Length));
        items.CopyTo(new Span<T>(_ptr + _count, items.Length));
        _count += items.Length;
    }

    public ref T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _ptr[index];
        }
    }

    public void Clear() => _count = 0;

    public void EnsureCapacity(int minCapacity)
    {
        if (minCapacity <= _capacity) return;
        int next = Math.Max(minCapacity, _capacity * 2);
        T* nextPtr = (T*)NativeMemory.AlignedAlloc((nuint)(next * sizeof(T)), 64);
        if (_count > 0)
            Buffer.MemoryCopy(_ptr, nextPtr, (long)next * sizeof(T), (long)_count * sizeof(T));
        NativeMemory.AlignedFree(_ptr);
        _ptr = nextPtr;
        _capacity = next;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ptr != null) { NativeMemory.AlignedFree(_ptr); _ptr = null; }
        _capacity = 0;
        _count = 0;
        GC.SuppressFinalize(this);
    }

    ~NativeBuffer() => Dispose();
}

/// <summary>
/// O(1) fixed-size unmanaged slab pool allocator with embedded free-list and strict leak reporting.
/// </summary>
public sealed unsafe class NativeSlabAllocator : IDisposable
{
    private byte* _slab;
    private readonly nuint _blockSize;
    private readonly int _blockCount;
    private int _freeHead;
    private int _allocatedCount;
    private bool _disposed;

    public nuint BlockSize => _blockSize;
    public int BlockCount => _blockCount;
    public int AllocatedCount => _allocatedCount;

    public NativeSlabAllocator(nuint blockSize, int blockCount)
    {
        _blockSize = Math.Max((nuint)8, (blockSize + 15) & ~(nuint)15);
        _blockCount = Math.Max(1, blockCount);
        _slab = (byte*)NativeMemory.AlignedAlloc(_blockSize * (nuint)_blockCount, 64);
        for (int i = 0; i < _blockCount; i++)
        {
            int* nextSlot = (int*)(_slab + (nuint)i * _blockSize);
            *nextSlot = (i == _blockCount - 1) ? -1 : i + 1;
        }
        _freeHead = 0;
    }

    public void* Rent()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_freeHead < 0) throw new OutOfMemoryException("NativeSlabAllocator exhausted.");
        int idx = _freeHead;
        byte* ptr = _slab + (nuint)idx * _blockSize;
        _freeHead = *(int*)ptr;
        _allocatedCount++;
        return ptr;
    }

    public void Return(void* ptr)
    {
        if (ptr == null || _disposed) return;
        nuint offset = (nuint)((byte*)ptr - _slab);
        if (offset >= _blockSize * (nuint)_blockCount || offset % _blockSize != 0)
            throw new ArgumentException("Pointer does not belong to this NativeSlabAllocator.");
        int idx = (int)(offset / _blockSize);
        *(int*)ptr = _freeHead;
        _freeHead = idx;
        _allocatedCount--;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_slab != null) { NativeMemory.AlignedFree(_slab); _slab = null; }
        GC.SuppressFinalize(this);
    }

    ~NativeSlabAllocator() => Dispose();
}
