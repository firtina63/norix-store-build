using System.Reflection;
using System.Runtime.InteropServices;

namespace Norixium.NativeBridge;

[StructLayout(LayoutKind.Sequential)]
public struct NativeDdaHit
{
    public int Hit;
    public int BlockX;
    public int BlockY;
    public int BlockZ;
    public int NormalX;
    public int NormalY;
    public int NormalZ;
    public float Distance;
}

/// <summary>
/// C++20 native hizlandirici (norixium_native_core.dll / .so / .dylib) icin sifir-NuGet P/Invoke koprusu.
/// Native kutuphane sistemde derlenmemisse hata firlatmadan otomatik olarak saf C# yedek yoluna gecer.
/// </summary>
public static class NorixiumNativeBridge
{
    public const int ExpectedAbiVersion = 121;
    private const string LibraryName = "norixium_native_core";

    private static readonly object InitLock = new();
    private static bool _initialized;
    private static bool _nativeLoaded;
    private static nint _libHandle;
    private static int _abiVersion;
    private static string _backendName = "C# Managed Fallback";

    public static bool IsNativeAvailable
    {
        get
        {
            EnsureInitialized();
            return _nativeLoaded;
        }
    }

    public static nint LoadedLibraryHandle { get { EnsureInitialized(); return _libHandle; } }

    public static int NativeAbiVersion
    {
        get
        {
            EnsureInitialized();
            return _abiVersion;
        }
    }

    public static string BackendName
    {
        get
        {
            EnsureInitialized();
            return _backendName;
        }
    }

    public static bool EnsureInitialized(string? explicitLibraryPath = null)
    {
        lock (InitLock)
        {
            if (_initialized && string.IsNullOrWhiteSpace(explicitLibraryPath))
                return _nativeLoaded;

            _initialized = true;
            _nativeLoaded = false;
            _abiVersion = 0;
            _backendName = "C# Managed Fallback";

            string fileName = OperatingSystem.IsWindows()
                ? $"{LibraryName}.dll"
                : (OperatingSystem.IsMacOS() ? $"lib{LibraryName}.dylib" : $"lib{LibraryName}.so");

            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(explicitLibraryPath))
                candidates.Add(explicitLibraryPath);

            string baseDir = AppContext.BaseDirectory;
            candidates.Add(Path.Combine(baseDir, fileName));
            candidates.Add(Path.Combine(baseDir, "native", fileName));
            candidates.Add(Path.Combine(baseDir, "runtimes", fileName));

            // Gelistirme ortaminda native/build/Release altindaki kutuphaneyi otomatik bul
            string? probe = baseDir;
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(probe); depth++)
            {
                candidates.Add(Path.Combine(probe, "native", "build", "Release", fileName));
                candidates.Add(Path.Combine(probe, "native", "build", fileName));
                probe = Directory.GetParent(probe)?.FullName;
            }

            foreach (string path in candidates)
            {
                if (File.Exists(path) && NativeLibrary.TryLoad(path, out nint handle))
                {
                    if (VerifyLoadedLibrary(handle)) return true;
                    NativeLibrary.Free(handle);
                }
            }

            if (NativeLibrary.TryLoad(LibraryName, Assembly.GetExecutingAssembly(), null, out nint defaultHandle))
            {
                if (VerifyLoadedLibrary(defaultHandle)) return true;
                NativeLibrary.Free(defaultHandle);
            }

            return false;
        }
    }

    private static bool VerifyLoadedLibrary(nint handle)
    {
        try
        {
            _libHandle = handle;
            int abi = nrx_get_abi_version();
            if (abi != ExpectedAbiVersion)
                return false;

            _abiVersion = abi;
            _nativeLoaded = true;
            _backendName = $"C++20 Native Core (ABI v{abi})";
            return true;
        }
        catch
        {
            _libHandle = 0;
            _nativeLoaded = false;
            return false;
        }
    }

    public static bool TrySampleSurfaceHeight(long seed, int wx, int wz, out int height)
    {
        if (!IsNativeAvailable)
        {
            height = 0;
            return false;
        }
        height = nrx_sample_surface_height((ulong)seed, wx, wz);
        return true;
    }

    public static bool TryGenerateChunk(long seed, int chunkX, int chunkZ, Span<byte> outBlocks)
    {
        if (!IsNativeAvailable || outBlocks.Length < 16 * 128 * 16)
            return false;

        unsafe
        {
            fixed (byte* ptr = outBlocks)
            {
                return nrx_generate_chunk((ulong)seed, chunkX, chunkZ, ptr, outBlocks.Length) != 0;
            }
        }
    }

    public static bool TryPerlin2D(long seed, float x, float y, out float value)
    {
        if (!IsNativeAvailable)
        {
            value = 0f;
            return false;
        }
        value = nrx_perlin_2d((ulong)seed, x, y);
        return true;
    }

    public static bool TryFbm2D(long seed, float x, float y, int octaves, out float value)
    {
        if (!IsNativeAvailable)
        {
            value = 0f;
            return false;
        }
        value = nrx_fbm_2d((ulong)seed, x, y, octaves);
        return true;
    }

    public static bool TryRaycastChunk(
        ReadOnlySpan<byte> chunkBlocks,
        int chunkX, int chunkZ,
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        float maxDist,
        out NativeDdaHit hit)
    {
        hit = default;
        if (!IsNativeAvailable || chunkBlocks.Length < 16 * 128 * 16)
            return false;

        unsafe
        {
            fixed (byte* ptr = chunkBlocks)
            {
                return nrx_raycast_single_chunk(ptr, chunkX, chunkZ, ox, oy, oz, dx, dy, dz, maxDist, out hit) != 0;
            }
        }
    }

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int nrx_get_abi_version();

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern float nrx_perlin_2d(ulong seed, float x, float y);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern float nrx_fbm_2d(ulong seed, float x, float y, int octaves);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern int nrx_sample_surface_height(ulong seed, int wx, int wz);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe int nrx_generate_chunk(ulong seed, int chunkX, int chunkZ, byte* outBlocks, int outLen);

    [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
    private static extern unsafe int nrx_raycast_single_chunk(
        byte* blocks, int chunkX, int chunkZ,
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        float maxDist, out NativeDdaHit hit);
}
