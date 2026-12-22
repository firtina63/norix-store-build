using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;
using Norixium.Core.Assets;
using Norixium.HybridAI.Studio3D;

namespace Norixium.HybridAI.Web;

public sealed record NorixiumHttpRequestContext(
    string Method,
    string Path,
    IReadOnlyDictionary<string, string> Query,
    string BodyText,
    NorixiumTokenRecord? AuthenticatedToken);

public sealed record NorixiumHttpResult(
    int StatusCode,
    string ContentType,
    byte[] Body)
{
    public static NorixiumHttpResult Json(object payload, int statusCode = 200)
        => new(statusCode, "application/json; charset=utf-8", JsonSerializer.SerializeToUtf8Bytes(payload, JsonOpts));

    public static NorixiumHttpResult Text(string text, int statusCode = 200, string contentType = "text/plain; charset=utf-8")
        => new(statusCode, contentType, Encoding.UTF8.GetBytes(text));

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };
}

/// <summary>
/// Sifir harici NuGet paketiyle .NET 8 HttpListener tabanli yerel REST API + Hot-Reload HTML/CSS/JS/WebGL sunucusu.
/// AetherCore'daki derlemesiz aninda arayuz guncelleme + canli API kontrol gucunu dogrudan Norixium'a kazandirir.
/// </summary>
public sealed class NorixiumLocalHttpServer : IDisposable
{
    private sealed record RouteDef(string Method, string Path, string RequiredScope, Func<NorixiumHttpRequestContext, Task<NorixiumHttpResult>> Handler);

    private readonly HttpListener _listener = new();
    private readonly INorixiumTokenAuthority _tokens;
    private readonly INorixiumDiagnosticsHub _diagnostics;
    private readonly INorixiumAsyncJobQueue _jobs;
    private readonly INorixiumAiBackend? _aiBackend;
    private readonly NorixiumStudioPipeline? _studio3D;
    private readonly string? _webRoot;
    private readonly ConcurrentDictionary<string, RouteDef> _customRoutes = new();
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    public int Port { get; private set; }
    public string BaseUrl => $"http://127.0.0.1:{Port}";
    public bool RequireTokenForLocal { get; set; }
    public bool IsListening => _listener.IsListening;
    public string AppDisplayName { get; set; } = "Norixium v1.2.3 OmniStudio";

