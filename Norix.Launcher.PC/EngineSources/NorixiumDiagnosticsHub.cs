using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;

namespace Norixium.HybridAI.Diagnostics;

/// <summary>
/// Canli GPU/CUDA/VRAM donanim probu, hata/cokme takip merkezi, otomatik sistem testi ve Markdown rapor ihraci.
/// </summary>
public sealed class NorixiumDiagnosticsHub : INorixiumDiagnosticsHub
{
    private sealed class StoredDiag
    {
        public string Id { get; set; } = string.Empty;
        public NorixiumDiagnosticSeverity Severity { get; set; }
        public string Subsystem { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string StackTrace { get; set; } = string.Empty;
        public bool Resolved { get; set; }
        public DateTimeOffset TimestampUtc { get; set; }
    }

    private readonly object _lock = new();
    private readonly string _storePath;
    private readonly List<StoredDiag> _entries = new();

    public event Action<NorixiumDiagnosticEntry>? EntryRecorded;

    public int OpenErrorCount
    {
        get { lock (_lock) return _entries.Count(e => !e.Resolved && e.Severity >= NorixiumDiagnosticSeverity.Error); }
    }

    public NorixiumDiagnosticsHub(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _storePath = Path.Combine(dataDirectory, "norixium_diagnostics.json");
        LoadFromDisk();
    }

    public NorixiumDiagnosticEntry Record(
        NorixiumDiagnosticSeverity severity,
        string subsystem,
        string title,
        string message,
        string stackTrace = "")
    {
        var s = new StoredDiag
        {
            Id = "diag_" + Guid.NewGuid().ToString("N")[..10],
            Severity = severity,
            Subsystem = string.IsNullOrWhiteSpace(subsystem) ? "System" : subsystem.Trim(),
            Title = Truncate(title, 180),
            Message = Truncate(message, 4000),
            StackTrace = Truncate(stackTrace, 8000),
            Resolved = false,
            TimestampUtc = DateTimeOffset.UtcNow
        };

        NorixiumDiagnosticEntry dto;
        lock (_lock)
        {
            _entries.Add(s);
            if (_entries.Count > 400) _entries.RemoveRange(0, _entries.Count - 400);
            SaveToDisk();
            dto = ToDto(s);
        }
        EntryRecorded?.Invoke(dto);
        return dto;
    }

    public IReadOnlyList<NorixiumDiagnosticEntry> List(bool? onlyOpen = null, int limit = 100)
    {
        lock (_lock)
        {
            IEnumerable<StoredDiag> q = _entries.AsEnumerable().Reverse();
            if (onlyOpen == true) q = q.Where(e => !e.Resolved);
            else if (onlyOpen == false) q = q.Where(e => e.Resolved);
            return q.Take(Math.Max(1, limit)).Select(ToDto).ToArray();
        }
    }

    public bool SetResolved(string entryId, bool resolved)
    {
        lock (_lock)
        {
            var found = _entries.FirstOrDefault(e => e.Id == entryId);
            if (found is null) return false;
            found.Resolved = resolved;
            SaveToDisk();
            return true;
        }
    }

    public int Clear(bool onlyResolved = false)
    {
        lock (_lock)
        {
            int removed = onlyResolved
                ? _entries.RemoveAll(e => e.Resolved)
                : _entries.Count;
            if (!onlyResolved) _entries.Clear();
            SaveToDisk();
            return removed;
        }
    }

    public NorixiumHardwareSnapshot ProbeHardware(string? rootDir = null, string? preferredPython = null)
    {
        string probeDir = string.IsNullOrWhiteSpace(rootDir) ? AppContext.BaseDirectory : rootDir;
        double diskFreeGb = 0.0;
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(probeDir));
            if (!string.IsNullOrEmpty(root))
            {
                var drive = new DriveInfo(root);
                if (drive.IsReady) diskFreeGb = Math.Round(drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 2);
            }
        }
        catch { }

        (bool hasGpu, string gpuName, double vramTot, double vramFree, string drv) = ProbeNvidiaSmi();
        (bool pyFound, string pyPath) = ProbePython(probeDir, preferredPython);

