using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Norixium.Network;

public sealed class NorixiumPacketWriter
{
    private readonly MemoryStream _ms;
    public NorixiumPacketWriter(int capacity = 128) => _ms = new MemoryStream(capacity);

    public void WriteByte(byte v) => _ms.WriteByte(v);
    public void WriteBool(bool v) => _ms.WriteByte(v ? (byte)1 : (byte)0);

    public void WriteVarUInt(uint value)
    {
        while (value >= 0x80u) { _ms.WriteByte((byte)((value & 0x7Fu) | 0x80u)); value >>= 7; }
        _ms.WriteByte((byte)value);
    }

    public void WriteVarInt(int value) => WriteVarUInt((uint)((value << 1) ^ (value >> 31)));
    public void WriteUInt16(ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, v); _ms.Write(b); }
    public void WriteInt32(int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); _ms.Write(b); }
    public void WriteFloat(float v) => WriteInt32(BitConverter.SingleToInt32Bits(v));
    public void WriteVector3(Vector3 v) { WriteFloat(v.X); WriteFloat(v.Y); WriteFloat(v.Z); }

    public void WriteQuantizedVector3(Vector3 v, Vector3 min, Vector3 max)
    {
        WriteUInt16(Quantize(v.X, min.X, max.X));
        WriteUInt16(Quantize(v.Y, min.Y, max.Y));
        WriteUInt16(Quantize(v.Z, min.Z, max.Z));
    }

    public void WriteString(string s)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(s ?? string.Empty);
        WriteVarUInt((uint)bytes.Length);
        _ms.Write(bytes);
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) { WriteVarUInt((uint)bytes.Length); _ms.Write(bytes); }
    public byte[] ToArray() => _ms.ToArray();

    private static ushort Quantize(float val, float min, float max)
        => (ushort)MathF.Round(Math.Clamp((val - min) / MathF.Max(1e-6f, max - min), 0f, 1f) * 65535f);
}

public ref struct NorixiumPacketReader
{
    private readonly ReadOnlySpan<byte> _span;
    private int _off;
    public NorixiumPacketReader(ReadOnlySpan<byte> span) { _span = span; _off = 0; }
    public int Remaining => _span.Length - _off;

    public byte ReadByte() => _span[_off++];
    public bool ReadBool() => ReadByte() != 0;

    public uint ReadVarUInt()
    {
        uint res = 0; int shift = 0;
        while (shift < 35)
        {
            byte b = ReadByte();
            res |= (uint)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) return res;
            shift += 7;
        }
        throw new InvalidDataException("Malformed VarUInt.");
    }

    public int ReadVarInt() { uint zig = ReadVarUInt(); return (int)((zig >> 1) ^ (uint)-(int)(zig & 1)); }
    public ushort ReadUInt16() { ushort v = BinaryPrimitives.ReadUInt16LittleEndian(_span.Slice(_off, 2)); _off += 2; return v; }
    public int ReadInt32() { int v = BinaryPrimitives.ReadInt32LittleEndian(_span.Slice(_off, 4)); _off += 4; return v; }
    public float ReadFloat() => BitConverter.Int32BitsToSingle(ReadInt32());
    public Vector3 ReadVector3() => new(ReadFloat(), ReadFloat(), ReadFloat());

    public Vector3 ReadQuantizedVector3(Vector3 min, Vector3 max)
        => new(min.X + (ReadUInt16() / 65535f) * (max.X - min.X),
               min.Y + (ReadUInt16() / 65535f) * (max.Y - min.Y),
               min.Z + (ReadUInt16() / 65535f) * (max.Z - min.Z));

    public string ReadString() { int len = (int)ReadVarUInt(); string s = Encoding.UTF8.GetString(_span.Slice(_off, len)); _off += len; return s; }
    public byte[] ReadBytes() { int len = (int)ReadVarUInt(); byte[] arr = _span.Slice(_off, len).ToArray(); _off += len; return arr; }
}
