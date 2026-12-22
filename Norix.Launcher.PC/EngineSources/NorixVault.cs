using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Norixium.Core.Storage;

namespace Norix.Engine.Core
{
    /// <summary>
    /// Norixium v1.0 Apex'in çökme-korumalı, atomik (.tmp -> .bak yedeklemeli) NorixiumVault
    /// motoru üzerine kurulu 5 bölmeli çevrimdışı Norix kasası.
    /// </summary>
    public sealed class NorixVault
    {
        private static readonly string[] ValidBuckets = { "configs", "apps", "saves", "blobs", "audit" };
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public NorixiumVault UnderlyingVault { get; }
        public string RootDirectory => UnderlyingVault.RootPath;

        public NorixVault(NorixiumVault existingVault = null, string rootDirectory = null)
        {
            if (existingVault != null)
            {
                UnderlyingVault = existingVault;
            }
            else
            {
                string dir = string.IsNullOrWhiteSpace(rootDirectory)
                    ? Path.Combine(AppContext.BaseDirectory, "NorixiumRuntime", "Data")
                    : rootDirectory;
                UnderlyingVault = new NorixiumVault(dir);
            }
            foreach (var b in ValidBuckets) Directory.CreateDirectory(Path.Combine(RootDirectory, b));
        }

        public void Set<T>(string bucket, string key, T value)
        {
            ValidateBucket(bucket);
            var wrapper = new VaultRecord<T> { Key = key, UpdatedAt = DateTime.UtcNow, Value = value };
            UnderlyingVault.Set(bucket, key, wrapper);
        }

        public T Get<T>(string bucket, string key, T fallback = default)
        {
            ValidateBucket(bucket);
            try
            {
                var rec = UnderlyingVault.Get<VaultRecord<T>>(bucket, key, null);
                return rec != null && rec.Value != null ? rec.Value : fallback;
            }
            catch { return fallback; }
        }

        public bool Remove(string bucket, string key)
        {
            ValidateBucket(bucket);
            string safeKey = Sanitize(key);
            string path = Path.Combine(RootDirectory, bucket, safeKey + ".json");
            bool removed = false;
            if (File.Exists(path)) { File.Delete(path); removed = true; }
            if (File.Exists(path + ".bak")) { File.Delete(path + ".bak"); removed = true; }
            return removed;
        }

        public List<string> ListKeys(string bucket)
        {
            if (!ValidBuckets.Contains(bucket)) return new List<string>();
            var dir = Path.Combine(RootDirectory, bucket);
            if (!Directory.Exists(dir)) return new List<string>();
            return Directory.GetFiles(dir, "*.json")
                .Where(f => !f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                .Select(f => Path.GetFileNameWithoutExtension(f))
                .ToList();
        }

        public string GenerateSyncCode(string theme, double uiScale, IEnumerable<string> installedAppIds)
        {
            var payload = new
            {
                v = 2,
                e = "norixium-1.0",
                t = theme ?? "norix-classic-v50",
                s = Math.Round(uiScale, 2),
                i = (installedAppIds ?? Array.Empty<string>()).ToArray(),
                ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            var b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))).TrimEnd('=');
            return "NRXM1-" + b64;
        }

        public string ExportSnapshotJson()
        {
            var dump = new Dictionary<string, Dictionary<string, JsonElement>>();
            foreach (var b in new[] { "configs", "apps", "saves", "audit" })
            {
                var map = new Dictionary<string, JsonElement>();
                foreach (var k in ListKeys(b))
                {
                    var p = Path.Combine(RootDirectory, b, Sanitize(k) + ".json");
                    if (File.Exists(p))
                        map[k] = JsonDocument.Parse(File.ReadAllText(p, Encoding.UTF8)).RootElement.Clone();
                }
                dump[b] = map;
            }
            return JsonSerializer.Serialize(new { schema = "norixium.vault.snapshot.v2", exportedAt = DateTime.UtcNow.ToString("O"), data = dump }, JsonOpts);
        }

        public static string ComputeSha256Text(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text ?? string.Empty))).ToLowerInvariant();

        public static string ComputeSha256File(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }

        private static void ValidateBucket(string bucket)
        {
            if (!ValidBuckets.Contains(bucket)) throw new ArgumentException($"Geçersiz kasa bölmesi: {bucket}");
        }

        private static string Sanitize(string s)
        {
            var inv = Path.GetInvalidFileNameChars();
            return new string((s ?? "key").Select(c => inv.Contains(c) ? '_' : c).ToArray());
        }

        private sealed class VaultRecord<T>
        {
            public string Key { get; set; }
            public DateTime UpdatedAt { get; set; }
            public T Value { get; set; }
        }
    }
}
