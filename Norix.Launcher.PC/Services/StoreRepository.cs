using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Norix.Engine.Core;
using Norix.Engine.UI;
using Norix.Store.PC.Models;

namespace Norix.Store.PC.Services
{
    public sealed class StoreRepository
    {
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public List<StoreItem> Items { get; private set; }
        public List<LibraryFolder> Folders { get; private set; }
        public List<SavedCustomizationProfile> SavedCustomizations { get; private set; }
        public List<string> WishlistIds { get; private set; }
        public StorePreferences Prefs { get; private set; }
        public NorixAiUserProfile AiProfile { get; private set; }
        public List<NorixAiChatTurn> AiHistory { get; private set; }

        public string AssetsDir => Path.Combine(AppContext.BaseDirectory, "Assets");
        public string EngineSourcesDir => Path.Combine(AppContext.BaseDirectory, "EngineSources");

        /// <summary>
        /// Uygulama klasörü silinip yeniden kurulsa bile 359 haneli Hesap Kodlarının
        /// bilgisayarda kalıcı olarak tanınmasını sağlayan kalıcı hesap kayıt dosyası.
        /// </summary>
        private static string SharedAccountRegistryPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "NorixApps", ".norix_accounts", "accounts_registry.json");

        public static List<SavedCustomizationProfile> GetHistoryThemes() => new()
        {
            new SavedCustomizationProfile
            {
                Id = "hist-classic-v50",
                Name = "Klasik Tema (v5.0 Görünümü)",
                VersionTag = "v5.0",
                SavedAt = "Orijinal Sürüm",
                Source = "Klasik Çekirdek",
                IsBuiltInHistory = true,
                Appearance = NorixAppearanceConfig.CreateClassicV50Look()
            },
            new SavedCustomizationProfile
            {
                Id = "hist-obsidian-v52",
                Name = "Obsidyen (v5.2 Görünümü)",
                VersionTag = "v5.2",
                SavedAt = "Hazır Sürüm",
                Source = "Geçmiş Tema",
                IsBuiltInHistory = true,
                Appearance = NorixAppearanceConfig.CreateObsidianV52Look()
            },
            new SavedCustomizationProfile
            {
                Id = "hist-matte-v51",
                Name = "Mat Gece (v5.1 Görünümü)",
                VersionTag = "v5.1",
                SavedAt = "Hazır Sürüm",
                Source = "Geçmiş Tema",
                IsBuiltInHistory = true,
                Appearance = NorixAppearanceConfig.CreateMatteV51Look()
            },
            new SavedCustomizationProfile
            {
                Id = "hist-glitch-v50",
                Name = "Işık Sızıntısı (v5.0 Hata Efekti)",
                VersionTag = "v5.0 Efekt",
                SavedAt = "Efekt Sürümü",
                Source = "Buzlu Cam Efekti",
                IsBuiltInHistory = true,
                Appearance = NorixAppearanceConfig.CreateGlitchEffectLook()
            }
        };

