using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Norix.Engine.Core;

namespace Norix.Store.Android
{
    public sealed class MobileCatalogItem
    {
        public string AppId { get; set; } = string.Empty;
        public string Kind { get; set; } = "oyun";
        public string Name { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Developer { get; set; } = "Norix Stüdyo";
        public string Version { get; set; } = "1.0.0";
        public string SizeLabel { get; set; } = "250 MB";
        public string Description { get; set; } = string.Empty;
        public string BannerFile { get; set; } = "banner-aether-sdk.jpg";
        public string IconFile { get; set; } = "icon-aether-sdk.png";
        public string ApkUrl { get; set; } = string.Empty;
        public bool ApkAvailable { get; set; }
        public string AndroidPackage { get; set; } = string.Empty;
    }

    public sealed class MobileStoreState
    {
        public string AccountIdHex { get; set; } = string.Empty;
        public string AccountCode { get; set; } = string.Empty;
        public string ThemeId { get; set; } = "norix-classic-v50";
        public string ThemeName { get; set; } = "Klasik Tema (v5.0 Görünümü)";
        public string HexBgVoid { get; set; } = "#060A14";
        public string HexSurface { get; set; } = "#10182B";
        public string HexAccent { get; set; } = "#00E0F8";
        public string HexAccentSecondary { get; set; } = "#8454F0";
        public string HexBorder { get; set; } = "#2E4466";
        public int CornerRadius { get; set; } = 12;
        public float UiScale { get; set; } = 1.0f;
        public string FontFamilyName { get; set; } = "Segoe UI";
        public string PcServerUrl { get; set; } = string.Empty;
        public string ConnectedPcName { get; set; } = string.Empty;
        public List<string> WishlistIds { get; set; } = new();
        public List<MobileCatalogItem> Items { get; set; } = new();
        public NorixAiUserProfile AiProfile { get; set; } = new();
        public List<NorixAiChatTurn> AiHistory { get; set; } = new();
    }

    /// <summary>
    /// Android NORIX STORE yerel C# Nori v1.2.3 köprü sunucusu.
    /// WebView ile tam asenkron JSON API üzerinden konuşur — sıfır Mono.Android.Export bağımlılığı,
    /// %100 gerçek Nori v1.2.3 çekirdeği, 359 haneli Hesap Kodu, Norix AI v3.5 ve PC NORIX LAUNCHER eşitlemesi!
    /// </summary>
    public sealed class NorixAndroidStoreBridge : IDisposable
    {
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

        private readonly Activity _activity;
        private readonly object _stateLock = new();
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private MobileStoreState _state;

        public int Port { get; private set; }
        public string BaseUrl => $"http://127.0.0.1:{Port}";

        public NorixAndroidStoreBridge(Activity activity)
        {
            _activity = activity;
            LoadOrInitState();
        }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;

            // Nori v1.2.3 UDP LAN Discovery dinleyicisi: aynı Wi-Fi'deki PC NORIX LAUNCHER'ı otomatik bulur!
            try { NorixKernel.Current.LanDiscovery.StartListening(); } catch { }

            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }

        private void LoadOrInitState()
        {
            var vault = NorixKernel.Current.Vault;
            _state = vault.Get<MobileStoreState>("configs", "norix_android_store_v570") ?? new MobileStoreState();
            if (_state.Items == null || _state.Items.Count == 0) _state.Items = CreateDefaultMobileItems();
            if (_state.WishlistIds == null) _state.WishlistIds = new List<string>();
            if (_state.AiProfile == null) _state.AiProfile = new NorixAiUserProfile();
            if (_state.AiHistory == null || _state.AiHistory.Count == 0)
            {
                _state.AiHistory = new List<NorixAiChatTurn>
                {
                    new()
                    {
                        Role = "assistant",
                        Text = $"Merhaba! Ben Norix AI v3.5 (Android Norix Store {NorixVersion.Tag} • Nori v{NorixKernel.Current.FoundationVersion}). Tema iste, oyun önerisi al veya PC NORIX LAUNCHER bağlantısını yönet!",
                        Badges = new[] { "Nori v1.2.3", "Android" }
                    }
                };
            }

            if (string.IsNullOrWhiteSpace(_state.AccountIdHex) || _state.AccountIdHex.Length != 16)
                _state.AccountIdHex = NorixAccountCodeEngine.CreateNewAccountIdHex();

            _state.AccountCode = BuildAccountCodeLocked();
            SaveStateLocked();
        }