        return new NorixiumHardwareSnapshot(
            OsDescription: RuntimeInformation.OSDescription,
            RuntimeVersion: RuntimeInformation.FrameworkDescription,
            CpuCores: Environment.ProcessorCount,
            DiskFreeGb: diskFreeGb,
            HasNvidiaGpu: hasGpu,
            GpuName: hasGpu ? gpuName : "CPU / Standart GPU Modu (nvidia-smi bulunamadı)",
            VramTotalGb: vramTot,
            VramFreeGb: vramFree,
            GpuDriverVersion: drv,
            PythonFound: pyFound,
            PythonPath: pyPath,
            CapturedAtUtc: DateTimeOffset.UtcNow);
    }

    public IReadOnlyList<NorixiumSelfTestItem> RunSelfTest(string? rootDir = null, string? preferredPython = null)
    {
        var hw = ProbeHardware(rootDir, preferredPython);
        var list = new List<NorixiumSelfTestItem>
        {
            new("Norixium .NET 8 Native Çekirdek", "ok", $"{hw.RuntimeVersion} • {hw.CpuCores} Çekirdek • {hw.OsDescription}"),
            new("Depolama & Boş Disk Alanı", hw.DiskFreeGb >= 5.0 ? "ok" : "warn", $"Kullanılabilir alan: {hw.DiskFreeGb:F2} GB"),
            new("NVIDIA RTX / CUDA GPU Probu", hw.HasNvidiaGpu ? "ok" : "warn",
                hw.HasNvidiaGpu
                    ? $"{hw.GpuName} • {hw.VramTotalGb:F2} GB VRAM (Boş: {hw.VramFreeGb:F2} GB, Sürücü: {hw.GpuDriverVersion})"
                    : hw.GpuName),
            new("Python AI Sidecar Ortamı (.venv / python)", hw.PythonFound ? "ok" : "warn",
                hw.PythonFound
                    ? $"Hazır: {hw.PythonPath}"
                    : "Bulunamadı (Opsiyonel: PyTorch/Hunyuan3D için ai_sidecar/KUR-AI-SIDECAR.ps1 çalıştırabilirsiniz)."),
            new("Açık Hata Kaydı", OpenErrorCount == 0 ? "ok" : "warn",
                OpenErrorCount == 0 ? "Sistem temiz (0 açık hata)." : $"{OpenErrorCount} adet çözülmemiş hata kaydı var.")
        };
        return list;
    }

    public string ExportMarkdownReport(bool onlyOpen = true)
    {
        var hw = ProbeHardware();
        var items = List(onlyOpen: onlyOpen ? true : null, limit: 50);
        var sb = new StringBuilder(2048);
        sb.AppendLine("# Norixium v1.2.1 (Nori) OmniPlatform — Teşhis Raporu");
        sb.AppendLine($"- **Tarih (UTC):** {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- **Sistem:** {hw.OsDescription} | {hw.RuntimeVersion} | {hw.CpuCores} Çekirdek");
        sb.AppendLine($"- **GPU:** {hw.GpuName} ({hw.VramTotalGb:F2} GB VRAM, Boş: {hw.VramFreeGb:F2} GB)");
        sb.AppendLine($"- **Boş Disk:** {hw.DiskFreeGb:F2} GB | **Python:** {(hw.PythonFound ? hw.PythonPath : "Yok")}");
        sb.AppendLine();
        sb.AppendLine($"## Kayıtlar ({items.Count})");
        if (items.Count == 0)
        {
            sb.AppendLine("_Kayıtlı hata bulunmuyor._");
        }
        else
        {
            foreach (var e in items)
            {
                sb.AppendLine($"### [{e.Severity}] {e.Title} (`{e.Subsystem}`)");
                sb.AppendLine($"- **ID:** `{e.Id}` | **Durum:** {(e.Resolved ? "Çözüldü" : "Açık")} | **Zaman:** {e.TimestampUtc:HH:mm:ss}");
                sb.AppendLine($"- **Mesaj:** {e.Message}");
                if (!string.IsNullOrWhiteSpace(e.StackTrace))
                {
                    sb.AppendLine("```");
                    sb.AppendLine(e.StackTrace);
                    sb.AppendLine("```");
                }
            }
        }
        return sb.ToString();
    }

    private static (bool hasGpu, string name, double totalGb, double freeGb, string driver) ProbeNvidiaSmi()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "nvidia-smi",
                Arguments = "--query-gpu=name,memory.total,memory.free,driver_version --format=csv,noheader,nounits",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return (false, string.Empty, 0, 0, string.Empty);
            string output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(1800) || proc.ExitCode != 0) return (false, string.Empty, 0, 0, string.Empty);

            string? line = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(line)) return (false, string.Empty, 0, 0, string.Empty);
            string[] parts = line.Split(',');
            if (parts.Length < 4) return (false, string.Empty, 0, 0, string.Empty);

            double totMb = double.TryParse(parts[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double t) ? t : 0;
            double freeMb = double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double f) ? f : 0;
            return (true, parts[0].Trim(), Math.Round(totMb / 1024.0, 2), Math.Round(freeMb / 1024.0, 2), parts[3].Trim());
        }
        catch
        {
            return (false, string.Empty, 0, 0, string.Empty);
        }
    }

    private static (bool found, string path) ProbePython(string rootDir, string? preferred)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(preferred)) candidates.Add(preferred);
        candidates.Add(Path.Combine(rootDir, "ai_sidecar", ".venv", "Scripts", "python.exe"));
        candidates.Add(Path.Combine(rootDir, ".venv", "Scripts", "python.exe"));
        candidates.Add(Path.Combine(rootDir, "ai_sidecar", ".venv", "bin", "python"));
        candidates.Add(Path.Combine(rootDir, ".venv", "bin", "python"));

        foreach (string c in candidates)
        {
            if (File.Exists(c)) return (true, c);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "where" : "which",
                Arguments = "python",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p is not null)
            {
                string outTxt = p.StandardOutput.ReadToEnd();
                if (p.WaitForExit(1200) && p.ExitCode == 0)
                {
                    string? first = outTxt.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(first)) return (true, first.Trim());
                }
            }
        }
        catch { }

        return (false, string.Empty);
    }

    private static string Truncate(string? s, int max)
        => string.IsNullOrEmpty(s) ? string.Empty : (s.Length <= max ? s : s[..max]);

    private static NorixiumDiagnosticEntry ToDto(StoredDiag s)
        => new(s.Id, s.Severity, s.Subsystem, s.Title, s.Message, s.StackTrace, s.Resolved, s.TimestampUtc);

    private void LoadFromDisk()
    {
        if (!File.Exists(_storePath)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<List<StoredDiag>>(File.ReadAllText(_storePath, Encoding.UTF8));
            if (loaded is not null) _entries.AddRange(loaded);
        }
        catch { }
    }

    private void SaveToDisk()
    {
        string tmp = _storePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        File.Move(tmp, _storePath, overwrite: true);
    }
}