        public static readonly CoreVersionEntry[] CoreUpdates =
        {
            new()
            {
                Version = "v5.7.0.1 (Güncel)", Badge = "DERLEME DÜZELTMESİ", Date = "23.12.2026",
                Changes = new[]
                {
                    "PC tarafındaki MainWindow.HomeAndStoreViews.cs dosyasında Wi-Fi durum metnindeki satır sonu kaçış hatası (CS1519 / CS1022) giderildi.",
                    "Android NorixApkFileProvider.cs içinde System.Uri ve Android.Net.Uri çakışma riski önlendi."
                }
            },
            new()
            {
                Version = "v5.7.0", Badge = "NORIX LAUNCHER + NORI v1.2.3 + ANDROID NORIX STORE", Date = "23.12.2026",
                Changes = new[]
                {
                    "Masaüstü uygulaması tüm özelliklerini koruyarak 'NORIX LAUNCHER' adıyla yenilendi (Android tarafı 'Norix Store' olarak çalışır).",
                    "Hem PC (NORIX LAUNCHER) hem Android (NORIX STORE) ortak motor tabanı en güncel Nori v1.2.3 OmniPlatform ApexStudio çekirdeğine yükseltildi (Norixium.HybridAI DiagnosticsHub, TokenAuthority, LAN Auto-Discovery dahil).",
                    "Bağlı Android 'Norix Store' uygulaması eklendi: aynı Nori v1.2.3 çekirdeği, aynı 359 haneli Hesap Kodu, İstek Listesi, Temalar, Norix AI v3.5 ve PC'den Wi-Fi üzerinden doğrudan .apk indirme/kurma desteği.",
                    "PC Wi-Fi sunucusu tam REST API (/api/ping, /api/catalog, /api/account/code, /api/account/sync), UDP otomatik PC keşfi ve tarayıcıdan anında açılabilen mobil eşlikçi ekranıyla güçlendirildi."
                }
            },
            new()
            {
                Version = "v5.6.2", Badge = "TAM EKRAN OYUNLAR & YAZI STİLİ STÜDYOSU", Date = "14.12.2026",
                Changes = new[]
                {
                    "Ana Ekran üst çubuğundaki 'OYUNLAR' düğmesi sağdaki arama kutusunun hemen soluna taşındı; tıklandığında sol menüyü gizleyerek tam ekran yeni Oyun Vitrini açılır ve sol üstteki 'ANA SAYFA' düğmesiyle geri dönülür.",
                    "Ayarlar → Özelleştirme ekranında 'Daha Fazla Tema Seçeneği' başlığının üstüne kaydırmasız yatay özelleştirme şeridi ve en sağa 'Yazı Stili' eklendi.",
                    "Hazır Temalar boyutunda açılan yeni 'Yazı Stili Stüdyosu' eklendi: Windows'taki tüm kurulu yazı tipleri + binlerce sanallaştırılmış kalınlık/eğiklik/genişlik kombinasyonu ile uygulamadaki tüm yazılar canlı olarak değiştirilebilir.",
                    "Klasik Ayar seçildiğinde yazı tipi, kalınlık, eğiklik ve genişlik de klasik Segoe UI ayarına sıfırlanır."
                }
            },
            new()
            {
                Version = "v5.6.1", Badge = "İSTEK LİSTESİ & YENİ YERLEŞİM", Date = "14.12.2026",
                Changes = new[]
                {
                    "Oyunlar ve Uygulamalar bölümündeki Kütüphane, Yayımla ve USB Master sekmeleri kaldırıldı; bu bölüm artık sade mağaza odaklı çalışır.",
                    "Ana Ekran üst çubuğundaki Kütüphane bağlantısı artık Kütüphane & Kitaplık ekranını doğrudan Ana Ekran içinde açar; Mağaza yerine şimdilik pasif duran 'OYUNLAR' başlığı eklendi.",
                    "Sol alttaki NORIX-MASTER (USB Master) kartına tıklandığında 'USB MASTER' ve 'YAYIMLA' sekmelerini barındıran bağımsız sayfa açılır.",
                    "Kaydedilenler bölümünde Özelleştirme'nin sağına Play Store mantığında çalışan, hesaba ve hesap koduna bağlı 'İstek Listesi' (üstte Oyunlar, altta Uygulamalar) eklendi."
                }
            },
            new()
            {
                Version = "v5.6.0.2", Badge = "HESAP KODU & SADE GÖRÜNÜM", Date = "14.12.2026",
                Changes = new[]
                {
                    "Sistem Ayarları solundaki Hesap Kodu alanı sadeleştirildi: kod önizleme siyah ekranı ve 'Yeni Hesap Kodu Üret' düğmesi kaldırıldı; 'Kodu Kopyala', 'Yapıştır' ve 'Hesabı Geri Yükle' düğmeleri düzenlendi.",
                    "Sol üstteki logo altında sürüm etiketi yalnızca ortadaki iki sayı (6.0) görünecek şekilde sadeleştirildi."
                }
            },
            new()
            {
                Version = "v5.6.0.1", Badge = "HESAP KODU + YENİ DÜZEN + DÜZELTME", Date = "14.12.2026",
                Changes = new[]
                {
                    "Ayarlar → Özelleştirme ekranındaki 1.304 tema kataloğunun WPF Template çökmesi (uygulamanın kapanması) tamamen giderildi; genel hata kalkanı eklendi.",
                    "359 haneli (büyük/küçük harf, rakam, geometrik şekil ve Roma rakamı karışık) benzersiz Norix Hesap Kodu sistemi Sistem Ayarları soluna eklendi — tüm temalar, klasörler, ayarlar ve AI hafızası kodla geri gelir; oyun/uygulama kurulu durumu bağımsız kalır.",
                    "Norix Store → Özelleştirme'de Klasik Ayar yanına doğrudan 'Uygula' düğmesi eklendi; 'Kaydet' düğmesi artık yalnızca Kaydedilen Temalar kitaplığına kaydeder.",
                    "4 basamaklı yeni sürüm sistemine (5.6.0.1) geçildi: 1. sayı kalıcı (5), 2. sayı ciddi büyük güncellemeler (6), 3. sayı arayüz/düzen güncellemeleri (0), 4. sayı ise kod/hata/hafif güncellemelerde görünür (.1).",
                    "Oyunlar/Uygulamalar'daki Yama Notları kaldırılıp Norix Store altına tam genişlikli 'Yama Notları' şeridi ve ortadan ikiye bölünmüş (Sol: Oyun/Uygulama, Sağ: Norix Store) ekran olarak taşındı; sağ panel 'Güncellemeler' olarak yenilendi.",
                    "Ana Ekran üst çubuğunda 'Norixium Konsol' yerine ortak çalışan 'Ayarlar' eklendi; 'Yama Notları' ve 'Ayarlar' sol menüde Ana Ekran seçili kalacak şekilde kendi detay ekranlarında açılır.",
                    "Ana Ekran en altına en son güncellenen oyun ve uygulamaları soldan sağa sıralayan yatay 'Güncellemeler' şeridi eklendi.",
                    "Sistem Ayarları'ndaki 'Windows Kurulum Klasörü' alanı 'İndirilen Uygulamalar' olarak yenilendi ve sağ tarafına doğrudan klasör seçici 'Seç' düğmesi eklendi."
                }
            },
            new()
            {
                Version = "v5.5.0", Badge = "NORIXIUM APEX + AI v3.5", Date = "14.12.2026",
                Changes = new[]
                {
                    "Norixium v1.0 Apex Evrensel Taban (8 proje, sıfır harici paket) tam entegre edildi: NorixiumKernel, çökme-korumalı .bak kurtarmalı NorixiumVault, 64 kanallı DSP NorixiumAudioEngine, DWM Mica/Acrylic destekli NorixiumShellWindow ve COM .lnk NorixiumShortcutService.",
                    "Norix AI v3.5 (Bilişsel Yapay Zeka) geliştirildi ve her sayfadan Ctrl+K ile açılan kayan sohbet çekmecesi eklendi."
                }
            },
            new()
            {
                Version = "v5.4.0", Badge = "DIRECTX GPU MOTORU", Date = "13.12.2026",
                Changes = new[]
                {
                    "DirectX GPU hızlandırmalı WPF arayüz motoruna geçildi; yeni sinematik Ana Ekran, SVG vektör ikonlar ve 60 FPS sanallaştırılmış 1.304 tema kataloğu eklendi."
                }
            },
            new()
            {
                Version = "v5.3.0", Badge = "ÖZELLEŞTİRME & TASLAK", Date = "13.12.2026",
                Changes = new[]
                {
                    "Kaydetmeden çıkış koruması, Geçmiş Temalar / Özel Temalar / Kaydedilen Temalar üçlü düzeni ve Klasik Ayar eklendi."
                }
            },
            new()
            {
                Version = "v5.0.0", Badge = "YEREL MOTOR", Date = "12.12.2026",
                Changes = new[]
                {
                    "İlk yerel çekirdek, .NRXPKG paketleme ve NORIX-MASTER USB protokolü oluşturuldu."
                }
            }
        };