    private static readonly Dictionary<string, string> MimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".htm"] = "text/html; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".js"] = "application/javascript; charset=utf-8",
        [".json"] = "application/json; charset=utf-8",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".ico"] = "image/x-icon",
        [".glb"] = "model/gltf-binary",
        [".obj"] = "text/plain; charset=utf-8",
        [".stl"] = "application/sla",
        [".zip"] = "application/zip",
        [".gltf"] = "model/gltf+json",
        [".wasm"] = "application/wasm",
        [".txt"] = "text/plain; charset=utf-8",
        [".md"] = "text/markdown; charset=utf-8"
    };

    public NorixiumLocalHttpServer(
        INorixiumTokenAuthority tokens,
        INorixiumDiagnosticsHub diagnostics,
        INorixiumAsyncJobQueue jobs,
        INorixiumAiBackend? aiBackend = null,
        string? webRootDirectory = null,
        bool requireTokenForLocal = false,
        NorixiumStudioPipeline? studio3D = null)
    {
        _tokens = tokens;
        _diagnostics = diagnostics;
        _jobs = jobs;
        _aiBackend = aiBackend;
        _studio3D = studio3D;
        _webRoot = string.IsNullOrWhiteSpace(webRootDirectory) ? null : Path.GetFullPath(webRootDirectory);
        RequireTokenForLocal = requireTokenForLocal;
    }

    public void MapRoute(string method, string path, string requiredScope, Func<NorixiumHttpRequestContext, Task<NorixiumHttpResult>> handler)
    {
        string key = $"{method.ToUpperInvariant()} {NormalizePath(path)}";
        _customRoutes[key] = new RouteDef(method.ToUpperInvariant(), NormalizePath(path), requiredScope, handler);
    }

    public int Start(int port = 0)
    {
        if (_listener.IsListening) return Port;
        Port = port > 0 ? port : FindFreeTcpPort();
        _listener.Prefixes.Clear();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();

        _cts = new CancellationTokenSource();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
        return Port;
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { if (_listener.IsListening) _listener.Stop(); } catch { }
        try { _acceptLoop?.Wait(1000); } catch { }
        _cts?.Dispose();
        _cts = null;
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener.IsListening)
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleContextAsync(ctx), CancellationToken.None);
        }
    }

    private async Task HandleContextAsync(HttpListenerContext ctx)
    {
        try
        {
            ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
            ctx.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, PUT, DELETE, OPTIONS";
            ctx.Response.Headers["Access-Control-Allow-Headers"] = "Content-Type, Authorization";
            ctx.Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";

            if (string.Equals(ctx.Request.HttpMethod, "OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Response.StatusCode = 204;
                ctx.Response.Close();
                return;
            }

            string method = ctx.Request.HttpMethod.ToUpperInvariant();
            string path = NormalizePath(ctx.Request.Url?.AbsolutePath ?? "/");
            var query = ParseQuery(ctx.Request.Url?.Query);

            string body = string.Empty;
            if (ctx.Request.HasEntityBody)
            {
                using var sr = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8);
                body = await sr.ReadToEndAsync().ConfigureAwait(false);
            }

            NorixiumHttpResult result;
            if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                result = await DispatchApiAsync(ctx.Request, method, path, query, body).ConfigureAwait(false);
            }
            else
            {
                result = ServeStaticWeb(path);
            }

            ctx.Response.StatusCode = result.StatusCode;
            ctx.Response.ContentType = result.ContentType;
            ctx.Response.ContentLength64 = result.Body.Length;
            if (result.Body.Length > 0)
                await ctx.Response.OutputStream.WriteAsync(result.Body).ConfigureAwait(false);
            ctx.Response.Close();
        }
        catch (Exception ex)
        {
            _diagnostics.Record(NorixiumDiagnosticSeverity.Error, "LocalHttpServer", "HTTP İstek Hatası", ex.Message, ex.ToString());
            try
            {
                byte[] err = JsonSerializer.SerializeToUtf8Bytes(new { ok = false, detail = ex.Message });
                ctx.Response.StatusCode = 500;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.ContentLength64 = err.Length;
                await ctx.Response.OutputStream.WriteAsync(err).ConfigureAwait(false);
                ctx.Response.Close();
            }
            catch { }
        }
    }

    private async Task<NorixiumHttpResult> DispatchApiAsync(
        HttpListenerRequest req,
        string method,
        string path,
        IReadOnlyDictionary<string, string> query,
        string body)
    {
        bool isLocal = req.IsLocal;

        // Public local bootstrap endpoint
        if (method == "GET" && path == "/api/v1/bootstrap")
        {
            string? master = isLocal ? _tokens.EnsureMasterToken() : null;
            return NorixiumHttpResult.Json(new
            {
                ok = true,
                appName = AppDisplayName,
                version = "1.2.3-OmniStudio",
                isLocal,
                masterToken = master,
                hardware = _diagnostics.ProbeHardware(),
                counts = new
                {
                    openErrors = _diagnostics.OpenErrorCount,
                    activeJobs = _jobs.ActiveJobCount
                }
            });
        }

        // Custom routes registered by host application
        if (_customRoutes.TryGetValue($"{method} {path}", out var custom))
        {
            if (!TryAuthorize(req, query, isLocal, custom.RequiredScope, out var cTok, out var errRes))
                return errRes!;
            return await custom.Handler(new NorixiumHttpRequestContext(method, path, query, body, cTok)).ConfigureAwait(false);
        }

        // Built-in routes
        string requiredScope = path.StartsWith("/api/v1/tokens") ? "admin"
            : path.StartsWith("/api/v1/ai") ? "ai"
            : (method == "GET" ? "read" : "jobs");

        if (!TryAuthorize(req, query, isLocal, requiredScope, out _, out var authErr))
            return authErr!;

        if (method == "GET" && path == "/api/v1/system/status")
        {
            return NorixiumHttpResult.Json(new
            {
                ok = true,
                appName = AppDisplayName,
                version = "1.2.3-OmniStudio",
                baseUrl = BaseUrl,
                hardware = _diagnostics.ProbeHardware(),
                openErrors = _diagnostics.OpenErrorCount,
                activeJobs = _jobs.ActiveJobCount,
                aiSidecarRunning = _aiBackend?.IsRunning ?? false
            });
        }

        if (method == "POST" && path == "/api/v1/system/self-test")
        {
            return NorixiumHttpResult.Json(new { ok = true, checks = _diagnostics.RunSelfTest() });
        }

        // Jobs API
        if (method == "GET" && path == "/api/v1/jobs")
            return NorixiumHttpResult.Json(new { ok = true, jobs = _jobs.ListJobs(30) });

        if (method == "POST" && path == "/api/v1/jobs/demo")
        {
            string label = ExtractJsonString(body, "label") ?? "Norixium Arka Plan Görevi";
            string jobId = _jobs.Enqueue(label, "demo", async (report, ct) =>
            {
                report(20, "Veri hazırlanıyor...");
                await Task.Delay(180, ct).ConfigureAwait(false);
                report(65, "Paralel işlem çalışıyor (60 FPS sahne donmaz)...");
                await Task.Delay(180, ct).ConfigureAwait(false);
                report(95, "Sonuç doğrulanıyor...");
                return new { label, message = $"'{label}' başarıyla tamamlandı!" };
            });
            return NorixiumHttpResult.Json(new { ok = true, jobId });
        }

        if (path.StartsWith("/api/v1/jobs/", StringComparison.Ordinal))
        {
            string tail = path["/api/v1/jobs/".Length..];
            if (method == "POST" && tail.EndsWith("/cancel", StringComparison.Ordinal))
            {
                string jid = tail[..^"/cancel".Length];
                return NorixiumHttpResult.Json(new { ok = _jobs.Cancel(jid) });
            }
            if (method == "GET")
            {
                var snap = _jobs.GetJob(tail);
                return snap is not null
                    ? NorixiumHttpResult.Json(snap)
                    : NorixiumHttpResult.Json(new { ok = false, detail = "Görev bulunamadı." }, 404);
            }
        }

        // Diagnostics API
        if (method == "GET" && path == "/api/v1/diagnostics/errors")
            return NorixiumHttpResult.Json(new { ok = true, errors = _diagnostics.List(null, 80) });

        if (method == "POST" && path == "/api/v1/diagnostics/errors")
        {
            string title = ExtractJsonString(body, "title") ?? "Uygulama Hatası";
            string msg = ExtractJsonString(body, "message") ?? "Detay yok";
            string sub = ExtractJsonString(body, "subsystem") ?? "WebUI";
            string st = ExtractJsonString(body, "stackTrace") ?? string.Empty;
            var entry = _diagnostics.Record(NorixiumDiagnosticSeverity.Error, sub, title, msg, st);
            return NorixiumHttpResult.Json(new { ok = true, entry });
        }

        if (method == "DELETE" && path == "/api/v1/diagnostics/errors")
            return NorixiumHttpResult.Json(new { ok = true, cleared = _diagnostics.Clear(false) });

        if (method == "GET" && path == "/api/v1/diagnostics/report")
            return NorixiumHttpResult.Text(_diagnostics.ExportMarkdownReport(onlyOpen: false), 200, "text/markdown; charset=utf-8");

        // v1.2 Studio 3D API (Hunyuan3D Multi-View / Pro / 2.1 / PBR / Retopo / Auto-Rig / Native C# Demo)
        if (_studio3D is not null && path.StartsWith("/api/v1/studio", StringComparison.Ordinal))
        {
            if (method == "GET" && path == "/api/v1/studio/capabilities")
                return NorixiumHttpResult.Json(new { ok = true, capabilities = _studio3D.GetCapabilities() });

            if (method == "GET" && path == "/api/v1/studio/models")
                return NorixiumHttpResult.Json(new { ok = true, models = _studio3D.ListModels() });

            if (method == "GET" && path.StartsWith("/api/v1/studio/files/", StringComparison.Ordinal))
            {
                string fname = Uri.UnescapeDataString(path["/api/v1/studio/files/".Length..]);
                if (_studio3D.TryReadOutputFile(fname, out byte[] fBytes, out string fMime))
                    return new NorixiumHttpResult(200, fMime, fBytes);
                return NorixiumHttpResult.Json(new { ok = false, detail = "Dosya bulunamadı." }, 404);
            }

            if (method == "POST" && path == "/api/v1/studio/demo-sculpt")
            {
                string dName = ExtractJsonString(body, "name") ?? "NorixiumDemo";
                float hCm = ExtractJsonFloat(body, "targetHeightCm", 170f);
                bool rig = ExtractJsonBool(body, "enableAutoRig", true);
                var entry = _studio3D.BuildDemoSculptModel(dName, new NorixiumDimensionRules(TargetHeightCm: hCm), rig, bakeAo: true);
                return NorixiumHttpResult.Json(new { ok = true, model = entry });
            }

            if (method == "POST" && path == "/api/v1/studio/save-combined-glb")
            {
                string cName = ExtractJsonString(body, "name") ?? "NorixiumBirlesikSahne";
                string? b64 = ExtractJsonString(body, "glbBase64");
                if (string.IsNullOrWhiteSpace(b64))
                    return NorixiumHttpResult.Json(new { ok = false, detail = "glbBase64 gerekli." }, 400);
                float hCm = ExtractJsonFloat(body, "heightCm", 170f);
                bool hasSkel = ExtractJsonBool(body, "hasSkeleton", false);
                var entry = _studio3D.SaveCombinedGlbBase64(cName, b64, hCm, hasSkel);
                return NorixiumHttpResult.Json(new { ok = true, model = entry });
            }

            if (method == "POST" && path == "/api/v1/studio/send-to-godot")
            {
                string? fname = ExtractJsonString(body, "fileName");
                if (string.IsNullOrWhiteSpace(fname))
                    return NorixiumHttpResult.Json(new { ok = false, detail = "fileName gerekli." }, 400);
                bool toGodot = ExtractJsonBool(body, "sendToGodot", true);
                bool toVoxel = ExtractJsonBool(body, "sendToVoxelSandbox", true);
                var res = _studio3D.SendModelToEngineTargets(fname, toGodot, toVoxel);
                return NorixiumHttpResult.Json(res);
            }

            if (method == "POST" && path == "/api/v1/studio/generate")
            {
                string? frontB64 = ExtractJsonString(body, "frontImageBase64");
                string frontName = ExtractJsonString(body, "frontFileName") ?? "karakter.png";
                if (string.IsNullOrWhiteSpace(frontB64))
                    return NorixiumHttpResult.Json(new { ok = false, detail = "frontImageBase64 gerekli." }, 400);

                string frontPath = _studio3D.SaveUploadedBase64Image(frontB64, frontName);
                string? backB64 = ExtractJsonString(body, "backImageBase64");
                string? leftB64 = ExtractJsonString(body, "leftImageBase64");
                string? rightB64 = ExtractJsonString(body, "rightImageBase64");

                var req3d = new NorixiumStudio3DRequest(
                    Name: ExtractJsonString(body, "name") ?? Path.GetFileNameWithoutExtension(frontName),
                    FrontImagePath: frontPath,
                    BackImagePath: !string.IsNullOrWhiteSpace(backB64) ? _studio3D.SaveUploadedBase64Image(backB64, "back.png") : null,
                    LeftImagePath: !string.IsNullOrWhiteSpace(leftB64) ? _studio3D.SaveUploadedBase64Image(leftB64, "left.png") : null,
                    RightImagePath: !string.IsNullOrWhiteSpace(rightB64) ? _studio3D.SaveUploadedBase64Image(rightB64, "right.png") : null,
                    Category: ExtractJsonString(body, "category") ?? "auto",
                    Engine: ExtractJsonString(body, "engine") ?? "hunyuan3d_pro",
                    Quality: ExtractJsonString(body, "quality") ?? "ultra",
                    PaintMode: ExtractJsonString(body, "paintMode") ?? "pbr_2k_uv",
                    TargetHeightCm: ExtractJsonFloat(body, "targetHeightCm", 170f),
                    DepthScale: ExtractJsonFloat(body, "depthScale", 1.0f),
                    Seed: ExtractJsonInt(body, "seed", 0),
                    PruneBackSpikes: ExtractJsonBool(body, "pruneBackSpikes", true),
                    EnableRetopology: ExtractJsonBool(body, "enableRetopology", true),
                    TargetFaces: ExtractJsonInt(body, "targetFaces", 35000),
                    EnableAutoRig: ExtractJsonBool(body, "enableAutoRig", true),
                    ExportPbrPack: ExtractJsonBool(body, "exportPbrPack", true),
                    CloudApiKey: ExtractJsonString(body, "cloudApiKey"));

                string jobId = _studio3D.EnqueueGeneration(req3d);
                return NorixiumHttpResult.Json(new { ok = true, jobId });
            }
        }

        // Tokens API
        if (method == "GET" && path == "/api/v1/tokens")
            return NorixiumHttpResult.Json(new { ok = true, tokens = _tokens.ListTokens() });

        if (method == "POST" && path == "/api/v1/tokens")
        {
            string name = ExtractJsonString(body, "name") ?? "API İstemcisi";
            var issued = _tokens.IssueToken(name);
            return NorixiumHttpResult.Json(new { ok = true, token = issued });
        }

        if (method == "DELETE" && path.StartsWith("/api/v1/tokens/", StringComparison.Ordinal))
        {
            string tid = path["/api/v1/tokens/".Length..];
            return NorixiumHttpResult.Json(new { ok = _tokens.Revoke(tid) });
        }

        // AI Sidecar API
        if (method == "GET" && path == "/api/v1/ai/health")
        {
            bool healthy = _aiBackend is not null && await _aiBackend.CheckHealthAsync().ConfigureAwait(false);
            return NorixiumHttpResult.Json(new { ok = true, backend = _aiBackend?.BackendName ?? "None", healthy });
        }

        if (method == "POST" && path == "/api/v1/ai/run")
        {
            if (_aiBackend is null)
                return NorixiumHttpResult.Json(new { ok = false, detail = "AI Sidecar bağlı değil." }, 503);

            string taskType = ExtractJsonString(body, "taskType") ?? "demo";
            string prompt = ExtractJsonString(body, "prompt") ?? string.Empty;
            string inputFile = ExtractJsonString(body, "inputFile") ?? string.Empty;

            string jid = _jobs.Enqueue($"AI: {taskType}", "ai", async (report, ct) =>
            {
                var res = await _aiBackend.ExecuteAsync(new NorixiumAiTaskRequest(taskType, prompt, inputFile), report, ct).ConfigureAwait(false);
                if (!res.Success) throw new InvalidOperationException(res.Message);
                return res;
            }, gpuExclusive: true);

            return NorixiumHttpResult.Json(new { ok = true, jobId = jid });
        }

        return NorixiumHttpResult.Json(new { ok = false, detail = $"Bilinmeyen uç nokta: {method} {path}" }, 404);
    }

    private NorixiumHttpResult ServeStaticWeb(string path)
    {
        if (_webRoot is null || !Directory.Exists(_webRoot))
            return NorixiumHttpResult.Text("Norixium Local HTTP Server çalışıyor. Web arayüzü için webRootDirectory tanımlayın.", 200);

        string rel = path == "/" ? "index.html" : path.TrimStart('/');
        string full = Path.GetFullPath(Path.Combine(_webRoot, rel.Replace('/', Path.DirectorySeparatorChar)));

        // Path traversal korumasi
        if (!full.StartsWith(_webRoot, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return NorixiumHttpResult.Text("404 - Dosya bulunamadı", 404);

        string ext = Path.GetExtension(full);
        string mime = MimeTypes.TryGetValue(ext, out string? m) ? m : "application/octet-stream";
        return new NorixiumHttpResult(200, mime, File.ReadAllBytes(full));
    }

    private bool TryAuthorize(
        HttpListenerRequest req,
        IReadOnlyDictionary<string, string> query,
        bool isLocal,
        string scope,
        out NorixiumTokenRecord? tokenRecord,
        out NorixiumHttpResult? errorResponse)
    {
        tokenRecord = null;
        errorResponse = null;

        string? authHdr = req.Headers["Authorization"];
        string? raw = null;
        if (!string.IsNullOrWhiteSpace(authHdr) && authHdr.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            raw = authHdr[7..].Trim();
        else if (query.TryGetValue("token", out string? qt) && !string.IsNullOrWhiteSpace(qt))
            raw = qt.Trim();

        if (!string.IsNullOrWhiteSpace(raw))
        {
            if (_tokens.Verify(raw, scope, out tokenRecord)) return true;
            errorResponse = NorixiumHttpResult.Json(new { ok = false, detail = "Geçersiz veya yetkisiz API Token." }, 401);
            return false;
        }

        if (isLocal && !RequireTokenForLocal)
            return true;

        errorResponse = NorixiumHttpResult.Json(new { ok = false, detail = "API Token gerekli." }, 401);
        return false;
    }

    private static string NormalizePath(string p)
    {
        if (string.IsNullOrWhiteSpace(p)) return "/";
        string trimmed = p.Trim();
        if (!trimmed.StartsWith('/')) trimmed = "/" + trimmed;
        return trimmed.Length > 1 ? trimmed.TrimEnd('/') : trimmed;
    }

    private static Dictionary<string, string> ParseQuery(string? q)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(q)) return dict;
        foreach (string part in q.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            if (eq > 0)
                dict[Uri.UnescapeDataString(part[..eq])] = Uri.UnescapeDataString(part[(eq + 1)..]);
        }
        return dict;
    }

    private static string? ExtractJsonString(string json, string prop)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String)
                return el.GetString();
        }
        catch { }
        return null;
    }

    private static float ExtractJsonFloat(string json, string prop, float fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(prop, out var el))
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetSingle(out float f)) return f;
                if (el.ValueKind == JsonValueKind.String && float.TryParse(el.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float fs)) return fs;
            }
        }
        catch { }
        return fallback;
    }

    private static int ExtractJsonInt(string json, string prop, int fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(prop, out var el))
            {
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int v)) return v;
                if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out int vs)) return vs;
            }
        }
        catch { }
        return fallback;
    }

    private static bool ExtractJsonBool(string json, string prop, bool fallback)
    {
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(prop, out var el))
            {
                if (el.ValueKind == JsonValueKind.True) return true;
                if (el.ValueKind == JsonValueKind.False) return false;
            }
        }
        catch { }
        return fallback;
    }

    private static int FindFreeTcpPort()
    {
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        int port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();
        return port;
    }

    public void Dispose()
    {
        Stop();
        _listener.Close();
    }
}
