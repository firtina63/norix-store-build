using System.IO;
using System.Diagnostics;

namespace Norixium.Shell.Host;

/// <summary>
/// Sifir harici NuGet paketiyle NorixiumLocalHttpServer uzerindeki hot-reload HTML/CSS/JS/WebGL
/// arayuzunu cercevesiz yerel uygulama penceresi (--app) olarak baslatip yoneten kabuk sinifi.
/// </summary>
public sealed class NorixiumHybridWebHost : IDisposable
{
    private Process? _windowProcess;
    private readonly string _profileDir;

    public bool IsRunning => _windowProcess is not null && !_windowProcess.HasExited;
    public string? ActiveUrl { get; private set; }

    public NorixiumHybridWebHost(string? profileDir = null)
    {
        _profileDir = profileDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Norixium", "HybridWebProfile");
        Directory.CreateDirectory(_profileDir);
    }

    public static string? FindAppModeBrowser()
    {
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string[] candidates =
        {
            Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe")
        };
        foreach (string c in candidates)
        {
            if (File.Exists(c)) return c;
        }
        return null;
    }

    public bool LaunchAppWindow(string url, int width = 1360, int height = 860)
    {
        if (string.IsNullOrWhiteSpace(url)) throw new ArgumentException("URL cannot be empty.", nameof(url));
        CloseWindow();

        string? browser = FindAppModeBrowser();
        ActiveUrl = url;
        if (browser is not null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = browser,
                Arguments = $"--app=\"{url}\" --user-data-dir=\"{_profileDir}\" --window-size={width},{height} --disable-features=TranslateUI",
                UseShellExecute = false
            };
            _windowProcess = Process.Start(psi);
            return _windowProcess is not null;
        }

        // Son yedek: sistem varsayilan tarayicisi
        Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        return true;
    }

    public void CloseWindow()
    {
        if (_windowProcess is null) return;
        try
        {
            if (!_windowProcess.HasExited)
            {
                _windowProcess.CloseMainWindow();
                if (!_windowProcess.WaitForExit(1500))
                    _windowProcess.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Pencere kullanici tarafindan zaten kapatilmis olabilir
        }
        finally
        {
            _windowProcess.Dispose();
            _windowProcess = null;
        }
    }

    public void Dispose() => CloseWindow();
}