        public StoreRepository()
        {
            var vault = NorixKernel.Current.Vault;
            Items = vault.Get<List<StoreItem>>("apps", "norix_items_v550") ?? CreateDefaultItems();
            Folders = vault.Get<List<LibraryFolder>>("apps", "norix_folders_v550") ?? CreateDefaultFolders();
            SavedCustomizations = vault.Get<List<SavedCustomizationProfile>>("configs", "norix_saved_custom_v550") ?? new List<SavedCustomizationProfile>();
            WishlistIds = vault.Get<List<string>>("configs", "norix_wishlist_v561") ?? new List<string>();
            Prefs = vault.Get<StorePreferences>("configs", "norix_prefs_v550") ?? new StorePreferences();
            AiProfile = vault.Get<NorixAiUserProfile>("configs", "norix_ai_profile_v550") ?? new NorixAiUserProfile();
            AiHistory = vault.Get<List<NorixAiChatTurn>>("configs", "norix_ai_history_v550") ?? new List<NorixAiChatTurn>();
            if (Prefs.Appearance == null) Prefs.Appearance = NorixAppearanceConfig.CreateClassicV50Look();

            EnsureAccountCodeInitialized();
        }

        private void EnsureAccountCodeInitialized()
        {
            if (string.IsNullOrWhiteSpace(Prefs.AccountIdHex) || Prefs.AccountIdHex.Length != 16)
                Prefs.AccountIdHex = NorixAccountCodeEngine.CreateNewAccountIdHex();

            if (string.IsNullOrWhiteSpace(Prefs.AccountCode) || Prefs.AccountCode.Length != NorixAccountCodeEngine.CodeLength)
            {
                Prefs.AccountCode = BuildCurrentAccountCode();
                PersistAccountRecordToRegistries();
            }
        }