        private string BuildAccountCodeLocked()
        {
            var emb = new NorixAccountEmbeddedState
            {
                AccountIdHex = _state.AccountIdHex,
                UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                ThemeId = _state.ThemeId,
                CustomName = _state.ThemeName,
                UseCustomColors = true,
                HexBgVoid = _state.HexBgVoid,
                HexBgSidebar = _state.HexBgVoid,
                HexSurface = _state.HexSurface,
                HexAccent = _state.HexAccent,
                HexAccentSecondary = _state.HexAccentSecondary,
                HexBorder = _state.HexBorder,
                CornerRadius = _state.CornerRadius,
                UiScale = _state.UiScale,
                FontFamilyName = _state.FontFamilyName,
                AiUserName = _state.AiProfile?.UserName ?? string.Empty,
                WishlistCsv = string.Join(",", (_state.WishlistIds ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase))
            };
            return NorixAccountCodeEngine.Encode(emb);
        }

        private void SaveStateLocked()
        {
            _state.AccountCode = BuildAccountCodeLocked();
            NorixKernel.Current.Vault.Set("configs", "norix_android_store_v570", _state);
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(ct);
                    _ = Task.Run(() => HandleClientAsync(client), ct);
                }
                catch { break; }
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            using (var stream = client.GetStream())
            {
                try
                {
                    var req = await ReadRequestAsync(stream);
                    if (req == null) return;
                    string path = Uri.UnescapeDataString(req.Path.Split('?')[0]);

                    if (req.Method == "OPTIONS") { await WriteResponseAsync(stream, 204, "No Content", "text/plain", Array.Empty<byte>()); return; }

                    // Static Mobile UI & Media from Android Assets
                    if (path == "/" || path == "/index.html" || path == "/mobile")
                    {
                        byte[] html = ReadAndroidAsset("mobile/index.html");
                        await WriteResponseAsync(stream, 200, "OK", "text/html; charset=utf-8", html);
                        return;
                    }

                    if (path.StartsWith("/media/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
                    {
                        string fname = Path.GetFileName(path);
                        byte[] bytes = ReadAndroidAsset("media/" + fname);
                        if (bytes != null && bytes.Length > 0)
                        {
                            string mime = fname.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
                            await WriteResponseAsync(stream, 200, "OK", mime, bytes);
                            return;
                        }
                        await WriteJsonAsync(stream, 404, new { ok = false, error = "Medya bulunamadı" });
                        return;
                    }

                    // API Routes
                    if (path == "/api/state")
                    {
                        await WriteJsonAsync(stream, 200, BuildStatePayload());
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/wishlist/toggle")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string appId = doc.RootElement.GetProperty("appId").GetString() ?? string.Empty;
                        bool added;
                        lock (_stateLock)
                        {
                            int idx = _state.WishlistIds.FindIndex(x => x.Equals(appId, StringComparison.OrdinalIgnoreCase));
                            if (idx >= 0) { _state.WishlistIds.RemoveAt(idx); added = false; }
                            else { _state.WishlistIds.Insert(0, appId); added = true; }
                            SaveStateLocked();
                        }
                        await WriteJsonAsync(stream, 200, new { ok = true, added, state = BuildStatePayload() });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/theme")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        var r = doc.RootElement;
                        lock (_stateLock)
                        {
                            if (r.TryGetProperty("themeId", out var p)) _state.ThemeId = p.GetString() ?? _state.ThemeId;
                            if (r.TryGetProperty("themeName", out var p2)) _state.ThemeName = p2.GetString() ?? _state.ThemeName;
                            if (r.TryGetProperty("hexBgVoid", out var p3)) _state.HexBgVoid = p3.GetString() ?? _state.HexBgVoid;
                            if (r.TryGetProperty("hexSurface", out var p4)) _state.HexSurface = p4.GetString() ?? _state.HexSurface;
                            if (r.TryGetProperty("hexAccent", out var p5)) _state.HexAccent = p5.GetString() ?? _state.HexAccent;
                            if (r.TryGetProperty("hexAccentSecondary", out var p6)) _state.HexAccentSecondary = p6.GetString() ?? _state.HexAccentSecondary;
                            if (r.TryGetProperty("hexBorder", out var p7)) _state.HexBorder = p7.GetString() ?? _state.HexBorder;
                            if (r.TryGetProperty("cornerRadius", out var p8)) _state.CornerRadius = p8.GetInt32();
                            if (r.TryGetProperty("uiScale", out var p9)) _state.UiScale = (float)p9.GetDouble();
                            SaveStateLocked();
                        }
                        await WriteJsonAsync(stream, 200, new { ok = true, state = BuildStatePayload() });
                        return;
                    }

                    if (path == "/api/account/code")
                    {
                        string code;
                        lock (_stateLock) { SaveStateLocked(); code = _state.AccountCode; }
                        CopyToAndroidClipboard(code);
                        await WriteJsonAsync(stream, 200, new { ok = true, code, message = "Hesap kodun panoya kopyalandı." });
                        return;
                    }

                    if (path == "/api/clipboard/paste")
                    {
                        string clip = ReadFromAndroidClipboard();
                        await WriteJsonAsync(stream, 200, new { ok = true, text = clip });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/account/restore")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string rawCode = doc.RootElement.GetProperty("code").GetString() ?? string.Empty;
                        if (!TryApplyAccountCode(rawCode, out string msg))
                        {
                            await WriteJsonAsync(stream, 400, new { ok = false, message = msg });
                            return;
                        }
                        await WriteJsonAsync(stream, 200, new { ok = true, message = msg, state = BuildStatePayload() });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/ai")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string prompt = doc.RootElement.GetProperty("prompt").GetString() ?? string.Empty;
                        var replyObj = RunMobileAi(prompt);
                        await WriteJsonAsync(stream, 200, replyObj);
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/console")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string cmd = doc.RootElement.GetProperty("command").GetString() ?? "norix.info";
                        string output = NorixKernel.Current.ExecuteConsoleCommand(cmd);
                        await WriteJsonAsync(stream, 200, new { ok = true, output });
                        return;
                    }

                    if (path == "/api/pc/discover")
                    {
                        var beacons = NorixKernel.Current.LanDiscovery.GetActiveSessions(8000)
                            .Select(b => new { b.Title, b.HostAddress, b.TcpPort, url = $"http://{b.HostAddress}:{b.TcpPort}", b.Metadata })
                            .ToList();
                        await WriteJsonAsync(stream, 200, new { ok = true, hosts = beacons });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/pc/connect")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string url = (doc.RootElement.GetProperty("url").GetString() ?? string.Empty).Trim().TrimEnd('/');
                        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                            url = "http://" + url;

                        var res = await ConnectAndPullCatalogFromPcAsync(url);
                        await WriteJsonAsync(stream, res.Ok ? 200 : 400, new { ok = res.Ok, message = res.Message, state = BuildStatePayload() });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/pc/sync-account")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string direction = doc.RootElement.TryGetProperty("direction", out var d) ? (d.GetString() ?? "pull") : "pull";
                        var res = await SyncAccountWithPcAsync(direction);
                        await WriteJsonAsync(stream, res.Ok ? 200 : 400, new { ok = res.Ok, message = res.Message, state = BuildStatePayload() });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/apk/install")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string appId = doc.RootElement.GetProperty("appId").GetString() ?? string.Empty;
                        var res = await DownloadAndInstallApkAsync(appId);
                        await WriteJsonAsync(stream, res.Ok ? 200 : 400, new { ok = res.Ok, message = res.Message });
                        return;
                    }

                    if (req.Method == "POST" && path == "/api/app/open")
                    {
                        using var doc = JsonDocument.Parse(req.Body);
                        string pkg = doc.RootElement.GetProperty("packageName").GetString() ?? string.Empty;
                        bool launched = TryLaunchAndroidApp(pkg);
                        await WriteJsonAsync(stream, launched ? 200 : 404, new { ok = launched, message = launched ? "Uygulama açılıyor..." : "Bu uygulama cihazda henüz kurulu değil." });
                        return;
                    }

                    await WriteJsonAsync(stream, 404, new { ok = false, error = "Bilinmeyen uç nokta" });
                }
                catch (Exception ex)
                {
                    try { await WriteJsonAsync(stream, 500, new { ok = false, error = ex.Message }); } catch { }
                }
            }
        }

        private object BuildStatePayload()
        {
            lock (_stateLock)
            {
                var items = _state.Items.Select(i =>
                {
                    bool installedOnDevice = !string.IsNullOrWhiteSpace(i.AndroidPackage) && IsAndroidPackageInstalled(i.AndroidPackage);
                    return new
                    {
                        appId = i.AppId,
                        kind = i.Kind,
                        name = i.Name,
                        subtitle = i.Subtitle,
                        developer = i.Developer,
                        version = i.Version,
                        sizeLabel = i.SizeLabel,
                        description = i.Description,
                        bannerUrl = $"media/{i.BannerFile}",
                        iconUrl = $"media/{i.IconFile}",
                        apkAvailable = i.ApkAvailable && !string.IsNullOrWhiteSpace(i.ApkUrl),
                        apkUrl = i.ApkUrl,
                        androidPackage = i.AndroidPackage,
                        installed = installedOnDevice,
                        wishlisted = _state.WishlistIds.Any(w => w.Equals(i.AppId, StringComparison.OrdinalIgnoreCase))
                    };
                }).ToList();

                return new
                {
                    ok = true,
                    mode = "native-android",
                    appName = "NORIX STORE",
                    version = NorixVersion.Display,
                    shortVersion = NorixVersion.SidebarShortDisplay,
                    noriVersion = NorixKernel.Current.FoundationVersion,
                    pcServerUrl = _state.PcServerUrl,
                    connectedPcName = _state.ConnectedPcName,
                    theme = new
                    {
                        themeId = _state.ThemeId,
                        themeName = _state.ThemeName,
                        hexBgVoid = _state.HexBgVoid,
                        hexSurface = _state.HexSurface,
                        hexAccent = _state.HexAccent,
                        hexAccentSecondary = _state.HexAccentSecondary,
                        hexBorder = _state.HexBorder,
                        cornerRadius = _state.CornerRadius,
                        uiScale = _state.UiScale,
                        fontFamilyName = _state.FontFamilyName
                    },
                    wishlistIds = _state.WishlistIds,
                    aiHistory = _state.AiHistory.TakeLast(16).ToList(),
                    items
                };
            }
        }

        private bool TryApplyAccountCode(string rawCode, out string message)
        {
            if (!NorixAccountCodeEngine.TryDecode(rawCode, out var emb, out string err))
            {
                message = err;
                return false;
            }
            lock (_stateLock)
            {
                _state.AccountIdHex = emb.AccountIdHex;
                _state.ThemeId = emb.ThemeId;
                _state.ThemeName = emb.CustomName;
                _state.HexBgVoid = emb.HexBgVoid;
                _state.HexSurface = emb.HexSurface;
                _state.HexAccent = emb.HexAccent;
                _state.HexAccentSecondary = emb.HexAccentSecondary;
                _state.HexBorder = emb.HexBorder;
                _state.CornerRadius = emb.CornerRadius;
                _state.UiScale = emb.UiScale;
                _state.FontFamilyName = emb.FontFamilyName;
                if (!string.IsNullOrWhiteSpace(emb.AiUserName)) _state.AiProfile.UserName = emb.AiUserName;
                _state.WishlistIds = string.IsNullOrWhiteSpace(emb.WishlistCsv)
                    ? new List<string>()
                    : emb.WishlistCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                SaveStateLocked();
            }
            message = $"Hesap geri yüklendi! ({emb.CustomName} • İstek Listesi eşitlendi)";
            return true;
        }

        private object RunMobileAi(string prompt)
        {
            lock (_stateLock)
            {
                if (!string.IsNullOrWhiteSpace(prompt))
                    _state.AiHistory.Add(new NorixAiChatTurn { Role = "user", Text = prompt });

                var ctx = new NorixAiAppContext
                {
                    ActiveThemeName = _state.ThemeName,
                    InstalledCount = _state.Items.Count(i => !string.IsNullOrWhiteSpace(i.AndroidPackage) && IsAndroidPackageInstalled(i.AndroidPackage)),
                    TotalItemCount = _state.Items.Count,
                    UsbConnected = !string.IsNullOrWhiteSpace(_state.ConnectedPcName),
                    UsbSummary = string.IsNullOrWhiteSpace(_state.ConnectedPcName) ? "PC bağlı değil" : $"PC: {_state.ConnectedPcName}",
                    WifiRunning = !string.IsNullOrWhiteSpace(_state.PcServerUrl),
                    WifiUrl = _state.PcServerUrl,
                    KnownItems = _state.Items.Select(i => new NorixAiItemInfo
                    {
                        AppId = i.AppId, Name = i.Name, Kind = i.Kind, Version = i.Version, SizeLabel = i.SizeLabel, Description = i.Description
                    }).ToList()
                };

                var resp = NorixSmartAiEngine.ProcessCommand(prompt, ctx, _state.AiProfile, _state.AiHistory);
                if (resp.Design != null)
                {
                    var d = resp.Design;
                    var (vr, vg, vb) = NorixSmartAiEngine.HslToRgb(d.PrimaryHue, Math.Min(0.32, d.Saturation * 0.50), d.BaseLightness);
                    var (cr, cg, cb) = NorixSmartAiEngine.HslToRgb(d.PrimaryHue, Math.Min(0.36, d.Saturation * 0.56), d.BaseLightness + 0.048);
                    var (ar, ag, ab) = NorixSmartAiEngine.HslToRgb(d.PrimaryHue, d.Saturation, d.AccentLightness);
                    var (a2r, a2g, a2b) = NorixSmartAiEngine.HslToRgb(d.SecondaryHue, Math.Min(0.64, d.Saturation), Math.Min(0.58, d.AccentLightness));
                    var (br, bg, bb) = NorixSmartAiEngine.HslToRgb(d.PrimaryHue, Math.Min(0.42, d.Saturation * 0.68), d.BaseLightness + 0.16);
                    _state.ThemeName = d.Title;
                    _state.HexBgVoid = $"#{vr:X2}{vg:X2}{vb:X2}";
                    _state.HexSurface = $"#{cr:X2}{cg:X2}{cb:X2}";
                    _state.HexAccent = $"#{ar:X2}{ag:X2}{ab:X2}";
                    _state.HexAccentSecondary = $"#{a2r:X2}{a2g:X2}{a2b:X2}";
                    _state.HexBorder = $"#{br:X2}{bg:X2}{bb:X2}";
                    _state.CornerRadius = d.CornerRadius;
                }

                _state.AiHistory.Add(new NorixAiChatTurn { Role = "assistant", Text = resp.Reply, Badges = resp.Badges ?? Array.Empty<string>() });
                SaveStateLocked();
                return new { ok = true, reply = resp.Reply, badges = resp.Badges, followUps = resp.FollowUpSuggestions, state = BuildStatePayload() };
            }
        }

        private async Task<(bool Ok, string Message)> ConnectAndPullCatalogFromPcAsync(string pcUrl)
        {
            try
            {
                string pingJson = await Http.GetStringAsync($"{pcUrl}/api/ping");
                using var pdoc = JsonDocument.Parse(pingJson);
                string pcName = pdoc.RootElement.TryGetProperty("pcName", out var pn) ? (pn.GetString() ?? "PC") : "PC";

                string catJson = await Http.GetStringAsync($"{pcUrl}/api/catalog");
                using var cdoc = JsonDocument.Parse(catJson);
                var pulled = new List<MobileCatalogItem>();
                if (cdoc.RootElement.TryGetProperty("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in arr.EnumerateArray())
                    {
                        pulled.Add(new MobileCatalogItem
                        {
                            AppId = GetStr(el, "appId"),
                            Kind = GetStr(el, "kind", "oyun"),
                            Name = GetStr(el, "name"),
                            Subtitle = GetStr(el, "subtitle"),
                            Developer = GetStr(el, "developer", "Norix Stüdyo"),
                            Version = GetStr(el, "version", "1.0.0"),
                            SizeLabel = GetStr(el, "sizeLabel", "250 MB"),
                            Description = GetStr(el, "description"),
                            BannerFile = GetStr(el, "bannerFile", "banner-aether-sdk.jpg"),
                            IconFile = GetStr(el, "iconFile", "icon-aether-sdk.png"),
                            ApkAvailable = el.TryGetProperty("apkAvailable", out var av) && av.GetBoolean(),
                            ApkUrl = GetStr(el, "apkUrl"),
                            AndroidPackage = GetStr(el, "androidPackage")
                        });
                    }
                }

                lock (_stateLock)
                {
                    _state.PcServerUrl = pcUrl;
                    _state.ConnectedPcName = pcName;
                    if (pulled.Count > 0) _state.Items = pulled;
                    SaveStateLocked();
                }
                return (true, $"PC NORIX LAUNCHER ({pcName}) bağlandı! {pulled.Count} paket eşitlendi.");
            }
            catch (Exception ex)
            {
                return (false, $"PC'ye bağlanılamadı ({pcUrl}): {ex.Message}");
            }
        }

        private async Task<(bool Ok, string Message)> SyncAccountWithPcAsync(string direction)
        {
            string pcUrl;
            string localCode;
            lock (_stateLock) { pcUrl = _state.PcServerUrl; SaveStateLocked(); localCode = _state.AccountCode; }
            if (string.IsNullOrWhiteSpace(pcUrl))
                return (false, "Önce PC NORIX LAUNCHER adresine bağlanmalısın.");

            try
            {
                if (direction == "push")
                {
                    var content = new StringContent(JsonSerializer.Serialize(new { code = localCode }), Encoding.UTF8, "application/json");
                    var resp = await Http.PostAsync($"{pcUrl}/api/account/sync", content);
                    string body = await resp.Content.ReadAsStringAsync();
                    return (resp.IsSuccessStatusCode, resp.IsSuccessStatusCode ? "Android hesabın PC NORIX LAUNCHER'a gönderildi!" : $"Eşitleme hatası: {body}");
                }
                else
                {
                    string json = await Http.GetStringAsync($"{pcUrl}/api/account/code");
                    using var doc = JsonDocument.Parse(json);
                    string pcCode = doc.RootElement.TryGetProperty("code", out var c) ? (c.GetString() ?? string.Empty) : string.Empty;
                    if (TryApplyAccountCode(pcCode, out string msg))
                        return (true, "PC NORIX LAUNCHER hesabın Android'e eşitlendi! " + msg);
                    return (false, msg);
                }
            }
            catch (Exception ex) { return (false, "Hesap eşitleme hatası: " + ex.Message); }
        }

        private async Task<(bool Ok, string Message)> DownloadAndInstallApkAsync(string appId)
        {
            MobileCatalogItem item;
            lock (_stateLock) { item = _state.Items.FirstOrDefault(i => i.AppId.Equals(appId, StringComparison.OrdinalIgnoreCase)); }
            if (item == null) return (false, "Paket bulunamadı.");
            if (string.IsNullOrWhiteSpace(item.ApkUrl))
                return (false, "Bu paket için PC NORIX LAUNCHER → Yayımla sekmesinden henüz .apk eklenmemiş.");

            try
            {
                byte[] apkBytes = await Http.GetByteArrayAsync(item.ApkUrl);
                string baseDir = _activity.GetExternalFilesDir(null)?.AbsolutePath ?? _activity.FilesDir?.AbsolutePath ?? string.Empty;
                string apkDir = Path.Combine(baseDir, "apks");
                Directory.CreateDirectory(apkDir);
                string fileName = $"{item.AppId}.apk";
                string fullPath = Path.Combine(apkDir, fileName);
                await File.WriteAllBytesAsync(fullPath, apkBytes);

                var apkUri = global::Android.Net.Uri.Parse($"content://{NorixApkFileProvider.Authority}/{fileName}");
                var intent = new Intent(Intent.ActionView);
                intent.SetDataAndType(apkUri, "application/vnd.android.package-archive");
                intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
                _activity.RunOnUiThread(() => _activity.StartActivity(intent));
                return (true, $"{item.Name} indirildi; Android kurulum ekranı açılıyor...");
            }
            catch (Exception ex) { return (false, "APK indirme/kurulum hatası: " + ex.Message); }
        }

        private bool IsAndroidPackageInstalled(string packageName)
        {
            try
            {
                return _activity.PackageManager?.GetLaunchIntentForPackage(packageName) != null;
            }
            catch { return false; }
        }

        private bool TryLaunchAndroidApp(string packageName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(packageName)) return false;
                var intent = _activity.PackageManager?.GetLaunchIntentForPackage(packageName);
                if (intent == null) return false;
                intent.AddFlags(ActivityFlags.NewTask);
                _activity.RunOnUiThread(() => _activity.StartActivity(intent));
                return true;
            }
            catch { return false; }
        }

