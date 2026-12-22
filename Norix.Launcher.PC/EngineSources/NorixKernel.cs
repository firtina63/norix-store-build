using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Norixium.Abstractions.Systems;
using Norixium.Core.Kernel;
using Norixium.HybridAI.Diagnostics;
using Norixium.HybridAI.Security;
using Norixium.Network;

namespace Norix.Engine.Core
{
    public sealed class NorixModuleRecord
    {
        public string Id { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Version { get; init; } = "2.0.0";
        public string Category { get; init; } = "core";
        public string Status { get; set; } = "AKTİF";
        public DateTime RegisteredAt { get; init; } = DateTime.Now;
    }

    public sealed class NorixLogEntry
    {
        public string Time { get; init; } = DateTime.Now.ToString("HH:mm:ss");
        public string Source { get; init; } = "KERNEL";
        public string Message { get; init; } = string.Empty;
    }

    /// <summary>
    /// Nori v1.2.3 OmniPlatform ApexStudio Çekirdeğini (NorixiumKernel) barındıran
    /// çapraz platform (PC NORIX LAUNCHER + Android NORIX STORE) ortak ana çekirdeği.
    /// </summary>
    public sealed class NorixKernel : IDisposable
    {
        /// <summary>
        /// Android gibi platformlarda ilk erişimden önce yazılabilir uygulama veri klasörünü belirler.
        /// </summary>
        public static string CustomRuntimeRoot { get; set; }

        /// <summary>
        /// Çalışma platformu etiketi ("PC:NORIX LAUNCHER" veya "Android:NORIX STORE").
        /// </summary>
        public static string HostAppName { get; set; } = "NORIX LAUNCHER";

        private static readonly Lazy<NorixKernel> LazyInstance = new(() => new NorixKernel());
        public static NorixKernel Current => LazyInstance.Value;

        public string Version => "2.0.0";
        public string FoundationVersion => NorixiumKernel.EngineVersion;
        public string Codename => "NORI-1.2.3-OMNI";
        public DateTime BootTime { get; } = DateTime.Now;

        public NorixiumKernel Foundation { get; }
        public NorixiumDiagnosticsHub Diagnostics { get; }
        public NorixiumTokenAuthority TokenAuthority { get; }
        public NorixiumLanDiscovery LanDiscovery { get; } = new();
        public NorixEventBus Ipc { get; } = new();
        public NorixSecurity Security { get; } = new();
        public NorixVault Vault { get; }
        public NorixLanSyncServer LanServer { get; } = new();
        public string PairingToken { get; }

        private readonly ConcurrentDictionary<string, NorixModuleRecord> _modules = new();
        private readonly LinkedList<NorixLogEntry> _logs = new();
        private readonly object _logLock = new();

