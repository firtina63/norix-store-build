using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Jobs;
using Norixium.Abstractions.Systems;
using Norixium.Core.Assets;
using Norixium.Core.Console;
using Norixium.Core.Ecs;
using Norixium.Core.Jobs;
using Norixium.Core.Memory;
using Norixium.Core.Profiling;
using Norixium.Core.Storage;

namespace Norixium.Core.Kernel;

public enum LogLevel : byte { Trace, Debug, Info, Warn, Error, Fatal }
public readonly record struct LogEntry(DateTime Timestamp, LogLevel Level, string Subsystem, string Message);

public sealed class NorixiumLogger : IDisposable
{
    private readonly string _path;
    private readonly ConcurrentQueue<LogEntry> _ring = new();
    private readonly ConcurrentQueue<string> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _flusher;

    public LogLevel MinimumLevel { get; set; } = LogLevel.Info;
    public event Action<LogEntry>? EntryLogged;

    public NorixiumLogger(string dir)
    {
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, $"norixium_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        _flusher = Task.Run(FlushLoopAsync);
    }

    public void Info(string sub, string msg) => Write(LogLevel.Info, sub, msg);
    public void Warn(string sub, string msg) => Write(LogLevel.Warn, sub, msg);
    public void Error(string sub, string msg, Exception? ex = null)
        => Write(LogLevel.Error, sub, ex is null ? msg : $"{msg} | {ex.GetType().Name}: {ex.Message}");

    public void Write(LogLevel level, string sub, string msg)
    {
        if (level < MinimumLevel) return;
        var e = new LogEntry(DateTime.Now, level, sub, msg);
        _ring.Enqueue(e);
        while (_ring.Count > 1000 && _ring.TryDequeue(out _)) { }
        _pending.Enqueue($"[{e.Timestamp:HH:mm:ss.fff}] [{e.Level,-5}] [{e.Subsystem}] {e.Message}");
        EntryLogged?.Invoke(e);
    }

    public IReadOnlyList<LogEntry> GetRecent() => _ring.ToArray();

    private async Task FlushLoopAsync()
    {
        var sb = new StringBuilder(2048);
        while (!_cts.IsCancellationRequested || !_pending.IsEmpty)
        {
            sb.Clear();
            while (_pending.TryDequeue(out var line)) sb.AppendLine(line);
            if (sb.Length > 0) { try { await File.AppendAllTextAsync(_path, sb.ToString(), Encoding.UTF8); } catch { } }
            if (!_cts.IsCancellationRequested) { try { await Task.Delay(200, _cts.Token); } catch { break; } }
        }
    }

    public void Dispose() { _cts.Cancel(); try { _flusher.Wait(500); } catch { } _cts.Dispose(); }
}

public sealed class NorixiumClock
{
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private readonly double[] _history = new double[240];
    private int _cursor, _count, _fpsFrames;
    private double _last, _accum, _fpsWin;

    public double FixedStepSeconds { get; set; } = 1.0 / 60.0;
    public double MaxFrameDelta { get; set; } = 0.1;
    public double TimeScale { get; set; } = 1.0;

    public double DeltaTime { get; private set; }
    public double TotalSeconds { get; private set; }
    public double Alpha { get; private set; }
    public double Fps { get; private set; }
    public double AvgFrameMs { get; private set; }
    public double P95FrameMs { get; private set; }
    public double P99FrameMs { get; private set; }
    public long FrameCount { get; private set; }
    public long TickCount { get; private set; }

    public void SetTickRate(double tps) => FixedStepSeconds = 1.0 / Math.Clamp(tps, 1.0, 240.0);

    public int StepFrame(Action<double>? onFixed = null)
    {
        double now = _sw.Elapsed.TotalSeconds;
        double raw = now - _last;
        _last = now;

        DeltaTime = Math.Clamp(raw, 0.00001, MaxFrameDelta) * Math.Max(0.0, TimeScale);
        TotalSeconds = now;
        FrameCount++;

        _history[_cursor] = raw * 1000.0;
        _cursor = (_cursor + 1) % _history.Length;
        if (_count < _history.Length) _count++;

        _fpsWin += raw;
        _fpsFrames++;
        if (_fpsWin >= 0.5)
        {
            Fps = _fpsFrames / _fpsWin;
            var sorted = new double[_count];
            Array.Copy(_history, sorted, _count);
            Array.Sort(sorted);
            double sum = 0; for (int i = 0; i < sorted.Length; i++) sum += sorted[i];
            AvgFrameMs = sorted.Length > 0 ? sum / sorted.Length : 0;
            P95FrameMs = sorted.Length > 0 ? sorted[(int)(sorted.Length * 0.95)] : 0;
            P99FrameMs = sorted.Length > 0 ? sorted[(int)(sorted.Length * 0.99)] : 0;
            _fpsWin = 0; _fpsFrames = 0;
        }

        _accum += DeltaTime;
        int ticks = 0;
        while (_accum >= FixedStepSeconds && ticks < 6)
        {
            _accum -= FixedStepSeconds;
            TickCount++;
            ticks++;
            onFixed?.Invoke(FixedStepSeconds);
        }
        Alpha = Math.Clamp(_accum / FixedStepSeconds, 0.0, 1.0);
        return ticks;
    }
}

