using System.Numerics;
using Norixium.Abstractions.Handles;

namespace Norixium.Abstractions.Systems;

public enum NorixiumUpdatePhase : byte
{
    PreSimulation = 0,
    FixedSimulation = 1,
    Physics = 2,
    Update = 3,
    LateUpdate = 4,
    ExtractRender = 5
}

public readonly record struct AssetHandle<T>(GenerationalHandle Handle)
{
    public bool IsValid => Handle.IsValid;
    public static readonly AssetHandle<T> Invalid = new(GenerationalHandle.Invalid);
}

public interface IAssetLoader<TAsset>
{
    TAsset Load(string virtualPath, ReadOnlySpan<byte> rawBytes);
    void Unload(TAsset asset);
}

public interface IVirtualFileSystem : IDisposable
{
    void MountDirectory(string directoryPath, int priority = 0, bool watchForChanges = false);
    void MountArchive(string archivePath, int priority = 10);
    bool Exists(string virtualPath);
    byte[]? ReadBytes(string virtualPath);
    string? ReadText(string virtualPath);
    event Action<string>? FileChanged;
}

public interface INorixiumInputState
{
    bool PointerLocked { get; }
    float MouseDeltaX { get; }
    float MouseDeltaY { get; }
    int MouseWheelDelta { get; }
    bool IsKeyDown(int virtualKey);
    bool IsKeyPressed(int virtualKey);
    bool IsKeyReleased(int virtualKey);
    bool IsActionDown(string actionName);
    bool IsActionPressed(string actionName);
    void SetPointerLock(bool locked);
}

public interface INorixiumProfiler
{
    IDisposable BeginScope(string name);
    void RecordSample(string name, double milliseconds);
    string ExportChromeTraceJson();
}

public readonly record struct PhysicsBodyHandle(GenerationalHandle Handle)
{
    public bool IsValid => Handle.IsValid;
    public static readonly PhysicsBodyHandle Invalid = new(GenerationalHandle.Invalid);
}

public readonly record struct RaycastHit(bool Hit, Vector3 Point, Vector3 Normal, float Distance, PhysicsBodyHandle Body, int UserTag);

public interface IVoxelColliderSource
{
    bool IsSolidAt(int x, int y, int z);
}

public sealed class NorixiumPackageSpec
{
    public string AppId { get; init; } = "norixium.module.unnamed";
    public string DisplayName { get; init; } = "Norixium Module";
    public string Version { get; init; } = "1.0.0";
    public string Category { get; init; } = "Application";
    public string Description { get; init; } = string.Empty;
    public string ExecutableRelativePath { get; init; } = string.Empty;
    public string IconRelativePath { get; init; } = string.Empty;
    public string LaunchArguments { get; init; } = string.Empty;
    public string StoreSlotId { get; init; } = "default";
    public bool SupportsDesktopShortcut { get; init; } = true;
    public bool SupportsPortableUsb { get; init; } = true;
    public bool RequiresGpuContext { get; init; } = true;
}

public interface INorixiumModule : IDisposable
{
    NorixiumPackageSpec Manifest { get; }
    void OnRegisterServices(IServiceProvider services);
    void OnBoot();
    void OnFixedTick(double fixedDeltaSeconds);
    void OnUpdate(double deltaSeconds);
    void OnRender(double deltaSeconds, double interpolationAlpha);
    void OnViewportResized(int width, int height);
    void OnShutdown();
}
