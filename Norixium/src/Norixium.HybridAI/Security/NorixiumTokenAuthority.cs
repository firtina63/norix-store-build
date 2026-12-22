using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;

namespace Norixium.HybridAI.Security;

/// <summary>
/// SHA-256 sabit-zamanli dogrulamali, yetki kapsamli (scoped) ve diske atomik kaydedilen API Token yoneticisi.
/// </summary>
public sealed class NorixiumTokenAuthority : INorixiumTokenAuthority
{
    public static readonly string[] AllScopes = { "read", "write", "ai", "jobs", "admin" };

    private sealed class StoredToken
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Sha256Hex { get; set; } = string.Empty;
        public List<string> Scopes { get; set; } = new();
        public DateTimeOffset CreatedAtUtc { get; set; }
        public DateTimeOffset? LastUsedUtc { get; set; }
        public bool Revoked { get; set; }
    }

    private readonly object _lock = new();
    private readonly string _storePath;
    private readonly string _masterTokenPath;
    private readonly List<StoredToken> _tokens = new();

    public NorixiumTokenAuthority(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _storePath = Path.Combine(dataDirectory, "norixium_tokens.json");
        _masterTokenPath = Path.Combine(dataDirectory, ".norixium_master_token");
        LoadFromDisk();
    }

    public string EnsureMasterToken()
    {
        lock (_lock)
        {
            if (File.Exists(_masterTokenPath))
            {
                string existing = File.ReadAllText(_masterTokenPath, Encoding.UTF8).Trim();
                if (!string.IsNullOrWhiteSpace(existing) && VerifyInternal(existing, "admin", out _))
                    return existing;
            }

            var issued = IssueTokenInternal("Yerel Master Token", AllScopes);
            File.WriteAllText(_masterTokenPath, issued.RawToken, Encoding.UTF8);
            return issued.RawToken;
        }
    }

    public NorixiumIssuedToken IssueToken(string name, IReadOnlyList<string>? scopes = null)
    {
        lock (_lock) return IssueTokenInternal(name, scopes);
    }

    public bool Verify(string? rawToken, string requiredScope, out NorixiumTokenRecord? record)
    {
        lock (_lock) return VerifyInternal(rawToken, requiredScope, out record);
    }

    public IReadOnlyList<NorixiumTokenRecord> ListTokens()
    {
        lock (_lock)
        {
            return _tokens
                .OrderByDescending(t => t.CreatedAtUtc)
                .Select(ToRecord)
                .ToArray();
        }
    }

    public bool Revoke(string tokenId)
    {
        lock (_lock)
        {
            var found = _tokens.FirstOrDefault(t => t.Id == tokenId);
            if (found is null || found.Revoked) return false;
            found.Revoked = true;
            SaveToDisk();
            return true;
        }
    }

    private NorixiumIssuedToken IssueTokenInternal(string name, IReadOnlyList<string>? scopes)
    {
        var validScopes = (scopes is null || scopes.Count == 0 ? new[] { "read", "write", "ai", "jobs" } : scopes)
            .Where(s => AllScopes.Contains(s, StringComparer.OrdinalIgnoreCase))
            .Select(s => s.ToLowerInvariant())
            .Distinct()
            .ToList();
        if (validScopes.Count == 0) validScopes.Add("read");

        byte[] rnd = RandomNumberGenerator.GetBytes(32);
        string raw = "nxm_" + Convert.ToBase64String(rnd).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        string id = "tok_" + Guid.NewGuid().ToString("N")[..10];
        string cleanName = string.IsNullOrWhiteSpace(name) ? "Norixium Token" : name.Trim();

        var st = new StoredToken
        {
            Id = id,
            Name = cleanName,
            Sha256Hex = ComputeSha256Hex(raw),
            Scopes = validScopes,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            Revoked = false
        };
        _tokens.Add(st);
        SaveToDisk();
        return new NorixiumIssuedToken(id, cleanName, raw, validScopes);
    }

    private bool VerifyInternal(string? rawToken, string requiredScope, out NorixiumTokenRecord? record)
    {
        record = null;
        if (string.IsNullOrWhiteSpace(rawToken)) return false;

        byte[] incomingHash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        string req = string.IsNullOrWhiteSpace(requiredScope) ? "read" : requiredScope.Trim().ToLowerInvariant();

        foreach (var t in _tokens)
        {
            if (t.Revoked) continue;
            byte[] storedHash = Convert.FromHexString(t.Sha256Hex);
            if (storedHash.Length == incomingHash.Length && CryptographicOperations.FixedTimeEquals(storedHash, incomingHash))
            {
                bool allowed = t.Scopes.Contains("admin") || t.Scopes.Contains(req);
                if (!allowed) return false;
                t.LastUsedUtc = DateTimeOffset.UtcNow;
                SaveToDisk();
                record = ToRecord(t);
                return true;
            }
        }
        return false;
    }

    private static string ComputeSha256Hex(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));

    private static NorixiumTokenRecord ToRecord(StoredToken s)
        => new(s.Id, s.Name, s.Scopes.ToArray(), s.CreatedAtUtc, s.LastUsedUtc, s.Revoked);

    private void LoadFromDisk()
    {
        if (!File.Exists(_storePath)) return;
        try
        {
            string json = File.ReadAllText(_storePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<List<StoredToken>>(json);
            if (loaded is not null) _tokens.AddRange(loaded);
        }
        catch
        {
            // Bozuk dosya durumunda temiz basla
        }
    }

    private void SaveToDisk()
    {
        string tmp = _storePath + ".tmp";
        string json = JsonSerializer.Serialize(_tokens, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(tmp, json, Encoding.UTF8);
        File.Move(tmp, _storePath, overwrite: true);
    }
}
