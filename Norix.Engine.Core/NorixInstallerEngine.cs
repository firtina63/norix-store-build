using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace Norix.Engine.Core
{
    public sealed class NorixInstallResult
    {
        public bool Success { get; init; }
        public string InstallDirectory { get; init; } = string.Empty;
        public string ExecutablePath { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
    }

    public static class NorixInstallerEngine
    {
        public static string GetDefaultInstallRoot() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "NorixApps");

        public static Task<NorixInstallResult> InstallWindowsPackageAsync(string appId, string sourceFilePath, string executableName, string installRoot = null)
        {
            return Task.Run(() =>
            {
                var root = string.IsNullOrWhiteSpace(installRoot) ? GetDefaultInstallRoot() : installRoot;
                var targetDir = Path.Combine(root, appId);
                Directory.CreateDirectory(targetDir);
                string resolvedExe = Path.Combine(targetDir, string.IsNullOrWhiteSpace(executableName) ? $"{appId}.exe" : executableName);

                if (!string.IsNullOrWhiteSpace(sourceFilePath) && File.Exists(sourceFilePath))
                {
                    if (sourceFilePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        ZipFile.ExtractToDirectory(sourceFilePath, targetDir, overwriteFiles: true);
                        if (!File.Exists(resolvedExe))
                        {
                            var foundExe = Directory.GetFiles(targetDir, "*.exe", SearchOption.AllDirectories).FirstOrDefault();
                            if (!string.IsNullOrEmpty(foundExe)) resolvedExe = foundExe;
                        }
                    }
                    else
                    {
                        var dest = Path.Combine(targetDir, Path.GetFileName(sourceFilePath));
                        File.Copy(sourceFilePath, dest, overwrite: true);
                        if (dest.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) resolvedExe = dest;
                    }
                }

                return new NorixInstallResult
                {
                    Success = true,
                    InstallDirectory = targetDir,
                    ExecutablePath = resolvedExe,
                    Message = File.Exists(resolvedExe) ? "Paket kuruldu ve başlatılmaya hazır." : "Kurulum klasörü hazırlandı (özel .exe/.zip paketi Yayımla sekmesinden bağlanabilir)."
                };
            });
        }

        public static bool UninstallWindowsPackage(string appId, string installRoot = null)
        {
            var root = string.IsNullOrWhiteSpace(installRoot) ? GetDefaultInstallRoot() : installRoot;
            var targetDir = Path.Combine(root, appId);
            if (!Directory.Exists(targetDir)) return false;
            Directory.Delete(targetDir, recursive: true);
            return true;
        }

        public static bool LaunchExecutable(string exePath, out string statusMessage)
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                statusMessage = "Kurulu .exe dosyası henüz bağlanmadı; Yayımla sekmesinden ekleyebilirsin.";
                return false;
            }
            Process.Start(new ProcessStartInfo { FileName = exePath, WorkingDirectory = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory, UseShellExecute = true });
            statusMessage = "Uygulama başlatıldı.";
            return true;
        }
    }
}
