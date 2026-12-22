namespace Norixium.Voxel;

/// <summary>
/// Harici PNG dosyasi gerektirmeyen, 16x16 piksel sanat RGBA doku katmani ureticisi.
/// INorixiumRhiDevice Texture2DArray katmanlarina dogrudan yuklenebilir.
/// </summary>
public static class VoxelTextureGenerator
{
    public const int TileSize = 16;

    public static byte[] GenerateLayerRgba(int layer)
    {
        byte[] buf = new byte[TileSize * TileSize * 4];
        for (int y = 0; y < TileSize; y++)
        {
            for (int x = 0; x < TileSize; x++)
            {
                int n = Hash(layer * 131 + x * 17 + y * 53) & 31;
                byte r = 200, g = 200, b = 200, a = 255;

                switch (layer)
                {
                    case 0:
                        r = Clamp(74 + n); g = Clamp(154 + n); b = Clamp(50 + n / 2);
                        break;
                    case 1:
                        int overhang = 11 + (Hash(x * 31) % 3);
                        if (y >= overhang) { r = Clamp(72 + n); g = Clamp(150 + n); b = Clamp(48 + n / 2); }
                        else { r = Clamp(120 + n); g = Clamp(84 + n / 2); b = Clamp(52 + n / 3); }
                        break;
                    case 2:
                        r = Clamp(120 + n); g = Clamp(84 + n / 2); b = Clamp(52 + n / 3);
                        break;
                    case 3:
                        r = g = b = Clamp(112 + n);
                        break;
                    case 4:
                        int bark = (x % 3 == 0) ? -14 : 8;
                        r = Clamp(96 + bark + n / 2); g = Clamp(68 + bark + n / 3); b = Clamp(42 + bark / 2 + n / 4);
                        break;
                    case 5:
                        int d = Math.Max(Math.Abs(x - 7), Math.Abs(y - 7));
                        if (d >= 7) { r = 90; g = 64; b = 38; }
                        else
                        {
                            int ring = (d % 2 == 0) ? 14 : -8;
                            r = Clamp(154 + ring + n / 3); g = Clamp(118 + ring + n / 4); b = Clamp(76 + ring / 2);
                        }
                        break;
                    case 6:
                        int ls = (n % 4 == 0) ? -22 : n;
                        r = Clamp(42 + ls / 2); g = Clamp(122 + ls); b = Clamp(38 + ls / 3);
                        break;
                    case 7:
                        r = Clamp(208 + n / 2); g = Clamp(192 + n / 2); b = Clamp(136 + n / 3);
                        break;
                    case 8:
                        bool seam = (y % 4 == 0) || (x == ((y / 4) % 2 == 0 ? 7 : 15));
                        int p = seam ? -34 : n / 2;
                        r = Clamp(170 + p); g = Clamp(130 + p); b = Clamp(80 + p / 2);
                        break;
                    case 9:
                        bool mortar = ((x % 5 == 0) && (y % 8 < 4)) || ((x % 5 == 2) && (y % 8 >= 4)) || (y % 4 == 0);
                        r = g = b = Clamp(mortar ? 66 : 114 + n);
                        break;
                    case 10:
                        r = g = b = Clamp(26 + n * 2);
                        break;
                    case 11:
                        int wave = ((x + y) % 5 == 0) ? 16 : 0;
                        r = Clamp(36 + wave / 2); g = Clamp(118 + wave + n / 3); b = Clamp(214 + n / 2); a = 175;
                        break;
                    case 12:
                        bool border = x == 0 || x == 15 || y == 0 || y == 15;
                        bool streak = (x == y + 3 && x is >= 4 and <= 7) || (x == y - 4 && x is >= 8 and <= 11);
                        if (border) { r = 205; g = 232; b = 245; a = 225; }
                        else if (streak) { r = 240; g = 250; b = 255; a = 155; }
                        else { r = 180; g = 220; b = 240; a = 55; }
                        break;
                    case 13:
                        r = Clamp(226 + n / 2); g = Clamp(232 + n / 2); b = Clamp(242 + n / 3);
                        break;
                    case 14:
                        bool bright = (n & 3) != 0;
                        r = Clamp(bright ? 245 : 196); g = Clamp(bright ? 208 + n : 148); b = Clamp(bright ? 94 + n : 52);
                        break;
                    case 15:
                        bool coal = ((x % 6 is 1 or 2) && (y % 6 is 2 or 3)) || ((x % 7 == 4) && (y % 5 == 1));
                        r = g = b = Clamp(coal ? 30 + (n & 7) : 112 + n);
                        break;
                    case 16:
                        bool iron = ((x % 5 is 1 or 2) && (y % 6 is 1 or 2)) || ((x % 7 == 5) && (y % 5 == 3));
                        if (iron) { r = Clamp(204 + n / 2); g = Clamp(174 + n / 2); b = Clamp(146 + n / 3); }
                        else { r = g = b = Clamp(112 + n); }
                        break;
                    default:
                        r = g = b = Clamp(128 + n);
                        break;
                }

                int idx = (y * TileSize + x) * 4;
                buf[idx + 0] = r;
                buf[idx + 1] = g;
                buf[idx + 2] = b;
                buf[idx + 3] = a;
            }
        }
        return buf;
    }

    private static int Hash(int x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return Math.Abs(x);
    }

    private static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);
}
