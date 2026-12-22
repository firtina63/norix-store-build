using Norixium.Abstractions.Hybrid;
using Norixium.Abstractions.Systems;
using Norixium.Core.Kernel;
using Norixium.HybridAI.Bridge;
using Norixium.HybridAI.Diagnostics;
using Norixium.HybridAI.Jobs;
using Norixium.HybridAI.Security;
using Norixium.HybridAI.Studio3D;
using Norixium.HybridAI.Web;

namespace Norixium.HybridAI;

public sealed class NorixiumHybridOptions
{
    public bool StartLocalHttpServer { get; init; } = true;
    public int HttpPort { get; init; } = 0; // 0 = otomatik bos port
    public bool RequireTokenForLocal { get; init; }
    public string? WebStudioDirectory { get; init; }
    public string? SolutionRootDirectory { get; init; }
    public int MaxConcurrentAsyncJobs { get; init; } = 4;
    public NorixiumPythonSidecarOptions? PythonSidecar { get; init; }
}

/// <summary>
/// Tek satirda `kernel.AppHost.MountModule(new NorixiumHybridModule(kernel))` ile Norixium v1.2.3'ye
/// SHA-256 Token, GPU Teshis, Non-Blocking AI Is Kuyrugu, Hot-Reload Web Sunucu, Python AI Koprusu
/// ve Tam Entegre 3D Studio Pipeline (Hunyuan3D-2mv/Pro/2.1 + PBR + Retopo + Auto-Rig) ekler.
/// </summary>
public sealed class NorixiumHybridModule : INorixiumModule
{
    private readonly NorixiumKernel _kernel;
    private readonly NorixiumHybridOptions _opts;

    public NorixiumPackageSpec Manifest { get; } = new()
    {
        AppId = "norixium.module.omni_apex_studio",
        DisplayName = "Norixium v1.2.3 OmniPlatform & ApexStudio Hybrid Core",
        Version = "1.2.3",
        Category = "CoreExtension",
        Description = "Full 3D AI Studio Pipeline (Hunyuan3D-2mv/Pro/2.1, 2K PBR, Retopo, Auto-Rig), non-blocking GPU job queue, hot-reload local web server, SHA-256 token auth and diagnostics hub.",
        RequiresGpuContext = false
    };

    public NorixiumTokenAuthority Tokens { get; }
    public NorixiumDiagnosticsHub Diagnostics { get; }
    public NorixiumAsyncJobQueue AsyncJobs { get; }
    public NorixiumPythonAiBridge PythonBridge { get; }
    public NorixiumStudioPipeline Studio3D { get; }
    public NorixiumLocalHttpServer WebServer { get; }

    public NorixiumHybridModule(NorixiumKernel kernel, NorixiumHybridOptions? options = null)
    {
        _kernel = kernel ?? throw new ArgumentNullException(nameof(kernel));
        _opts = options ?? new NorixiumHybridOptions();

        string hybridDataDir = Path.Combine(kernel.PortableRoot, "HybridAI");
        string studioDataDir = Path.Combine(kernel.PortableRoot, "Studio3D");
        Tokens = new NorixiumTokenAuthority(hybridDataDir);
        Diagnostics = new NorixiumDiagnosticsHub(hybridDataDir);
        AsyncJobs = new NorixiumAsyncJobQueue(_opts.MaxConcurrentAsyncJobs, Diagnostics);
        PythonBridge = new NorixiumPythonAiBridge(_opts.PythonSidecar, Diagnostics);
        Studio3D = new NorixiumStudioPipeline(studioDataDir, AsyncJobs, PythonBridge, Diagnostics, _opts.SolutionRootDirectory);
        WebServer = new NorixiumLocalHttpServer(
            Tokens,
            Diagnostics,
            AsyncJobs,
            PythonBridge,
            _opts.WebStudioDirectory,
            _opts.RequireTokenForLocal,
            Studio3D);
    }

    public void OnRegisterServices(IServiceProvider services)
    {
        _kernel.Services.Register<INorixiumTokenAuthority>(Tokens);
        _kernel.Services.Register(Tokens);
        _kernel.Services.Register<INorixiumDiagnosticsHub>(Diagnostics);
        _kernel.Services.Register(Diagnostics);
        _kernel.Services.Register<INorixiumAsyncJobQueue>(AsyncJobs);
        _kernel.Services.Register(AsyncJobs);
        _kernel.Services.Register<INorixiumAiBackend>(PythonBridge);
        _kernel.Services.Register(PythonBridge);
        _kernel.Services.Register(Studio3D);
        _kernel.Services.Register(WebServer);

        _kernel.Console.RegisterCommand("ai.gpu", "NVIDIA GPU/VRAM ve Python donanim durumunu gosterir.", _ =>
        {
            var hw = Diagnostics.ProbeHardware(_kernel.PortableRoot);
            return $"GPU={hw.GpuName} | VRAM={hw.VramFreeGb:F2}/{hw.VramTotalGb:F2}GB | Python={(hw.PythonFound ? hw.PythonPath : "Yok")}";
        });
        _kernel.Console.RegisterCommand("web.url", "Yerel hot-reload Web/REST sunucu adresini dondurur.", _ =>
            WebServer.IsListening ? WebServer.BaseUrl : "Kapali");
        _kernel.Console.RegisterCommand("jobs.list", "Aktif ve son asenkron AI/GPU gorevlerini listeler.", _ =>
            $"Active={AsyncJobs.ActiveJobCount} | TotalTracked={AsyncJobs.ListJobs(20).Count}");
        _kernel.Console.RegisterCommand("studio.models", "Norixium v1.2.3 Studio3D icinde uretilen 3D modelleri listeler.", _ =>
            $"StudioModels={Studio3D.ListModels().Count} | Outputs={Studio3D.OutputsDirectory}");
        _kernel.Console.RegisterCommand("diag.report", "Kisa teshis ozetini dondurur.", _ =>
            $"OpenErrors={Diagnostics.OpenErrorCount} | Entries={Diagnostics.List(null, 50).Count}");
    }

    public void OnBoot()
    {
        Tokens.EnsureMasterToken();
        if (_opts.StartLocalHttpServer)
        {
            int port = WebServer.Start(_opts.HttpPort);
            _kernel.Logger.Info("OmniStudio", $"Norixium v1.2.3 LocalHttpServer hazir -> http://127.0.0.1:{port}");
        }
    }

    public void OnFixedTick(double fixedDeltaSeconds) { }
    public void OnUpdate(double deltaSeconds) { }
    public void OnRender(double deltaSeconds, double interpolationAlpha) { }
    public void OnViewportResized(int width, int height) { }

    public void OnShutdown()
    {
        try { WebServer.Stop(); } catch { }
        try { PythonBridge.StopSidecar(); } catch { }
    }

    public void Dispose()
    {
        try { WebServer.Dispose(); } catch { }
        try { PythonBridge.Dispose(); } catch { }
        try { AsyncJobs.Dispose(); } catch { }
    }
}