        public string BuildCurrentAccountCode()
        {
            var a = Prefs.Appearance ?? NorixAppearanceConfig.CreateClassicV50Look();
            var embedded = new NorixAccountEmbeddedState
            {
                AccountIdHex = Prefs.AccountIdHex,
                UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                ThemeId = a.ThemeId,
                CustomName = a.CustomName,
                UseCustomColors = a.UseCustomColors,
                HexBgVoid = a.HexBgVoid,
                HexBgSidebar = a.HexBgSidebar,
                HexSurface = a.HexSurface,
                HexAccent = a.HexAccent,
                HexAccentSecondary = a.HexAccentSecondary,
                HexBorder = a.HexBorder,
                BackdropStyle = a.BackdropStyle,
                BorderTexture = a.BorderTexture,
                GlowStrength = a.GlowStrength,
                CornerRadius = a.CornerRadius,
                PanelOpacity = a.PanelOpacity,
                ParticleDensity = a.ParticleDensity,
                LightAngle = a.LightAngle,
                BackdropDim = a.BackdropDim,
                BorderThickness = a.BorderThickness,
                SidebarDepth = a.SidebarDepth,
                FrostHighlightEffect = a.FrostHighlightEffect,
                WindowBackdrop = a.WindowBackdrop,
                FontFamilyName = a.FontFamilyName,
                FontWeightName = a.FontWeightName,
                FontStyleName = a.FontStyleName,
                FontStretchName = a.FontStretchName,
                CardDensity = a.CardDensity,
                UiScale = a.UiScale,
                SoundEnabled = a.SoundEnabled,
                SoundProfile = a.SoundProfile,
                WifiPort = Prefs.WifiPort,
                UsbAutoSync = Prefs.UsbAutoSync,
                AiUserName = AiProfile?.UserName ?? string.Empty,
                WishlistCsv = string.Join(",", (WishlistIds ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase))
            };
            return NorixAccountCodeEngine.Encode(embedded);
        }

        public void Save()
        {
            EnsureAccountCodeInitialized();
            // Mevcut hesabın son halini hem yerel kasa hem kalıcı hesap deposuna yaz (AccountId sabit kalır!)
            PersistAccountRecordToRegistries();

            var vault = NorixKernel.Current.Vault;
            vault.Set("apps", "norix_items_v550", Items);
            vault.Set("apps", "norix_folders_v550", Folders);
            vault.Set("configs", "norix_saved_custom_v550", SavedCustomizations);
            vault.Set("configs", "norix_wishlist_v561", WishlistIds);
            vault.Set("configs", "norix_prefs_v550", Prefs);
            vault.Set("configs", "norix_ai_profile_v550", AiProfile);
            vault.Set("configs", "norix_ai_history_v550", AiHistory.TakeLast(24).ToList());
        }

        /// <summary>
        /// Yeni benzersiz 359 haneli hesap kodu oluşturur (mevcut ayarlarla yeni bir hesap kimliği başlatır).
        /// Kurulu/silinmiş oyunlara dokunmaz!
        /// </summary>
        public string GenerateFreshAccountIdentity()
        {
            Prefs.AccountIdHex = NorixAccountCodeEngine.CreateNewAccountIdHex();
            Prefs.AccountCode = BuildCurrentAccountCode();
            Save();
            return Prefs.AccountCode;
        }