        private NorixKernel()
        {
            string root = string.IsNullOrWhiteSpace(CustomRuntimeRoot) ? null : CustomRuntimeRoot;
            Foundation = new NorixiumKernel(customRoot: root);
            Vault = new NorixVault(Foundation.Vault);

            string diagDir = Path.Combine(Foundation.PortableRoot, "Diagnostics");
            string secDir = Path.Combine(Foundation.PortableRoot, "Security");
            Diagnostics = new NorixiumDiagnosticsHub(diagDir);
            TokenAuthority = new NorixiumTokenAuthority(secDir);
            PairingToken = TokenAuthority.EnsureMasterToken();

            // Nori v1.2.3 Geliştirici Konsoluna ortak komutları kaydet
            Foundation.Console.RegisterCommand("vault.info", "Nori çökme-korumalı kasa konumunu ve kayıt sayılarını gösterir.", _ =>
                $"Vault Yolu: {Vault.RootDirectory} | Configs={Vault.ListKeys("configs").Count}, Apps={Vault.ListKeys("apps").Count}, Saves={Vault.ListKeys("saves").Count}");

            Foundation.Console.RegisterCommand("norix.info", "Norix ve Nori v1.2.3 temel bilgilerini yazar.", _ =>
                $"{HostAppName} {NorixVersion.Tag} (Core v{Version}) | Taban: Nori v{FoundationVersion} | Workers={Foundation.Jobs.WorkerCount} | DiagOpen={Diagnostics.OpenErrorCount} | Süre={(DateTime.Now - BootTime):hh\\:mm\\:ss}");

            Foundation.Console.RegisterCommand("lan.info", "PC <-> Android yerel Wi-Fi eşitleme sunucusu durumunu gösterir.", _ =>
                LanServer.IsRunning
                    ? $"LAN Sunucu AKTİF: {LanServer.ActiveUrl} | Android Norix Store bağlanabilir."
                    : "LAN Sunucu KAPALI. USB Master / Android Bağlantı ekranından başlatabilirsin.");

            Foundation.AppHost.Define(new NorixiumPackageSpec
            {
                AppId = HostAppName.Contains("STORE", StringComparison.OrdinalIgnoreCase) ? "com.norixium.store" : "norix.launcher.pc",
                DisplayName = HostAppName,
                Version = NorixVersion.Display,
                Category = "Launcher & Store",
                Description = "Nori v1.2.3 OmniPlatform tabanlı çapraz platform oyun/uygulama merkezi.",
                StoreSlotId = "core-shell",
                SupportsDesktopShortcut = true,
                SupportsPortableUsb = true,
                RequiresGpuContext = true
            });

            RegisterModule("nori.omni", "Nori v1.2.3 OmniPlatform ApexStudio Tabanı", FoundationVersion, "foundation");
            RegisterModule("nori.jobs", $"DAG İş Zamanlayıcı ({Foundation.Jobs.WorkerCount} İşçi)", FoundationVersion, "foundation");
            RegisterModule("nori.vault", "Atomik .bak Kurtarmalı Kasa", FoundationVersion, "storage");
            RegisterModule("nori.hybridai", "Nori HybridAI Diagnostics & TokenAuthority", FoundationVersion, "security");
            RegisterModule("nori.network", "Nori LAN Keşif & PC↔Android Eşitleme", FoundationVersion, "sync");
            RegisterModule("norix.ai.v3", "Norix Akıllı Yapay Zeka v3.5 (NLP + Komut + Tasarım)", "3.5.0", "ai");

            Log("NORI", $"Nori v{FoundationVersion} tabanı {HostAppName} üzerinde başlatıldı ({Foundation.Jobs.WorkerCount} paralel işçi).");
        }

        public string ExecuteConsoleCommand(string line)
        {
            string res = Foundation.Console.Execute(line ?? string.Empty);
            Log("CONSOLE", $"> {line} => {(res.Length > 120 ? res[..120] + "..." : res)}");
            return res;
        }

        public NorixModuleRecord RegisterModule(string id, string name, string version = "2.0.0", string category = "app", IEnumerable<string> permissions = null)
        {
            var rec = new NorixModuleRecord { Id = id, Name = name, Version = version, Category = category };
            _modules[id] = rec;
            if (permissions != null) Security.Grant(id, permissions);
            Log("MODÜL", $"{name} ({id} v{version}) bağlandı.");
            Foundation.Logger.Info("Module", $"{name} ({id} v{version})");
            Ipc.Emit("kernel:module-registered", rec, "norix.kernel");
            return rec;
        }

        public IReadOnlyList<NorixModuleRecord> ListModules() => _modules.Values.OrderBy(m => m.Category).ToList();

        public void Log(string source, string message)
        {
            var entry = new NorixLogEntry { Source = source.ToUpperInvariant(), Message = message };
            lock (_logLock)
            {
                _logs.AddFirst(entry);
                while (_logs.Count > 250) _logs.RemoveLast();
            }
            Foundation.Logger.Info(source, message);
            Ipc.Emit("kernel:log", entry, "norix.kernel");
        }

        public IReadOnlyList<NorixLogEntry> GetLogs(int limit = 80)
        {
            lock (_logLock) { return _logs.Take(limit).ToList(); }
        }

        public void Dispose()
        {
            LanDiscovery.Dispose();
            LanServer.Dispose();
            Foundation.Dispose();
        }
    }
}