        private void CopyToAndroidClipboard(string text)
        {
            var done = new ManualResetEventSlim(false);
            _activity.RunOnUiThread(() =>
            {
                try
                {
                    if (_activity.GetSystemService(Context.ClipboardService) is ClipboardManager cm)
                        cm.PrimaryClip = ClipData.NewPlainText("NorixAccountCode", text);
                }
                catch { }
                finally { done.Set(); }
            });
            done.Wait(1000);
        }

        private string ReadFromAndroidClipboard()
        {
            string result = string.Empty;
            var done = new ManualResetEventSlim(false);
            _activity.RunOnUiThread(() =>
            {
                try
                {
                    if (_activity.GetSystemService(Context.ClipboardService) is ClipboardManager cm && cm.HasPrimaryClip && cm.PrimaryClip?.ItemCount > 0)
                        result = cm.PrimaryClip.GetItemAt(0)?.CoerceToText(_activity) ?? string.Empty;
                }
                catch { }
                finally { done.Set(); }
            });
            done.Wait(1000);
            return result;
        }

        private byte[] ReadAndroidAsset(string assetPath)
        {
            try
            {
                using var s = _activity.Assets?.Open(assetPath);
                if (s == null) return Array.Empty<byte>();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
            catch { return Array.Empty<byte>(); }
        }

        private static string GetStr(JsonElement el, string prop, string def = "") =>
            el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? def) : def;