        /// <summary>
        /// Girilen 359 haneli Hesap Kodunu doğrular ve o hesaba geçiş yapar.
        /// - Aynı PC'de/klasörde daha güncel bir kayıt varsa (orijinal kod girilmiş olsa bile!) en güncel tam profili geri yükler.
        /// - Başka PC'de veya sıfırlanmış sistemde kodun içine gömülü sıkıştırılmış durumu doğrudan geri yükler.
        /// - OYUN/UYGULAMA KURULUM DURUMLARINA KESİNLİKLE DOKUNMAZ!
        /// </summary>
        public bool TryRestoreFromAccountCode(string rawCode, out string statusMessage)
        {
            if (!NorixAccountCodeEngine.TryDecode(rawCode, out var embedded, out string err))
            {
                statusMessage = err;
                return false;
            }

            string cleanCode = System.Text.RegularExpressions.Regex.Replace(rawCode, @"\s+", string.Empty);

            // Önce mevcut hesabın güncel halini kendi kimliği altına kaydet ki kaybolmasın
            PersistAccountRecordToRegistries();

            // Hedef hesap kimliğini kalıcı kayıtlarda ara
            var registry = LoadAccountRegistry();
            if (registry.TryGetValue(embedded.AccountIdHex, out var stored) && stored != null)
            {
                Prefs.AccountIdHex = stored.AccountIdHex;
                Prefs.AccountCode = cleanCode; // Kullanıcı bu kodu girdiği için hesabın kodu artık budur
                Prefs.Appearance = (stored.Appearance ?? NorixAppearanceConfig.CreateClassicV50Look()).Clone();
                Prefs.WifiPort = stored.WifiPort > 1000 ? stored.WifiPort : 4646;
                Prefs.UsbAutoSync = stored.UsbAutoSync;
                SavedCustomizations = stored.SavedCustomizations ?? new List<SavedCustomizationProfile>();
                Folders = stored.Folders ?? CreateDefaultFolders();
                WishlistIds = (stored.WishlistIds ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                AiProfile = stored.AiProfile ?? new NorixAiUserProfile();
                Save();
                statusMessage = $"Hesap başarıyla geri yüklendi! ({Prefs.Appearance.CustomName} • {SavedCustomizations.Count} kayıtlı tema • {Folders.Count} klasör). Kurulu oyun/uygulama durumların korundu.";
                return true;
            }

            // Yerel kayıt yoksa (yeni bilgisayar / sıfır kurulum) doğrudan 359 haneli kodun içindeki gömülü durumdan yükle!
            Prefs.AccountIdHex = embedded.AccountIdHex;
            Prefs.AccountCode = cleanCode;
            Prefs.Appearance = new NorixAppearanceConfig
            {
                ThemeId = embedded.ThemeId,
                CustomName = embedded.CustomName,
                UseCustomColors = embedded.UseCustomColors,
                HexBgVoid = embedded.HexBgVoid,
                HexBgSidebar = embedded.HexBgSidebar,
                HexSurface = embedded.HexSurface,
                HexAccent = embedded.HexAccent,
                HexAccentSecondary = embedded.HexAccentSecondary,
                HexBorder = embedded.HexBorder,
                BackdropStyle = embedded.BackdropStyle,
                BorderTexture = embedded.BorderTexture,
                GlowStrength = embedded.GlowStrength,
                CornerRadius = embedded.CornerRadius,
                PanelOpacity = embedded.PanelOpacity,
                ParticleDensity = embedded.ParticleDensity,
                LightAngle = embedded.LightAngle,
                BackdropDim = embedded.BackdropDim,
                BorderThickness = embedded.BorderThickness,
                SidebarDepth = embedded.SidebarDepth,
                FrostHighlightEffect = embedded.FrostHighlightEffect,
                WindowBackdrop = embedded.WindowBackdrop,
                FontFamilyName = embedded.FontFamilyName,
                FontWeightName = string.IsNullOrWhiteSpace(embedded.FontWeightName) ? "Normal" : embedded.FontWeightName,
                FontStyleName = string.IsNullOrWhiteSpace(embedded.FontStyleName) ? "Normal" : embedded.FontStyleName,
                FontStretchName = string.IsNullOrWhiteSpace(embedded.FontStretchName) ? "Normal" : embedded.FontStretchName,
                CardDensity = embedded.CardDensity,
                UiScale = embedded.UiScale,
                SoundEnabled = embedded.SoundEnabled,
                SoundProfile = embedded.SoundProfile
            };
            Prefs.WifiPort = embedded.WifiPort > 1000 ? embedded.WifiPort : 4646;
            Prefs.UsbAutoSync = embedded.UsbAutoSync;
            if (!string.IsNullOrWhiteSpace(embedded.AiUserName))
                AiProfile.UserName = embedded.AiUserName;
            WishlistIds = string.IsNullOrWhiteSpace(embedded.WishlistCsv)
                ? new List<string>()
                : embedded.WishlistCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            Save();
            statusMessage = $"Hesap kodu çözümlendi ve hesabın geri yüklendi! ({Prefs.Appearance.CustomName}). Kurulu oyun/uygulama durumların bağımsız olarak korundu.";
            return true;
        }

        private void PersistAccountRecordToRegistries()
        {
            if (string.IsNullOrWhiteSpace(Prefs.AccountIdHex)) return;
            try
            {
                // Kod içindeki gömülü veriyi de güncel tut (ilk üretilen AccountId değişmeden!)
                // Kullanıcı başka bilgisayara taşırsa en son teması kodun içinde de hazır olsun:
                var rec = new AccountProfileRecord
                {
                    AccountIdHex = Prefs.AccountIdHex,
                    ActiveCode = Prefs.AccountCode,
                    UpdatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    Appearance = (Prefs.Appearance ?? NorixAppearanceConfig.CreateClassicV50Look()).Clone(),
                    SavedCustomizations = SavedCustomizations.ToList(),
                    Folders = Folders.ToList(),
                    WishlistIds = (WishlistIds ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    AiProfile = AiProfile ?? new NorixAiUserProfile(),
                    WifiPort = Prefs.WifiPort,
                    UsbAutoSync = Prefs.UsbAutoSync
                };

                var reg = LoadAccountRegistry();
                reg[Prefs.AccountIdHex] = rec;

                NorixKernel.Current.Vault.Set("configs", "norix_account_registry_v56", reg);

                string sharedPath = SharedAccountRegistryPath;
                Directory.CreateDirectory(Path.GetDirectoryName(sharedPath)!);
                string tmp = sharedPath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(reg, JsonOpts), Encoding.UTF8);
                File.Move(tmp, sharedPath, overwrite: true);
            }
            catch { }
        }

        private Dictionary<string, AccountProfileRecord> LoadAccountRegistry()
        {
            var merged = new Dictionary<string, AccountProfileRecord>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var fromVault = NorixKernel.Current.Vault.Get<Dictionary<string, AccountProfileRecord>>("configs", "norix_account_registry_v56");
                if (fromVault != null)
                    foreach (var kv in fromVault) merged[kv.Key] = kv.Value;
            }
            catch { }

            try
            {
                string sharedPath = SharedAccountRegistryPath;
                if (File.Exists(sharedPath))
                {
                    var fromDisk = JsonSerializer.Deserialize<Dictionary<string, AccountProfileRecord>>(File.ReadAllText(sharedPath, Encoding.UTF8), JsonOpts);
                    if (fromDisk != null)
                    {
                        foreach (var kv in fromDisk)
                        {
                            if (!merged.TryGetValue(kv.Key, out var cur) || kv.Value.UpdatedUnix >= cur.UpdatedUnix)
                                merged[kv.Key] = kv.Value;
                        }
                    }
                }
            }
            catch { }

            return merged;
        }

