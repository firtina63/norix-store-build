using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Norix.Engine.Core;
using Norix.Engine.UI;
using Norix.Store.PC.Dialogs;
using Norix.Store.PC.Models;
using Norix.Store.PC.Services;

namespace Norix.Store.PC
{
    public sealed partial class MainWindow
    {
        // ======================================================================
        // 1. ANA EKRAN (Hero + Hızlı Erişim + Dashboard + Alt Yatay Güncellemeler Şeridi)
        // ======================================================================
        private UIElement BuildAnaEkranView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            // A. SİNEMATİK ÖNE ÇIKAN HERO BANNER (Kızıl Burç)
            var heroItem = _repo.Items.FirstOrDefault(i => i.AppId == "kizil-burc") ?? _repo.Items.First();
            root.Children.Add(BuildCinematicHeroCard(heroItem, showHomeActions: true));

            // B. HIZLI ERİŞİM VE SON KULLANILANLAR (4 Sütunlu Kart Şeridi)
            var quickHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 12), VerticalAlignment = VerticalAlignment.Center };
            var qIcon = NorixIcons.Create(NorixIcons.AppsGrid, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            qIcon.Margin = new Thickness(0, 0, 9, 0);
            quickHdr.Children.Add(qIcon);
            quickHdr.Children.Add(new TextBlock
            {
                Text = "Hızlı Erişim ve Son Kullanılanlar",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(15),
                FontWeight = FontWeights.Bold
            });
            root.Children.Add(quickHdr);

            var quickIds = new[] { "firtina-arena", "core-builder-3d", "aetheris-rift", "kuantum-harita" };
            var quickItems = quickIds.Select(id => _repo.Items.FirstOrDefault(x => x.AppId == id)).Where(x => x != null).ToList();
            var quickGrid = new UniformGrid { Columns = Math.Max(1, quickItems.Count), Rows = 1, Margin = new Thickness(-6, 0, -6, 0) };
            for (int i = 0; i < quickItems.Count; i++)
                quickGrid.Children.Add(BuildHomeQuickCard(quickItems[i], highlight: i == 0));
            root.Children.Add(quickGrid);

            // C. ALT 2 SÜTUNLU DASHBOARD: SON GÜNCELLEMELER + USB & Wİ-Fİ DURUMU
            var bottomGrid = new Grid { Margin = new Thickness(0, 22, 0, 0) };
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Sol Panel: Son Güncellemeler
            var updStack = new StackPanel();
            var updHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            var uIco = NorixIcons.Create(NorixIcons.Refresh, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            uIco.Margin = new Thickness(0, 0, 8, 0);
            updHdr.Children.Add(uIco);
            updHdr.Children.Add(new TextBlock
            {
                Text = "Son Güncellemeler",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14),
                FontWeight = FontWeights.Bold
            });
            updStack.Children.Add(updHdr);

            var recentEntries = new (string IconFile, string Title, string Date, Action ClickAction)[]
            {
                ("norix-emblem-3d.png", $"NORIX LAUNCHER {NorixVersion.Tag} — Hesap Kodu & Arayüz İyileştirmeleri", "14.12.2026", () => { _section = "ana-ekran"; _homeSubView = "yama-notlari"; RenderAll(); }),
                ("icon-kizil-burc.png", "Kızıl Burç v5.4.0 — Kaos Modu & Yeni Kahramanlar", "13.12.2026", () => { _section = "ana-ekran"; _homeSubView = "yama-notlari"; RenderAll(); }),
                ("icon-firtina.png", "Fırtına Ekibi v2.0.0 — Mekanik Muhafız Arenası", "12.12.2026", () => { _section = "ana-ekran"; _homeSubView = "yama-notlari"; RenderAll(); })
            };

            for (int i = 0; i < recentEntries.Length; i++)
            {
                var entry = recentEntries[i];
                var rowDock = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
                var dateLbl = new TextBlock
                {
                    Text = entry.Date,
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0)
                };
                DockPanel.SetDock(dateLbl, Dock.Right);
                rowDock.Children.Add(dateLbl);

                var icoImg = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(entry.IconFile)), Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0) };
                RenderOptions.SetBitmapScalingMode(icoImg, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(icoImg, Dock.Left);
                rowDock.Children.Add(icoImg);

                rowDock.Children.Add(new TextBlock
                {
                    Text = entry.Title,
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(12),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                var rowBtn = new Border
                {
                    Padding = new Thickness(8, 6, 8, 6),
                    CornerRadius = new CornerRadius(8),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = rowDock
                };
                rowBtn.MouseEnter += (_, _) => rowBtn.Background = NorixThemeManager.FreezeBrush(Color.FromArgb(24, 255, 255, 255));
                rowBtn.MouseLeave += (_, _) => rowBtn.Background = Brushes.Transparent;
                rowBtn.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); entry.ClickAction(); };
                updStack.Children.Add(rowBtn);
            }

            var leftDash = NorixUiFactory.CreateGlassCard(updStack, padding: new Thickness(18, 16, 18, 14));
            Grid.SetColumn(leftDash, 0);
            bottomGrid.Children.Add(leftDash);

            // Sağ Panel: USB & Wi-Fi Durumu
            var lan = NorixKernel.Current.LanServer;
            bool usbOk = _usbDrive != null || !string.IsNullOrWhiteSpace(_manualUsbPath);
            var usbStack = new StackPanel();

            var usbHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var bUsbGo = NorixUiFactory.CreateButton(lan.IsRunning ? "Wi-Fi Durdur" : "Wi-Fi Başlat", lan.IsRunning ? NorixTone.Danger : NorixTone.Primary, () =>
            {
                if (lan.IsRunning) { lan.Stop(); ShowToast("Wi-Fi Durduruldu", "Yerel dağıtım kapatıldı.", "click"); }
                else
                {
                    var url = StartAndroidWifiServer();
                    ShowToast("Wi-Fi Sunucusu Aktif", $"Android bağlantı adresi: {url}", "success");
                }
                RenderStageOnly();
            }, NorixIcons.Wifi, 28, 10.8);
            DockPanel.SetDock(bUsbGo, Dock.Right);
            usbHdr.Children.Add(bUsbGo);

            var uhLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var uUsbIco = NorixIcons.Create(NorixIcons.Usb, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            uUsbIco.Margin = new Thickness(0, 0, 8, 0);
            uhLeft.Children.Add(uUsbIco);
            uhLeft.Children.Add(new TextBlock
            {
                Text = "USB & Wi-Fi Durumu",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14),
                FontWeight = FontWeights.Bold
            });
            usbHdr.Children.Add(uhLeft);
            usbStack.Children.Add(usbHdr);

            var drvTop = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var speedLbl = new TextBlock
            {
                Text = _usbDrive != null ? $"{_usbDrive.FreeSpaceLabel} Boş" : (usbOk ? "Yerel Klasör" : "Bağlı Değil"),
                Foreground = NorixThemeManager.FreezeBrush(usbOk ? pal.Emerald : pal.TextMuted),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.2
            };
            DockPanel.SetDock(speedLbl, Dock.Right);
            drvTop.Children.Add(speedLbl);
            drvTop.Children.Add(new TextBlock
            {
                Text = _usbDrive != null ? $"Sürücü: NORIX-MASTER ({_usbDrive.DriveLetter})" : (usbOk ? $"Klasör: {_manualUsbPath}" : "NORIX-MASTER Flaş Bellek Bekleniyor"),
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            usbStack.Children.Add(drvTop);

            double frac = (_usbDrive != null && _usbDrive.TotalBytes > 0)
                ? Math.Clamp((double)(_usbDrive.TotalBytes - _usbDrive.FreeBytes) / _usbDrive.TotalBytes, 0.08, 1.0)
                : (usbOk ? 0.55 : 0.06);
            var capGrid = new Grid { Height = 7, Margin = new Thickness(0, 0, 0, 14) };
            capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(frac, GridUnitType.Star) });
            capGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.01, 1.0 - frac), GridUnitType.Star) });
            var trackBg = new Border { CornerRadius = new CornerRadius(3.5), Background = NorixThemeManager.FreezeBrush(pal.BgVoid) };
            Grid.SetColumnSpan(trackBg, 2);
            var fillBar = new Border
            {
                CornerRadius = new CornerRadius(3.5),
                Background = new LinearGradientBrush(pal.Emerald, pal.Accent, 0)
            };
            Grid.SetColumn(fillBar, 0);
            capGrid.Children.Add(trackBg);
            capGrid.Children.Add(fillBar);
            usbStack.Children.Add(capGrid);

            var wifiRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var wIco = NorixIcons.Create(NorixIcons.Wifi, NorixThemeManager.FreezeBrush(lan.IsRunning ? pal.Emerald : pal.TextMuted), 14, 1.8);
            wIco.Margin = new Thickness(0, 0, 9, 0);
            wifiRow.Children.Add(wIco);
            wifiRow.Children.Add(new TextBlock
            {
                Text = lan.IsRunning ? $"Yerel Wi-Fi Aktif • {lan.ActiveUrl}" : "Çevrimdışı Mod Hazır • Yerel Senkronizasyon Bekliyor",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = NorixThemeManager.ScaleFont(11.6),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            usbStack.Children.Add(wifiRow);

            var vaultRow = new StackPanel { Orientation = Orientation.Horizontal };
            var vIco = NorixIcons.Create(NorixIcons.Check, NorixThemeManager.FreezeBrush(pal.Emerald), 14, 2.0);
            vIco.Margin = new Thickness(0, 0, 9, 0);
            vaultRow.Children.Add(vIco);
            vaultRow.Children.Add(new TextBlock
            {
                Text = $"Yerel Kasa (Vault) Senkronize • {_repo.Items.Count(i => i.Installed)} Yüklü Paket",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = NorixThemeManager.ScaleFont(11.6)
            });
            usbStack.Children.Add(vaultRow);

            var rightDash = NorixUiFactory.CreateGlassCard(usbStack, padding: new Thickness(18, 16, 18, 14));
            Grid.SetColumn(rightDash, 2);
            bottomGrid.Children.Add(rightDash);

            root.Children.Add(bottomGrid);

            // D. MADDE 8: ALT KISIMDA SOLDAN SAĞA EN SON GÜNCELLENEN OYUN & UYGULAMALAR ŞERİDİ ("Güncellemeler")
            var latestHdr = new DockPanel { Margin = new Thickness(0, 26, 0, 12) };
            var bAllNotes = NorixUiFactory.CreateButton("Detaylı Yama Notları", NorixTone.Ghost, () =>
            {
                _section = "ana-ekran";
                _homeSubView = "yama-notlari";
                RenderAll();
            }, null, 28, 10.8);
            DockPanel.SetDock(bAllNotes, Dock.Right);
            latestHdr.Children.Add(bAllNotes);

            var lhLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var lIco = NorixIcons.Create(NorixIcons.Sparkles, NorixThemeManager.FreezeBrush(pal.Gold), 15, 1.8);
            lIco.Margin = new Thickness(0, 0, 9, 0);
            lhLeft.Children.Add(lIco);
            lhLeft.Children.Add(new TextBlock
            {
                Text = "Güncellemeler",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(15),
                FontWeight = FontWeights.Bold
            });
            lhLeft.Children.Add(new TextBlock
            {
                Text = "  (En son güncellenenden başlayarak soldan sağa)",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.2),
                VerticalAlignment = VerticalAlignment.Center
            });
            latestHdr.Children.Add(lhLeft);
            root.Children.Add(latestHdr);

            var orderedLatest = _repo.GetItemsOrderedByLatestUpdate();
            var hUpdates = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var it in orderedLatest)
                hUpdates.Children.Add(BuildHomeUpdateStripCard(it));

            root.Children.Add(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 0, 6),
                Content = hUpdates
            });

            return root;
        }

        private Border BuildHomeUpdateStripCard(StoreItem item)
        {
            var pal = NorixThemeManager.Current;
            var latest = item.Updates?.FirstOrDefault();
            string updDate = latest?.Date ?? "Güncel";
            string updVer = latest?.Version ?? ("v" + item.Version);
            string updNote = latest?.Notes ?? item.Description;

            var st = new StackPanel();
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var pill = NorixUiFactory.CreatePill(updVer, item.HasUpdate ? pal.Gold : pal.Accent);
            DockPanel.SetDock(pill, Dock.Right);
            top.Children.Add(pill);

            var ico = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.IconFile)), Width = 32, Height = 32, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
            DockPanel.SetDock(ico, Dock.Left);
            top.Children.Add(ico);

            var titleBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleBox.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.2),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            titleBox.Children.Add(new TextBlock
            {
                Text = $"{(item.Kind == "oyun" ? "Oyun" : "Uygulama")}  •  {updDate}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10.2
            });
            top.Children.Add(titleBox);
            st.Children.Add(top);

            st.Children.Add(new TextBlock
            {
                Text = updNote,
                Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(200, 212, 230)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 11.2,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 48,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var foot = new DockPanel();
            var bAction = NorixUiFactory.CreateButton(
                item.HasUpdate ? "Güncelle" : (item.Installed ? "Aç" : "İncele"),
                item.HasUpdate ? NorixTone.Gold : (item.Installed ? NorixTone.Emerald : NorixTone.Primary),
                () =>
                {
                    if (item.HasUpdate) HandleInstallOrUpdate(item);
                    else if (item.Installed) HandleOpen(item);
                    else { _section = item.Kind == "oyun" ? "oyunlar" : "uygulamalar"; _storeTab = "magaza"; _selectedHeroId = item.AppId; RenderAll(); }
                }, null, 28, 10.8);
            DockPanel.SetDock(bAction, Dock.Right);
            foot.Children.Add(bAction);
            foot.Children.Add(new TextBlock
            {
                Text = item.HasUpdate ? "Güncelleme Hazır" : (item.Installed ? "✓ Kurulu" : item.SizeLabel),
                Foreground = NorixThemeManager.FreezeBrush(item.HasUpdate ? pal.Gold : (item.Installed ? pal.Emerald : pal.TextMuted)),
                FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center
            });
            st.Children.Add(foot);

            var card = NorixUiFactory.CreateGlassCard(st, padding: new Thickness(14, 12, 14, 12));
            card.Width = 296;
            card.Margin = new Thickness(0, 0, 14, 4);
            card.Cursor = Cursors.Hand;
            card.MouseEnter += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            card.MouseLeave += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            return card;
        }

        // ======================================================================
        // 1A. MADDE 1: ANA EKRAN ALT SAYFASI — KÜTÜPHANE & KİTAPLIK
        //     (Oyun/Uygulama bölümünden kaldırılıp Ana Ekran'daki Kütüphane'ye taşındı!)
        // ======================================================================
        private UIElement BuildHomeKutuphaneView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var bBack = NorixUiFactory.CreateButton("← Ana Ekrana Dön", NorixTone.Default, () =>
            {
                _homeSubView = "genel";
                RenderAll();
            }, null, 34, 11.6);
            DockPanel.SetDock(bBack, Dock.Right);
            hdr.Children.Add(bBack);

            hdr.Children.Add(new TextBlock
            {
                Text = "KÜTÜPHANE & KİTAPLIK",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16.5),
                FontWeight = FontWeights.ExtraBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(hdr);
            root.Children.Add(BuildKutuphaneView());
            return root;
        }

        // ======================================================================
        // 1B. MADDE 7: ANA EKRAN ALT SAYFASI — DETAYLI YAMA NOTLARI & GÜNCELLEMELER
        //     (Sol menüde Ana Ekran seçili kalır!)
        // ======================================================================
        private UIElement BuildHomeDetailedPatchNotesView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var bBack = NorixUiFactory.CreateButton("← Ana Ekrana Dön", NorixTone.Default, () =>
            {
                _homeSubView = "genel";
                RenderAll();
            }, null, 34, 11.6);
            DockPanel.SetDock(bBack, Dock.Right);
            hdr.Children.Add(bBack);

            var titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock
            {
                Text = $"NORIX LAUNCHER {NorixVersion.Tag} — DETAYLI YAMA NOTLARI & GÜNCELLEMELER",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16.5),
                FontWeight = FontWeights.ExtraBold
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Sürüm Kuralı: [5: Kalıcı Nesil] . [6: Büyük Ciddi Güncelleme] . [1: Arayüz/Özellik] (4. sayı hata/kod güncellemesinde görünür)",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11, Margin = new Thickness(0, 3, 0, 0)
            });
            hdr.Children.Add(titleStack);
            root.Children.Add(hdr);

            // İki sütunlu detaylı görünüm: Sol = Norix Store Detaylı Güncellemeleri, Sağ = Oyun & Uygulama Güncellemeleri
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftStack = new StackPanel();
            leftStack.Children.Add(new TextBlock
            {
                Text = "UYGULAMA SÜRÜM GEÇMİŞİ VE DETAYLI DEĞİŞİKLİKLER",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontWeight = FontWeights.ExtraBold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 12)
            });
            foreach (var u in StoreRepository.CoreUpdates)
            {
                var st = new StackPanel();
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var dateT = new TextBlock { Text = u.Date, Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontFamily = new FontFamily("Consolas"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(dateT, Dock.Right);
                row.Children.Add(dateT);
                var leftP = new StackPanel { Orientation = Orientation.Horizontal };
                leftP.Children.Add(new TextBlock { Text = u.Version + "  ", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.ExtraBold, FontSize = 13.2, VerticalAlignment = VerticalAlignment.Center });
                leftP.Children.Add(NorixUiFactory.CreatePill(u.Badge, pal.Accent));
                row.Children.Add(leftP);
                st.Children.Add(row);

                foreach (var ch in u.Changes)
                {
                    st.Children.Add(new TextBlock
                    {
                        Text = "• " + ch,
                        Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                        FontSize = 11.8, TextWrapping = TextWrapping.Wrap, LineHeight = 18,
                        Margin = new Thickness(6, 2, 0, 5)
                    });
                }
                var c = NorixUiFactory.CreateGlassCard(st, padding: new Thickness(15, 12, 15, 10));
                c.Margin = new Thickness(0, 0, 0, 12);
                leftStack.Children.Add(c);
            }
            Grid.SetColumn(leftStack, 0);
            split.Children.Add(leftStack);

            var rightStack = new StackPanel();
            rightStack.Children.Add(new TextBlock
            {
                Text = "OYUN & UYGULAMA GÜNCELLEME NOTLARI",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontWeight = FontWeights.ExtraBold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 12)
            });
            foreach (var it in _repo.GetItemsOrderedByLatestUpdate())
            {
                var st = new StackPanel();
                st.Children.Add(new TextBlock
                {
                    Text = $"{it.Name}  (v{it.Version})",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, 0, 0, 8)
                });
                foreach (var u in it.Updates)
                {
                    st.Children.Add(new TextBlock { Text = $"● {u.Version}  •  {u.Date}", Foreground = NorixThemeManager.FreezeBrush(pal.Emerald), FontWeight = FontWeights.Bold, FontSize = 11.4 });
                    st.Children.Add(new TextBlock { Text = u.Notes, Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 8) });
                }
                var c = NorixUiFactory.CreateGlassCard(st, padding: new Thickness(14, 12, 14, 10));
                c.Margin = new Thickness(0, 0, 0, 12);
                rightStack.Children.Add(c);
            }
            Grid.SetColumn(rightStack, 2);
            split.Children.Add(rightStack);

            root.Children.Add(split);
            return root;
        }

        // ======================================================================
        // 1C. MADDE 7: ANA EKRAN ALT SAYFASI — ORTAK ÇALIŞAN AYARLAR
        //     (Soldaki Ayarlar ile birebir aynı veriyi paylaşır, sol menü Ana Ekran'da kalır!)
        // ======================================================================
        private UIElement BuildHomeSharedSettingsView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var bBack = NorixUiFactory.CreateButton("← Ana Ekrana Dön", NorixTone.Default, () =>
            {
                _homeSubView = "genel";
                RenderAll();
            }, null, 34, 11.6);
            DockPanel.SetDock(bBack, Dock.Right);
            hdr.Children.Add(bBack);

            var subTabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var bSys = NorixUiFactory.CreateButton("SİSTEM AYARLARI", _settingsTab == "sistem" ? NorixTone.Primary : NorixTone.Default, () =>
            {
                _settingsTab = "sistem";
                RenderAll();
            }, NorixIcons.Settings, 34, 11.6);
            bSys.Margin = new Thickness(0, 0, 10, 0);
            var bCust = NorixUiFactory.CreateButton("ÖZELLEŞTİRME", _settingsTab == "ozellestirme" ? NorixTone.Primary : NorixTone.Default, () =>
            {
                _settingsTab = "ozellestirme";
                RenderAll();
            }, NorixIcons.Sliders, 34, 11.6);
            subTabs.Children.Add(bSys);
            subTabs.Children.Add(bCust);
            hdr.Children.Add(subTabs);

            root.Children.Add(hdr);
            root.Children.Add(_settingsTab == "sistem" ? BuildSistemAyarlariView() : BuildAyarlarOzellestirmeView());
            return root;
        }

        private Border BuildCinematicHeroCard(StoreItem item, bool showHomeActions)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            double rad = cfg.CornerRadius + 4;

            var grid = new Grid { Height = 278, ClipToBounds = true };

            var bmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.BannerFile));
            if (bmp != null)
            {
                var bgImg = new Image { Source = bmp, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
                grid.Children.Add(bgImg);
            }

            var vignette = new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(245, 7, 11, 20), 0.0),
                    new(Color.FromArgb(228, 7, 11, 20), 0.44),
                    new(Color.FromArgb(110, 7, 11, 20), 0.72),
                    new(Color.FromArgb(28, 7, 11, 20), 1.0)
                }, new Point(0, 0.5), new Point(1, 0.5))
            };
            grid.Children.Add(vignette);

            var content = new StackPanel
            {
                Margin = new Thickness(28, 22, 28, 22),
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 580,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var pills = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            if (showHomeActions)
            {
                pills.Children.Add(NorixUiFactory.CreatePill(item.Subtitle, pal.TextMuted));
            }
            else
            {
                pills.Children.Add(NorixUiFactory.CreatePill(string.Join(" + ", item.Platforms), pal.Gold));
                pills.Children.Add(NorixUiFactory.CreatePill(item.Installed ? (item.HasUpdate ? "GÜNCELLEME HAZIR" : "YÜKLÜ") : item.SizeLabel, item.Installed ? pal.Emerald : pal.Accent));
                pills.Children.Add(NorixUiFactory.CreatePill("v" + item.Version, pal.TextMuted));
            }
            content.Children.Add(pills);

            content.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(26),
                FontWeight = FontWeights.ExtraBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            content.Children.Add(new TextBlock
            {
                Text = item.Description,
                Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(208, 218, 234)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.6),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
                Margin = new Thickness(0, 0, 0, 18)
            });

            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            if (item.Installed)
            {
                var bPlay = NorixUiFactory.CreateButton(showHomeActions ? "OYNA" : "AÇ / BAŞLAT", NorixTone.Emerald, () => HandleOpen(item), NorixIcons.Play, 38, 12.6, filledIcon: true);
                bPlay.Margin = new Thickness(0, 0, 10, 0);
                actions.Children.Add(bPlay);

                if (item.HasUpdate)
                {
                    var bUpd = NorixUiFactory.CreateButton($"GÜNCELLE (v{item.Version})", NorixTone.Gold, () => HandleInstallOrUpdate(item), NorixIcons.Refresh, 38, 12);
                    bUpd.Margin = new Thickness(0, 0, 10, 0);
                    actions.Children.Add(bUpd);
                }
            }
            else
            {
                var bInst = NorixUiFactory.CreateButton($"YÜKLE ({item.SizeLabel})", NorixTone.Emerald, () => HandleInstallOrUpdate(item), NorixIcons.Download, 38, 12.4);
                bInst.Margin = new Thickness(0, 0, 10, 0);
                actions.Children.Add(bInst);
            }

            bool heroWish = _repo.IsInWishlist(item.AppId);
            var bWishHero = NorixUiFactory.CreateButton(
                heroWish ? "İstek Listesinde" : "İstek Listesi",
                heroWish ? NorixTone.Gold : NorixTone.Ghost,
                () => ToggleWishlistItem(item),
                NorixIcons.Bookmark,
                38, 11.4, filledIcon: heroWish);
            bWishHero.Margin = new Thickness(0, 0, 10, 0);
            actions.Children.Add(bWishHero);

            if (showHomeActions)
            {
                var bNotes = NorixUiFactory.CreateButton("GÜNCELLEME NOTLARI", NorixTone.Ghost, () => { _section = "ana-ekran"; _homeSubView = "yama-notlari"; RenderAll(); }, null, 38, 11.4);
                bNotes.Margin = new Thickness(0, 0, 10, 0);
                var bDet = NorixUiFactory.CreateButton("DETAYLAR", NorixTone.Ghost, () => { _section = "oyunlar"; _storeTab = "magaza"; _selectedHeroId = item.AppId; RenderAll(); }, null, 38, 11.4);
                actions.Children.Add(bNotes);
                actions.Children.Add(bDet);
            }

            content.Children.Add(actions);
            grid.Children.Add(content);

            return new Border
            {
                CornerRadius = new CornerRadius(rad),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor()),
                BorderThickness = new Thickness(cfg.BorderThickness),
                ClipToBounds = true,
                Child = grid
            };
        }

        private Border BuildHomeQuickCard(StoreItem item, bool highlight)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            double rad = cfg.CornerRadius + 1;

            var grid = new Grid { Height = 152, ClipToBounds = true };
            var bmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.BannerFile));
            if (bmp != null)
            {
                var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                grid.Children.Add(img);
            }

            grid.Children.Add(new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(20, 6, 10, 18), 0.0),
                    new(Color.FromArgb(140, 6, 10, 18), 0.55),
                    new(Color.FromArgb(242, 6, 10, 18), 1.0)
                }, new Point(0.5, 0), new Point(0.5, 1))
            });

            var footer = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 12, 11) };
            if (highlight)
            {
                var playBadge = new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(8),
                    Background = NorixThemeManager.FreezeBrush(pal.Emerald),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = NorixIcons.Create(NorixIcons.Play, Brushes.White, 12, 1.5, filled: true)
                };
                DockPanel.SetDock(playBadge, Dock.Left);
                footer.Children.Add(playBadge);
            }
            else
            {
                var icoBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.IconFile));
                var ico = new Image { Source = icoBmp, Width = 30, Height = 30, Margin = new Thickness(0, 0, 10, 0) };
                RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(ico, Dock.Left);
                footer.Children.Add(ico);
            }

            var txtStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txtStack.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.2),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            txtStack.Children.Add(new TextBlock
            {
                Text = item.Installed ? item.LastPlayedLabel : item.SizeLabel,
                Foreground = NorixThemeManager.FreezeBrush(item.Installed ? pal.Emerald : pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(10.5),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            footer.Children.Add(txtStack);
            grid.Children.Add(footer);

            var card = new Border
            {
                Margin = new Thickness(6, 0, 6, 0),
                CornerRadius = new CornerRadius(rad),
                BorderBrush = NorixThemeManager.FreezeBrush(highlight ? pal.Accent : NorixThemeManager.GetFrameBorderColor()),
                BorderThickness = new Thickness(highlight ? 1.5 : cfg.BorderThickness),
                ClipToBounds = true,
                Cursor = Cursors.Hand,
                Child = grid
            };
            card.MouseEnter += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            card.MouseLeave += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(highlight ? pal.Accent : NorixThemeManager.GetFrameBorderColor());
            card.MouseLeftButtonUp += (_, _) =>
            {
                NorixAudioSynth.Play("click");
                if (item.Installed) HandleOpen(item);
                else { _section = item.Kind == "oyun" ? "oyunlar" : "uygulamalar"; _storeTab = "magaza"; _selectedHeroId = item.AppId; RenderAll(); }
            };
            return card;
        }

        // ======================================================================
        // 2. MAĞAZA (OYUNLAR / UYGULAMALAR)
        // ======================================================================
        private UIElement BuildMagazaView()
        {
            var pal = NorixThemeManager.Current;
            string kind = _section == "oyunlar" ? "oyun" : "uygulama";
            var filtered = _repo.Items.Where(i => i.Kind == kind &&
                (string.IsNullOrWhiteSpace(_searchQuery) || i.Name.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase) || i.Description.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase))).ToList();

            var root = new StackPanel();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var sWrap = NorixUiFactory.CreateTextInput(_searchQuery, kind == "oyun" ? "Oyunlarda ara..." : "Uygulamalarda ara...", out var tb, NorixIcons.Search, 34);
            sWrap.Width = 270;
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { _searchQuery = tb.Text; RenderStageOnly(); } };
            var bAra = NorixUiFactory.CreateButton("Ara", NorixTone.Primary, () => { _searchQuery = tb.Text; RenderStageOnly(); }, null, 34, 11.8);
            bAra.Margin = new Thickness(0, 0, 8, 0);

            var rightSearch = new StackPanel { Orientation = Orientation.Horizontal };
            rightSearch.Children.Add(bAra);
            rightSearch.Children.Add(sWrap);
            DockPanel.SetDock(rightSearch, Dock.Right);
            hdr.Children.Add(rightSearch);

            hdr.Children.Add(new TextBlock
            {
                Text = (kind == "oyun" ? "OYUN MAĞAZASI" : "UYGULAMA MAĞAZASI") + $"  ({filtered.Count} Paket)",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16),
                FontWeight = FontWeights.ExtraBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(hdr);

            var heroItem = filtered.FirstOrDefault(x => x.AppId == _selectedHeroId) ?? filtered.FirstOrDefault() ?? _repo.Items.First(x => x.Kind == kind);
            var hero = BuildCinematicHeroCard(heroItem, showHomeActions: false);
            hero.Margin = new Thickness(0, 0, 0, 18);
            root.Children.Add(hero);

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var it in filtered)
                wrap.Children.Add(BuildStoreCard(it, libraryMode: false));
            root.Children.Add(wrap);

            return root;
        }

        private Border BuildStoreCard(StoreItem item, bool libraryMode)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            double cardW = cfg.CardDensity == "Kompakt" ? 256 : (cfg.CardDensity == "Ferah" ? 298 : 276);

            var stack = new StackPanel();

            var media = new Grid { Height = 136, ClipToBounds = true };
            var banBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.BannerFile));
            if (banBmp != null)
            {
                var img = new Image { Source = banBmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                media.Children.Add(img);
            }
            media.Children.Add(new Border
            {
                Background = new LinearGradientBrush(Color.FromArgb(24, 5, 8, 16), Color.FromArgb(230, pal.Surface.R, pal.Surface.G, pal.Surface.B), 90)
            });

            var icoBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.IconFile));
            if (icoBmp != null)
            {
                var ico = new Image { Source = icoBmp, Width = 38, Height = 38, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10) };
                RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
                media.Children.Add(ico);
            }

            string badgeTxt = item.Installed ? (item.HasUpdate ? "Güncelleme Var" : "✓ Yüklü") : item.SizeLabel;
            var badge = NorixUiFactory.CreatePill(badgeTxt, item.Installed ? (item.HasUpdate ? pal.Gold : pal.Emerald) : pal.Accent);
            badge.HorizontalAlignment = HorizontalAlignment.Right;
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.Margin = new Thickness(10);
            media.Children.Add(badge);
            stack.Children.Add(media);

            var body = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            body.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.8),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            body.Children.Add(new TextBlock
            {
                Text = $"{string.Join(" • ", item.Platforms)}  •  v{item.Version}  •  {item.Developer}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(10.5),
                Margin = new Thickness(0, 3, 0, 12),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var btnGrid = new UniformGrid { Rows = 1 };
            if (libraryMode)
            {
                btnGrid.Columns = 4;
                var b1 = NorixUiFactory.CreateButton("Aç", NorixTone.Primary, () => HandleOpen(item), null, 31, 10.6);
                b1.Margin = new Thickness(0, 0, 3, 0);
                var b2 = NorixUiFactory.CreateButton(item.HasUpdate ? "Güncelle" : "Doğrula", item.HasUpdate ? NorixTone.Gold : NorixTone.Default, () => HandleInstallOrUpdate(item), null, 31, 10.4);
                b2.Margin = new Thickness(2, 0, 2, 0);
                var bShort = NorixUiFactory.CreateButton("", NorixTone.Ghost, () => CreateItemDesktopShortcut(item), NorixIcons.Shortcut, 31, 10.5);
                bShort.ToolTip = "Masaüstü Kısayolu (.lnk) Oluştur";
                bShort.Margin = new Thickness(2, 0, 2, 0);
                var b3 = NorixUiFactory.CreateButton("Kaldır", NorixTone.Danger, () => HandleUninstall(item), null, 31, 10.4);
                b3.Margin = new Thickness(3, 0, 0, 0);
                btnGrid.Children.Add(b1); btnGrid.Children.Add(b2); btnGrid.Children.Add(bShort); btnGrid.Children.Add(b3);
            }
            else if (item.Installed)
            {
                btnGrid.Columns = item.HasUpdate ? 2 : 1;
                var b1 = NorixUiFactory.CreateButton("Aç", NorixTone.Primary, () => HandleOpen(item), null, 31, 11.5);
                if (item.HasUpdate) b1.Margin = new Thickness(0, 0, 4, 0);
                btnGrid.Children.Add(b1);
                if (item.HasUpdate)
                {
                    var b2 = NorixUiFactory.CreateButton("Güncelle", NorixTone.Gold, () => HandleInstallOrUpdate(item), null, 31, 11.5);
                    b2.Margin = new Thickness(4, 0, 0, 0);
                    btnGrid.Children.Add(b2);
                }
            }
            else
            {
                btnGrid.Columns = 1;
                btnGrid.Children.Add(NorixUiFactory.CreateButton("Yükle", NorixTone.Primary, () => HandleInstallOrUpdate(item), NorixIcons.Download, 31, 11.5));
            }

            if (!libraryMode)
            {
                var actionDock = new DockPanel();
                bool inWish = _repo.IsInWishlist(item.AppId);
                var bWish = NorixUiFactory.CreateButton("", inWish ? NorixTone.Gold : NorixTone.Ghost, () => ToggleWishlistItem(item), NorixIcons.Bookmark, 31, 11, filledIcon: inWish);
                bWish.Width = 36;
                bWish.Margin = new Thickness(6, 0, 0, 0);
                bWish.ToolTip = inWish ? "İstek Listesinden Çıkar" : "İstek Listesine Ekle";
                DockPanel.SetDock(bWish, Dock.Right);
                actionDock.Children.Add(bWish);
                actionDock.Children.Add(btnGrid);
                body.Children.Add(actionDock);
            }
            else
            {
                body.Children.Add(btnGrid);
            }
            stack.Children.Add(body);

            var card = NorixUiFactory.CreateGlassCard(stack, padding: new Thickness(0));
            card.Width = cardW;
            card.Margin = new Thickness(0, 0, 14, 14);
            card.ClipToBounds = true;
            card.Cursor = Cursors.Hand;
            card.MouseEnter += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            card.MouseLeave += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            card.MouseLeftButtonUp += (_, _) =>
            {
                if (!libraryMode) { _selectedHeroId = item.AppId; RenderStageOnly(); }
            };
            return card;
        }

        // ======================================================================
        // 3. KÜTÜPHANE + KİTAPLIK
        // ======================================================================
        private UIElement BuildKutuphaneView()
        {
            var pal = NorixThemeManager.Current;
            var installed = _repo.Items.Where(i => i.Installed).ToList();
            var root = new StackPanel();

            root.Children.Add(new TextBlock
            {
                Text = $"YÜKLÜ OYUN VE UYGULAMALAR  ({installed.Count} YÜKLÜ)",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var hStack = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var it in installed) hStack.Children.Add(BuildStoreCard(it, libraryMode: true));
            root.Children.Add(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 22),
                Content = hStack
            });

            var kitHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var bNew = NorixUiFactory.CreateButton("Yeni Klasör Oluştur", NorixTone.Emerald, () =>
            {
                var dlg = new NewFolderWindow(_repo.Items) { Owner = this };
                if (dlg.ShowDialog() == true)
                {
                    var fld = new LibraryFolder { Id = "fld-" + Guid.NewGuid().ToString("N")[..6], Name = dlg.FolderName, ItemIds = dlg.SelectedItemIds };
                    _repo.Folders.Add(fld); _selectedFolderId = fld.Id; _repo.Save();
                    ShowToast("Klasör Oluşturuldu", $"'{fld.Name}' kitaplığa eklendi.", "success");
                    RenderStageOnly();
                }
            }, NorixIcons.Plus, 34, 11.8);
            DockPanel.SetDock(bNew, Dock.Right);
            kitHdr.Children.Add(bNew);
            kitHdr.Children.Add(new TextBlock
            {
                Text = $"KİTAPLIK  (KLASÖRLER & KOLEKSİYONLAR — {_repo.Folders.Count})",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            root.Children.Add(kitHdr);

            var fWrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var f in _repo.Folders)
                fWrap.Children.Add(BuildFolderCard(f));
            root.Children.Add(fWrap);

            var activeFld = _repo.Folders.FirstOrDefault(f => f.Id == _selectedFolderId);
            if (activeFld != null)
            {
                var editStack = new StackPanel();
                editStack.Children.Add(new TextBlock
                {
                    Text = $"{activeFld.Name} — Öğe Yönetimi (İşaretleyerek Ekle / Çıkar)",
                    Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                    FontWeight = FontWeights.Bold,
                    FontSize = NorixThemeManager.ScaleFont(13),
                    Margin = new Thickness(0, 0, 0, 10)
                });
                var uGrid = new UniformGrid { Columns = 3 };
                foreach (var it in _repo.Items)
                {
                    var cur = it;
                    uGrid.Children.Add(NorixUiFactory.CreateToggleField(cur.Name, activeFld.ItemIds.Contains(cur.AppId), ch =>
                    {
                        if (ch && !activeFld.ItemIds.Contains(cur.AppId)) activeFld.ItemIds.Add(cur.AppId);
                        else if (!ch) activeFld.ItemIds.Remove(cur.AppId);
                        _repo.Save();
                        RenderStageOnly();
                    }));
                }
                editStack.Children.Add(uGrid);
                var editCard = NorixUiFactory.CreateGlassCard(editStack, borderOverride: pal.Gold);
                editCard.Margin = new Thickness(0, 8, 0, 0);
                root.Children.Add(editCard);
            }

            return root;
        }

        private Border BuildFolderCard(LibraryFolder fld)
        {
            var pal = NorixThemeManager.Current;
            bool selected = _selectedFolderId == fld.Id;

            var stack = new StackPanel();
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var cnt = new TextBlock { Text = $"{fld.ItemIds.Count} ÖĞE", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(cnt, Dock.Right);
            top.Children.Add(cnt);

            var ico = NorixIcons.Create(NorixIcons.Folder, NorixThemeManager.FreezeBrush(selected ? pal.Gold : pal.Accent), 16, 1.8);
            ico.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(ico, Dock.Left);
            top.Children.Add(ico);

            top.Children.Add(new TextBlock
            {
                Text = fld.Name, Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontWeight = FontWeights.Bold, FontSize = NorixThemeManager.ScaleFont(12.6),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            stack.Children.Add(top);

            var thumbs = fld.ItemIds.Select(id => _repo.Items.FirstOrDefault(x => x.AppId == id)).Where(x => x != null).Take(3).ToList();
            if (thumbs.Count > 0)
            {
                var tGrid = new UniformGrid { Columns = 3, Rows = 1, Height = 64, Margin = new Thickness(0, 0, 0, 10) };
                foreach (var t in thumbs)
                {
                    var img = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(t.BannerFile)), Stretch = Stretch.UniformToFill };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    tGrid.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(7), Margin = new Thickness(0, 0, 6, 0),
                        ClipToBounds = true, BorderBrush = NorixThemeManager.FreezeBrush(pal.Border), BorderThickness = new Thickness(1),
                        Child = img
                    });
                }
                stack.Children.Add(tGrid);
            }
            else
            {
                stack.Children.Add(new TextBlock { Text = "Boş klasör — öğe eklemek için tıkla", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11, Height = 64, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
            }

            var foot = new DockPanel();
            var bDel = NorixUiFactory.CreateButton("Sil", NorixTone.Danger, () =>
            {
                _repo.Folders.Remove(fld);
                if (_selectedFolderId == fld.Id) _selectedFolderId = null;
                _repo.Save();
                ShowToast("Klasör Silindi", $"'{fld.Name}' kaldırıldı.", "click");
                RenderStageOnly();
            }, null, 28, 11);
            DockPanel.SetDock(bDel, Dock.Right);
            foot.Children.Add(bDel);
            foot.Children.Add(new TextBlock { Text = "İçeriği düzenlemek için tıkla", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(foot);

            var card = NorixUiFactory.CreateGlassCard(stack, borderOverride: selected ? pal.Gold : null, padding: new Thickness(14));
            card.Width = 304;
            card.Margin = new Thickness(0, 0, 14, 14);
            card.Cursor = Cursors.Hand;
            card.MouseLeftButtonUp += (_, _) => { _selectedFolderId = selected ? null : fld.Id; RenderStageOnly(); };
            return card;
        }

        // ======================================================================
        // 4. YAYIMLA (.NRXPKG)
        // ======================================================================
        private UIElement BuildYayimlaView()
        {
            var pal = NorixThemeManager.Current;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ls = new StackPanel();
            ls.Children.Add(new TextBlock { Text = "1. Yeni Paket Yayımla (.NRXPKG — PC + APK)", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 14) });

            string selectedKind = "oyun";
            var row1 = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 10) };
            var idWrap = NorixUiFactory.CreateTextInput("yeni-projem", "Uygulama Kimliği", out var tId, null, 34);
            idWrap.Margin = new Thickness(0, 0, 6, 0);
            var cbKind = new ComboBox { Height = 34, Margin = new Thickness(6, 0, 0, 0) };
            cbKind.Items.Add("oyun"); cbKind.Items.Add("uygulama"); cbKind.SelectedIndex = 0;
            cbKind.SelectionChanged += (_, _) => { if (cbKind.SelectedItem is string s) selectedKind = s; };
            row1.Children.Add(idWrap); row1.Children.Add(cbKind);
            ls.Children.Add(row1);

            var nameWrap = NorixUiFactory.CreateTextInput("", "Oyun veya Uygulama Adı", out var tName, null, 34);
            nameWrap.Margin = new Thickness(0, 0, 0, 10);
            ls.Children.Add(nameWrap);

            var row2 = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 10) };
            var verWrap = NorixUiFactory.CreateTextInput("1.0.0", "Sürüm", out var tVer, null, 34); verWrap.Margin = new Thickness(0, 0, 6, 0);
            var szWrap = NorixUiFactory.CreateTextInput("250 MB", "Boyut", out var tSize, null, 34); szWrap.Margin = new Thickness(6, 0, 0, 0);
            row2.Children.Add(verWrap); row2.Children.Add(szWrap);
            ls.Children.Add(row2);

            var descWrap = NorixUiFactory.CreateTextInput("", "Açıklama ve yama notu...", out var tDesc, null, 68);
            tDesc.AcceptsReturn = true; tDesc.TextWrapping = TextWrapping.Wrap; tDesc.VerticalContentAlignment = VerticalAlignment.Top; tDesc.Padding = new Thickness(10, 8, 10, 8);
            descWrap.Margin = new Thickness(0, 0, 0, 12);
            ls.Children.Add(descWrap);

            var rowFiles = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 14) };
            var bWin = NorixUiFactory.CreateButton(_pubWinFile == null ? "Windows (.zip/.exe) Seç" : "✓ " + Path.GetFileName(_pubWinFile), NorixTone.Primary, () =>
            {
                var ofd = new OpenFileDialog { Filter = "Windows Paketi|*.zip;*.exe" };
                if (ofd.ShowDialog() == true) { _pubWinFile = ofd.FileName; RenderStageOnly(); }
            }, NorixIcons.Folder, 36, 11.4);
            bWin.Margin = new Thickness(0, 0, 6, 0);

            var bApk = NorixUiFactory.CreateButton(_pubApkFile == null ? "Android (.apk) Seç" : "✓ " + Path.GetFileName(_pubApkFile), NorixTone.Gold, () =>
            {
                var ofd = new OpenFileDialog { Filter = "Android Paketi|*.apk" };
                if (ofd.ShowDialog() == true) { _pubApkFile = ofd.FileName; RenderStageOnly(); }
            }, NorixIcons.Folder, 36, 11.4);
            bApk.Margin = new Thickness(6, 0, 0, 0);
            rowFiles.Children.Add(bWin); rowFiles.Children.Add(bApk);
            ls.Children.Add(rowFiles);

            ls.Children.Add(NorixUiFactory.CreateButton("MAĞAZAYA & NORIX-MASTER USB'YE YAYIMLA", NorixTone.Emerald, () =>
            {
                if (string.IsNullOrWhiteSpace(tName.Text)) { ShowToast("Ad Eksik", "Oyun veya uygulama adı gir.", "error"); return; }
                string appId = (string.IsNullOrWhiteSpace(tId.Text) ? tName.Text : tId.Text).Trim().ToLowerInvariant().Replace(' ', '-');
                var item = new StoreItem
                {
                    AppId = appId, Kind = selectedKind, Name = tName.Text.Trim(),
                    Version = tVer.Text.Trim(), SizeLabel = tSize.Text.Trim(),
                    Description = string.IsNullOrWhiteSpace(tDesc.Text) ? "Norix Native Engine ile yayımlandı." : tDesc.Text.Trim(),
                    BannerFile = "banner-aether-sdk.jpg", IconFile = "icon-plus-3d.png", WinSourcePath = _pubWinFile, ApkSourcePath = _pubApkFile,
                    CodeSnippet = $"var app = NorixAppHost.Define(\"{appId}\", \"{tName.Text.Trim()}\", \"{tVer.Text.Trim()}\");",
                    Updates = new() { new() { Version = "v" + tVer.Text.Trim(), Notes = "NORIX LAUNCHER & Android Norix Store'da yayımlandı." } }
                };
                int idx = _repo.Items.FindIndex(x => x.AppId == appId);
                if (idx >= 0) _repo.Items[idx] = item; else _repo.Items.Insert(0, item);
                _repo.Save();

                string publishTarget = !string.IsNullOrWhiteSpace(_manualUsbPath) ? _manualUsbPath : _repo.Prefs.InstallRoot;
                if (!string.IsNullOrWhiteSpace(publishTarget))
                {
                    var mf = new NorixPackageManifest { AppId = appId, Name = item.Name, Kind = item.Kind, Description = item.Description };
                    mf.Windows.Version = item.Version; mf.Android.Version = item.Version;
                    NorixUsbProtocol.PublishPackageToMaster(publishTarget, mf, _pubWinFile, _pubApkFile);
                }
                _pubWinFile = null; _pubApkFile = null;
                ShowToast("Yayımlandı", $"{item.Name} (v{item.Version}) kataloğa eklendi.", "success");
                _section = item.Kind == "oyun" ? "oyunlar" : "uygulamalar";
                _storeTab = "magaza";
                RenderAll();
            }, NorixIcons.Check, 40, 12.2));

            var leftCard = NorixUiFactory.CreateGlassCard(ls);
            Grid.SetColumn(leftCard, 0);
            grid.Children.Add(leftCard);

            var rs = new StackPanel();
            rs.Children.Add(new TextBlock { Text = "2. Mevcut Paketlere Güncelleme Ver", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 14) });
            foreach (var it in _repo.Items)
            {
                var cur = it;
                var row = new DockPanel();
                var bump = NorixUiFactory.CreateButton("Sürüm +", NorixTone.Gold, () =>
                {
                    var p = cur.Version.Split('.');
                    int patch = p.Length > 2 && int.TryParse(p[2], out var v) ? v + 1 : 1;
                    cur.Version = $"{(p.Length > 0 ? p[0] : "1")}.{(p.Length > 1 ? p[1] : "0")}.{patch}";
                    if (cur.Installed) cur.HasUpdate = true;
                    cur.Updates.Insert(0, new NorixChangelogEntry { Version = "v" + cur.Version, Notes = "NORIX-MASTER üzerinden yeni sürüm yayımlandı." });
                    _repo.Save();
                    ShowToast("Yeni Sürüm Hazır", $"{cur.Name} → v{cur.Version}", "success");
                    RenderStageOnly();
                }, null, 28, 11);
                DockPanel.SetDock(bump, Dock.Right);
                row.Children.Add(bump);
                row.Children.Add(new TextBlock
                {
                    Text = $"{cur.Name}  (v{cur.Version})",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontWeight = FontWeights.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 10, 0)
                });
                rs.Children.Add(new Border
                {
                    Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                    CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 8), Child = row
                });
            }
            var rightCard = NorixUiFactory.CreateGlassCard(rs);
            Grid.SetColumn(rightCard, 2);
            grid.Children.Add(rightCard);

            return grid;
        }

        // ======================================================================
        // 5. USB MASTER & YEREL WI-FI SUNUCUSU
        // ======================================================================
        private UIElement BuildUsbMasterView()
        {
            var pal = NorixThemeManager.Current;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ls = new StackPanel();
            ls.Children.Add(new TextBlock { Text = "NORIX-MASTER Flaş Bellek Yönetimi", Foreground = NorixThemeManager.FreezeBrush(pal.Emerald), FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 0, 0, 12) });
            ls.Children.Add(new TextBlock
            {
                Text = _usbDrive != null
                    ? $"Sürücü: {_usbDrive.DriveLetter} ({_usbDrive.VolumeLabel})\nYol: {_usbDrive.MasterPath}\nBoş Alan: {_usbDrive.FreeSpaceLabel} / {_usbDrive.TotalSpaceLabel}"
                    : (!string.IsNullOrWhiteSpace(_manualUsbPath) ? $"Bağlı Klasör:\n{_manualUsbPath}" : "Takılı bir NORIX-MASTER flaş belleği bulunamadı.\nAşağıdan flaş belleğini seçip tek tıkla kurabilirsin."),
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            var uBtns = new UniformGrid { Columns = 2 };
            var bScan = NorixUiFactory.CreateButton("USB Sürücüleri Tara", NorixTone.Primary, () =>
            {
                DetectUsbDrives();
                RebuildUsbDockCard();
                ShowToast("USB Taraması", _usbDrive != null ? $"Bulundu: {_usbDrive.MasterPath}" : "NORIX-MASTER bulunamadı.", "click");
                RenderStageOnly();
            }, NorixIcons.Refresh, 36, 11.6);
            bScan.Margin = new Thickness(0, 0, 6, 0);

            var bInit = NorixUiFactory.CreateButton("Flaş Klasörü Seç / Kur", NorixTone.Emerald, () =>
            {
                var ofd = new OpenFolderDialog { Title = "Flaş belleğini veya NORIX-MASTER klasörünü seç" };
                if (ofd.ShowDialog() == true)
                {
                    _manualUsbPath = NorixUsbProtocol.InitializeMasterDirectory(ofd.FolderName);
                    DetectUsbDrives();
                    RebuildUsbDockCard();
                    ShowToast("NORIX-MASTER Hazır", $"Yönetici belleği kuruldu: {_manualUsbPath}", "success");
                    RenderStageOnly();
                }
            }, NorixIcons.Usb, 36, 11.6);
            bInit.Margin = new Thickness(6, 0, 0, 0);
            uBtns.Children.Add(bScan); uBtns.Children.Add(bInit);
            ls.Children.Add(uBtns);

            var leftCard = NorixUiFactory.CreateGlassCard(ls);
            Grid.SetColumn(leftCard, 0);
            grid.Children.Add(leftCard);

            var lan = NorixKernel.Current.LanServer;
            var rs = new StackPanel();
            rs.Children.Add(new TextBlock { Text = "Android (Norix Store) Bağlantı & Wi-Fi Sunucusu", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 0, 0, 12) });
            rs.Children.Add(new TextBlock
            {
                Text = lan.IsRunning
                    ? $"DURUM: AKTİF\nAdres: {lan.ActiveUrl}\nAndroid Norix Store uygulaması bu PC'yi otomatik bulur (UDP Keşif) veya bu adresi telefon tarayıcısından da açabilirsin.\nSon Android Eşitleme: {(lan.LastAndroidSyncAt.HasValue ? lan.LastAndroidSyncAt.Value.ToString("HH:mm:ss") : "Bekleniyor")}"
                    : $"DURUM: KAPALI\nPort: {_repo.Prefs.WifiPort}\nBaşlattığında flaş belleğindeki paketler aynı Wi-Fi üzerinden telefona açılır.",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });
            rs.Children.Add(NorixUiFactory.CreateButton(lan.IsRunning ? "Wi-Fi Sunucusunu Durdur" : "Yerel Wi-Fi Sunucusunu Başlat", lan.IsRunning ? NorixTone.Danger : NorixTone.Gold, () =>
            {
                if (lan.IsRunning) { lan.Stop(); ShowToast("Wi-Fi Durduruldu", "Yerel dağıtım kapatıldı.", "click"); }
                else
                {
                    var url = StartAndroidWifiServer();
                    ShowToast("Wi-Fi Aktif", $"Telefon bağlantı adresi: {url}", "success");
                }
                RenderStageOnly();
            }, NorixIcons.Wifi, 36, 11.8));

            var rightCard = NorixUiFactory.CreateGlassCard(rs);
            Grid.SetColumn(rightCard, 2);
            grid.Children.Add(rightCard);
            return grid;
        }

        // ======================================================================
        // 6. NORIX STORE → UYGULAMALAR / OYUNLAR İNCELEYİCİ & ÇEKİRDEK + YAMA NOTLARI ŞERİDİ (Madde 6)
        // ======================================================================
        private UIElement BuildNorixInspectorView(string kind)
        {
            var pal = NorixThemeManager.Current;
            var list = _repo.Items.Where(i => i.Kind == kind).ToList();
            string curId = kind == "oyun" ? _inspectorGameId : _inspectorAppId;
            var sel = list.FirstOrDefault(i => i.AppId == curId) ?? list.First();

            var root = new StackPanel();
            var pills = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (var it in list)
            {
                var cur = it;
                var b = NorixUiFactory.CreateButton(cur.Name, cur.AppId == sel.AppId ? NorixTone.Primary : NorixTone.Default, () =>
                {
                    if (kind == "oyun") _inspectorGameId = cur.AppId; else _inspectorAppId = cur.AppId;
                    RenderStageOnly();
                }, null, 34, 11.8);
                b.Margin = new Thickness(0, 0, 10, 8);
                pills.Children.Add(b);
            }
            root.Children.Add(pills);

            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ls = new StackPanel();
            ls.Children.Add(new TextBlock { Text = $"KODLAR ({sel.AppId})", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, 0, 0, 8) });
            var cv = new NorixCodeViewer { Height = 160, Margin = new Thickness(0, 0, 0, 14) };
            cv.SetCode(sel.CodeSnippet);
            ls.Children.Add(cv);

            ls.Children.Add(new TextBlock { Text = "3B RESİM TASARIMLARI", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, 0, 0, 8) });
            var artGrid = new Grid { Height = 200 };
            artGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.7, GridUnitType.Star) });
            artGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            artGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var img1 = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(sel.BannerFile)), Stretch = Stretch.Uniform };
            var img2 = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(sel.IconFile)), Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(img1, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(img2, BitmapScalingMode.HighQuality);

            var b1 = new Border { Background = NorixThemeManager.FreezeBrush(pal.BgVoid), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = img1 };
            var b2 = new Border { Background = NorixThemeManager.FreezeBrush(pal.BgVoid), CornerRadius = new CornerRadius(10), Padding = new Thickness(8), Child = img2 };
            Grid.SetColumn(b1, 0); Grid.SetColumn(b2, 2);
            artGrid.Children.Add(b1); artGrid.Children.Add(b2);
            ls.Children.Add(artGrid);

            var leftCard = NorixUiFactory.CreateGlassCard(ls);
            Grid.SetColumn(leftCard, 0);
            split.Children.Add(leftCard);

            var rs = new StackPanel();
            rs.Children.Add(new TextBlock { Text = $"GÜNCELLEMELER ({sel.Name})", Foreground = NorixThemeManager.FreezeBrush(pal.Emerald), FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, 0, 0, 12) });
            foreach (var u in sel.Updates)
            {
                rs.Children.Add(new TextBlock { Text = $"● {u.Version}  ({u.Date})", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 12 });
                rs.Children.Add(new TextBlock { Text = u.Notes, Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 14) });
            }
            var rightCard = NorixUiFactory.CreateGlassCard(rs);
            Grid.SetColumn(rightCard, 2);
            split.Children.Add(rightCard);

            root.Children.Add(split);
            return root;
        }

        private UIElement BuildNorixCoreSplitView()
        {
            var pal = NorixThemeManager.Current;
            var sources = _repo.LoadEngineSourceFiles();
            if (!sources.ContainsKey(_activeCodeFile) && sources.Count > 0) _activeCodeFile = sources.Keys.First();
            string activeCode = sources.TryGetValue(_activeCodeFile, out var c) ? c : "// Kaynak kodu bulunamadı.";

            var root = new StackPanel();

            // ÜST ŞERİT: NORIXIUM v1.0 APEX CANLI TELEMETRİ + PROFILER DIŞA AKTAR
            var statsBar = new DockPanel();
            var bTrace = NorixUiFactory.CreateButton("Chrome Trace Profiler Kaydet", NorixTone.Gold, () =>
            {
                var sfd = new SaveFileDialog { FileName = "norixium-trace.json", Filter = "Chrome Trace JSON|*.json" };
                if (sfd.ShowDialog() == true)
                {
                    File.WriteAllText(sfd.FileName, NorixKernel.Current.Foundation.Profiler.ExportChromeTraceJson());
                    ShowToast("Profiler Kaydedildi", sfd.FileName, "success");
                }
            }, NorixIcons.Download, 30, 11);
            DockPanel.SetDock(bTrace, Dock.Right);
            statsBar.Children.Add(bTrace);

            var statRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var cpuIco = NorixIcons.Create(NorixIcons.Cpu, NorixThemeManager.FreezeBrush(pal.Accent), 16, 1.8);
            cpuIco.Margin = new Thickness(0, 0, 9, 0);
            statRow.Children.Add(cpuIco);
            double memMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            statRow.Children.Add(new TextBlock
            {
                Text = $"NORIX LAUNCHER {NorixVersion.Tag}   •   NORI v{NorixKernel.Current.FoundationVersion}   •   İşçiler: {NorixKernel.Current.Foundation.Jobs.WorkerCount}   •   DSP: {(NorixAudioSynth.IsDspActive ? "64ch" : "Hazır")}   •   Bellek: {memMb:F1} MB",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.2, FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            statsBar.Children.Add(statRow);
            var statsCard = NorixUiFactory.CreateGlassCard(statsBar, padding: new Thickness(14, 9, 14, 9));
            statsCard.Margin = new Thickness(0, 0, 0, 12);
            root.Children.Add(statsCard);

            // ORTA BÖLÜM (Madde 6: İki alan alttan yukarıya hafifçe küçültüldü; sağ taraf artık 'GÜNCELLEMELER')
            var split = new Grid { MinHeight = 445 };
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftStack = new StackPanel();
            var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var bCopy = NorixUiFactory.CreateButton("Kopyala", NorixTone.Primary, () =>
            {
                Clipboard.SetText(activeCode.Replace("\n", "\r\n"));
                ShowToast("Kopyalandı", $"{_activeCodeFile} panoya kopyalandı.", "success");
            }, NorixIcons.Copy, 28, 11);
            bCopy.Margin = new Thickness(0, 0, 8, 0);
            var bExp = NorixUiFactory.CreateButton("Dışa Aktar", NorixTone.Gold, () =>
            {
                var sfd = new SaveFileDialog { FileName = _activeCodeFile, Filter = "C# Dosyası|*.cs" };
                if (sfd.ShowDialog() == true) { File.WriteAllText(sfd.FileName, activeCode.Replace("\n", "\r\n")); ShowToast("Dışa Aktarıldı", sfd.FileName, "success"); }
            }, NorixIcons.Download, 28, 11);
            btns.Children.Add(bCopy); btns.Children.Add(bExp);
            DockPanel.SetDock(btns, Dock.Right);
            topBar.Children.Add(btns);
            topBar.Children.Add(new TextBlock { Text = "NORI v1.2.3 OMNIPLATFORM & ENGINE", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.ExtraBold, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            leftStack.Children.Add(topBar);

            var tabsStack = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var fn in sources.Keys)
            {
                string f = fn;
                var tb = NorixUiFactory.CreateButton(f, f == _activeCodeFile ? NorixTone.Primary : NorixTone.Default, () => { _activeCodeFile = f; RenderStageOnly(); }, null, 26, 10.6);
                tb.Margin = new Thickness(0, 0, 6, 6);
                tabsStack.Children.Add(tb);
            }
            leftStack.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, 0, 8), Content = tabsStack });

            var codeViewer = new NorixCodeViewer { Height = 232, Margin = new Thickness(0, 0, 0, 10) };
            codeViewer.SetCode(activeCode);
            leftStack.Children.Add(codeViewer);

            var conHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
            var tIco = NorixIcons.Create(NorixIcons.Terminal, NorixThemeManager.FreezeBrush(pal.Emerald), 13.5, 1.8);
            tIco.Margin = new Thickness(0, 0, 7, 0);
            conHdr.Children.Add(tIco);
            conHdr.Children.Add(new TextBlock { Text = "NORI v1.2.3 GELİŞTİRİCİ KONSOLU (CVar & Komutlar)", Foreground = NorixThemeManager.FreezeBrush(pal.Emerald), FontWeight = FontWeights.Bold, FontSize = 11.2 });
            leftStack.Children.Add(conHdr);

            var outBox = new Border
            {
                Background = NorixThemeManager.FreezeBrush(Color.FromRgb(6, 9, 16)),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7, 10, 7), Height = 76, Margin = new Thickness(0, 0, 0, 7),
                Child = new ScrollViewer
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Content = new TextBlock
                    {
                        Text = _consoleOutput,
                        Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(154, 230, 198)),
                        FontFamily = new FontFamily("Consolas"), FontSize = 10.8, TextWrapping = TextWrapping.Wrap
                    }
                }
            };
            leftStack.Children.Add(outBox);

            var cmdRow = new DockPanel();
            var cmdWrap = NorixUiFactory.CreateTextInput("", "Komut yaz: help, sys.stats, vault.info, norix.info, sim.tps 120...", out var txtCmd, NorixIcons.Terminal, 30);
            void RunCmd()
            {
                string cLine = txtCmd.Text.Trim();
                if (string.IsNullOrWhiteSpace(cLine)) return;
                _consoleOutput = NorixKernel.Current.ExecuteConsoleCommand(cLine);
                RenderStageOnly();
            }
            txtCmd.KeyDown += (_, e) => { if (e.Key == Key.Enter) RunCmd(); };
            var bRun = NorixUiFactory.CreateButton("Çalıştır", NorixTone.Emerald, RunCmd, null, 30, 11);
            bRun.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(bRun, Dock.Right);
            cmdRow.Children.Add(bRun);
            cmdRow.Children.Add(cmdWrap);
            leftStack.Children.Add(cmdRow);

            var leftCard = NorixUiFactory.CreateGlassCard(leftStack, padding: new Thickness(14));
            Grid.SetColumn(leftCard, 0);
            split.Children.Add(leftCard);

            // SAĞ: GÜNCELLEMELER (Madde 6: Başlık 'Güncellemeler' olarak değişti!) + CANLI GÜNLÜK
            var rs = new StackPanel();
            rs.Children.Add(new TextBlock { Text = "GÜNCELLEMELER", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.ExtraBold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 10) });
            foreach (var u in StoreRepository.CoreUpdates)
            {
                rs.Children.Add(new TextBlock { Text = $"● {u.Version}  [{u.Badge}]  —  {u.Date}", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 11.4, TextWrapping = TextWrapping.Wrap });
                foreach (var ch in u.Changes)
                    rs.Children.Add(new TextBlock { Text = "• " + ch, Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 2, 0, 2) });
                rs.Children.Add(new Border { Height = 1, Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Border, 100)), Margin = new Thickness(0, 7, 0, 7) });
            }

            rs.Children.Add(new TextBlock { Text = "CANLI NORI v1.2.3 GÜNLÜĞÜ (LOGGER)", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 11.5, Margin = new Thickness(0, 4, 0, 5) });
            foreach (var log in NorixKernel.Current.GetLogs(8))
            {
                rs.Children.Add(new TextBlock
                {
                    Text = $"[{log.Time}] [{log.Source}] {log.Message}",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontFamily = new FontFamily("Consolas"), FontSize = 10, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 2)
                });
            }

            var rightCard = NorixUiFactory.CreateGlassCard(new ScrollViewer { MaxHeight = 438, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = rs }, padding: new Thickness(14));
            Grid.SetColumn(rightCard, 2);
            split.Children.Add(rightCard);

            root.Children.Add(split);

            // MADDE 6: İKİSİNİN ALTINDA SOLDAN SAĞA UZUN ÇİZGİ HALİNDE TIKLANABİLİR 'YAMA NOTLARI' BÖLÜMÜ!
            var stripGrid = new Grid();
            var stripContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var stripIco = NorixIcons.Create(NorixIcons.Sparkles, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            stripIco.Margin = new Thickness(0, 0, 10, 0);
            stripContent.Children.Add(stripIco);
            stripContent.Children.Add(new TextBlock
            {
                Text = "YAMA NOTLARI",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(13.5),
                FontWeight = FontWeights.ExtraBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            stripContent.Children.Add(new TextBlock
            {
                Text = "   —   Sol: Oyun & Uygulama Yama Notları  |  Sağ: NORIX LAUNCHER Yama Notları (Açmak için tıkla)",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.4),
                VerticalAlignment = VerticalAlignment.Center
            });
            stripGrid.Children.Add(stripContent);

            var patchBar = new Border
            {
                Height = 46,
                Margin = new Thickness(0, 14, 0, 0),
                CornerRadius = new CornerRadius(10),
                Background = new LinearGradientBrush(NorixThemeManager.WithAlpha(pal.Accent, 32), NorixThemeManager.WithAlpha(pal.AccentSecondary, 34), 0),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand,
                Child = stripGrid
            };
            patchBar.MouseEnter += (_, _) => patchBar.Background = new LinearGradientBrush(NorixThemeManager.WithAlpha(pal.Accent, 62), NorixThemeManager.WithAlpha(pal.AccentSecondary, 58), 0);
            patchBar.MouseLeave += (_, _) => patchBar.Background = new LinearGradientBrush(NorixThemeManager.WithAlpha(pal.Accent, 32), NorixThemeManager.WithAlpha(pal.AccentSecondary, 34), 0);
            patchBar.MouseLeftButtonUp += (_, _) =>
            {
                NorixAudioSynth.Play("click");
                var dlg = new PatchNotesSplitWindow(_repo.Items) { Owner = this };
                dlg.ShowDialog();
            };
            root.Children.Add(patchBar);

            return root;
        }

        // ======================================================================
        // 7. AYARLAR → SİSTEM AYARLARI
        //    - MADDE 3: SOLDA BENZERSİZ HESAP KODU (Geri Yükle / Değiştir — Oyun kurulumundan bağımsız!)
        //    - MADDE 9: SAĞDA 'İndirilen Uygulamalar' + 'Seç' Klasör Seçici + Yerel Depolama & Kasa Yedeği
        // ======================================================================
        private UIElement BuildSistemAyarlariView()
        {
            var pal = NorixThemeManager.Current;
            var unicodeCodeFont = new FontFamily("Segoe UI, Segoe UI Symbol, Consolas");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // ==================================================================
            // SOL SÜTUN: NORIX HESAP KODU & GERİ YÜKLEME MERKEZİ
            // ==================================================================
            var acctStack = new StackPanel();

            acctStack.Children.Add(new TextBlock
            {
                Text = "Norix Hesap Kodu",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14.5),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            acctStack.Children.Add(new TextBlock
            {
                Text = "Bu benzersiz hesap kodu yaptığın tüm tema, özelleştirme, istek listesi, klasör, ayar ve AI değişikliklerini taşır. Başka bir bilgisayarda veya yeniden kurulumda bu kodu girdiğinde hesabın aynen geri gelir.\nNot: Yüklediğin veya sildiğin oyun/uygulamalar bu koddan tamamen bağımsızdır.",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = 11.4,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var bCopyCode = NorixUiFactory.CreateButton("Kodu Kopyala", NorixTone.Primary, () =>
            {
                string latestPortable = _repo.BuildCurrentAccountCode();
                _repo.Prefs.AccountCode = latestPortable;
                _repo.Save();
                Clipboard.SetText(latestPortable);
                ShowToast("Hesap Kodu Kopyalandı", "Güncel hesap kodun panoya kopyalandı.", "success");
            }, NorixIcons.Copy, 38, 12);
            bCopyCode.Margin = new Thickness(0, 0, 0, 18);
            acctStack.Children.Add(bCopyCode);

            acctStack.Children.Add(new Border
            {
                Height = 1,
                Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Border, 120)),
                Margin = new Thickness(0, 0, 0, 14)
            });

            acctStack.Children.Add(new TextBlock
            {
                Text = "Hesap Kodu Gir:",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontWeight = FontWeights.Bold,
                FontSize = 11.8,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var restoreBox = new TextBox
            {
                Text = string.Empty,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = false,
                Height = 84,
                FontFamily = unicodeCodeFont,
                FontSize = 11,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                CaretBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10, 8, 10, 8)
            };
            var restoreBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1.1),
                Margin = new Thickness(0, 0, 0, 12),
                Child = restoreBox
            };
            acctStack.Children.Add(restoreBorder);

            var restoreRow = new UniformGrid { Columns = 2 };
            var bPaste = NorixUiFactory.CreateButton("Yapıştır", NorixTone.Ghost, () =>
            {
                try { if (Clipboard.ContainsText()) restoreBox.Text = Clipboard.GetText().Trim(); } catch { }
            }, NorixIcons.Copy, 36, 11.6);
            bPaste.Margin = new Thickness(0, 0, 6, 0);

            var bRestore = NorixUiFactory.CreateButton("Hesabı Geri Yükle", NorixTone.Emerald, () =>
            {
                if (_repo.TryRestoreFromAccountCode(restoreBox.Text, out string msg))
                    ApplyRestoredAccountToUi(msg);
                else
                    ShowToast("Geçersiz Hesap Kodu", msg, "error");
            }, NorixIcons.Check, 36, 11.6);
            bRestore.Margin = new Thickness(6, 0, 0, 0);
            restoreRow.Children.Add(bPaste);
            restoreRow.Children.Add(bRestore);
            acctStack.Children.Add(restoreRow);

            var leftAcctCard = NorixUiFactory.CreateGlassCard(acctStack, borderOverride: NorixThemeManager.WithAlpha(pal.Gold, 145));
            Grid.SetColumn(leftAcctCard, 0);
            grid.Children.Add(leftAcctCard);

            // ==================================================================
            // SAĞ SÜTUN: MADDE 9 ('İndirilen Uygulamalar' + 'Seç') & KASA YEDEĞİ
            // ==================================================================
            var rightColStack = new StackPanel();

            // ÜST SAĞ KART: İndirilen Uygulamalar & Yerel Ayarlar
            var sysStack = new StackPanel();
            sysStack.Children.Add(new TextBlock { Text = "Depolama & Sistem Ayarları", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 14, Margin = new Thickness(0, 0, 0, 12) });

            // MADDE 9: 'İndirilen Uygulamalar' + Sağda 'Seç' Klasör Seçici!
            sysStack.Children.Add(new TextBlock { Text = "İndirilen Uygulamalar:", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11.4, Margin = new Thickness(0, 0, 0, 5) });
            var folderRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var bPickFolder = NorixUiFactory.CreateButton("Seç", NorixTone.Primary, () =>
            {
                var ofd = new OpenFolderDialog
                {
                    Title = "İndirilen Uygulamalar klasörünü seç",
                    InitialDirectory = Directory.Exists(_repo.Prefs.InstallRoot) ? _repo.Prefs.InstallRoot : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
                };
                if (ofd.ShowDialog() == true && !string.IsNullOrWhiteSpace(ofd.FolderName))
                {
                    _repo.Prefs.InstallRoot = ofd.FolderName;
                    _repo.Save();
                    ShowToast("Klasör Seçildi", $"İndirilen Uygulamalar konumu güncellendi:\n{ofd.FolderName}", "success");
                    RenderStageOnly();
                }
            }, NorixIcons.Folder, 34, 11.6);
            bPickFolder.Width = 86;
            bPickFolder.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(bPickFolder, Dock.Right);
            folderRow.Children.Add(bPickFolder);

            var rootWrap = NorixUiFactory.CreateTextInput(_repo.Prefs.InstallRoot, "Klasör seç...", out var tRoot, NorixIcons.Folder, 34);
            tRoot.IsReadOnly = true;
            folderRow.Children.Add(rootWrap);
            sysStack.Children.Add(folderRow);

            sysStack.Children.Add(new TextBlock { Text = "Yerel Wi-Fi Dağıtım Portu:", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11.4, Margin = new Thickness(0, 0, 0, 5) });
            var portWrap = NorixUiFactory.CreateTextInput(_repo.Prefs.WifiPort.ToString(), "4646", out var tPort, null, 34);
            portWrap.Width = 150; portWrap.HorizontalAlignment = HorizontalAlignment.Left; portWrap.Margin = new Thickness(0, 0, 0, 10);
            sysStack.Children.Add(portWrap);

            bool autoSync = _repo.Prefs.UsbAutoSync;
            sysStack.Children.Add(NorixUiFactory.CreateToggleField("Flaş bellek takıldığında otomatik tara", autoSync, v => autoSync = v));

            var leftBtns = new UniformGrid { Columns = 2, Margin = new Thickness(0, 10, 0, 0) };
            var bSave = NorixUiFactory.CreateButton("Ayarları Kaydet", NorixTone.Emerald, () =>
            {
                if (int.TryParse(tPort.Text, out int p) && p > 1000) _repo.Prefs.WifiPort = p;
                _repo.Prefs.UsbAutoSync = autoSync;
                _repo.Save();
                ShowToast("Kaydedildi", "Sistem ayarları Norixium Vault'a kaydedildi.", "success");
            }, NorixIcons.Check, 35, 11.4);
            bSave.Margin = new Thickness(0, 0, 6, 0);

            var bShortcut = NorixUiFactory.CreateButton("Masaüstü Kısayolu (.lnk)", NorixTone.Primary, CreateStoreDesktopShortcut, NorixIcons.Shortcut, 35, 11.2);
            bShortcut.Margin = new Thickness(6, 0, 0, 0);
            leftBtns.Children.Add(bSave);
            leftBtns.Children.Add(bShortcut);
            sysStack.Children.Add(leftBtns);

            var sysCard = NorixUiFactory.CreateGlassCard(sysStack);
            sysCard.Margin = new Thickness(0, 0, 0, 14);
            rightColStack.Children.Add(sysCard);

            // ALT SAĞ KART: Norixium Kasa Yedeği
            var rs = new StackPanel();
            rs.Children.Add(new TextBlock { Text = "Norixium Kasa Yedeği & Sıfırlama", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 8) });
            rs.Children.Add(new TextBlock
            {
                Text = $"Atomik .bak korumalı kasa konumu:\n{NorixKernel.Current.Vault.RootDirectory}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Consolas"), FontSize = 10.4, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var bRow = new UniformGrid { Columns = 2 };
            var bBak = NorixUiFactory.CreateButton("Tam Kasa Yedeği İndir", NorixTone.Primary, () =>
            {
                var sfd = new SaveFileDialog { FileName = "norixium-vault-yedek.json", Filter = "JSON|*.json" };
                if (sfd.ShowDialog() == true) { File.WriteAllText(sfd.FileName, NorixKernel.Current.Vault.ExportSnapshotJson()); ShowToast("Yedeklendi", sfd.FileName, "success"); }
            }, NorixIcons.Download, 35, 11.2);
            bBak.Margin = new Thickness(0, 0, 6, 0);

            var bRes = NorixUiFactory.CreateButton("Kataloğu Sıfırla", NorixTone.Gold, () =>
            {
                _repo.ResetDefaults();
                ShowToast("Sıfırlandı", "Varsayılan katalog yüklendi.", "success");
                RenderStageOnly();
            }, NorixIcons.Refresh, 35, 11.2);
            bRes.Margin = new Thickness(6, 0, 0, 0);
            bRow.Children.Add(bBak); bRow.Children.Add(bRes);
            rs.Children.Add(bRow);

            rightColStack.Children.Add(NorixUiFactory.CreateGlassCard(rs));
            Grid.SetColumn(rightColStack, 2);
            grid.Children.Add(rightColStack);

            return grid;
        }
        // ======================================================================
        // 8. MADDE 3: KAYDEDİLENLER → İSTEK LİSTESİ (Play Store Mantığı — Hesaba Bağlı!)
        //    Üstte: OYUNLAR | Bir altında: UYGULAMALAR
        // ======================================================================
        private UIElement BuildIstekListesiView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            var wishItems = _repo.WishlistIds
                .Select(id => _repo.Items.FirstOrDefault(x => string.Equals(x.AppId, id, StringComparison.OrdinalIgnoreCase)))
                .Where(x => x != null)
                .ToList();

            var wishGames = wishItems.Where(i => i.Kind == "oyun").ToList();
            var wishApps = wishItems.Where(i => i.Kind == "uygulama").ToList();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            var countPill = NorixUiFactory.CreatePill($"{wishGames.Count} Oyun  •  {wishApps.Count} Uygulama", pal.Gold);
            DockPanel.SetDock(countPill, Dock.Right);
            hdr.Children.Add(countPill);

            var titleStack = new StackPanel();
            var tRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var bIco = NorixIcons.Create(NorixIcons.Bookmark, NorixThemeManager.FreezeBrush(pal.Gold), 17, 1.8, filled: true);
            bIco.Margin = new Thickness(0, 0, 9, 0);
            tRow.Children.Add(bIco);
            tRow.Children.Add(new TextBlock
            {
                Text = "İSTEK LİSTESİ",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16.5),
                FontWeight = FontWeights.ExtraBold
            });
            titleStack.Children.Add(tRow);
            titleStack.Children.Add(new TextBlock
            {
                Text = "Beğendiğin oyun ve uygulamaları burada topla — istek listen hesabına bağlıdır ve hesap kodunla birlikte taşınır.",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = 11.4,
                Margin = new Thickness(0, 4, 0, 0)
            });
            hdr.Children.Add(titleStack);
            root.Children.Add(hdr);

            // ÜST BÖLÜM: OYUNLAR
            var gameHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var gIco = NorixIcons.Create(NorixIcons.Gamepad, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            gIco.Margin = new Thickness(0, 0, 8, 0);
            gameHdr.Children.Add(gIco);
            gameHdr.Children.Add(new TextBlock
            {
                Text = $"OYUNLAR  ({wishGames.Count})",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14.5),
                FontWeight = FontWeights.ExtraBold
            });
            root.Children.Add(gameHdr);

            if (wishGames.Count == 0)
            {
                var emptyG = new DockPanel();
                var bGoG = NorixUiFactory.CreateButton("Oyunlara Göz At", NorixTone.Primary, () =>
                {
                    _section = "oyunlar"; _storeTab = "magaza"; RenderAll();
                }, NorixIcons.Gamepad, 32, 11.2);
                DockPanel.SetDock(bGoG, Dock.Right);
                emptyG.Children.Add(bGoG);
                emptyG.Children.Add(new TextBlock
                {
                    Text = "İstek listende henüz oyun yok. Oyunlar mağazasındaki yer imi düğmesine basarak istediğin oyunları buraya ekleyebilirsin.",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontSize = 11.8, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 14, 0)
                });
                var egCard = NorixUiFactory.CreateGlassCard(emptyG, padding: new Thickness(16, 18, 16, 18));
                egCard.Margin = new Thickness(0, 0, 0, 22);
                root.Children.Add(egCard);
            }
            else
            {
                var gWrap = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                foreach (var g in wishGames) gWrap.Children.Add(BuildWishlistCard(g));
                root.Children.Add(gWrap);
            }

            // AYIRICI ÇİZGİ
            root.Children.Add(new Border
            {
                Height = 1.2,
                Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(NorixThemeManager.GetFrameBorderColor(), 150)),
                Margin = new Thickness(0, 2, 0, 18)
            });

            // ALT BÖLÜM: UYGULAMALAR
            var appHdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var aIco = NorixIcons.Create(NorixIcons.AppsGrid, NorixThemeManager.FreezeBrush(pal.Gold), 15, 1.8);
            aIco.Margin = new Thickness(0, 0, 8, 0);
            appHdr.Children.Add(aIco);
            appHdr.Children.Add(new TextBlock
            {
                Text = $"UYGULAMALAR  ({wishApps.Count})",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14.5),
                FontWeight = FontWeights.ExtraBold
            });
            root.Children.Add(appHdr);

            if (wishApps.Count == 0)
            {
                var emptyA = new DockPanel();
                var bGoA = NorixUiFactory.CreateButton("Uygulamalara Göz At", NorixTone.Gold, () =>
                {
                    _section = "uygulamalar"; _storeTab = "magaza"; RenderAll();
                }, NorixIcons.AppsGrid, 32, 11.2);
                DockPanel.SetDock(bGoA, Dock.Right);
                emptyA.Children.Add(bGoA);
                emptyA.Children.Add(new TextBlock
                {
                    Text = "İstek listende henüz uygulama yok. Uygulamalar mağazasındaki yer imi düğmesine basarak istediğin uygulamaları buraya ekleyebilirsin.",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontSize = 11.8, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 14, 0)
                });
                root.Children.Add(NorixUiFactory.CreateGlassCard(emptyA, padding: new Thickness(16, 18, 16, 18)));
            }
            else
            {
                var aWrap = new WrapPanel { Orientation = Orientation.Horizontal };
                foreach (var a in wishApps) aWrap.Children.Add(BuildWishlistCard(a));
                root.Children.Add(aWrap);
            }

            return root;
        }

        private Border BuildWishlistCard(StoreItem item)
        {
            var pal = NorixThemeManager.Current;
            var stack = new StackPanel();

            var media = new Grid { Height = 124, ClipToBounds = true };
            var banBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.BannerFile));
            if (banBmp != null)
            {
                var img = new Image { Source = banBmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                media.Children.Add(img);
            }
            media.Children.Add(new Border
            {
                Background = new LinearGradientBrush(Color.FromArgb(24, 5, 8, 16), Color.FromArgb(232, pal.Surface.R, pal.Surface.G, pal.Surface.B), 90)
            });

            var icoBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(item.IconFile));
            if (icoBmp != null)
            {
                var ico = new Image { Source = icoBmp, Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10) };
                RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
                media.Children.Add(ico);
            }

            string badgeTxt = item.Installed ? (item.HasUpdate ? "Güncelleme Var" : "✓ Yüklü") : item.SizeLabel;
            var badge = NorixUiFactory.CreatePill(badgeTxt, item.Installed ? (item.HasUpdate ? pal.Gold : pal.Emerald) : pal.Accent);
            badge.HorizontalAlignment = HorizontalAlignment.Right;
            badge.VerticalAlignment = VerticalAlignment.Top;
            badge.Margin = new Thickness(10);
            media.Children.Add(badge);
            stack.Children.Add(media);

            var body = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            body.Children.Add(new TextBlock
            {
                Text = item.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.6),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            body.Children.Add(new TextBlock
            {
                Text = $"v{item.Version}  •  {item.Developer}  •  {string.Join(" / ", item.Platforms)}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = 10.4,
                Margin = new Thickness(0, 3, 0, 8),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            body.Children.Add(new TextBlock
            {
                Text = item.Description,
                Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(198, 210, 228)),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 36,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var actionDock = new DockPanel();
            var bRemove = NorixUiFactory.CreateButton("Çıkar", NorixTone.Danger, () => ToggleWishlistItem(item), NorixIcons.Trash, 31, 10.8);
            bRemove.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(bRemove, Dock.Right);
            actionDock.Children.Add(bRemove);

            var bMain = item.Installed
                ? NorixUiFactory.CreateButton(item.HasUpdate ? "Güncelle" : "Aç", item.HasUpdate ? NorixTone.Gold : NorixTone.Emerald, () => { if (item.HasUpdate) HandleInstallOrUpdate(item); else HandleOpen(item); }, item.HasUpdate ? NorixIcons.Refresh : NorixIcons.Play, 31, 11.2, filledIcon: !item.HasUpdate)
                : NorixUiFactory.CreateButton($"Yükle ({item.SizeLabel})", NorixTone.Primary, () => HandleInstallOrUpdate(item), NorixIcons.Download, 31, 11.2);
            actionDock.Children.Add(bMain);

            body.Children.Add(actionDock);
            stack.Children.Add(body);

            var card = NorixUiFactory.CreateGlassCard(stack, padding: new Thickness(0));
            card.Width = 294;
            card.Margin = new Thickness(0, 0, 14, 14);
            card.ClipToBounds = true;
            card.MouseEnter += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(pal.Gold);
            card.MouseLeave += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            return card;
        }
        // ======================================================================
        // 9. TAM EKRAN 'OYUNLAR' VİTRİNİ (Sol menü gizli, sol üstte 'ANA SAYFA')
        //    Farklı yerleşim ve tasarım — sonraki aşamalarda özelleştirmeye hazır!
        // ======================================================================
        private UIElement BuildOyunlarVitrinView()
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            var games = _repo.Items.Where(i => i.Kind == "oyun").ToList();
            var featured = games.FirstOrDefault(g => g.AppId == _activeVitrinGameId) ?? games.FirstOrDefault() ?? _repo.Items.First();

            var root = new StackPanel();

            // A. ÜST PANORAMİK SAHNE (Sol: Büyük Vitrin Kartı | Sağ: Dikey Hızlı Seçim & Özel Alan)
            var topArena = new Grid { Margin = new Thickness(0, 0, 0, 22) };
            topArena.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) });
            topArena.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            topArena.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Sol Panoramik Sahne
            var stageGrid = new Grid { Height = 330, ClipToBounds = true };
            var banBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(featured.BannerFile));
            if (banBmp != null)
            {
                var bgImg = new Image { Source = banBmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(bgImg, BitmapScalingMode.HighQuality);
                stageGrid.Children.Add(bgImg);
            }
            stageGrid.Children.Add(new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(40, 5, 8, 16), 0.0),
                    new(Color.FromArgb(185, 5, 8, 16), 0.52),
                    new(Color.FromArgb(248, 5, 8, 16), 1.0)
                }, new Point(0.5, 0), new Point(0.5, 1))
            });

            var stageContent = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(28, 22, 28, 24) };
            var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            badgeRow.Children.Add(NorixUiFactory.CreatePill("VİTRİN OYUNU", pal.Gold));
            badgeRow.Children.Add(NorixUiFactory.CreatePill(featured.Installed ? "✓ KURULU & HAZIR" : featured.SizeLabel, featured.Installed ? pal.Emerald : pal.Accent));
            badgeRow.Children.Add(NorixUiFactory.CreatePill("v" + featured.Version, pal.TextMuted));
            stageContent.Children.Add(badgeRow);

            stageContent.Children.Add(new TextBlock
            {
                Text = featured.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(28),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 6)
            });
            stageContent.Children.Add(new TextBlock
            {
                Text = featured.Description,
                Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(210, 220, 236)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.6),
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 620,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 16)
            });

            var actRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (featured.Installed)
            {
                var bPlay = NorixUiFactory.CreateButton("HEMEN OYNA", NorixTone.Emerald, () => HandleOpen(featured), NorixIcons.Play, 40, 12.8, filledIcon: true);
                bPlay.Margin = new Thickness(0, 0, 10, 0);
                actRow.Children.Add(bPlay);
            }
            else
            {
                var bInst = NorixUiFactory.CreateButton($"YÜKLE ({featured.SizeLabel})", NorixTone.Emerald, () => HandleInstallOrUpdate(featured), NorixIcons.Download, 40, 12.4);
                bInst.Margin = new Thickness(0, 0, 10, 0);
                actRow.Children.Add(bInst);
            }
            bool fwish = _repo.IsInWishlist(featured.AppId);
            var bWish = NorixUiFactory.CreateButton(fwish ? "İstek Listesinde" : "İstek Listesine Ekle", fwish ? NorixTone.Gold : NorixTone.Ghost, () => ToggleWishlistItem(featured), NorixIcons.Bookmark, 40, 11.6, filledIcon: fwish);
            actRow.Children.Add(bWish);
            stageContent.Children.Add(actRow);
            stageGrid.Children.Add(stageContent);

            var leftStageCard = new Border
            {
                CornerRadius = new CornerRadius(cfg.CornerRadius + 6),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 180)),
                BorderThickness = new Thickness(1.3),
                ClipToBounds = true,
                Child = stageGrid
            };
            Grid.SetColumn(leftStageCard, 0);
            topArena.Children.Add(leftStageCard);

            // Sağ Dikey Oyun Seçici + Durum Özeti
            var sideList = new StackPanel();
            sideList.Children.Add(new TextBlock
            {
                Text = "HIZLI VİTRİN SEÇİCİ",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.2),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            foreach (var g in games)
            {
                var cur = g;
                bool isSel = cur.AppId == featured.AppId;
                var rowDock = new DockPanel();
                var ico = new Image { Source = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath(cur.IconFile)), Width = 38, Height = 38, Margin = new Thickness(0, 0, 12, 0) };
                RenderOptions.SetBitmapScalingMode(ico, BitmapScalingMode.HighQuality);
                DockPanel.SetDock(ico, Dock.Left);
                rowDock.Children.Add(ico);

                var statusDot = NorixUiFactory.CreatePill(cur.Installed ? "Hazır" : cur.SizeLabel, cur.Installed ? pal.Emerald : pal.TextMuted);
                DockPanel.SetDock(statusDot, Dock.Right);
                rowDock.Children.Add(statusDot);

                var txtSt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                txtSt.Children.Add(new TextBlock { Text = cur.Name, Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontWeight = FontWeights.Bold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
                txtSt.Children.Add(new TextBlock { Text = $"v{cur.Version}  •  {cur.Developer}", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 10.2, TextTrimming = TextTrimming.CharacterEllipsis });
                rowDock.Children.Add(txtSt);

                var itemBtn = new Border
                {
                    Padding = new Thickness(10, 9, 10, 9),
                    Margin = new Thickness(0, 0, 0, 9),
                    CornerRadius = new CornerRadius(10),
                    Background = NorixThemeManager.FreezeBrush(isSel ? NorixThemeManager.WithAlpha(pal.Accent, 42) : pal.BgVoid),
                    BorderBrush = NorixThemeManager.FreezeBrush(isSel ? pal.Accent : pal.Border),
                    BorderThickness = new Thickness(isSel ? 1.4 : 1.0),
                    Cursor = Cursors.Hand,
                    Child = rowDock
                };
                itemBtn.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); _activeVitrinGameId = cur.AppId; RenderStageOnly(); };
                sideList.Children.Add(itemBtn);
            }

            // İleride özelleştirilecek tasarım alanı not kartı
            var slotBox = new Border
            {
                Padding = new Thickness(12, 10, 12, 10),
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Gold, 18)),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Gold, 120)),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = $"✦ Tam Ekran Oyun Alanı — Yüklü: {games.Count(x => x.Installed)}/{games.Count} oyun. Bu ekran sonraki düzenlemelerin için özel vitrin düzeninde hazırlandı.",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontSize = 10.8, TextWrapping = TextWrapping.Wrap, LineHeight = 16
                }
            };
            sideList.Children.Add(slotBox);

            var rightSideCard = NorixUiFactory.CreateGlassCard(sideList, padding: new Thickness(14));
            Grid.SetColumn(rightSideCard, 2);
            topArena.Children.Add(rightSideCard);
            root.Children.Add(topArena);

            // B. KATEGORİ FİLTRE ŞERİDİ (4 Geniş Tür Kartı)
            var cats = new (string Id, string Title, string Sub)[]
            {
                ("Tümü", "Tüm Oyunlar", $"{games.Count} Oyun"),
                ("Strateji", "Strateji & Kule Savunma", "Taktik & Kaos Modu"),
                ("Aksiyon", "Aksiyon & Arena", "Hızlı Karşılaşmalar"),
                ("RPG", "Açık Dünya & RPG", "Keşif & Hikâye")
            };
            var catGrid = new UniformGrid { Columns = 4, Rows = 1, Margin = new Thickness(-6, 0, -6, 20) };
            foreach (var c in cats)
            {
                var cat = c;
                bool activeC = _vitrinCategory == cat.Id;
                var cs = new StackPanel();
                cs.Children.Add(new TextBlock { Text = cat.Title, Foreground = NorixThemeManager.FreezeBrush(activeC ? pal.Accent : pal.TextPrimary), FontWeight = FontWeights.Bold, FontSize = 12.6 });
                cs.Children.Add(new TextBlock { Text = cat.Sub, Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 10.6, Margin = new Thickness(0, 3, 0, 0) });
                var cc = NorixUiFactory.CreateGlassCard(cs, borderOverride: activeC ? pal.Accent : null, padding: new Thickness(14, 12, 14, 12));
                cc.Margin = new Thickness(6, 0, 6, 0);
                cc.Cursor = Cursors.Hand;
                cc.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); _vitrinCategory = cat.Id; RenderStageOnly(); };
                catGrid.Children.Add(cc);
            }
            root.Children.Add(catGrid);

            // C. ALT GENİŞ OYUN KARTLARI
            var filteredGames = games.Where(g =>
                _vitrinCategory == "Tümü" ||
                (_vitrinCategory == "Strateji" && (g.Subtitle.Contains("SAVUNMA", StringComparison.OrdinalIgnoreCase) || g.Subtitle.Contains("STRATEJİ", StringComparison.OrdinalIgnoreCase))) ||
                (_vitrinCategory == "Aksiyon" && g.Subtitle.Contains("AKSİYON", StringComparison.OrdinalIgnoreCase)) ||
                (_vitrinCategory == "RPG" && g.Subtitle.Contains("RPG", StringComparison.OrdinalIgnoreCase))).ToList();
            if (filteredGames.Count == 0) filteredGames = games;

            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var g in filteredGames)
                wrap.Children.Add(BuildStoreCard(g, libraryMode: false));
            root.Children.Add(wrap);

            return root;
        }
    }
}
