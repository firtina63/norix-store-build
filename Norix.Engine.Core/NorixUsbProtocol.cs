using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Norix.Engine.Core
{
    public sealed class NorixUsbDriveInfo
    {
        public string DriveLetter { get; init; } = string.Empty;
        public string VolumeLabel { get; init; } = string.Empty;
        public string MasterPath { get; init; } = string.Empty;
        public long FreeBytes { get; init; }
        public long TotalBytes { get; init; }
        public bool HasMasterKey { get; init; }
        public string FreeSpaceLabel => FormatBytes(FreeBytes);
        public string TotalSpaceLabel => FormatBytes(TotalBytes);

        public static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024 * 1024):0.1} GB";
            if (bytes >= 1024L * 1024) return $"{bytes / (1024.0 * 1024):0.1} MB";
            return $"{bytes / 1024.0:0} KB";
        }
    }

    public sealed class NorixCatalogDocument
    {
        public string Schema { get; set; } = "norix.catalog.v1";
        public string StoreName { get; set; } = "NORIX STORE";
        public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("O");
        public List<NorixPackageManifest> Apps { get; set; } = new();
    }

    public static class NorixUsbProtocol
    {
        public const string RootFolderName = "NORIX-MASTER";
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public static List<NorixUsbDriveInfo> ScanMasterDrives()
        {
            var found = new List<NorixUsbDriveInfo>();
            foreach (var drv in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drv.IsReady) continue;
                    var masterDir = Path.Combine(drv.RootDirectory.FullName, RootFolderName);
                    if (Directory.Exists(masterDir))
                    {
                        found.Add(new NorixUsbDriveInfo
                        {
                            DriveLetter = drv.Name.TrimEnd('\\'),
                            VolumeLabel = string.IsNullOrWhiteSpace(drv.VolumeLabel) ? "NORIX USB" : drv.VolumeLabel,
                            MasterPath = masterDir,
                            FreeBytes = drv.AvailableFreeSpace,
                            TotalBytes = drv.TotalSize,
                            HasMasterKey = File.Exists(Path.Combine(masterDir, "master-key.nrx.json"))
                        });
                    }
                }
                catch { }
            }
            return found;
        }

        public static string InitializeMasterDirectory(string selectedPath, string ownerName = "KURUCU_MİMAR")
        {
            var name = Path.GetFileName(selectedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var masterDir = string.Equals(name, RootFolderName, StringComparison.OrdinalIgnoreCase)
                ? selectedPath : Path.Combine(selectedPath, RootFolderName);

            Directory.CreateDirectory(Path.Combine(masterDir, "packages"));
            Directory.CreateDirectory(Path.Combine(masterDir, "updates"));

            File.WriteAllText(Path.Combine(masterDir, "master-key.nrx.json"), JsonSerializer.Serialize(new
            {
                schema = "norix.master-key.v1",
                owner = ownerName,
                keyId = "NRX-KEY-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
                createdAt = DateTime.UtcNow.ToString("O")
            }, JsonOpts), Encoding.UTF8);

            var cfgPath = Path.Combine(masterDir, "store-config.json");
            if (!File.Exists(cfgPath))
                File.WriteAllText(cfgPath, JsonSerializer.Serialize(new { schema = "norix.store-config.v1", storeName = "NORIX STORE", theme = "norix-obsidian", updatedAt = DateTime.UtcNow.ToString("O") }, JsonOpts), Encoding.UTF8);

            var catPath = Path.Combine(masterDir, "catalog.nrx.json");
            if (!File.Exists(catPath))
                File.WriteAllText(catPath, JsonSerializer.Serialize(new NorixCatalogDocument(), JsonOpts), Encoding.UTF8);

            return masterDir;
        }

        public static NorixCatalogDocument ReadCatalog(string masterDir)
        {
            var catPath = Path.Combine(masterDir, "catalog.nrx.json");
            if (!File.Exists(catPath)) return new NorixCatalogDocument();
            return JsonSerializer.Deserialize<NorixCatalogDocument>(File.ReadAllText(catPath, Encoding.UTF8), JsonOpts) ?? new NorixCatalogDocument();
        }

        public static void PublishPackageToMaster(string masterDir, NorixPackageManifest manifest, string winSourceFile = null, string apkSourceFile = null)
        {
            Directory.CreateDirectory(masterDir);
            var pkgRoot = Path.Combine(masterDir, "packages", manifest.AppId);

            if (!string.IsNullOrWhiteSpace(winSourceFile) && File.Exists(winSourceFile))
            {
                var winDir = Path.Combine(pkgRoot, "windows");
                Directory.CreateDirectory(winDir);
                var fileName = Path.GetFileName(winSourceFile);
                var dest = Path.Combine(winDir, fileName);
                File.Copy(winSourceFile, dest, true);
                manifest.Windows.Available = true;
                manifest.Windows.FilePath = $"packages/{manifest.AppId}/windows/{fileName}";
                manifest.Windows.SizeBytes = new FileInfo(dest).Length;
                manifest.Windows.Sha256 = NorixVault.ComputeSha256File(dest);
            }

            if (!string.IsNullOrWhiteSpace(apkSourceFile) && File.Exists(apkSourceFile))
            {
                var andDir = Path.Combine(pkgRoot, "android");
                Directory.CreateDirectory(andDir);
                var fileName = Path.GetFileName(apkSourceFile);
                var dest = Path.Combine(andDir, fileName);
                File.Copy(apkSourceFile, dest, true);
                manifest.Android.Available = true;
                manifest.Android.FilePath = $"packages/{manifest.AppId}/android/{fileName}";
                manifest.Android.SizeBytes = new FileInfo(dest).Length;
                manifest.Android.Sha256 = NorixVault.ComputeSha256File(dest);
            }

            manifest.UpdatedAt = DateTime.UtcNow.ToString("O");
            manifest.Signature = NorixPackageSpec.Sign(manifest);

            var catalog = ReadCatalog(masterDir);
            var idx = catalog.Apps.FindIndex(a => string.Equals(a.AppId, manifest.AppId, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) catalog.Apps[idx] = manifest; else catalog.Apps.Insert(0, manifest);
            catalog.UpdatedAt = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(masterDir, "catalog.nrx.json"), JsonSerializer.Serialize(catalog, JsonOpts), Encoding.UTF8);
        }
    }
}