        public bool IsInWishlist(string appId) =>
            !string.IsNullOrWhiteSpace(appId) &&
            WishlistIds != null &&
            WishlistIds.Any(id => string.Equals(id, appId, StringComparison.OrdinalIgnoreCase));

        public bool ToggleWishlist(string appId)
        {
            if (string.IsNullOrWhiteSpace(appId)) return false;
            WishlistIds ??= new List<string>();
            int idx = WishlistIds.FindIndex(id => string.Equals(id, appId, StringComparison.OrdinalIgnoreCase));
            bool added;
            if (idx >= 0) { WishlistIds.RemoveAt(idx); added = false; }
            else { WishlistIds.Insert(0, appId); added = true; }
            Save();
            return added;
        }

        public string ExportCatalogJsonForAndroid(string baseUrl)
        {
            string b = (baseUrl ?? string.Empty).TrimEnd('/');
            var list = Items.Select(i =>
            {
                string apkUrl = string.Empty;
                if (!string.IsNullOrWhiteSpace(i.ApkSourcePath) && File.Exists(i.ApkSourcePath))
                    apkUrl = $"{b}/packages/{i.AppId}/android/{Path.GetFileName(i.ApkSourcePath)}";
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
                    platforms = i.Platforms,
                    bannerFile = i.BannerFile,
                    iconFile = i.IconFile,
                    bannerUrl = string.IsNullOrEmpty(b) ? $"media/{i.BannerFile}" : $"{b}/assets/{i.BannerFile}",
                    iconUrl = string.IsNullOrEmpty(b) ? $"media/{i.IconFile}" : $"{b}/assets/{i.IconFile}",
                    apkAvailable = !string.IsNullOrEmpty(apkUrl),
                    apkUrl,
                    androidPackage = i.AndroidPackageName ?? string.Empty,
                    updates = i.Updates
                };
            }).ToList();

