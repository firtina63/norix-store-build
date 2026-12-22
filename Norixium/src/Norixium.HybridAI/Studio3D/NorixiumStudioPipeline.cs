using System.Numerics;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;
using Norixium.Core.Assets;
using Norixium.Core.Scene;

namespace Norixium.HybridAI.Studio3D;

public sealed record NorixiumStudio3DRequest(
    string Name,
    string FrontImagePath,
    string? BackImagePath = null,
    string? LeftImagePath = null,
    string? RightImagePath = null,
    string Category = "auto",
    string Engine = "hunyuan3d_pro",
    string Quality = "ultra",
    string PaintMode = "pbr_2k_uv",
    float TargetHeightCm = 170f,
    float DepthScale = 1.0f,
    int Seed = 0,
    bool PruneBackSpikes = true,
    bool EnableRetopology = true,
    int TargetFaces = 35000,
    bool EnableAutoRig = true,
    bool ExportPbrPack = true,
    string? CloudApiKey = null);

public sealed record NorixiumStudioModelEntry(
    string Id,
    string Name,
    string EngineUsed,
    string ColoredGlbFile,
    string? ClayGlbFile,
    string? ObjFile,
    string? StlFile,
    string? PbrPackZipFile,
    bool HasSkeleton,
    bool HasPbrPack,
    float HeightCm,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Norixium v1.2 ApexStudio 3D Uretim Hatti:
/// Cok-acili Hunyuan3D-2mv / 2.0 Pro (1.1B) / 2.1 (3.3B) + Zero123++ + xatlas 2K PBR +
/// Retopoloji + Arka Cikinti Korumasi + Saf C# Taubin/AO/cm-Kurallari/22-Kemik Auto-Rigging yoneticisi.
/// </summary>
public sealed class NorixiumStudioPipeline
{
    private readonly string _rootDir;
    private readonly string _uploadsDir;
    private readonly string _outputsDir;
    private readonly string _indexPath;
    private readonly string? _solutionRoot;
    private readonly INorixiumAsyncJobQueue _jobs;
    private readonly INorixiumAiBackend? _aiBackend;
    private readonly INorixiumDiagnosticsHub _diagnostics;
    private readonly object _lock = new();
    private readonly List<NorixiumStudioModelEntry> _models = new();

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public string UploadsDirectory => _uploadsDir;
    public string OutputsDirectory => _outputsDir;

    public NorixiumStudioPipeline(
        string studioDataDir,
        INorixiumAsyncJobQueue jobs,
        INorixiumAiBackend? aiBackend,
        INorixiumDiagnosticsHub diagnostics,
        string? solutionRoot = null)
    {
        _rootDir = Path.GetFullPath(studioDataDir);
        _solutionRoot = string.IsNullOrWhiteSpace(solutionRoot) ? AutoDetectSolutionRoot(_rootDir) : Path.GetFullPath(solutionRoot);
        _uploadsDir = Path.Combine(_rootDir, "Uploads");
        _outputsDir = Path.Combine(_rootDir, "Outputs");
        _indexPath = Path.Combine(_rootDir, "studio_models.json");
        _jobs = jobs;
        _aiBackend = aiBackend;
        _diagnostics = diagnostics;

        Directory.CreateDirectory(_uploadsDir);
        Directory.CreateDirectory(_outputsDir);
        LoadIndex();
    }

    public object GetCapabilities() => new
    {
        version = "1.2.3-OmniStudio",
        aiBackendName = _aiBackend?.BackendName ?? "C# Native Core",
        aiBackendRunning = _aiBackend?.IsRunning ?? false,
        engines = new[]
        {
            new { id = "hunyuan3d_mv", name = "Hunyuan3D-2mv (Çok-Açılı Ön+Arka • Çıkıntı Yok)", local = true },
            new { id = "hunyuan3d_pro", name = "Hunyuan3D-2.0 Pro (1.1B Stage-Offload • 6 GB VRAM)", local = true },
            new { id = "hunyuan3d_21", name = "Hunyuan3D-2.1 Ultra (3.3B Stage-Offload)", local = true },
            new { id = "hunyuan3d_mini", name = "Hunyuan3D-2mini (Hızlı + AO)", local = true },
            new { id = "hunyuan3d_turbo", name = "Hunyuan3D-2mini Turbo (5 Adım Çok Hızlı)", local = true },
            new { id = "triposr", name = "TripoSR RTX (Hızlı 3D)", local = true },
            new { id = "cloud_tripo", name = "Tripo3D Bulut API v2 (İsteğe Bağlı API Anahtarı)", local = false }
        },
        dimensionPresets = new[]
        {
            new { id = "char_170", label = "Standart Karakter", heightCm = 170f },
            new { id = "char_185", label = "Uzun Karakter", heightCm = 185f },
            new { id = "katana_105", label = "Katana / Kılıç", heightCm = 105f },
            new { id = "mask_24", label = "Oni / Kitsune Maske", heightCm = 24f },
            new { id = "shield_75", label = "Ejderha Kalkanı", heightCm = 75f },
            new { id = "print_18", label = "3D Baskı Figür", heightCm = 18f }
        },
        features = new[]
        {
            "Multi-View (Ön + Arka + Sol + Sağ) Hunyuan3D-2mv",
            "6 GB RTX 4050 Stage-Offload (conditioner -> DiT -> VAE)",
            "Gerçek UV Açılımı (xatlas) + Zero123++ 360° AI Boyama + 2K PBR Paketi",
            "Tek Tıkla Godot 4 / VoxelSandbox Gönderim Köprüsü + Birleşik Sahne .GLB",
            "Otomatik Retopoloji (pyfqmr / LOD) + Taubin Hacim-Koruyan Pürüzsüzleştirme",
            "Arka Çıkıntı Koruması + 14-Yönlü Geometrik AO",
            "22-Kemikli İnsansı Otomatik İskelet (Auto-Rig) + glTF 2.0 Skinning",
            "Pro cm 3D Boyutlandırma Kuralları + .GLB / .OBJ / .STL (3D Baskı)"
        }
    };

    public IReadOnlyList<NorixiumStudioModelEntry> ListModels()
    {
        lock (_lock) return _models.OrderByDescending(m => m.CreatedAtUtc).ToArray();
    }

    public string SaveUploadedBase64Image(string base64Data, string fileNameHint)
    {
        string clean = base64Data;
        int comma = clean.IndexOf(',');
        if (comma >= 0) clean = clean[(comma + 1)..];
        byte[] bytes = Convert.FromBase64String(clean.Trim());
        string ext = Path.GetExtension(fileNameHint);
        if (string.IsNullOrWhiteSpace(ext) || ext.Length > 6) ext = ".png";
        string safe = $"up_{Guid.NewGuid():N}"[..16] + ext.ToLowerInvariant();
        string full = Path.Combine(_uploadsDir, safe);
        File.WriteAllBytes(full, bytes);
        return full;
    }

    public string EnqueueGeneration(NorixiumStudio3DRequest req)
    {
        ArgumentNullException.ThrowIfNull(req);
        if (string.IsNullOrWhiteSpace(req.FrontImagePath) || !File.Exists(req.FrontImagePath))
            throw new FileNotFoundException("Ön karakter görseli bulunamadı.", req.FrontImagePath);

        string safeTitle = string.IsNullOrWhiteSpace(req.Name) ? Path.GetFileNameWithoutExtension(req.FrontImagePath) : req.Name;

        return _jobs.Enqueue($"3D Üretim: {safeTitle}", "studio3d", async (report, ct) =>
        {
            if (_aiBackend is null)
                throw new InvalidOperationException("Python AI Sidecar köprüsü bağlı değil.");

            report(6, "Norixium v1.2 3D AI Sidecar hazırlanıyor...");
            var (octree, steps) = req.Quality switch
            {
                "fast" => (256, 22),
                "balanced" => (320, 30),
                "extreme" => (448, 48),
                _ => (384, 40)
            };

            var p = new Dictionary<string, string>
            {
                ["name"] = safeTitle,
                ["output_dir"] = _outputsDir,
                ["category"] = req.Category,
                ["engine"] = req.Engine,
                ["paint_mode"] = req.PaintMode,
                ["height_cm"] = req.TargetHeightCm.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["depth_scale"] = req.DepthScale.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["octree_res"] = octree.ToString(),
                ["steps"] = steps.ToString(),
                ["seed"] = req.Seed.ToString(),
                ["prune_back_spikes"] = req.PruneBackSpikes ? "true" : "false",
                ["enable_retopology"] = req.EnableRetopology ? "true" : "false",
                ["target_faces"] = Math.Clamp(req.TargetFaces, 5000, 150000).ToString(),
                ["enable_auto_rig"] = req.EnableAutoRig ? "true" : "false",
                ["export_pbr_pack"] = req.ExportPbrPack ? "true" : "false"
            };
            if (!string.IsNullOrWhiteSpace(req.BackImagePath)) p["back_image"] = req.BackImagePath;
            if (!string.IsNullOrWhiteSpace(req.LeftImagePath)) p["left_image"] = req.LeftImagePath;
            if (!string.IsNullOrWhiteSpace(req.RightImagePath)) p["right_image"] = req.RightImagePath;
            if (!string.IsNullOrWhiteSpace(req.CloudApiKey)) p["cloud_api_key"] = req.CloudApiKey;

            var aiRes = await _aiBackend.ExecuteAsync(
                new NorixiumAiTaskRequest("nori_studio_3d", safeTitle, req.FrontImagePath, p),
                report,
                ct).ConfigureAwait(false);

            if (!aiRes.Success)
                throw new InvalidOperationException(aiRes.Message);

            var entry = RegisterFromSidecarPayload(safeTitle, req, aiRes);
            return new { ok = true, model = entry };
        }, gpuExclusive: true);
    }

    /// <summary>
    /// Saf C# motorunda anlik (GPU'suz) Taubin + 14-yonlu AO + 22-kemikli Auto-Rig + cm kurallariyla
    /// .GLB, .OBJ ve .STL ureten dogrulama/demo fonksiyonu.
    /// </summary>
    public NorixiumStudioModelEntry BuildDemoSculptModel(
        string name,
        NorixiumDimensionRules? rules = null,
        bool enableAutoRig = true,
        bool bakeAo = true)
    {
        string id = "nori_" + Guid.NewGuid().ToString("N")[..10];
        string safeName = string.IsNullOrWhiteSpace(name) ? "NorixiumDemoKarakter" : name.Trim();

        NorixiumMeshData mesh = NorixiumMeshProcessor.CreateDemoSculptCharacter(1.70f);
        mesh = NorixiumMeshProcessor.ApplyTaubinSmooth(mesh, iterations: 2);
        mesh = NorixiumMeshProcessor.ApplyDimensionRules(mesh, rules ?? NorixiumDimensionRules.Character170Cm);
        if (bakeAo) mesh = NorixiumMeshProcessor.BakeAoToMesh(mesh, new Vector3(0.80f, 0.82f, 0.86f));

        if (enableAutoRig)
        {
            var rigged = NorixiumAutoRigger.AutoRigHumanoid(mesh);
            mesh = rigged.RiggedMesh;
        }

        var dims = NorixiumMeshProcessor.GetDimensionsCm(mesh);
        string glbName = $"{id}_colored.glb";
        string objName = $"{id}.obj";
        string stlName = $"{id}.stl";

        File.WriteAllBytes(Path.Combine(_outputsDir, glbName), NorixiumMeshExporter.ExportGlbBytes(mesh));
        File.WriteAllText(Path.Combine(_outputsDir, objName), NorixiumMeshExporter.ExportObjText(mesh), Encoding.UTF8);
        File.WriteAllBytes(Path.Combine(_outputsDir, stlName), NorixiumMeshExporter.ExportBinaryStlBytes(mesh));

        var entry = new NorixiumStudioModelEntry(
            id,
            safeName,
            "norixium_native_csharp_v1.2",
            glbName,
            glbName,
            objName,
            stlName,
            null,
            enableAutoRig,
            false,
            dims.HeightCm,
            DateTimeOffset.UtcNow);

        AddModel(entry);
        return entry;
    }


    /// <summary>
    /// Tarayicida birlestirilen sahne (.GLB — karakter + takili 36 Ultra-HD parcalar) ciktisini kaydeder.
    /// </summary>
    public NorixiumStudioModelEntry SaveCombinedGlbBase64(string name, string base64Glb, float heightCm = 170f, bool hasSkeleton = false)
    {
        if (string.IsNullOrWhiteSpace(base64Glb))
            throw new ArgumentException("base64Glb bos olamaz.", nameof(base64Glb));

        string clean = base64Glb;
        int comma = clean.IndexOf(',');
        if (comma >= 0) clean = clean[(comma + 1)..];
        byte[] bytes = Convert.FromBase64String(clean.Trim());
        // Verify valid binary glTF 2.0 header via GlbContainer.Parse!
        _ = GlbContainer.Parse(bytes);

        string id = "nori_scene_" + Guid.NewGuid().ToString("N")[..8];
        string safeName = string.IsNullOrWhiteSpace(name) ? "NorixiumBirlesikSahne" : name.Trim();
        string glbName = $"{id}.glb";
        File.WriteAllBytes(Path.Combine(_outputsDir, glbName), bytes);

        var entry = new NorixiumStudioModelEntry(
            id,
            safeName,
            "norixium_v1.2.3_combined_glb",
            glbName,
            null,
            null,
            null,
            null,
            hasSkeleton,
            false,
            heightCm > 0.5f ? heightCm : 170f,
            DateTimeOffset.UtcNow);
        AddModel(entry);
        return entry;
    }

    /// <summary>
    /// Secilen .GLB (ve varsa PBR .ZIP) dosyasini tek tikla Godot 4 ve/veya VoxelSandbox proje klasorune kopyalar.
    /// </summary>
    public object SendModelToEngineTargets(string fileName, bool sendToGodot = true, bool sendToVoxelSandbox = false, string? customRoot = null)
    {
        string clean = Path.GetFileName(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(clean))
            throw new ArgumentException("Gecerli bir dosya adi gerekli.", nameof(fileName));

        string srcFull = Path.GetFullPath(Path.Combine(_outputsDir, clean));
        if (!srcFull.StartsWith(_outputsDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(srcFull))
            throw new FileNotFoundException("Model dosyasi bulunamadi.", clean);

        string root = !string.IsNullOrWhiteSpace(customRoot)
            ? Path.GetFullPath(customRoot)
            : (_solutionRoot ?? AutoDetectSolutionRoot(_rootDir) ?? _rootDir);

        var copiedPaths = new List<string>();
        var targets = new List<(string Label, string Dir)>();
        if (sendToGodot) targets.Add(("Godot 4", Path.Combine(root, "godot", "Nori.Godot4", "assets", "models")));
        if (sendToVoxelSandbox) targets.Add(("VoxelSandbox", Path.Combine(root, "samples", "Nori.VoxelSandbox", "assets", "models")));

        NorixiumStudioModelEntry? meta;
        lock (_lock)
            meta = _models.FirstOrDefault(m => string.Equals(m.ColoredGlbFile, clean, StringComparison.OrdinalIgnoreCase) || string.Equals(m.ClayGlbFile, clean, StringComparison.OrdinalIgnoreCase));

        foreach (var (label, targetDir) in targets)
        {
            Directory.CreateDirectory(targetDir);
            string dstGlb = Path.Combine(targetDir, clean);
            File.Copy(srcFull, dstGlb, overwrite: true);
            copiedPaths.Add(dstGlb);

            if (meta is not null && !string.IsNullOrWhiteSpace(meta.PbrPackZipFile))
            {
                string srcZip = Path.Combine(_outputsDir, Path.GetFileName(meta.PbrPackZipFile));
                if (File.Exists(srcZip))
                {
                    string dstZip = Path.Combine(targetDir, Path.GetFileName(meta.PbrPackZipFile));
                    File.Copy(srcZip, dstZip, overwrite: true);
                    copiedPaths.Add(dstZip);
                }
            }

            string manifestPath = Path.Combine(targetDir, Path.GetFileNameWithoutExtension(clean) + ".norixium.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
            {
                engine = "Norixium v1.2.3 OmniPlatform ApexStudio",
                target = label,
                glbFile = clean,
                name = meta?.Name ?? Path.GetFileNameWithoutExtension(clean),
                heightCm = meta?.HeightCm ?? 170f,
                hasSkeleton = meta?.HasSkeleton ?? false,
                exportedAtUtc = DateTimeOffset.UtcNow
            }, JsonOpts), Encoding.UTF8);
        }

        return new
        {
            ok = true,
            fileName = clean,
            copiedCount = copiedPaths.Count,
            destinations = copiedPaths
        };
    }

    private static string? AutoDetectSolutionRoot(string startDir)
    {
        string? cur = startDir;
        for (int i = 0; i < 6 && !string.IsNullOrWhiteSpace(cur); i++)
        {
            if (Directory.Exists(Path.Combine(cur, "godot")) || File.Exists(Path.Combine(cur, "Norixium.sln")))
                return cur;
            cur = Directory.GetParent(cur)?.FullName;
        }
        return null;
    }

    public bool TryReadOutputFile(string fileName, out byte[] bytes, out string contentType)
    {
        bytes = Array.Empty<byte>();
        contentType = "application/octet-stream";
        if (string.IsNullOrWhiteSpace(fileName)) return false;

        string clean = Path.GetFileName(fileName);
        string full = Path.GetFullPath(Path.Combine(_outputsDir, clean));
        if (!full.StartsWith(_outputsDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
            return false;

        bytes = File.ReadAllBytes(full);
        string ext = Path.GetExtension(full).ToLowerInvariant();
        contentType = ext switch
        {
            ".glb" => "model/gltf-binary",
            ".obj" => "text/plain; charset=utf-8",
            ".stl" => "application/sla",
            ".png" => "image/png",
            ".zip" => "application/zip",
            ".json" => "application/json; charset=utf-8",
            _ => "application/octet-stream"
        };
        return true;
    }

    private NorixiumStudioModelEntry RegisterFromSidecarPayload(string name, NorixiumStudio3DRequest req, NorixiumAiTaskResult res)
    {
        string id = "nori_" + Guid.NewGuid().ToString("N")[..10];
        string engineUsed = req.Engine;
        string colored = !string.IsNullOrWhiteSpace(res.OutputFilePath) ? Path.GetFileName(res.OutputFilePath) : "";
        string? clay = null;
        string? obj = null;
        string? stl = null;
        string? pbrZip = null;
        bool hasRig = req.EnableAutoRig;
        bool hasPbr = false;

        if (!string.IsNullOrWhiteSpace(res.PayloadJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(res.PayloadJson);
                var r = doc.RootElement;
                if (r.TryGetProperty("id", out var pId) && !string.IsNullOrWhiteSpace(pId.GetString())) id = pId.GetString()!;
                if (r.TryGetProperty("engine_used", out var pEng) && !string.IsNullOrWhiteSpace(pEng.GetString())) engineUsed = pEng.GetString()!;
                if (r.TryGetProperty("colored_glb", out var pCol) && !string.IsNullOrWhiteSpace(pCol.GetString())) colored = Path.GetFileName(pCol.GetString()!);
                if (r.TryGetProperty("clay_glb", out var pClay) && !string.IsNullOrWhiteSpace(pClay.GetString())) clay = Path.GetFileName(pClay.GetString()!);
                if (r.TryGetProperty("obj_file", out var pObj) && !string.IsNullOrWhiteSpace(pObj.GetString())) obj = Path.GetFileName(pObj.GetString()!);
                if (r.TryGetProperty("stl_file", out var pStl) && !string.IsNullOrWhiteSpace(pStl.GetString())) stl = Path.GetFileName(pStl.GetString()!);
                if (r.TryGetProperty("pbr_pack_zip", out var pZip) && !string.IsNullOrWhiteSpace(pZip.GetString()))
                {
                    pbrZip = Path.GetFileName(pZip.GetString()!);
                    hasPbr = true;
                }
                if (r.TryGetProperty("has_skeleton", out var pRig) && pRig.ValueKind == JsonValueKind.True) hasRig = true;
            }
            catch (Exception ex)
            {
                _diagnostics.Record(NorixiumDiagnosticSeverity.Warning, "Studio3D", "Sidecar JSON ayrıştırma uyarısı", ex.Message);
            }
        }

        var entry = new NorixiumStudioModelEntry(
            id,
            name,
            engineUsed,
            colored,
            clay,
            obj,
            stl,
            pbrZip,
            hasRig,
            hasPbr,
            req.TargetHeightCm,
            DateTimeOffset.UtcNow);
        AddModel(entry);
        return entry;
    }

    private void AddModel(NorixiumStudioModelEntry entry)
    {
        lock (_lock)
        {
            _models.RemoveAll(m => m.Id == entry.Id);
            _models.Add(entry);
            SaveIndex();
        }
    }

    private void LoadIndex()
    {
        try
        {
            if (!File.Exists(_indexPath)) return;
            var list = JsonSerializer.Deserialize<List<NorixiumStudioModelEntry>>(File.ReadAllText(_indexPath), JsonOpts);
            if (list is not null) _models.AddRange(list);
        }
        catch { }
    }

    private void SaveIndex()
    {
        try
        {
            File.WriteAllText(_indexPath, JsonSerializer.Serialize(_models, JsonOpts), Encoding.UTF8);
        }
        catch { }
    }
}
