using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Norixium.Network;

namespace Norix.Engine.Core
{
    /// <summary>
    /// PC (NORIX LAUNCHER) <-> Android (NORIX STORE) çift yönlü LAN Wi-Fi eşitleme ve APK dağıtım sunucusu.
    /// - GET /api/ping            -> Bağlantı ve Nori v1.2.3 bilgisi
    /// - GET /api/catalog         -> PC'deki canlı oyun/uygulama kataloğu + APK indirme yolları
    /// - GET /api/account/code    -> PC'nin güncel 359 haneli Hesap Kodu
    /// - POST /api/account/sync   -> Android'den gelen 359 haneli Hesap Kodunu PC'ye iletir
    /// - GET /assets/{file}       -> Oyun/uygulama kapak ve 3B ikonları
    /// - GET /packages/...        -> Android .apk paket akışı
    /// - GET / veya /mobile       -> Android tarayıcısından anında açılabilen Norix Store Mobil Arayüzü
    /// </summary>
    public sealed class NorixLanSyncServer : IDisposable
    {
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private string _rootDir = string.Empty;
        private string _assetsDir = string.Empty;
        private string _mobileHtmlPath = string.Empty;

        public Func<string> CatalogJsonProvider { get; set; }
        public Func<string> AccountCodeProvider { get; set; }
        public Func<string, (bool Ok, string Message)> AccountCodeReceiver { get; set; }

        public bool IsRunning { get; private set; }
        public int Port { get; private set; } = 4646;
        public string ActiveUrl { get; private set; } = string.Empty;
        public int ConnectedRequestsCount { get; private set; }
        public DateTime? LastAndroidSyncAt { get; private set; }

        public string Start(string serveDirectory, int port = 4646, string assetsDirectory = null, string mobileHtmlPath = null)
        {
            if (IsRunning) return ActiveUrl;
            _rootDir = Path.GetFullPath(string.IsNullOrWhiteSpace(serveDirectory) ? AppContext.BaseDirectory : serveDirectory);
            Directory.CreateDirectory(_rootDir);
            _assetsDir = !string.IsNullOrWhiteSpace(assetsDirectory) && Directory.Exists(assetsDirectory)
                ? Path.GetFullPath(assetsDirectory)
                : Path.Combine(AppContext.BaseDirectory, "Assets");
            _mobileHtmlPath = mobileHtmlPath ?? Path.Combine(_assetsDir, "mobile-companion.html");

            Port = port;
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            IsRunning = true;
            string ip = GetLocalIPv4();
            ActiveUrl = $"http://{ip}:{port}";

            // Nori v1.2.3 UDP LAN Discovery yayını: Android Norix Store bu PC'yi otomatik bulur!
            try
            {
                string pcName = Environment.MachineName;
                NorixKernel.Current.LanDiscovery.StartAdvertising(() => new LanSessionBeacon(
                    SessionId: $"norix-pc-{pcName}",
                    Title: $"NORIX LAUNCHER ({pcName})",
                    HostAddress: ip,
                    TcpPort: port,
                    CurrentPeers: ConnectedRequestsCount,
                    MaxPeers: 32,
                    Metadata: $"NorixLauncher|{NorixVersion.Display}|Nori-{NorixKernel.Current.FoundationVersion}"));
            }
            catch { }

            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
            return ActiveUrl;
        }

        public void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;
            try { NorixKernel.Current.LanDiscovery.Stop(); } catch { }
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
            ActiveUrl = string.Empty;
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
                    var req = await ReadHttpRequestAsync(stream);
                    if (req == null) return;

                    ConnectedRequestsCount++;
                    string method = req.Method;
                    string pathOnly = Uri.UnescapeDataString(req.Path.Split('?')[0]);

                    if (method == "OPTIONS")
                    {
                        await WriteTextResponseAsync(stream, 204, "No Content", "text/plain", string.Empty);
                        return;
                    }

                    // 1. /api/ping
                    if (pathOnly.Equals("/api/ping", StringComparison.OrdinalIgnoreCase))
                    {
                        LastAndroidSyncAt = DateTime.Now;
                        string json = JsonSerializer.Serialize(new
                        {
                            ok = true,
                            app = "NORIX LAUNCHER",
                            version = NorixVersion.Display,
                            noriVersion = NorixKernel.Current.FoundationVersion,
                            pcName = Environment.MachineName,
                            url = ActiveUrl,
                            port = Port
                        });
                        await WriteTextResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", json);
                        return;
                    }

                    // 2. /api/catalog
                    if (pathOnly.Equals("/api/catalog", StringComparison.OrdinalIgnoreCase))
                    {
                        LastAndroidSyncAt = DateTime.Now;
                        string json = CatalogJsonProvider?.Invoke() ?? "{\"items\":[]}";
                        await WriteTextResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", json);
                        return;
                    }

                    // 3. /api/account/code
                    if (pathOnly.Equals("/api/account/code", StringComparison.OrdinalIgnoreCase))
                    {
                        LastAndroidSyncAt = DateTime.Now;
                        string code = AccountCodeProvider?.Invoke() ?? string.Empty;
                        string json = JsonSerializer.Serialize(new { ok = !string.IsNullOrEmpty(code), code });
                        await WriteTextResponseAsync(stream, 200, "OK", "application/json; charset=utf-8", json);
                        return;
                    }

