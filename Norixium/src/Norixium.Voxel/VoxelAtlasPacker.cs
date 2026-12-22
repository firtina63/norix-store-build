namespace Norixium.Voxel;

/// <summary>
/// VoxelTextureGenerator'in 18 katmanini 5x4 duz RGBA8 doku atlasina paketler ve
/// OpenGL CCW mesh indekslerini Godot 4 CW sarim sirasina donusturur.
/// </summary>
public static class VoxelAtlasPacker
{
    public const int GridCols = 5;
    public const int GridRows = 4;
    public const int TileSize = VoxelTextureGenerator.TileSize;
    public const int AtlasWidth = GridCols * TileSize;
    public const int AtlasHeight = GridRows * TileSize;

    /// <summary>
    /// Godot 4 Image.CreateFromData (ustten-alta satir sirasi) icin 5x4 RGBA8 atlas uretir.
    /// </summary>
    public static byte[] BuildTopDownRgbaAtlas()
    {
        byte[] atlas = new byte[AtlasWidth * AtlasHeight * 4];
        for (int layer = 0; layer < VoxelBlockRegistry.TextureLayerCount; layer++)
        {
            byte[] tile = VoxelTextureGenerator.GenerateLayerRgba(layer);
            int baseCol = (layer % GridCols) * TileSize;
            int baseRow = (layer / GridCols) * TileSize;

            for (int y = 0; y < TileSize; y++)
            {
                // VoxelTextureGenerator y=0 alt satirdir; top-down goruntu icin y eksenini cevir
                int srcY = TileSize - 1 - y;
                int dstOff = ((baseRow + y) * AtlasWidth + baseCol) * 4;
                int srcOff = (srcY * TileSize) * 4;
                Buffer.BlockCopy(tile, srcOff, atlas, dstOff, TileSize * 4);
            }
        }
        return atlas;
    }

    /// <summary>
    /// OpenGL birim UV (u, v; v=0 alt, v=1 ust) degerini 5x4 top-down atlas UV koordinatina haritalar.
    /// </summary>
    public static (float U, float V) RemapUvToTopDownAtlas(int layer, float u, float v)
    {
        const float inset = 0.015f;
        int clampedLayer = Math.Clamp(layer, 0, GridCols * GridRows - 1);
        int col = clampedLayer % GridCols;
        int row = clampedLayer / GridCols;

        float lu = inset + Math.Clamp(u, 0f, 1f) * (1f - 2f * inset);
        float lv = inset + (1f - Math.Clamp(v, 0f, 1f)) * (1f - 2f * inset);

        float atlasU = (col + lu) / GridCols;
        float atlasV = (row + lv) / GridRows;
        return (atlasU, atlasV);
    }

    /// <summary>
    /// OpenGL CCW ucgen indekslerini Godot 4 CW on-yuz sarim sirasina cevirir.
    /// </summary>
    public static int[] ConvertCcwIndicesToGodotCw(ReadOnlySpan<uint> ccwIndices)
    {
        int[] cw = new int[ccwIndices.Length];
        for (int i = 0; i + 2 < ccwIndices.Length; i += 3)
        {
            cw[i + 0] = (int)ccwIndices[i + 0];
            cw[i + 1] = (int)ccwIndices[i + 2];
            cw[i + 2] = (int)ccwIndices[i + 1];
        }
        return cw;
    }
}