        private sealed class LoopReq { public string Method = "GET"; public string Path = "/"; public string Body = string.Empty; }

        private static async Task<LoopReq> ReadRequestAsync(NetworkStream stream)
        {
            var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int hdrEnd = -1;
            while (hdrEnd < 0 && ms.Length < 65536)
            {
                int n = await stream.ReadAsync(buf, 0, buf.Length);
                if (n <= 0) return null;
                ms.Write(buf, 0, n);
                byte[] cur = ms.ToArray();
                for (int i = 0; i <= cur.Length - 4; i++)
                    if (cur[i] == '\r' && cur[i + 1] == '\n' && cur[i + 2] == '\r' && cur[i + 3] == '\n') { hdrEnd = i; break; }
            }
            if (hdrEnd < 0) return null;
            byte[] all = ms.ToArray();
            var lines = Encoding.ASCII.GetString(all, 0, hdrEnd).Split("\r\n");
            var first = lines[0].Split(' ');
            if (first.Length < 2) return null;
            int contentLen = 0;
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(lines[i][15..].Trim(), out contentLen);
            int bodyOff = hdrEnd + 4;
            int got = all.Length - bodyOff;
            while (got < contentLen && contentLen <= 2 * 1024 * 1024)
            {
                int n = await stream.ReadAsync(buf, 0, Math.Min(buf.Length, contentLen - got));
                if (n <= 0) break;
                ms.Write(buf, 0, n);
                got += n;
            }
            byte[] fin = ms.ToArray();
            string body = contentLen > 0 && fin.Length >= bodyOff + contentLen ? Encoding.UTF8.GetString(fin, bodyOff, contentLen) : string.Empty;
            return new LoopReq { Method = first[0].ToUpperInvariant(), Path = first[1], Body = body };
        }

