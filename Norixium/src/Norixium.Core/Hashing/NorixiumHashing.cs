using System.Buffers.Binary;
using System.Text;

namespace Norixium.Core.Hashing;

public static class XxHash64
{
    private const ulong P1 = 11400714785074694791UL;
    private const ulong P2 = 14029467366897019727UL;
    private const ulong P3 = 1609587929392839161UL;
    private const ulong P4 = 9650029242287828579UL;
    private const ulong P5 = 2870177450012600261UL;

    public static ulong Compute(string text, ulong seed = 0) => Compute(Encoding.UTF8.GetBytes(text), seed);

    public static ulong Compute(ReadOnlySpan<byte> data, ulong seed = 0)
    {
        int len = data.Length, idx = 0;
        ulong h64;
        if (len >= 32)
        {
            ulong v1 = seed + P1 + P2, v2 = seed + P2, v3 = seed, v4 = seed - P1;
            int limit = len - 32;
            while (idx <= limit)
            {
                v1 = Round(v1, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(idx, 8))); idx += 8;
                v2 = Round(v2, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(idx, 8))); idx += 8;
                v3 = Round(v3, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(idx, 8))); idx += 8;
                v4 = Round(v4, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(idx, 8))); idx += 8;
            }
            h64 = RotL(v1, 1) + RotL(v2, 7) + RotL(v3, 12) + RotL(v4, 18);
            h64 = MergeRound(h64, v1);
            h64 = MergeRound(h64, v2);
            h64 = MergeRound(h64, v3);
            h64 = MergeRound(h64, v4);
        }
        else h64 = seed + P5;

        h64 += (ulong)len;
        while (idx + 8 <= len) { h64 ^= Round(0, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(idx, 8))); h64 = RotL(h64, 27) * P1 + P4; idx += 8; }
        if (idx + 4 <= len) { h64 ^= BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(idx, 4)) * P1; h64 = RotL(h64, 23) * P2 + P3; idx += 4; }
        while (idx < len) { h64 ^= data[idx] * P5; h64 = RotL(h64, 11) * P1; idx++; }

        h64 ^= h64 >> 33; h64 *= P2; h64 ^= h64 >> 29; h64 *= P3; h64 ^= h64 >> 32;
        return h64;
    }

    private static ulong Round(ulong acc, ulong input) => RotL(acc + input * P2, 31) * P1;
    private static ulong MergeRound(ulong acc, ulong val) => (acc ^ Round(0, val)) * P1 + P4;
    private static ulong RotL(ulong x, int r) => (x << r) | (x >> (64 - r));
}

public static class Crc32
{
    private static readonly uint[] Table = Build();

    public static uint Compute(ReadOnlySpan<byte> data, uint initial = 0xFFFFFFFFu)
    {
        uint crc = initial;
        for (int i = 0; i < data.Length; i++)
            crc = (crc >> 8) ^ Table[(crc ^ data[i]) & 0xFF];
        return ~crc;
    }

    private static uint[] Build()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            t[i] = c;
        }
        return t;
    }
}
