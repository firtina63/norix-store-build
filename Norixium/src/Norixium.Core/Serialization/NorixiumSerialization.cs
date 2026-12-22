using System.Buffers.Binary;
using System.IO.Compression;
using Norixium.Core.Hashing;

namespace Norixium.Core.Serialization;

[Flags]
public enum EnvelopeFlags : ushort
{
    None = 0,
    ZLibCompressed = 1 << 0
}

/// <summary>
/// Versioned, optionally ZLib-compressed, IEEE CRC32-protected binary container ("NRXM" magic).
/// </summary>
public static class BinaryEnvelope
{
    public const uint Magic = 0x4D58524Eu; // "NRXM"
    public const int HeaderSize = 16;

    public static byte[] Pack(ushort schemaVersion, ReadOnlySpan<byte> payload, bool compress = false)
    {
        EnvelopeFlags flags = EnvelopeFlags.None;
        byte[] body;
        if (compress && payload.Length > 32)
        {
            using var ms = new MemoryStream();
            using (var zs = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                zs.Write(payload);
            body = ms.ToArray();
            flags |= EnvelopeFlags.ZLibCompressed;
        }
        else
        {
            body = payload.ToArray();
        }

        byte[] outBuf = new byte[HeaderSize + body.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(outBuf.AsSpan(0, 4), Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(outBuf.AsSpan(4, 2), schemaVersion);
        BinaryPrimitives.WriteUInt16LittleEndian(outBuf.AsSpan(6, 2), (ushort)flags);
        BinaryPrimitives.WriteInt32LittleEndian(outBuf.AsSpan(8, 4), body.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(outBuf.AsSpan(12, 4), Crc32.Compute(body));
        body.CopyTo(outBuf.AsSpan(HeaderSize));
        return outBuf;
    }

    public static bool TryUnpack(ReadOnlySpan<byte> container, out ushort schemaVersion, out byte[] payload)
    {
        schemaVersion = 0;
        payload = Array.Empty<byte>();
        if (container.Length < HeaderSize) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(container[..4]) != Magic) return false;

        schemaVersion = BinaryPrimitives.ReadUInt16LittleEndian(container.Slice(4, 2));
        var flags = (EnvelopeFlags)BinaryPrimitives.ReadUInt16LittleEndian(container.Slice(6, 2));
        int bodyLen = BinaryPrimitives.ReadInt32LittleEndian(container.Slice(8, 4));
        uint expectedCrc = BinaryPrimitives.ReadUInt32LittleEndian(container.Slice(12, 4));

        if (bodyLen < 0 || container.Length < HeaderSize + bodyLen) return false;
        var bodySpan = container.Slice(HeaderSize, bodyLen);
        if (Crc32.Compute(bodySpan) != expectedCrc) return false;

        if ((flags & EnvelopeFlags.ZLibCompressed) != 0)
        {
            try
            {
                using var src = new MemoryStream(bodySpan.ToArray());
                using var zs = new ZLibStream(src, CompressionMode.Decompress);
                using var dst = new MemoryStream();
                zs.CopyTo(dst);
                payload = dst.ToArray();
            }
            catch { return false; }
        }
        else
        {
            payload = bodySpan.ToArray();
        }
        return true;
    }
}

/// <summary>
/// Arbitrary bit-width writer (1..32 bits per value) for compact palette storage and bit-packed network snapshots.
/// </summary>
public sealed class NorixiumBitWriter
{
    private readonly List<byte> _bytes;
    private ulong _bitBuffer;
    private int _bitCount;

    public int TotalBitsWritten { get; private set; }

    public NorixiumBitWriter(int initialByteCapacity = 128) => _bytes = new List<byte>(initialByteCapacity);

    public void WriteBits(uint value, int bitWidth)
    {
        if (bitWidth <= 0 || bitWidth > 32) throw new ArgumentOutOfRangeException(nameof(bitWidth));
        uint mask = bitWidth == 32 ? 0xFFFFFFFFu : ((1u << bitWidth) - 1u);
        _bitBuffer |= ((ulong)(value & mask)) << _bitCount;
        _bitCount += bitWidth;
        TotalBitsWritten += bitWidth;

        while (_bitCount >= 8)
        {
            _bytes.Add((byte)(_bitBuffer & 0xFF));
            _bitBuffer >>= 8;
            _bitCount -= 8;
        }
    }

    public byte[] ToArray()
    {
        if (_bitCount > 0)
        {
            var copy = new byte[_bytes.Count + 1];
            _bytes.CopyTo(copy);
            copy[^1] = (byte)(_bitBuffer & 0xFF);
            return copy;
        }
        return _bytes.ToArray();
    }
}

public ref struct NorixiumBitReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _bytePos;
    private ulong _bitBuffer;
    private int _bitCount;

    public NorixiumBitReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _bytePos = 0;
        _bitBuffer = 0;
        _bitCount = 0;
    }

    public uint ReadBits(int bitWidth)
    {
        if (bitWidth <= 0 || bitWidth > 32) throw new ArgumentOutOfRangeException(nameof(bitWidth));
        while (_bitCount < bitWidth)
        {
            if (_bytePos >= _data.Length) throw new EndOfStreamException("NorixiumBitReader reached end of buffer.");
            _bitBuffer |= ((ulong)_data[_bytePos++]) << _bitCount;
            _bitCount += 8;
        }
        uint mask = bitWidth == 32 ? 0xFFFFFFFFu : ((1u << bitWidth) - 1u);
        uint result = (uint)(_bitBuffer & mask);
        _bitBuffer >>= bitWidth;
        _bitCount -= bitWidth;
        return result;
    }
}