public sealed class NorixiumEventBus
{
    private readonly ConcurrentDictionary<Type, List<Delegate>> _subs = new();
    private readonly ConcurrentDictionary<(Type, Type), Delegate> _rpcs = new();
    private readonly object _lock = new();

    public IDisposable Subscribe<T>(Action<T> handler)
    {
        lock (_lock)
        {
            if (!_subs.TryGetValue(typeof(T), out var l)) { l = new List<Delegate>(); _subs[typeof(T)] = l; }
            l.Add(handler);
        }
        return new Token(() => Unsubscribe(handler));
    }

    public void Unsubscribe<T>(Action<T> handler) { lock (_lock) { if (_subs.TryGetValue(typeof(T), out var l)) l.Remove(handler); } }

    public void Publish<T>(T evt)
    {
        Delegate[] snap;
        lock (_lock) { if (!_subs.TryGetValue(typeof(T), out var l) || l.Count == 0) return; snap = l.ToArray(); }
        for (int i = 0; i < snap.Length; i++) ((Action<T>)snap[i])(evt);
    }

    public void RegisterRpc<TReq, TRes>(Func<TReq, Task<TRes>> fn) => _rpcs[(typeof(TReq), typeof(TRes))] = fn;

    public Task<TRes> RequestAsync<TReq, TRes>(TReq req)
        => _rpcs.TryGetValue((typeof(TReq), typeof(TRes)), out var d)
            ? ((Func<TReq, Task<TRes>>)d)(req)
            : throw new InvalidOperationException($"No RPC for {typeof(TReq).Name} -> {typeof(TRes).Name}.");

    private sealed class Token(Action dispose) : IDisposable { private int _d; public void Dispose() { if (Interlocked.Exchange(ref _d, 1) == 0) dispose(); } }
}

public sealed class NorixiumServiceContainer : IServiceProvider
{
    private readonly ConcurrentDictionary<Type, object> _map = new();
    public void Register<T>(T service) where T : notnull => _map[typeof(T)] = service;
    public object? GetService(Type t) => _map.TryGetValue(t, out var o) ? o : null;
    public T Resolve<T>() where T : notnull => _map.TryGetValue(typeof(T), out var o) ? (T)o : throw new InvalidOperationException($"Missing service {typeof(T).Name}.");
}

public sealed class NorixiumAppHost(NorixiumKernel kernel)
{
    private readonly ConcurrentDictionary<string, NorixiumPackageSpec> _specs = new();
    private readonly List<INorixiumModule> _modules = new();

    public NorixiumPackageSpec Define(NorixiumPackageSpec spec)
    {
        _specs[spec.AppId] = spec;
        kernel.Logger.Info("AppHost", $"Defined '{spec.DisplayName}' ({spec.AppId} v{spec.Version}) -> Slot '{spec.StoreSlotId}'.");
        return spec;
    }

    public void MountModule(INorixiumModule module)
    {
        Define(module.Manifest);
        module.OnRegisterServices(kernel.Services);
        _modules.Add(module);
        module.OnBoot();
    }

    public void StepFixed(double dt) { for (int i = 0; i < _modules.Count; i++) _modules[i].OnFixedTick(dt); }
    public void StepUpdate(double dt) { for (int i = 0; i < _modules.Count; i++) _modules[i].OnUpdate(dt); }
    public void StepRender(double dt, double alpha) { for (int i = 0; i < _modules.Count; i++) _modules[i].OnRender(dt, alpha); }
    public void NotifyResize(int w, int h) { for (int i = 0; i < _modules.Count; i++) _modules[i].OnViewportResized(w, h); }

