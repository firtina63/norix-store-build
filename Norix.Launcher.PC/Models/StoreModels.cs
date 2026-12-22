using System;
using System.Collections.Generic;
using Norix.Engine.Core;
using Norix.Engine.UI;

namespace Norix.Store.PC.Models
{
    public sealed class StoreItem
    {
        public string AppId { get; set; } = string.Empty;
        public string Kind { get; set; } = "oyun";
        public string Name { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string Developer { get; set; } = "Norix Kurucu Stüdyo";
        public string Version { get; set; } = "1.0.0";
        public string InstalledVersion { get; set; }
        public bool Installed { get; set; }
        public bool HasUpdate { get; set; }
        public string SizeLabel { get; set; } = "250 MB";
        public string LastPlayedLabel { get; set; } = "Hazır";
        public List<string> Platforms { get; set; } = new() { "PC", "APK" };
        public string BannerFile { get; set; } = "banner-aether-sdk.jpg";
        public string IconFile { get; set; } = "icon-aether-sdk.png";
        public string Description { get; set; } = string.Empty;
        public string CodeSnippet { get; set; } = string.Empty;
        public string WinSourcePath { get; set; }
        public string ApkSourcePath { get; set; }
        public string AndroidPackageName { get; set; } = string.Empty;
        public string InstalledExePath { get; set; }
        public List<NorixChangelogEntry> Updates { get; set; } = new();
    }

    public sealed class LibraryFolder
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<string> ItemIds { get; set; } = new();
    }

    public sealed class SavedCustomizationProfile
    {
        public string Id { get; set; } = "sav-" + Guid.NewGuid().ToString("N")[..8];
        public string Name { get; set; } = "Özel Tasarım";
        public string VersionTag { get; set; } = string.Empty;
        public string SavedAt { get; set; } = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        public string Source { get; set; } = "Kaydedilen";
        public bool IsBuiltInHistory { get; set; }
        public NorixAppearanceConfig Appearance { get; set; } = NorixAppearanceConfig.CreateClassicV50Look();
    }

    public sealed class StorePreferences
    {
        public NorixAppearanceConfig Appearance { get; set; } = NorixAppearanceConfig.CreateClassicV50Look();
        public string InstallRoot { get; set; } = NorixInstallerEngine.GetDefaultInstallRoot();
        public int WifiPort { get; set; } = 4646;
        public bool UsbAutoSync { get; set; } = true;
        public string AccountIdHex { get; set; } = string.Empty;
        public string AccountCode { get; set; } = string.Empty;
    }

    /// <summary>
    /// 359 haneli Hesap Koduna bağlı tam hesap profili.
    /// NOT: Oyun/uygulama kurulu veya silinmiş durumları (Installed) bu profile BİLEREK dahil edilmez — tamamen bağımsızdır!
    /// </summary>
    public sealed class AccountProfileRecord
    {
        public string AccountIdHex { get; set; } = string.Empty;
        public string ActiveCode { get; set; } = string.Empty;
        public long UpdatedUnix { get; set; }
        public NorixAppearanceConfig Appearance { get; set; } = NorixAppearanceConfig.CreateClassicV50Look();
        public List<SavedCustomizationProfile> SavedCustomizations { get; set; } = new();
        public List<LibraryFolder> Folders { get; set; } = new();
        public List<string> WishlistIds { get; set; } = new();
        public NorixAiUserProfile AiProfile { get; set; } = new();
        public int WifiPort { get; set; } = 4646;
        public bool UsbAutoSync { get; set; } = true;
    }

    public sealed class CoreVersionEntry
    {
        public string Version { get; init; } = string.Empty;
        public string Badge { get; init; } = string.Empty;
        public string Date { get; init; } = string.Empty;
        public string[] Changes { get; init; } = Array.Empty<string>();
    }
}
