using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Norix.Engine.Core
{
    public sealed class NorixPlatformTarget
    {
        public bool Available { get; set; }
        public string Version { get; set; } = "1.0.0";
        public int BuildCode { get; set; } = 100;
        public string Format { get; set; } = "zip-portable";
        public string FilePath { get; set; } = string.Empty;
        public string Executable { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; } = string.Empty;
    }

    public sealed class NorixChangelogEntry
    {
        public string Version { get; set; } = "v1.0.0";
        public string Date { get; set; } = DateTime.Now.ToString("dd.MM.yyyy");
        public string Notes { get; set; } = string.Empty;
    }

    public sealed class NorixPackageManifest
    {
        public string Schema { get; set; } = "norix.nrxpkg.v1";
        public string AppId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Kind { get; set; } = "oyun";
        public string Subtitle { get; set; } = string.Empty;
        public string Developer { get; set; } = "Norix Stüdyo";
        public string Description { get; set; } = string.Empty;
        public string MinKernelVersion { get; set; } = "1.0.0";
        public NorixPlatformTarget Windows { get; set; } = new();
        public NorixPlatformTarget Android { get; set; } = new();
        public List<NorixChangelogEntry> Changelog { get; set; } = new();
        public string Signature { get; set; } = string.Empty;
        public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("O");
    }

    public static class NorixPackageSpec
    {
        public static int CompareSemver(string a, string b)
        {
            static int[] Parse(string v)
            {
                var parts = (v ?? "0.0.0").TrimStart('v', 'V').Split('-')[0].Split('.');
                return new[]
                {
                    parts.Length > 0 && int.TryParse(parts[0], out var x) ? x : 0,
                    parts.Length > 1 && int.TryParse(parts[1], out var y) ? y : 0,
                    parts.Length > 2 && int.TryParse(parts[2], out var z) ? z : 0
                };
            }
            var pa = Parse(a); var pb = Parse(b);
            for (int i = 0; i < 3; i++) if (pa[i] != pb[i]) return pa[i].CompareTo(pb[i]);
            return 0;
        }

        public static string Sign(NorixPackageManifest manifest)
        {
            var prev = manifest.Signature;
            manifest.Signature = string.Empty;
            var sig = "NRX-SHA256:" + NorixVault.ComputeSha256Text(JsonSerializer.Serialize(manifest));
            manifest.Signature = string.IsNullOrEmpty(prev) ? sig : prev;
            return sig;
        }

        public static bool Verify(NorixPackageManifest manifest)
        {
            if (manifest == null || string.IsNullOrWhiteSpace(manifest.Signature)) return false;
            var given = manifest.Signature;
            manifest.Signature = string.Empty;
            var expected = "NRX-SHA256:" + NorixVault.ComputeSha256Text(JsonSerializer.Serialize(manifest));
            manifest.Signature = given;
            return string.Equals(given, expected, StringComparison.OrdinalIgnoreCase);
        }
    }
}