    public string ExportManifest(string appId, string? targetDir = null)
    {
        if (!_specs.TryGetValue(appId, out var spec)) throw new KeyNotFoundException(appId);
        string dir = targetDir ?? Path.Combine(kernel.PortableRoot, "Manifests");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"{spec.AppId}.nrxpkg.json");
        File.WriteAllText(path, JsonSerializer.Serialize(spec, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    public void ShutdownAll()
    {
        for (int i = _modules.Count - 1; i >= 0; i--) { _modules[i].OnShutdown(); _modules[i].Dispose(); }
        _modules.Clear();
    }
}

public sealed class NorixiumKernel : IDisposable
{
    public const string EngineVersion = "1.2.3-NoriOmniStudio";

    public string PortableRoot { get; }
    public NorixiumServiceContainer Services { get; }
    public NorixiumLogger Logger { get; }
    public NorixiumProfiler Profiler { get; }
    public NorixiumConsole Console { get; }
    public NorixiumClock Clock { get; }
    public NativeArena FrameArena { get; }
    public INorixiumJobScheduler Jobs { get; }
    public NorixiumEventBus EventBus { get; }
    public IVirtualFileSystem Vfs { get; }
    public NorixiumAssetManager Assets { get; }
    public NorixiumVault Vault { get; }
    public NorixiumRegionArchive Regions { get; }
    public NorixiumEcsWorld Ecs { get; }
    public NorixiumSystemScheduler Systems { get; }
    public NorixiumAppHost AppHost { get; }

    public NorixiumKernel(string? customRoot = null, nuint frameArenaBytes = 8 * 1024 * 1024)
    {
        PortableRoot = customRoot ?? Path.Combine(AppContext.BaseDirectory, "NorixiumRuntime");
        Directory.CreateDirectory(PortableRoot);

        Services = new NorixiumServiceContainer();
        Logger = new NorixiumLogger(Path.Combine(PortableRoot, "Logs"));
        Profiler = new NorixiumProfiler();
        Console = new NorixiumConsole();
        Clock = new NorixiumClock();
        FrameArena = new NativeArena(frameArenaBytes);
        Jobs = new NorixiumJobScheduler();
        EventBus = new NorixiumEventBus();
        Vfs = new NorixiumVfs();
        Assets = new NorixiumAssetManager(Vfs);
        Vault = new NorixiumVault(Path.Combine(PortableRoot, "Data"));
        Regions = new NorixiumRegionArchive(Path.Combine(PortableRoot, "Archives"));
        Ecs = new NorixiumEcsWorld();
        Systems = new NorixiumSystemScheduler(Profiler);
        AppHost = new NorixiumAppHost(this);

        Jobs.JobFaulted += ex => Logger.Error("JobScheduler", "Background job threw an unhandled exception", ex);

        Console.RegisterFloat("time.scale", 1.0f, 0.0f, 10.0f, "Simulation time multiplier").Changed += v => Clock.TimeScale = v;
        Console.RegisterInt("sim.tps", 60, 10, 240, "Fixed simulation ticks per second").Changed += v => Clock.SetTickRate(v);
        Console.RegisterCommand("sys.stats", "Prints live memory, FPS, and job stats.", _ =>
        {
            double mb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            return $"Norixium v{EngineVersion} | FPS={Clock.Fps:F1} (P99={Clock.P99FrameMs:F2}ms) | Managed={mb:F1}MB | Jobs={Jobs.PendingJobs} | Entities={Ecs.AliveCount}";
        });

        Services.Register(this);
        Services.Register(Logger);
        Services.Register<INorixiumProfiler>(Profiler);
        Services.Register(Profiler);
        Services.Register(Console);
        Services.Register(Clock);
        Services.Register(FrameArena);
        Services.Register(Jobs);
        Services.Register(EventBus);
        Services.Register(Vfs);
        Services.Register(Assets);
        Services.Register(Vault);
        Services.Register(Regions);
        Services.Register(Ecs);
        Services.Register(Systems);
        Services.Register(AppHost);

        Logger.Info("Kernel", $"Norixium v{EngineVersion} ready | Workers={Jobs.WorkerCount} | Arena={frameArenaBytes / 1024}KB");
    }

    public void TickFrame()
    {
        using var _ = Profiler.BeginScope("Norixium.Frame");
        FrameArena.Reset();
        Jobs.DrainMainThread(4.0);

        Clock.StepFrame(fixedDt =>
        {
            Systems.RunPhase(NorixiumUpdatePhase.PreSimulation, Ecs, fixedDt);
            Systems.RunPhase(NorixiumUpdatePhase.FixedSimulation, Ecs, fixedDt);
            Systems.RunPhase(NorixiumUpdatePhase.Physics, Ecs, fixedDt);
            AppHost.StepFixed(fixedDt);
        });

        Systems.RunPhase(NorixiumUpdatePhase.Update, Ecs, Clock.DeltaTime);
        AppHost.StepUpdate(Clock.DeltaTime);
        Systems.RunPhase(NorixiumUpdatePhase.LateUpdate, Ecs, Clock.DeltaTime);
        Systems.RunPhase(NorixiumUpdatePhase.ExtractRender, Ecs, Clock.DeltaTime);
        AppHost.StepRender(Clock.DeltaTime, Clock.Alpha);
    }

    public void Dispose()
    {
        AppHost.ShutdownAll();
        Regions.FlushAll();
        Assets.Dispose();
        Vfs.Dispose();
        Jobs.Dispose();
        FrameArena.Dispose();
        Logger.Dispose();
    }
}
