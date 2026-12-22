namespace Norixium.Voxel;

public enum VoxelBlockType : byte
{
    Air = 0,
    Grass = 1,
    Dirt = 2,
    Stone = 3,
    Wood = 4,
    Leaves = 5,
    Sand = 6,
    Planks = 7,
    Cobblestone = 8,
    Bedrock = 9,
    Water = 10,
    Glass = 11,
    Snow = 12,
    Glowstone = 13,
    CoalOre = 14,
    IronOre = 15
}

public enum VoxelBiome : byte
{
    Plains = 0,
    Forest = 1,
    Desert = 2,
    Mountains = 3,
    SnowPeaks = 4
}

public static class VoxelBlockRegistry
{
    public const int TextureLayerCount = 18;

    public static bool IsSolid(VoxelBlockType type) => type is not VoxelBlockType.Air and not VoxelBlockType.Water;
    public static bool IsTranslucent(VoxelBlockType type) => type is VoxelBlockType.Water or VoxelBlockType.Glass;
    public static bool IsOpaque(VoxelBlockType type) => type != VoxelBlockType.Air && !IsTranslucent(type);
    public static bool IsBreakable(VoxelBlockType type) => type is not VoxelBlockType.Air and not VoxelBlockType.Bedrock and not VoxelBlockType.Water;
    public static float GetEmission(VoxelBlockType type) => type == VoxelBlockType.Glowstone ? 1.25f : 0f;

    // faceIndex: 0=+X, 1=-X, 2=+Y(ust), 3=-Y(alt), 4=+Z, 5=-Z
    public static int GetTextureLayer(VoxelBlockType type, int faceIndex) => type switch
    {
        VoxelBlockType.Grass => faceIndex switch { 2 => 0, 3 => 2, _ => 1 },
        VoxelBlockType.Dirt => 2,
        VoxelBlockType.Stone => 3,
        VoxelBlockType.Wood => (faceIndex is 2 or 3) ? 5 : 4,
        VoxelBlockType.Leaves => 6,
        VoxelBlockType.Sand => 7,
        VoxelBlockType.Planks => 8,
        VoxelBlockType.Cobblestone => 9,
        VoxelBlockType.Bedrock => 10,
        VoxelBlockType.Water => 11,
        VoxelBlockType.Glass => 12,
        VoxelBlockType.Snow => faceIndex == 3 ? 2 : 13,
        VoxelBlockType.Glowstone => 14,
        VoxelBlockType.CoalOre => 15,
        VoxelBlockType.IronOre => 16,
        _ => 17
    };
}