            return JsonSerializer.Serialize(new
            {
                ok = true,
                sourceApp = "NORIX LAUNCHER",
                version = NorixVersion.Display,
                noriVersion = NorixKernel.Current.FoundationVersion,
                pcName = Environment.MachineName,
                items = list
            }, JsonOpts);
        }

        public List<StoreItem> GetItemsOrderedByLatestUpdate()
        {
            static DateTime ParseDate(StoreItem it)
            {
                var latest = it.Updates?.FirstOrDefault()?.Date;
                if (!string.IsNullOrWhiteSpace(latest) &&
                    DateTime.TryParseExact(latest.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    return dt;
                return DateTime.MinValue;
            }
            return Items.OrderByDescending(ParseDate).ThenBy(i => i.Name).ToList();
        }

        public void ResetDefaults()
        {
            Items = CreateDefaultItems();
            Folders = CreateDefaultFolders();
            Save();
        }

        public string ResolveAssetPath(string fileOrFullPath)
        {
            if (string.IsNullOrWhiteSpace(fileOrFullPath)) return string.Empty;
            if (File.Exists(fileOrFullPath)) return fileOrFullPath;
            return Path.Combine(AssetsDir, fileOrFullPath);
        }

        public Dictionary<string, string> LoadEngineSourceFiles()
        {
            var dict = new Dictionary<string, string>();
            if (!Directory.Exists(EngineSourcesDir)) return dict;
            foreach (var f in Directory.GetFiles(EngineSourcesDir, "*.cs").OrderBy(x => x))
            {
                string raw = File.ReadAllText(f).Replace("\r\n", "\n").Replace("\r", "\n");
                dict[Path.GetFileName(f)] = raw;
            }
            return dict;
        }

        private static List<StoreItem> CreateDefaultItems() => new()
        {
            new StoreItem
            {
                AppId = "kizil-burc", Kind = "oyun", Name = "Kızıl Burç: Gölge Kuşatması",
                Subtitle = "YENİ SEZON • KAOS MODU • KULE SAVUNMASI",
                Developer = "Norix Kurucu Stüdyo", Version = "5.4.0", InstalledVersion = "5.4.0",
                Installed = true, HasUpdate = false, SizeLabel = "842 MB", LastPlayedLabel = "Bugün Oynandı",
                BannerFile = "banner-kizil-burc.jpg", IconFile = "icon-kizil-burc.png",
                Description = "Karanlık güçlerin kuşatmasına karşı krallığını savun. Seçilebilir kahramanlar, 5 haritalı Sonsuz Dalga modu ve Kaos Beta yayında.",
                CodeSnippet = "// Kızıl Burç — Norixium AppHost Tanımı\nvar spec = new NorixiumPackageSpec { AppId = \"kizil-burc\", DisplayName = \"Kızıl Burç\", Version = \"5.4.0\" };\nNorixKernel.Current.Foundation.AppHost.Define(spec);",
                Updates = new()
                {
                    new() { Version = "v5.4.0", Date = "13.12.2026", Notes = "Kaos Modu, yeni kahraman yetenek çubuğu ve 3B haritalar yayında." },
                    new() { Version = "v5.3.3", Date = "06.12.2026", Notes = "Kule menzili seviye 6 dengesi ve 24 karakterli kayıt kodları yenilendi." }
                }
            },
            new StoreItem
            {
                AppId = "firtina-arena", Kind = "oyun", Name = "Fırtına Ekibi: Taktik Arena",
                Subtitle = "AKSİYON & TAKIM STRATEJİSİ • SEZON 2",
                Developer = "Özgün Evrenler", Version = "2.0.0", InstalledVersion = "1.8.0",
                Installed = true, HasUpdate = true, SizeLabel = "2.4 GB", LastPlayedLabel = "Son Oynama: Dün",
                BannerFile = "banner-firtina.jpg", IconFile = "icon-firtina.png",
                Description = "Fırtına Ekibi karakter kadrosu, şimşek element sinerjileri ve mekanik muhafız boss karşılaşmalarıyla yüksek tempolu arena savaşları.",
                CodeSnippet = "// Fırtına Ekibi Arena — Norixium EventBus\nNorixKernel.Current.Foundation.EventBus.Publish(\"combat:ultimate:yoru\");",
                Updates = new()
                {
                    new() { Version = "v2.0.0", Date = "12.12.2026", Notes = "Mekanik Muhafız arenası, şimşek efekt motoru ve kontrolcü desteği eklendi." },
                    new() { Version = "v1.8.0", Date = "29.11.2026", Notes = "Çevrimdışı yapay zekâ arenası dengelendi." }
                }
            },
            new StoreItem
            {
                AppId = "aetheris-rift", Kind = "oyun", Name = "Aetheris: Yarık Günlükleri",
                Subtitle = "AÇIK DÜNYA RPG & RÜN TEKNOLOJİSİ",
                Developer = "Aether Foundry", Version = "2.4.0", InstalledVersion = null,
                Installed = false, HasUpdate = false, SizeLabel = "14.2 GB", LastPlayedLabel = "Yüklemeye Hazır",
                BannerFile = "banner-aetheris.jpg", IconFile = "icon-aetheris.png",
                Description = "Gökyüzünde süzülen rünik adaları keşfet, Tunaş Madeni ve Kara Kan Çeliği ile kadim silahlar döv ve imparatorluğunu yönet.",
                CodeSnippet = "// Aetheris — Norixium Vault Atomik Kayıt\nNorixKernel.Current.Vault.Set(\"saves\", \"aetheris_dunya_1\", new { Bolge = \"Rünik Bağlantı\", Seviye = 34 });",
                Updates = new() { new() { Version = "v2.4.0", Date = "11.12.2026", Notes = "Yüzen şelale adaları ve hava gemisi seyahat sistemi eklendi." } }
            },
            new StoreItem
            {
                AppId = "core-builder-3d", Kind = "uygulama", Name = "Core Builder 3D",
                Subtitle = "3B DÜNYA, KARAKTER & EKLENTİ TASARIMCISI",
                Developer = "Norix Core Labs", Version = "3.0.1", InstalledVersion = "3.0.1",
                Installed = true, HasUpdate = false, SizeLabel = "540 MB", LastPlayedLabel = "Güncel",
                BannerFile = "banner-core-builder.jpg", IconFile = "icon-core-builder.png",
                Description = "3B sahneleri, .glb karakter pozlarını, blok yapılarını ve özel eklenti paketlerini çevrimdışı düzenleyip Norix Store'a paketle.",
                CodeSnippet = "// Core Builder 3D — Norixium GlbContainer + OpenGL RHI\nvar scene = new Norixium.Core.Scene.NorixiumSceneGraph();",
                Updates = new() { new() { Version = "v3.0.1", Date = "12.12.2026", Notes = "Yerel .glb önizleyici ve tek tıkla .nrxpkg paketleme eklendi." } }
            },
            new StoreItem
            {
                AppId = "norix-engine-sdk", Kind = "uygulama", Name = "Nori v1.2.3 OmniPlatform SDK",
                Subtitle = "EVRENSEL YEREL MOTOR • RHI + FİZİK + 3B SES + AĞ",
                Developer = "Norixium Systems", Version = "1.2.3", InstalledVersion = "1.2.3",
                Installed = true, HasUpdate = false, SizeLabel = "145 MB", LastPlayedLabel = "Aktif Taban",
                Platforms = new() { "PC" },
                BannerFile = "banner-aether-sdk.jpg", IconFile = "icon-aether-sdk.png",
                Description = "Norixium v1.0 Apex 8-projeli evrensel çekirdek tabanı: OpenGL RHI, ECS, Swept CCD Fizik, 64-kanallı 3B DSP Ses, LAN Ağ ve WPF Shell.",
                CodeSnippet = "// Norixium v1.0 Apex — Çekirdek Başlatma\nusing var kernel = new Norixium.Core.Kernel.NorixiumKernel();\nkernel.Console.Execute(\"sys.stats\");",
                Updates = new() { new() { Version = "v1.2.3-NoriOmni", Date = "14.12.2026", Notes = "NORIX LAUNCHER v5.7.0 çekirdeğine tam entegre edildi; 12/12 otomatik test paketi dahil." } }
            },
            new StoreItem
            {
                AppId = "kuantum-harita", Kind = "uygulama", Name = "Kuantum Harita",
                Subtitle = "DÜNYA HARİTASI, KARAKTER & EVREN ATÖLYESİ",
                Developer = "Aether Foundry", Version = "3.1.0", InstalledVersion = null,
                Installed = false, HasUpdate = false, SizeLabel = "210 MB", LastPlayedLabel = "Yüklemeye Hazır",
                BannerFile = "banner-kuantum-harita.jpg", IconFile = "icon-kuantum-harita.png",
                Description = "Kendi kurgusal evrenlerinin haritalarını, karakter kartlarını, maden ve büyü sistemlerini yerel kasada düzenle.",
                CodeSnippet = "// Kuantum Harita — Norixium RegionArchive\nNorixKernel.Current.Foundation.Regions.WriteSector(\"evren-1\", \"harita\", 0, 0, 1, new byte[64]);",
                Updates = new() { new() { Version = "v3.1.0", Date = "09.12.2026", Notes = "Holografik harita katmanları ve JSON yedekleme eklendi." } }
            }
        };

        private static List<LibraryFolder> CreateDefaultFolders() => new()
        {
            new LibraryFolder { Id = "fld-strateji", Name = "Strateji & Aksiyon Oyunlarım", ItemIds = new() { "kizil-burc", "firtina-arena" } },
            new LibraryFolder { Id = "fld-araclar", Name = "3B & Geliştirme Araçlarım", ItemIds = new() { "core-builder-3d", "norix-engine-sdk" } },
            new LibraryFolder { Id = "fld-favoriler", Name = "Favorilerim", ItemIds = new() { "kizil-burc", "core-builder-3d" } }
        };
    }
}
