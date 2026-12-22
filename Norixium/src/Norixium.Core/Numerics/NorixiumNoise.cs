namespace Norixium.Core.Numerics;

public sealed class NorixiumRandom
{
    private ulong _s0, _s1;
    public NorixiumRandom(long seed) { ulong z = unchecked((ulong)seed); _s0 = SplitMix64(ref z); _s1 = SplitMix64(ref z); }
    public ulong NextUInt64() { ulong s0 = _s0, s1 = _s1; ulong r = RotL(s0 + s1, 17) + s0; s1 ^= s0; _s0 = RotL(s0, 49) ^ s1 ^ (s1 << 21); _s1 = RotL(s1, 28); return r; }
    public int NextInt(int maxExclusive) => (int)(NextUInt64() % (ulong)Math.Max(1, maxExclusive));
    public float NextFloat() => (NextUInt64() >> 40) * (1.0f / (1 << 24));
    private static ulong SplitMix64(ref ulong x) { ulong z = (x += 0x9E3779B97F4A7C15UL); z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
    private static ulong RotL(ulong x, int k) => (x << k) | (x >> (64 - k));
}

public sealed class NorixiumNoise
{
    private readonly byte[] _perm = new byte[512];
    private readonly long _seed;

    public NorixiumNoise(long seed)
    {
        _seed = seed;
        var rng = new NorixiumRandom(seed);
        byte[] p = new byte[256];
        for (int i = 0; i < 256; i++) p[i] = (byte)i;
        for (int i = 255; i > 0; i--) { int j = rng.NextInt(i + 1); (p[i], p[j]) = (p[j], p[i]); }
        for (int i = 0; i < 512; i++) _perm[i] = p[i & 255];
    }

    public float Perlin2D(float x, float y)
    {
        int X = Floor(x) & 255, Y = Floor(y) & 255;
        float xf = x - Floor(x), yf = y - Floor(y);
        float u = Fade(xf), v = Fade(yf);
        int aa = _perm[_perm[X] + Y], ab = _perm[_perm[X] + Y + 1];
        int ba = _perm[_perm[X + 1] + Y], bb = _perm[_perm[X + 1] + Y + 1];
        return Lerp(Lerp(Grad2(aa, xf, yf), Grad2(ba, xf - 1f, yf), u),
                    Lerp(Grad2(ab, xf, yf - 1f), Grad2(bb, xf - 1f, yf - 1f), u), v);
    }

    public float Perlin3D(float x, float y, float z)
    {
        int X = Floor(x) & 255, Y = Floor(y) & 255, Z = Floor(z) & 255;
        float xf = x - Floor(x), yf = y - Floor(y), zf = z - Floor(z);
        float u = Fade(xf), v = Fade(yf), w = Fade(zf);
        int a = _perm[X] + Y, aa = _perm[a] + Z, ab = _perm[a + 1] + Z;
        int b = _perm[X + 1] + Y, ba = _perm[b] + Z, bb = _perm[b + 1] + Z;
        float y1 = Lerp(Lerp(Grad3(_perm[aa], xf, yf, zf), Grad3(_perm[ba], xf - 1f, yf, zf), u),
                        Lerp(Grad3(_perm[ab], xf, yf - 1f, zf), Grad3(_perm[bb], xf - 1f, yf - 1f, zf), u), v);
        float y2 = Lerp(Lerp(Grad3(_perm[aa + 1], xf, yf, zf - 1f), Grad3(_perm[ba + 1], xf - 1f, yf, zf - 1f), u),
                        Lerp(Grad3(_perm[ab + 1], xf, yf - 1f, zf - 1f), Grad3(_perm[bb + 1], xf - 1f, yf - 1f, zf - 1f), u), v);
        return Lerp(y1, y2, w);
    }

    public float Fbm2D(float x, float y, int octaves = 4, float lacunarity = 2f, float gain = 0.5f)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int i = 0; i < octaves; i++) { sum += Perlin2D(x * freq, y * freq) * amp; norm += amp; freq *= lacunarity; amp *= gain; }
        return norm > 0f ? sum / norm : 0f;
    }

    public float Fbm3D(float x, float y, float z, int octaves = 3, float lacunarity = 2f, float gain = 0.5f)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int i = 0; i < octaves; i++) { sum += Perlin3D(x * freq, y * freq, z * freq) * amp; norm += amp; freq *= lacunarity; amp *= gain; }
        return norm > 0f ? sum / norm : 0f;
    }

    public float Ridged2D(float x, float y, int octaves = 4, float lacunarity = 2f, float gain = 0.5f)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int i = 0; i < octaves; i++) { float n = 1f - MathF.Abs(Perlin2D(x * freq, y * freq)); sum += n * n * amp; norm += amp; freq *= lacunarity; amp *= gain; }
        return norm > 0f ? sum / norm : 0f;
    }

    public (float Distance, ulong CellId) Voronoi2D(float x, float y)
    {
        int cx = Floor(x), cy = Floor(y);
        float minDistSq = float.MaxValue;
        ulong bestId = 0;
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = cx + dx, ny = cy + dy;
                ulong h = Hash2D(nx, ny);
                float px = nx + ((h & 0xFFFF) / 65535f);
                float py = ny + (((h >> 16) & 0xFFFF) / 65535f);
                float ddx = px - x, ddy = py - y;
                float d2 = ddx * ddx + ddy * ddy;
                if (d2 < minDistSq) { minDistSq = d2; bestId = h; }
            }
        return (MathF.Sqrt(minDistSq), bestId);
    }

    private ulong Hash2D(int x, int y)
    {
        ulong h = unchecked((ulong)_seed) ^ ((ulong)(uint)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)y * 0xBF58476D1CE4E5B9UL);
        h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
        h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
        return h ^ (h >> 31);
    }

    private static int Floor(float x) => x >= 0 ? (int)x : (int)x - 1;
    private static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    private static float Lerp(float a, float b, float t) => a + t * (b - a);
    private static float Grad2(int h, float x, float y) => (h & 7) switch { 0 => x + y, 1 => -x + y, 2 => x - y, 3 => -x - y, 4 => x, 5 => -x, 6 => y, _ => -y };
    private static float Grad3(int h, float x, float y, float z) { int k = h & 15; float u = k < 8 ? x : y; float v = k < 4 ? y : (k == 12 || k == 14 ? x : z); return ((k & 1) == 0 ? u : -u) + ((k & 2) == 0 ? v : -v); }
}
