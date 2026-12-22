using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;

namespace Norixium.HybridAI.Bridge;

public sealed class NorixiumPythonSidecarOptions
{
    public string SidecarDirectory { get; init; } = Path.Combine(AppContext.BaseDirectory, "ai_sidecar");
    public string ScriptName { get; init; } = "worker_server.py";
    public string? PythonExecutableOverride { get; init; }
    public int Port { get; init; } = 7895;
    public string SharedSecret { get; init; } = "norixium_sidecar_local";
    public int StartupTimeoutSeconds { get; init; } = 30;
}

/// <summary>
/// C# Norixium motoru ile yerel Python AI Sidecar (PyTorch / CUDA / Hunyuan3D / Diffusers / LLM)
/// arasindaki non-blocking HTTP + surec yonetimi koprusu.
/// </summary>
public sealed class NorixiumPythonAiBridge : INorixiumAiBackend
{
    private readonly NorixiumPythonSidecarOptions _opts;
    private readonly INorixiumDiagnosticsHub? _diagnostics;
    private readonly HttpClient _http;
    private readonly object _procLock = new();
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private Process? _workerProcess;
    private StreamWriter? _logWriter;

    public string BackendName => "Norixium Python CUDA Sidecar";
    public string BaseUrl => $"http://127.0.0.1:{_opts.Port}";
    public bool IsRunning => _workerProcess is not null && !_workerProcess.HasExited;