                    // 4. POST /api/account/sync
                    if (method == "POST" && pathOnly.Equals("/api/account/sync", StringComparison.OrdinalIgnoreCase))
                    {
                        LastAndroidSyncAt = DateTime.Now;
                        string incomingCode = string.Empty;
                        try
                        {
                            using var doc = JsonDocument.Parse(req.Body);
                            if (doc.RootElement.TryGetProperty("code", out var prop))
                                incomingCode = prop.GetString() ?? string.Empty;
                        }
                        catch { incomingCode = req.Body.Trim(); }

                        var res = AccountCodeReceiver?.Invoke(incomingCode) ?? (false, "PC alıcısı bağlı değil.");
                        string json = JsonSerializer.Serialize(new { ok = res.Ok, message = res.Message });
                        await WriteTextResponseAsync(stream, res.Ok ? 200 : 400, res.Ok ? "OK" : "Bad Request", "application/json; charset=utf-8", json);
                        return;
                    }

                    // 5. /assets/{file} -> PC kapak ve ikonları
                    if (pathOnly.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase) || pathOnly.StartsWith("/media/", StringComparison.OrdinalIgnoreCase))
                    {
                        string fileName = Path.GetFileName(pathOnly);
                        string fullAsset = Path.Combine(_assetsDir, fileName);
                        if (File.Exists(fullAsset))
                        {
                            await WriteFileResponseAsync(stream, fullAsset, GetMime(fullAsset));
                            return;
                        }
                    }

                    // 6. / veya /mobile -> Yerleşik Norix Store Mobil Arayüzü!
                    if (pathOnly == "/" || pathOnly.Equals("/mobile", StringComparison.OrdinalIgnoreCase) || pathOnly.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrWhiteSpace(_mobileHtmlPath) && File.Exists(_mobileHtmlPath))
                        {
                            await WriteFileResponseAsync(stream, _mobileHtmlPath, "text/html; charset=utf-8");
                            return;
                        }
                    }

                    // 7. Dosya / .apk / catalog.nrx.json akışı (_rootDir içinden)
                    string rel = pathOnly.TrimStart('/');
                    if (string.IsNullOrEmpty(rel)) rel = "catalog.nrx.json";
                    string fullPath = Path.GetFullPath(Path.Combine(_rootDir, rel.Replace('/', Path.DirectorySeparatorChar)));

                    if (!fullPath.StartsWith(_rootDir, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
                    {
                        await WriteTextResponseAsync(stream, 404, "Not Found", "application/json; charset=utf-8", "{\"error\":\"Dosya bulunamadı\"}");
                        return;
                    }

                    await WriteFileResponseAsync(stream, fullPath, GetMime(fullPath));
                }
                catch { }
            }
        }

        private sealed class SimpleHttpRequest
        {
            public string Method { get; init; } = "GET";
            public string Path { get; init; } = "/";
            public string Body { get; init; } = string.Empty;
        }

        private static async Task<SimpleHttpRequest> ReadHttpRequestAsync(NetworkStream stream)
        {
            var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int headerEnd = -1;
            int contentLength = 0;

            while (headerEnd < 0 && ms.Length < 65536)
            {
                int n = await stream.ReadAsync(buf, 0, buf.Length);
                if (n <= 0) return null;
                ms.Write(buf, 0, n);
                byte[] cur = ms.ToArray();
                headerEnd = FindHeaderEnd(cur);
            }

            if (headerEnd < 0) return null;
            byte[] all = ms.ToArray();
            string headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
            var lines = headerText.Split("\r\n");
            if (lines.Length == 0) return null;
            var first = lines[0].Split(' ');
            if (first.Length < 2) return null;

            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(lines[i][15..].Trim(), out contentLength);
            }

            int bodyOffset = headerEnd + 4;
            int alreadyRead = all.Length - bodyOffset;
            while (alreadyRead < contentLength && contentLength <= 2 * 1024 * 1024)
            {
                int n = await stream.ReadAsync(buf, 0, Math.Min(buf.Length, contentLength - alreadyRead));
                if (n <= 0) break;
                ms.Write(buf, 0, n);
                alreadyRead += n;
            }

            byte[] finalBytes = ms.ToArray();
            string body = contentLength > 0 && finalBytes.Length >= bodyOffset + contentLength
                ? Encoding.UTF8.GetString(finalBytes, bodyOffset, contentLength)
                : string.Empty;

            return new SimpleHttpRequest { Method = first[0].ToUpperInvariant(), Path = first[1], Body = body };
        }

        private static int FindHeaderEnd(byte[] data)
        {
            for (int i = 0; i <= data.Length - 4; i++)
                if (data[i] == '\r' && data[i + 1] == '\n' && data[i + 2] == '\r' && data[i + 3] == '\n') return i;
            return -1;
        }

        private static async Task WriteTextResponseAsync(NetworkStream stream, int code, string reason, string contentType, string body)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
            string hdr = $"HTTP/1.1 {code} {reason}\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: Content-Type\r\nContent-Type: {contentType}\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(hdr));
            if (bytes.Length > 0) await stream.WriteAsync(bytes);
        }

        private static async Task WriteFileResponseAsync(NetworkStream stream, string fullPath, string mime)
        {
            var info = new FileInfo(fullPath);
            string extra = fullPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
                ? $"Content-Disposition: attachment; filename=\"{info.Name}\"\r\n"
                : string.Empty;
            string hdr = $"HTTP/1.1 200 OK\r\nAccess-Control-Allow-Origin: *\r\n{extra}Content-Type: {mime}\r\nContent-Length: {info.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(hdr));
            using var fs = File.OpenRead(fullPath);
            await fs.CopyToAsync(stream);
        }

        private static string GetMime(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext switch
            {
                ".json" => "application/json; charset=utf-8",
                ".html" => "text/html; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".js" => "application/javascript; charset=utf-8",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".ico" => "image/x-icon",
                ".apk" => "application/vnd.android.package-archive",
                _ => "application/octet-stream"
            };
        }

        public static string GetLocalIPv4()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork) return ua.Address.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }

        public void Dispose() => Stop();
    }
}