        private static Task WriteJsonAsync(NetworkStream stream, int code, object obj)
        {
            byte[] b = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(obj, JsonOpts));
            return WriteResponseAsync(stream, code, code == 200 ? "OK" : "Error", "application/json; charset=utf-8", b);
        }

        private static async Task WriteResponseAsync(NetworkStream stream, int code, string reason, string contentType, byte[] body)
        {
            string hdr = $"HTTP/1.1 {code} {reason}\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: Content-Type\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(hdr));
            if (body.Length > 0) await stream.WriteAsync(body);
        }

        private static List<MobileCatalogItem> CreateDefaultMobileItems() => new()
        {
            new() { AppId = "kizil-burc", Kind = "oyun", Name = "Kızıl Burç: Gölge Kuşatması", Subtitle = "KULE SAVUNMASI • KAOS MODU", Developer = "Norix Kurucu Stüdyo", Version = "5.4.0", SizeLabel = "842 MB", BannerFile = "banner-kizil-burc.jpg", IconFile = "icon-kizil-burc.png", Description = "Karanlık güçlerin kuşatmasına karşı krallığını savun. Kahramanlar, Sonsuz Dalga ve Kaos Modu!" },
            new() { AppId = "firtina-arena", Kind = "oyun", Name = "Fırtına Ekibi: Taktik Arena", Subtitle = "AKSİYON & TAKIM STRATEJİSİ", Developer = "Özgün Evrenler", Version = "2.0.0", SizeLabel = "2.4 GB", BannerFile = "banner-firtina.jpg", IconFile = "icon-firtina.png", Description = "Fırtına Ekibi kadrosu, şimşek sinerjileri ve mekanik muhafız arenası." },
            new() { AppId = "aetheris-rift", Kind = "oyun", Name = "Aetheris: Yarık Günlükleri", Subtitle = "AÇIK DÜNYA RPG", Developer = "Aether Foundry", Version = "2.4.0", SizeLabel = "14.2 GB", BannerFile = "banner-aetheris.jpg", IconFile = "icon-aetheris.png", Description = "Rünik yüzen adaları keşfet ve kadim silahlar döv." },
            new() { AppId = "core-builder-3d", Kind = "uygulama", Name = "Core Builder 3D", Subtitle = "3B DÜNYA & KARAKTER STÜDYOSU", Developer = "Norix Core Labs", Version = "3.0.1", SizeLabel = "540 MB", BannerFile = "banner-core-builder.jpg", IconFile = "icon-core-builder.png", Description = "3B sahneleri ve .glb karakter modellerini çevrimdışı düzenle." },
            new() { AppId = "norix-engine-sdk", Kind = "uygulama", Name = "Nori v1.2.3 OmniPlatform SDK", Subtitle = "EVRENSEL YEREL MOTOR", Developer = "Norixium Systems", Version = "1.2.3", SizeLabel = "145 MB", BannerFile = "banner-aether-sdk.jpg", IconFile = "icon-aether-sdk.png", Description = "PC ve Android ortak Nori v1.2.3 çekirdek motor tabanı." },
            new() { AppId = "kuantum-harita", Kind = "uygulama", Name = "Kuantum Harita", Subtitle = "EVREN & HARİTA ATÖLYESİ", Developer = "Aether Foundry", Version = "3.1.0", SizeLabel = "210 MB", BannerFile = "banner-kuantum-harita.jpg", IconFile = "icon-kuantum-harita.png", Description = "Kurgusal evren haritalarını ve karakter kartlarını düzenle." }
        };

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
        }
    }
}