    public NorixiumPythonAiBridge(NorixiumPythonSidecarOptions? options = null, INorixiumDiagnosticsHub? diagnostics = null)
    {
        _opts = options ?? new NorixiumPythonSidecarOptions();
        _diagnostics = diagnostics;
        _http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        if (!string.IsNullOrWhiteSpace(_opts.SharedSecret))
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _opts.SharedSecret);
    }

    public string? ResolvePythonExecutable()
    {
        if (!string.IsNullOrWhiteSpace(_opts.PythonExecutableOverride) && File.Exists(_opts.PythonExecutableOverride))
            return _opts.PythonExecutableOverride;

        string[] candidates =
        {
            Path.Combine(_opts.SidecarDirectory, ".venv", "Scripts", "python.exe"),
            Path.Combine(_opts.SidecarDirectory, ".venv", "bin", "python"),
            Path.Combine(AppContext.BaseDirectory, ".venv", "Scripts", "python.exe"),
            @"C:\AetherRig-Studio-PC\.venv\Scripts\python.exe"
        };
        foreach (string c in candidates)
        {
            if (File.Exists(c)) return c;
        }
        return null;
    }

    public async Task<bool> StartSidecarAsync(CancellationToken ct = default)
    {
        if (await CheckHealthAsync(ct).ConfigureAwait(false)) return true;

        await _startLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (await CheckHealthAsync(ct).ConfigureAwait(false)) return true;

            string? py = ResolvePythonExecutable();
            string script = Path.Combine(_opts.SidecarDirectory, _opts.ScriptName);
            if (py is null || !File.Exists(script))
            {
                _diagnostics?.Record(
                    NorixiumDiagnosticSeverity.Warning,
                    "PythonAiBridge",
                    "Python AI Sidecar bulunamadı",
                    $"Beklenen ortam bulunamadı: python={py ?? "yok"}, script={script}");
                return false;
            }

            lock (_procLock)
            {
                if (_workerProcess is null || _workerProcess.HasExited)
                {
                    string logDir = Path.Combine(_opts.SidecarDirectory, "logs");
                    Directory.CreateDirectory(logDir);
                    _logWriter?.Dispose();
                    _logWriter = new StreamWriter(Path.Combine(logDir, "sidecar.log"), append: true, Encoding.UTF8) { AutoFlush = true };

                    var psi = new ProcessStartInfo
                    {
                        FileName = py,
                        Arguments = $"\"{script}\" --port {_opts.Port}",
                        WorkingDirectory = _opts.SidecarDirectory,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    psi.Environment["NORIXIUM_SIDECAR_TOKEN"] = _opts.SharedSecret;
                    psi.Environment["PYTHONUNBUFFERED"] = "1";

                    var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                    proc.OutputDataReceived += (_, e) => { if (e.Data is not null) WriteLog("OUT", e.Data); };
                    proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) WriteLog("ERR", e.Data); };
                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    _workerProcess = proc;
                }
            }

            var deadline = DateTimeOffset.UtcNow.AddSeconds(Math.Max(5, _opts.StartupTimeoutSeconds));
            while (DateTimeOffset.UtcNow < deadline && !ct.IsCancellationRequested)
            {
                if (await CheckHealthAsync(ct).ConfigureAwait(false)) return true;
                lock (_procLock)
                {
                    if (_workerProcess is not null && _workerProcess.HasExited)
                    {
                        _diagnostics?.Record(
                            NorixiumDiagnosticSeverity.Error,
                            "PythonAiBridge",
                            "Python AI Sidecar başlatılırken kapandı",
                            $"Çıkış kodu: {_workerProcess.ExitCode}. Detaylar: ai_sidecar\\logs\\sidecar.log");
                        return false;
                    }
                }
                await Task.Delay(350, ct).ConfigureAwait(false);
            }
            return false;
        }
        finally
        {
            _startLock.Release();
        }
    }

    public async Task<bool> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var hCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            hCts.CancelAfter(TimeSpan.FromSeconds(2));
            using var res = await _http.GetAsync($"{BaseUrl}/health", hCts.Token).ConfigureAwait(false);
            return res.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<NorixiumAiTaskResult> ExecuteAsync(
        NorixiumAiTaskRequest request,
        Action<int, string>? onProgress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        onProgress?.Invoke(5, "Python AI Sidecar bağlantısı doğrulanıyor...");

        bool ready = await CheckHealthAsync(ct).ConfigureAwait(false)
                  || await StartSidecarAsync(ct).ConfigureAwait(false);

        if (!ready)
        {
            return new NorixiumAiTaskResult(
                false,
                request.TaskType,
                "Python AI Sidecar çalışmıyor (ai_sidecar\\KUR-NORI-1.2.3-TAM.ps1 ile kurup başlatabilirsiniz).");
        }

        string bodyJson = JsonSerializer.Serialize(new
        {
            task_type = request.TaskType,
            prompt = request.Prompt ?? string.Empty,
            input_file = request.InputFilePath ?? string.Empty,
            parameters = request.Parameters ?? new Dictionary<string, string>()
        });

        using var startContent = new StringContent(bodyJson, Encoding.UTF8, "application/json");
        using var startRes = await _http.PostAsync($"{BaseUrl}/v1/jobs/start", startContent, ct).ConfigureAwait(false);
        string startRaw = await startRes.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!startRes.IsSuccessStatusCode)
            return new NorixiumAiTaskResult(false, request.TaskType, $"Sidecar başlangıç hatası ({(int)startRes.StatusCode}): {startRaw}");

        using var startDoc = JsonDocument.Parse(startRaw);
        string jobId = startDoc.RootElement.TryGetProperty("job_id", out var jp) ? (jp.GetString() ?? "") : "";
        if (string.IsNullOrWhiteSpace(jobId))
            return new NorixiumAiTaskResult(false, request.TaskType, "Sidecar geçerli bir job_id döndürmedi.");

        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(500, ct).ConfigureAwait(false);
            using var stRes = await _http.GetAsync($"{BaseUrl}/v1/jobs/{Uri.EscapeDataString(jobId)}", ct).ConfigureAwait(false);
            string stRaw = await stRes.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!stRes.IsSuccessStatusCode)
                return new NorixiumAiTaskResult(false, request.TaskType, $"Sidecar durum hatası: {stRaw}");

            using var doc = JsonDocument.Parse(stRaw);
            var root = doc.RootElement;
            string status = root.TryGetProperty("status", out var sp) ? (sp.GetString() ?? "running") : "running";
            int pct = root.TryGetProperty("progress", out var pp) ? pp.GetInt32() : 10;
            string stage = root.TryGetProperty("stage", out var stg) ? (stg.GetString() ?? "Çalışıyor...") : "Çalışıyor...";
            onProgress?.Invoke(pct, stage);

            if (status == "done")
            {
                string? outPath = root.TryGetProperty("output_file", out var op) ? op.GetString() : null;
                string? payload = root.TryGetProperty("result", out var rp) ? rp.GetRawText() : null;
                return new NorixiumAiTaskResult(true, request.TaskType, "Tamamlandı.", outPath, payload);
            }
            if (status == "error" || status == "cancelled")
            {
                string err = root.TryGetProperty("error", out var ep) ? (ep.GetString() ?? status) : status;
                return new NorixiumAiTaskResult(false, request.TaskType, err);
            }
        }

        // Iptal edildiyse sidecar'a bildir
        try { await _http.PostAsync($"{BaseUrl}/v1/jobs/{Uri.EscapeDataString(jobId)}/cancel", null, CancellationToken.None).ConfigureAwait(false); } catch { }
        ct.ThrowIfCancellationRequested();
        return new NorixiumAiTaskResult(false, request.TaskType, "İptal edildi.");
    }

    public void StopSidecar()
    {
        lock (_procLock)
        {
            if (_workerProcess is not null)
            {
                try
                {
                    if (!_workerProcess.HasExited) _workerProcess.Kill(entireProcessTree: true);
                }
                catch { }
                finally
                {
                    _workerProcess.Dispose();
                    _workerProcess = null;
                }
            }
            _logWriter?.Dispose();
            _logWriter = null;
        }
    }

    private void WriteLog(string stream, string line)
    {
        lock (_procLock)
        {
            try { _logWriter?.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{stream}] {line}"); } catch { }
        }
    }

    public void Dispose()
    {
        StopSidecar();
        _http.Dispose();
    }
}
