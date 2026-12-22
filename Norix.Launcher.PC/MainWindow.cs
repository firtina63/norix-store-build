using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Norix.Engine.Core;
using Norix.Engine.UI;
using Norix.Store.PC.Dialogs;
using Norix.Store.PC.Models;
using Norix.Store.PC.Services;
using Norixium.Shell.Host;
using Norixium.Shell.Platform;

namespace Norix.Store.PC
{
    /// <summary>
    /// NorixiumShellWindow (Nori v1.2.3 OmniPlatform — DWM Koyu Başlık, Mica/Acrylic, F11 Tam Ekran)
    /// üzerine kurulu Norix Store PC v5.6.2 ana penceresi.
    /// </summary>
    public sealed partial class MainWindow : NorixiumShellWindow
    {
        private readonly StoreRepository _repo = new();

        private NorixAppearanceConfig _committedAppearance;
        private NorixAppearanceConfig _draftAppearance;
        private readonly Stack<NorixAppearanceConfig> _aiUndoStack = new();
        private bool _hasUnsavedDraft;

        private string _lastAiSummary = string.Empty;
        private string[] _lastAiBadges = Array.Empty<string>();
        private string[] _lastAiFollowUps = { "Tasarımımı analiz et", "Mor şimşek siber tema yap", "Göz yormayan gece teması", "Sistem durumunu göster" };
        private List<NorixThemePalette> _lastAiSuggestions = new();
        private string _consoleOutput = "Nori v1.2.3 OmniPlatform Geliştirici Konsolu hazır. 'help', 'sys.stats', 'vault.info' veya 'norix.info' yazabilirsin.";

        private string _section = "ana-ekran";
        private string _homeSubView = "genel"; // genel | kutuphane | yama-notlari | ayarlar
        private string _storeTab = "magaza";   // magaza
        private string _usbTab = "usb-master"; // usb-master | yayimla
        private string _settingsTab = "sistem";
        private string _norixTab = "ozellestirme";
        private string _savedTab = "ozellestirme"; // ozellestirme | istek-listesi

        private string _searchQuery = string.Empty;
        private string _homeSearchQuery = string.Empty;
        private string _themeSearchQuery = string.Empty;
        private string _themeCategoryFilter = "Tümü";
        private string _selectedHeroId = "kizil-burc";
        private string _selectedFolderId;
        private string _inspectorAppId = "core-builder-3d";
        private string _inspectorGameId = "kizil-burc";
        private string _activeCodeFile = "NorixiumKernel.cs";

        private NorixUsbDriveInfo _usbDrive;
        private string _manualUsbPath;
        private string _pubWinFile;
        private string _pubApkFile;

        private string _activeVitrinGameId = "kizil-burc";
        private string _vitrinCategory = "Tümü";
        private ColumnDefinition _sidebarColumn;
        private TextBlock _brandTitleText;
        private TextBlock _brandSubText;
        private Border _rootFrame;
        private Border _sidebarBorder;
        private StackPanel _navStack;
        private Border _usbDockHost;
        private Border _topBarBorder;
        private Grid _topTabsHost;
        private NorixBackdropCanvas _backdrop;
        private ScrollViewer _stageScroll;
        private Grid _stageContainer;
        private Border _statusBarBorder;
        private TextBlock _statusTextBlock;
        private Border _toastBorder;
        private TextBlock _toastTitle;
        private TextBlock _toastBody;
        private DispatcherTimer _toastTimer;

        // Global Kayan Norix AI v3.5 Sohbet & Komuta Çekmecesi (Ctrl+K veya '✦ Norix AI')
        private Border _aiDrawerOverlay;
        private ScrollViewer _aiDrawerScroll;
        private StackPanel _aiDrawerMessages;
        private WrapPanel _aiDrawerChips;
        private TextBox _aiDrawerInput;
        private bool _aiDrawerOpen;

        public MainWindow()
        {
            Title = $"NORIX LAUNCHER {NorixVersion.Tag} — Nori v1.2.3";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            MinWidth = 980;
            MinHeight = 620;

            var wa = SystemParameters.WorkArea;
            Width = Math.Clamp(wa.Width * 0.90, 1060, 1400);
            Height = Math.Clamp(wa.Height * 0.88, 660, 880);

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });

            StateChanged += (_, _) =>
            {
                if (_rootFrame != null)
                    _rootFrame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            };

            KeyDown += (_, e) =>
            {
                if (e.Key == Key.K && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    ToggleAiDrawer();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape && _aiDrawerOpen)
                {
                    ToggleAiDrawer(forceClose: true);
                    e.Handled = true;
                }
            };

            _committedAppearance = (_repo.Prefs.Appearance ?? NorixAppearanceConfig.CreateClassicV50Look()).Clone();
            _draftAppearance = _committedAppearance.Clone();
            SystemBackdrop = _committedAppearance.WindowBackdrop switch
            {
                "Mica" => SystemBackdropKind.Mica,
                "Acrylic" => SystemBackdropKind.Acrylic,
                _ => SystemBackdropKind.None
            };

            NorixThemeManager.ApplyConfig(_committedAppearance, notify: false);
            NorixAudioSynth.EnsureInitialized();

            TryLoadWindowIcon();
            BuildShellLayout();
            DetectUsbDrives();
            WireAndroidLanSyncBridge();

            NorixThemeManager.AppearanceChanged += OnAppearanceChanged;

            if (_repo.AiHistory.Count == 0)
            {
                _repo.AiHistory.Add(new NorixAiChatTurn
                {
                    Role = "assistant",
                    Text = $"Merhaba! Ben **Norix AI v3.5** (Norix Store {NorixVersion.Tag} • Nori v1.2.3 OmniPlatform üzerinde). Tema tasarla, mevcut tasarımı adım adım ince ayarla, oyun/uygulama aç, USB/Wi-Fi yönet veya sistem durumunu sor — hepsini doğal Türkçe ile yazabilirsin.",
                    Badges = new[] { "Norix AI v3.5", NorixVersion.Tag }
                });
            }

            RenderAll();
            RebuildAiDrawerHistory();
            NorixAudioSynth.Play("boot");
        }

        protected override void OnClosed(EventArgs e)
        {
            NorixThemeManager.AppearanceChanged -= OnAppearanceChanged;
            _repo.Save();
            NorixAudioSynth.Shutdown();
            NorixKernel.Current.Dispose();
            base.OnClosed(e);
        }

        private void OnAppearanceChanged()
        {
            var pal = NorixThemeManager.Current;
            var ff = NorixThemeManager.GetFontFamily();
            var fs = NorixThemeManager.GetFontStyle();
            var fst = NorixThemeManager.GetFontStretch();
            var fw = NorixThemeManager.GetFontWeight();

            FontFamily = ff;
            FontStyle = fs;
            FontStretch = fst;
            FontWeight = fw;

            if (_brandTitleText != null) { _brandTitleText.FontFamily = ff; _brandTitleText.FontStyle = fs; _brandTitleText.FontStretch = fst; }
            if (_brandSubText != null) { _brandSubText.FontFamily = ff; _brandSubText.FontStyle = fs; _brandSubText.FontStretch = fst; }
            if (_statusTextBlock != null) { _statusTextBlock.FontFamily = ff; _statusTextBlock.FontStyle = fs; _statusTextBlock.FontStretch = fst; }

            Background = NorixThemeManager.FreezeBrush(pal.BgVoid);
            if (_sidebarBorder != null)
            {
                _sidebarBorder.Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);
                _sidebarBorder.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            }
            if (_topBarBorder != null)
            {
                _topBarBorder.Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);
                _topBarBorder.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            }
            if (_statusBarBorder != null)
            {
                _statusBarBorder.Background = NorixThemeManager.FreezeBrush(pal.BgVoid);
                _statusBarBorder.BorderBrush = NorixThemeManager.FreezeBrush(pal.Border);
            }
            if (_aiDrawerOverlay != null)
            {
                _aiDrawerOverlay.Background = NorixThemeManager.FreezeBrush(Color.FromArgb(245, pal.BgSidebar.R, pal.BgSidebar.G, pal.BgSidebar.B));
                _aiDrawerOverlay.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            }
            _backdrop?.InvalidateVisual();
            RefreshChromeOnly();
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                string ico = _repo.ResolveAssetPath("norix-store.ico");
                if (File.Exists(ico)) Icon = new BitmapImage(new Uri(ico, UriKind.Absolute));
            }
            catch { }
        }

        private void DetectUsbDrives()
        {
            var drives = NorixUsbProtocol.ScanMasterDrives();
            _usbDrive = drives.FirstOrDefault();
            if (_usbDrive != null) _manualUsbPath = _usbDrive.MasterPath;
        }

        private void WireAndroidLanSyncBridge()
        {
            var lan = NorixKernel.Current.LanServer;
            lan.CatalogJsonProvider = () => _repo.ExportCatalogJsonForAndroid(lan.ActiveUrl);
            lan.AccountCodeProvider = () =>
            {
                string code = _repo.BuildCurrentAccountCode();
                _repo.Prefs.AccountCode = code;
                _repo.Save();
                return code;
            };
            lan.AccountCodeReceiver = incomingCode =>
            {
                bool ok = false;
                string msg = string.Empty;
                Dispatcher.Invoke(() =>
                {
                    if (_repo.TryRestoreFromAccountCode(incomingCode, out msg))
                    {
                        ok = true;
                        ApplyRestoredAccountToUi("Android Norix Store'dan hesap eşitlendi: " + msg);
                    }
                });
                return (ok, ok ? msg : "Android'den gelen hesap kodu doğrulanamadı.");
            };
        }

        private string StartAndroidWifiServer()
        {
            var lan = NorixKernel.Current.LanServer;
            var serveDir = string.IsNullOrWhiteSpace(_manualUsbPath) ? _repo.Prefs.InstallRoot : _manualUsbPath;
            return lan.Start(serveDir, _repo.Prefs.WifiPort, _repo.AssetsDir, _repo.ResolveAssetPath("mobile-companion.html"));
        }

        private bool IsOnCustomizationPage() =>
            (_section == "ayarlar" && _settingsTab == "ozellestirme") ||
            (_section == "ana-ekran" && _homeSubView == "ayarlar" && _settingsTab == "ozellestirme") ||
            (_section == "norix-store" && _norixTab == "ozellestirme");

        private void SyncAppearanceForCurrentRoute()
        {
            if (IsOnCustomizationPage())
                NorixThemeManager.ApplyConfig(_hasUnsavedDraft ? _draftAppearance : _committedAppearance, notify: true);
            else
                NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
        }

        private void BuildShellLayout()
        {
            var pal = NorixThemeManager.Current;
            Background = NorixThemeManager.FreezeBrush(pal.BgVoid);

            var mainGrid = new Grid();
            _sidebarColumn = new ColumnDefinition { Width = new GridLength(244) };
            mainGrid.ColumnDefinitions.Add(_sidebarColumn);
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // SOL MENÜ
            var sideDock = new DockPanel { Margin = new Thickness(14, 12, 14, 14) };

            var brandGrid = new Grid { Height = 64, Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
            brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            brandGrid.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) ToggleMaximize(); else DragMoveSafe(); };

            var logoStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var logoBmp = NorixUiFactory.LoadImageCached(_repo.ResolveAssetPath("norix-emblem-3d.png"));
            var logoImg = new Image { Source = logoBmp, Width = 42, Height = 42, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(logoImg, BitmapScalingMode.HighQuality);
            logoStack.Children.Add(logoImg);
            logoStack.Children.Add(new TextBlock
            {
                Text = NorixVersion.SidebarShortDisplay,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(logoStack, 0);

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, -8, 0, 0) };
            _brandTitleText = new TextBlock
            {
                Text = "NORIX LAUNCHER",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 15, FontWeight = FontWeights.ExtraBold
            };
            _brandSubText = new TextBlock
            {
                Text = "NORI v1.2.3 APEX",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 9.5, FontWeight = FontWeights.Bold, Margin = new Thickness(1, 2, 0, 0)
            };
            titleStack.Children.Add(_brandTitleText);
            titleStack.Children.Add(_brandSubText);
            Grid.SetColumn(titleStack, 1);
            brandGrid.Children.Add(logoStack);
            brandGrid.Children.Add(titleStack);

            DockPanel.SetDock(brandGrid, Dock.Top);
            sideDock.Children.Add(brandGrid);

            _usbDockHost = new Border { Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(_usbDockHost, Dock.Bottom);
            sideDock.Children.Add(_usbDockHost);

            _navStack = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            sideDock.Children.Add(_navStack);

            _sidebarBorder = new Border
            {
                Background = NorixThemeManager.FreezeBrush(pal.BgSidebar),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor()),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Child = sideDock
            };
            Grid.SetColumn(_sidebarBorder, 0);
            mainGrid.Children.Add(_sidebarBorder);

            // SAĞ ANA ALAN
            var rightDock = new DockPanel();

            var topGrid = new Grid { Height = 48 };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _topTabsHost = new Grid { Background = Brushes.Transparent };
            _topTabsHost.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Source == _topTabsHost) { if (e.ClickCount == 2) ToggleMaximize(); else DragMoveSafe(); }
            };
            Grid.SetColumn(_topTabsHost, 0);
            topGrid.Children.Add(_topTabsHost);

            // Sağ üst çubuk: Global '✦ Norix AI' butonu + Pencere Kontrolleri
            var winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 10, 0) };
            var bAiGlobal = NorixUiFactory.CreateButton("Norix AI", NorixTone.Gold, () => ToggleAiDrawer(), NorixIcons.Sparkles, 28, 11.2);
            bAiGlobal.Margin = new Thickness(0, 0, 10, 0);
            bAiGlobal.ToolTip = "Norix AI v3.5 Asistanını Aç / Kapat (Ctrl+K)";

            var bMin = NorixUiFactory.CreateButton("", NorixTone.Ghost, () => WindowState = WindowState.Minimized, NorixIcons.Minimize, 28, 11);
            bMin.Width = 32; bMin.Margin = new Thickness(0, 0, 5, 0);
            var bMax = NorixUiFactory.CreateButton("", NorixTone.Ghost, ToggleMaximize, NorixIcons.Maximize, 28, 11);
            bMax.Width = 32; bMax.Margin = new Thickness(0, 0, 5, 0);
            var bCls = NorixUiFactory.CreateButton("", NorixTone.Danger, () => Close(), NorixIcons.Close, 28, 11);
            bCls.Width = 32;

            winBtns.Children.Add(bAiGlobal);
            winBtns.Children.Add(bMin);
            winBtns.Children.Add(bMax);
            winBtns.Children.Add(bCls);
            Grid.SetColumn(winBtns, 1);
            topGrid.Children.Add(winBtns);

            _topBarBorder = new Border
            {
                Background = NorixThemeManager.FreezeBrush(pal.BgSidebar),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor()),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = topGrid
            };
            DockPanel.SetDock(_topBarBorder, Dock.Top);
            rightDock.Children.Add(_topBarBorder);

            // Alt Durum Çubuğu
            _statusTextBlock = new TextBlock
            {
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 16, 0)
            };
            _statusBarBorder = new Border
            {
                Height = 26,
                Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Child = _statusTextBlock
            };
            DockPanel.SetDock(_statusBarBorder, Dock.Bottom);
            rightDock.Children.Add(_statusBarBorder);

            // Orta Sahne + Kayan AI Çekmecesi + Toast
            var stageLayer = new Grid { ClipToBounds = true };
            _backdrop = new NorixBackdropCanvas();
            stageLayer.Children.Add(_backdrop);

            _stageContainer = new Grid { Margin = new Thickness(24, 18, 24, 24) };
            _stageScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = Brushes.Transparent,
                Content = _stageContainer
            };
            stageLayer.Children.Add(_stageScroll);

            BuildAiDrawerOverlay();
            stageLayer.Children.Add(_aiDrawerOverlay);

            // Toast Bildirimi
            _toastTitle = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
            _toastBody = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            var toastStack = new StackPanel();
            toastStack.Children.Add(_toastTitle);
            toastStack.Children.Add(_toastBody);
            _toastBorder = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 14, 18, 0),
                MaxWidth = 390,
                Padding = new Thickness(14, 10, 14, 10),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1.2),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 20, ShadowDepth = 4, Opacity = 0.55 },
                Child = toastStack
            };
            stageLayer.Children.Add(_toastBorder);

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.6) };
            _toastTimer.Tick += (_, _) => { _toastBorder.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };

            rightDock.Children.Add(stageLayer);
            Grid.SetColumn(rightDock, 1);
            mainGrid.Children.Add(rightDock);

            _rootFrame = new Border
            {
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1),
                Child = mainGrid
            };
            Content = _rootFrame;
        }

        private void BuildAiDrawerOverlay()
        {
            var pal = NorixThemeManager.Current;
            var dock = new DockPanel { Margin = new Thickness(14) };

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var bClose = NorixUiFactory.CreateButton("", NorixTone.Ghost, () => ToggleAiDrawer(forceClose: true), NorixIcons.Close, 28, 11);
            bClose.Width = 28;
            DockPanel.SetDock(bClose, Dock.Right);
            hdr.Children.Add(bClose);

            var bClear = NorixUiFactory.CreateButton("Temizle", NorixTone.Ghost, () =>
            {
                _repo.AiHistory.Clear();
                _repo.AiHistory.Add(new NorixAiChatTurn { Role = "assistant", Text = "Sohbet geçmişi temizlendi. Sana nasıl yardımcı olabilirim?" });
                _repo.Save();
                RebuildAiDrawerHistory();
            }, null, 28, 10.5);
            bClear.Margin = new Thickness(0, 0, 6, 0);
            DockPanel.SetDock(bClear, Dock.Right);
            hdr.Children.Add(bClear);

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var ico = NorixIcons.Create(NorixIcons.Sparkles, NorixThemeManager.FreezeBrush(pal.Gold), 16, 1.8);
            ico.Margin = new Thickness(0, 0, 8, 0);
            titleRow.Children.Add(ico);
            var tStack = new StackPanel();
            tStack.Children.Add(new TextBlock { Text = "NORIX AI v3.5", Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontWeight = FontWeights.ExtraBold, FontSize = 13.5 });
            tStack.Children.Add(new TextBlock { Text = "Akıllı Tasarım & Uygulama Asistanı (Ctrl+K)", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontSize = 10 });
            titleRow.Children.Add(tStack);
            hdr.Children.Add(titleRow);
            DockPanel.SetDock(hdr, Dock.Top);
            dock.Children.Add(hdr);

            var bottomStack = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _aiDrawerChips = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            bottomStack.Children.Add(_aiDrawerChips);

            var inputDock = new DockPanel();
            var bSend = NorixUiFactory.CreateButton("Gönder", NorixTone.Gold, () => SubmitAiFromDrawer(), NorixIcons.Send, 34, 11.4);
            bSend.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(bSend, Dock.Right);
            inputDock.Children.Add(bSend);

            var inWrap = NorixUiFactory.CreateTextInput("", "Ne yapmamı istersin? (örn. mor şimşek tema, Kızıl Burç aç, analiz et...)", out _aiDrawerInput, null, 34);
            _aiDrawerInput.KeyDown += (_, e) => { if (e.Key == Key.Enter) SubmitAiFromDrawer(); };
            inputDock.Children.Add(inWrap);
            bottomStack.Children.Add(inputDock);

            DockPanel.SetDock(bottomStack, Dock.Bottom);
            dock.Children.Add(bottomStack);

            _aiDrawerMessages = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
            _aiDrawerScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _aiDrawerMessages
            };
            dock.Children.Add(_aiDrawerScroll);

            _aiDrawerOverlay = new Border
            {
                Width = 420,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 10, 10, 10),
                CornerRadius = new CornerRadius(14),
                Background = NorixThemeManager.FreezeBrush(Color.FromArgb(245, pal.BgSidebar.R, pal.BgSidebar.G, pal.BgSidebar.B)),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.4),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 28, ShadowDepth = 0, Opacity = 0.65 },
                Child = dock
            };
        }

        private void ToggleAiDrawer(bool forceClose = false)
        {
            _aiDrawerOpen = !forceClose && !_aiDrawerOpen;
            _aiDrawerOverlay.Visibility = _aiDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
            if (_aiDrawerOpen)
            {
                RebuildAiDrawerHistory();
                _aiDrawerInput?.Focus();
            }
        }

        private void SubmitAiFromDrawer()
        {
            string txt = _aiDrawerInput?.Text ?? string.Empty;
            if (_aiDrawerInput != null) _aiDrawerInput.Text = string.Empty;
            ExecuteSmartAiPrompt(txt);
        }

        private void RebuildAiDrawerHistory()
        {
            if (_aiDrawerMessages == null) return;
            var pal = NorixThemeManager.Current;
            _aiDrawerMessages.Children.Clear();

            foreach (var turn in _repo.AiHistory.TakeLast(18))
            {
                bool isUser = turn.Role == "user";
                var bubbleStack = new StackPanel();
                bubbleStack.Children.Add(new TextBlock
                {
                    Text = isUser ? $"Sen  •  {turn.Time}" : $"✦ Norix AI v3.5  •  {turn.Time}",
                    Foreground = NorixThemeManager.FreezeBrush(isUser ? pal.Gold : pal.Accent),
                    FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4)
                });
                bubbleStack.Children.Add(new TextBlock
                {
                    Text = turn.Text.Replace("**", ""),
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = 11.8, TextWrapping = TextWrapping.Wrap, LineHeight = 17
                });
                if (turn.Badges != null && turn.Badges.Length > 0)
                {
                    var bWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                    foreach (var b in turn.Badges)
                        bWrap.Children.Add(NorixUiFactory.CreatePill(b, pal.Accent));
                    bubbleStack.Children.Add(bWrap);
                }

                _aiDrawerMessages.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(isUser ? 34 : 0, 0, isUser ? 0 : 20, 8),
                    Background = NorixThemeManager.FreezeBrush(isUser ? NorixThemeManager.WithAlpha(pal.Accent, 30) : pal.Surface),
                    BorderBrush = NorixThemeManager.FreezeBrush(isUser ? NorixThemeManager.WithAlpha(pal.Accent, 120) : pal.Border),
                    BorderThickness = new Thickness(1),
                    Child = bubbleStack
                });
            }

            _aiDrawerChips.Children.Clear();
            foreach (var sug in _lastAiFollowUps.Take(4))
            {
                string s = sug;
                var chip = NorixUiFactory.CreateButton(s, NorixTone.Ghost, () => ExecuteSmartAiPrompt(s), null, 25, 10.4);
                chip.Margin = new Thickness(0, 0, 6, 5);
                _aiDrawerChips.Children.Add(chip);
            }

            _aiDrawerScroll?.ScrollToEnd();
        }

        private void ToggleMaximize() =>
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private void DragMoveSafe() { try { DragMove(); } catch { } }

        public void ShowToast(string title, string message, string sound = "click")
        {
            NorixAudioSynth.Play(sound);
            var pal = NorixThemeManager.Current;
            _toastBorder.Background = NorixThemeManager.FreezeBrush(pal.SurfaceElevated);
            _toastBorder.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            _toastTitle.Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary);
            _toastBody.Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted);
            _toastTitle.Text = title;
            _toastBody.Text = message;
            _toastBorder.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void RenderAll()
        {
            SyncAppearanceForCurrentRoute();
            RefreshChromeOnly();
            RenderStageOnly(resetScroll: true);
        }

        private void RefreshChromeOnly()
        {
            bool fullScreenShowcase = _section == "oyunlar-vitrin";
            if (_sidebarColumn != null && _sidebarBorder != null)
            {
                _sidebarColumn.Width = fullScreenShowcase ? new GridLength(0) : new GridLength(244);
                _sidebarBorder.Visibility = fullScreenShowcase ? Visibility.Collapsed : Visibility.Visible;
            }
            if (!fullScreenShowcase)
            {
                RebuildSidebarNav();
                RebuildUsbDockCard();
            }
            RebuildTopTabs();
            UpdateStatusText();
        }

        private void UpdateStatusText()
        {
            var pal = NorixThemeManager.Current;
            _statusTextBlock.Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted);
            string draftNote = (IsOnCustomizationPage() && _hasUnsavedDraft) ? "  •  Kaydedilmemiş taslak" : string.Empty;
            string dspNote = NorixAudioSynth.IsDspActive ? "  •  Norixium DSP 64ch" : string.Empty;
            _statusTextBlock.Text = $"● NORIX LAUNCHER {NorixVersion.Tag} (Nori {NorixKernel.Current.FoundationVersion})  •  Tema: {pal.DisplayName}{dspNote}{draftNote}";
        }

        private void RebuildSidebarNav()
        {
            _navStack.Children.Clear();
            _navStack.Children.Add(MakeSideNavButton("Ana Ekran", NorixIcons.Home, "ana-ekran"));
            _navStack.Children.Add(MakeSideNavButton("Ayarlar", NorixIcons.Settings, "ayarlar"));
            _navStack.Children.Add(MakeSideNavButton("Norix Launcher", NorixIcons.StoreBag, "norix-store"));
            _navStack.Children.Add(MakeSideDivider());
            _navStack.Children.Add(MakeSideNavButton("Oyunlar", NorixIcons.Gamepad, "oyunlar"));
            _navStack.Children.Add(MakeSideNavButton("Uygulamalar", NorixIcons.AppsGrid, "uygulamalar"));
            _navStack.Children.Add(MakeSideDivider());
            _navStack.Children.Add(MakeSideNavButton("Kaydedilenler", NorixIcons.Folder, "kaydedilenler"));
        }

        private Border MakeSideNavButton(string label, string iconPath, string sectionId)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            bool active = _section == sectionId;
            double rad = Math.Min(11, cfg.CornerRadius);

            var normalBg = active
                ? (Brush)new LinearGradientBrush(NorixThemeManager.WithAlpha(pal.Accent, (byte)Math.Clamp(44 * cfg.GlowStrength, 20, 90)), pal.BgVoid, 0)
                : Brushes.Transparent;
            var hoverBg = active ? normalBg : (Brush)NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.SurfaceElevated, 175));

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (active)
            {
                var bar = new Border { Width = 3.5, Height = 22, CornerRadius = new CornerRadius(2), Background = NorixThemeManager.FreezeBrush(pal.Accent), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(bar, 0);
                grid.Children.Add(bar);
            }

            var ic = NorixIcons.Create(iconPath, NorixThemeManager.FreezeBrush(active ? pal.Accent : pal.TextMuted), 15.5, 1.8);
            Grid.SetColumn(ic, 1);
            grid.Children.Add(ic);

            var txt = new TextBlock
            {
                Text = label,
                Foreground = NorixThemeManager.FreezeBrush(active ? pal.TextPrimary : Color.FromRgb(196, 208, 224)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(13),
                FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(txt, 2);
            grid.Children.Add(txt);

            var btn = new Border
            {
                Height = 42, Margin = new Thickness(0, 0, 0, 5), Padding = new Thickness(4, 0, 10, 0),
                CornerRadius = new CornerRadius(rad), Background = normalBg,
                BorderBrush = active ? NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 185)) : Brushes.Transparent,
                BorderThickness = new Thickness(active ? 1.2 : 1.0),
                Cursor = Cursors.Hand, Child = grid
            };
            btn.MouseEnter += (_, _) => { if (!active) { btn.Background = hoverBg; btn.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Border, 180)); txt.Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary); } };
            btn.MouseLeave += (_, _) => { if (!active) { btn.Background = Brushes.Transparent; btn.BorderBrush = Brushes.Transparent; txt.Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(196, 208, 224)); } };
            btn.MouseLeftButtonUp += (_, _) =>
            {
                NorixAudioSynth.Play("click");
                _section = sectionId;
                if (sectionId == "ana-ekran") _homeSubView = "genel";
                RenderAll();
            };
            return btn;
        }

        private static Border MakeSideDivider() => new()
        {
            Height = 1, Margin = new Thickness(8, 8, 8, 12),
            Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(NorixThemeManager.GetFrameBorderColor(), 135))
        };

        private void RebuildUsbDockCard()
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            bool connected = _usbDrive != null || !string.IsNullOrWhiteSpace(_manualUsbPath);
            Color accent = connected ? pal.Emerald : pal.TextMuted;

            double usedFrac = 0.0;
            string spaceLine = "Bağlamak İçin Tıkla";
            if (_usbDrive != null && _usbDrive.TotalBytes > 0)
            {
                long used = Math.Max(0, _usbDrive.TotalBytes - _usbDrive.FreeBytes);
                usedFrac = Math.Clamp((double)used / _usbDrive.TotalBytes, 0.05, 1.0);
                spaceLine = $"{NorixUsbDriveInfo.FormatBytes(used)} / {_usbDrive.TotalSpaceLabel}";
            }
            else if (connected) { usedFrac = 0.45; spaceLine = "Özel Klasör Hazır"; }

            var stack = new StackPanel();
            var top = new DockPanel();
            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = NorixThemeManager.FreezeBrush(accent), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(dot, Dock.Right); top.Children.Add(dot);

            var ico = NorixIcons.Create(NorixIcons.Usb, NorixThemeManager.FreezeBrush(accent), 17, 1.8);
            ico.Margin = new Thickness(0, 0, 9, 0);
            DockPanel.SetDock(ico, Dock.Left); top.Children.Add(ico);

            var tStack = new StackPanel();
            tStack.Children.Add(new TextBlock { Text = _usbDrive != null ? $"NORIX-MASTER ({_usbDrive.DriveLetter})" : "NORIX-MASTER", Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontWeight = FontWeights.Bold, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis });
            tStack.Children.Add(new TextBlock { Text = connected ? "BAĞLI" : "BEKLENİYOR", Foreground = NorixThemeManager.FreezeBrush(accent), FontWeight = FontWeights.Bold, FontSize = 9.8 });
            top.Children.Add(tStack);
            stack.Children.Add(top);

            stack.Children.Add(new Border
            {
                Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 9, 0, 5),
                Background = NorixThemeManager.FreezeBrush(Color.FromArgb(140, 0, 0, 0)),
                Child = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(14, 186 * usedFrac), CornerRadius = new CornerRadius(2.5), Background = NorixThemeManager.FreezeBrush(accent) }
            });

            var foot = new DockPanel();
            var modeLbl = new TextBlock { Text = "Yerel Mod", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 9.8 };
            DockPanel.SetDock(modeLbl, Dock.Right); foot.Children.Add(modeLbl);
            foot.Children.Add(new TextBlock { Text = spaceLine, Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 9.8, TextTrimming = TextTrimming.CharacterEllipsis });
            stack.Children.Add(foot);

            bool usbPageActive = _section == "usb-master";
            var cardBg = new LinearGradientBrush(NorixThemeManager.WithAlpha(usbPageActive ? pal.Accent : accent, usbPageActive ? (byte)54 : (connected ? (byte)36 : (byte)16)), pal.BgVoid, 135);
            var card = new Border
            {
                Padding = new Thickness(11, 10, 11, 9), CornerRadius = new CornerRadius(Math.Min(12, cfg.CornerRadius)),
                Background = cardBg,
                BorderBrush = NorixThemeManager.FreezeBrush(usbPageActive ? pal.Accent : NorixThemeManager.WithAlpha(accent, connected ? (byte)165 : (byte)90)),
                BorderThickness = new Thickness(usbPageActive ? 1.6 : 1.1), Cursor = Cursors.Hand, Child = stack
            };
            if (connected || usbPageActive) card.Effect = new DropShadowEffect { Color = usbPageActive ? pal.Accent : pal.Emerald, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.28 };
            card.MouseLeftButtonUp += (_, _) =>
            {
                NorixAudioSynth.Play("click");
                _section = "usb-master";
                RenderAll();
            };
            _usbDockHost.Child = card;
        }

        private void RebuildTopTabs()
        {
            _topTabsHost.Children.Clear();
            _topTabsHost.ColumnDefinitions.Clear();

            if (_section == "oyunlar-vitrin")
            {
                // Tam ekran OYUNLAR sayfası — sol üst köşede 'ANA SAYFA' butonu (sol menü gizlidir!)
                var dock = new DockPanel { Margin = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                var bAnaSayfa = NorixUiFactory.CreateButton("ANA SAYFA", NorixTone.Primary, () =>
                {
                    _section = "ana-ekran";
                    _homeSubView = "genel";
                    RenderAll();
                }, NorixIcons.Home, 32, 11.8);
                DockPanel.SetDock(bAnaSayfa, Dock.Left);
                dock.Children.Add(bAnaSayfa);

                var centerTitle = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var gIco = NorixIcons.Create(NorixIcons.Gamepad, NorixThemeManager.FreezeBrush(NorixThemeManager.Current.Gold), 16, 1.8);
                gIco.Margin = new Thickness(0, 0, 8, 0);
                centerTitle.Children.Add(gIco);
                centerTitle.Children.Add(new TextBlock
                {
                    Text = "OYUNLAR  •  TAM EKRAN VİTRİN",
                    Foreground = NorixThemeManager.FreezeBrush(NorixThemeManager.Current.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(12.5),
                    FontWeight = FontWeights.ExtraBold,
                    VerticalAlignment = VerticalAlignment.Center
                });
                dock.Children.Add(centerTitle);
                _topTabsHost.Children.Add(dock);
            }
            else if (_section == "ana-ekran")
            {
                var dock = new DockPanel { Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };

                // Sağ grup: [OYUNLAR] hemen solda, [Arama Kutusu] hemen sağda!
                var rightGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                var bHomeGames = NorixUiFactory.CreateButton("OYUNLAR", NorixTone.Primary, () =>
                {
                    _section = "oyunlar-vitrin";
                    RenderAll();
                }, NorixIcons.Gamepad, 32, 11.6);
                bHomeGames.Margin = new Thickness(0, 0, 10, 0);
                rightGroup.Children.Add(bHomeGames);

                var searchBox = NorixUiFactory.CreateTextInput(_homeSearchQuery, "Ara veya Norix AI'a komut yaz...", out var tb, NorixIcons.Search, 32);
                searchBox.Width = 266;
                tb.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Enter)
                    {
                        string q = tb.Text.Trim();
                        _homeSearchQuery = q;
                        if (string.IsNullOrWhiteSpace(q)) return;
                        var match = _repo.Items.FirstOrDefault(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
                        if (match != null)
                        {
                            _section = match.Kind == "oyun" ? "oyunlar" : "uygulamalar";
                            _storeTab = "magaza"; _searchQuery = q; _selectedHeroId = match.AppId;
                            RenderAll();
                        }
                        else
                        {
                            if (!_aiDrawerOpen) ToggleAiDrawer();
                            ExecuteSmartAiPrompt(q);
                        }
                    }
                };
                rightGroup.Children.Add(searchBox);

                DockPanel.SetDock(rightGroup, Dock.Right);
                dock.Children.Add(rightGroup);

                var links = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                void AddQuickLink(string text, bool isSelected, Action onClick)
                {
                    var pal = NorixThemeManager.Current;
                    var b = new TextBlock
                    {
                        Text = text,
                        Foreground = NorixThemeManager.FreezeBrush(isSelected ? pal.Accent : pal.TextMuted),
                        FontFamily = NorixThemeManager.GetFontFamily(),
                        FontSize = NorixThemeManager.ScaleFont(12.5),
                        FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                        Margin = new Thickness(0, 0, 22, 0),
                        Cursor = Cursors.Hand,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    b.MouseEnter += (_, _) => b.Foreground = NorixThemeManager.FreezeBrush(NorixThemeManager.Current.Accent);
                    b.MouseLeave += (_, _) => b.Foreground = NorixThemeManager.FreezeBrush(isSelected ? NorixThemeManager.Current.Accent : NorixThemeManager.Current.TextMuted);
                    b.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); onClick(); };
                    links.Children.Add(b);
                }

                AddQuickLink("Kütüphane", _homeSubView == "kutuphane", () =>
                {
                    _section = "ana-ekran";
                    _homeSubView = _homeSubView == "kutuphane" ? "genel" : "kutuphane";
                    RenderAll();
                });
                AddQuickLink("Yama Notları", _homeSubView == "yama-notlari", () =>
                {
                    _section = "ana-ekran";
                    _homeSubView = _homeSubView == "yama-notlari" ? "genel" : "yama-notlari";
                    RenderAll();
                });
                AddQuickLink("Ayarlar", _homeSubView == "ayarlar", () =>
                {
                    _section = "ana-ekran";
                    _homeSubView = _homeSubView == "ayarlar" ? "genel" : "ayarlar";
                    RenderAll();
                });

                dock.Children.Add(links);
                _topTabsHost.Children.Add(dock);
            }
            else if (_section == "oyunlar" || _section == "uygulamalar")
            {
                // Madde 1 & 2: Kütüphane, Yayımla ve USB Master kaldırıldı; yalnızca Mağaza gösterilir
                _storeTab = "magaza";
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                sp.Children.Add(MakeTopTabElement("MAĞAZA", true, 152, () => { _storeTab = "magaza"; RenderAll(); }));
                _topTabsHost.Children.Add(sp);
            }
            else if (_section == "usb-master")
            {
                // Madde 2: Sol alttaki USB Master kartına tıklanınca açılan bağımsız Yayımla + USB Master sayfası
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                sp.Children.Add(MakeTopTabElement("USB MASTER", _usbTab == "usb-master", 166, () => { _usbTab = "usb-master"; RenderAll(); }));
                sp.Children.Add(MakeTopTabElement("YAYIMLA", _usbTab == "yayimla", 152, () => { _usbTab = "yayimla"; RenderAll(); }));
                _topTabsHost.Children.Add(sp);
            }
            else if (_section == "norix-store")
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                foreach (var (lbl, id) in new[] { ("ÖZELLEŞTİRME", "ozellestirme"), ("UYGULAMALAR", "uygulamalar"), ("OYUNLAR", "oyunlar"), ("NORIX LAUNCHER", "norix-store") })
                    sp.Children.Add(MakeTopTabElement(lbl, _norixTab == id, 142, () => { _norixTab = id; RenderAll(); }));
                _topTabsHost.Children.Add(sp);
            }
            else if (_section == "ayarlar")
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                foreach (var (lbl, id) in new[] { ("SİSTEM AYARLARI", "sistem"), ("ÖZELLEŞTİRME", "ozellestirme") })
                    sp.Children.Add(MakeTopTabElement(lbl, _settingsTab == id, 166, () => { _settingsTab = id; RenderAll(); }));
                _topTabsHost.Children.Add(sp);
            }
            else if (_section == "kaydedilenler")
            {
                // Madde 3: Özelleştirme'nin sağına Play Store mantıklı 'İstek Listesi' eklendi
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                sp.Children.Add(MakeTopTabElement("ÖZELLEŞTİRME", _savedTab == "ozellestirme", 166, () => { _savedTab = "ozellestirme"; RenderAll(); }));
                sp.Children.Add(MakeTopTabElement("İSTEK LİSTESİ", _savedTab == "istek-listesi", 166, () => { _savedTab = "istek-listesi"; RenderAll(); }));
                _topTabsHost.Children.Add(sp);
            }
        }

        private void AddTopTab(string label, int col, bool active, Action onClick)
        {
            var tab = MakeTopTabElement(label, active, double.NaN, onClick);
            Grid.SetColumn(tab, col);
            _topTabsHost.Children.Add(tab);
        }

        private static Border MakeTopTabElement(string label, bool active, double width, Action onClick)
        {
            var pal = NorixThemeManager.Current;
            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = label, Foreground = NorixThemeManager.FreezeBrush(active ? pal.TextPrimary : pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(), FontSize = NorixThemeManager.ScaleFont(11.6),
                FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });
            if (active) grid.Children.Add(new Border { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Background = NorixThemeManager.FreezeBrush(pal.Accent) });

            var normalBg = active ? (Brush)new LinearGradientBrush(NorixThemeManager.WithAlpha(pal.Accent, 12), NorixThemeManager.WithAlpha(pal.Accent, 38), 90) : Brushes.Transparent;
            var bd = new Border { Height = 48, Background = normalBg, Cursor = Cursors.Hand, Child = grid };
            if (!double.IsNaN(width)) bd.Width = width;
            bd.MouseEnter += (_, _) => { if (!active) bd.Background = NorixThemeManager.FreezeBrush(Color.FromArgb(16, 255, 255, 255)); };
            bd.MouseLeave += (_, _) => { if (!active) bd.Background = Brushes.Transparent; };
            bd.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); onClick(); };
            return bd;
        }

        private void RenderStageOnly(bool resetScroll = false)
        {
            using var _ = NorixKernel.Current.Foundation.Profiler.BeginScope("NorixStore.RenderStage");
            _stageContainer.Children.Clear();
            if (resetScroll) _stageScroll.ScrollToTop();

            UIElement view;
            if (_section == "oyunlar-vitrin") view = BuildOyunlarVitrinView();
            else if (_section == "ana-ekran")
            {
                if (_homeSubView == "kutuphane") view = BuildHomeKutuphaneView();
                else if (_homeSubView == "yama-notlari") view = BuildHomeDetailedPatchNotesView();
                else if (_homeSubView == "ayarlar") view = BuildHomeSharedSettingsView();
                else view = BuildAnaEkranView();
            }
            else if (_section == "ayarlar") view = _settingsTab == "sistem" ? BuildSistemAyarlariView() : BuildAyarlarOzellestirmeView();
            else if (_section == "kaydedilenler") view = _savedTab == "istek-listesi" ? BuildIstekListesiView() : BuildKaydedilenlerView();
            else if (_section == "usb-master") view = _usbTab == "yayimla" ? BuildYayimlaView() : BuildUsbMasterView();
            else if (_section == "norix-store")
            {
                if (_norixTab == "ozellestirme") view = BuildNorixManualStudioView();
                else if (_norixTab == "uygulamalar") view = BuildNorixInspectorView("uygulama");
                else if (_norixTab == "oyunlar") view = BuildNorixInspectorView("oyun");
                else view = BuildNorixCoreSplitView();
            }
            else
            {
                view = BuildMagazaView();
            }

            _stageContainer.Children.Add(view);
            UpdateStatusText();
        }

        private async void HandleInstallOrUpdate(StoreItem item)
        {
            bool wasUpdate = item.Installed && item.HasUpdate;
            var res = await NorixInstallerEngine.InstallWindowsPackageAsync(item.AppId, item.WinSourcePath, $"{item.AppId}.exe", _repo.Prefs.InstallRoot);
            item.Installed = true; item.HasUpdate = false; item.InstalledVersion = item.Version; item.InstalledExePath = res.ExecutablePath;
            item.LastPlayedLabel = "Yeni Kuruldu";
            _repo.Save();
            ShowToast(wasUpdate ? "Güncelleme Tamamlandı" : "Kurulum Tamamlandı", $"{item.Name} (v{item.Version}) — {res.Message}", "success");
            RenderStageOnly();
        }

        private void HandleOpen(StoreItem item)
        {
            if (NorixInstallerEngine.LaunchExecutable(item.InstalledExePath, out var msg))
            {
                item.LastPlayedLabel = "Az Önce Oynandı";
                _repo.Save();
                ShowToast("Başlatıldı", $"{item.Name} çalıştırılıyor.", "success");
            }
            else ShowToast(item.Name, msg, "click");
        }

        private void HandleUninstall(StoreItem item)
        {
            NorixInstallerEngine.UninstallWindowsPackage(item.AppId, _repo.Prefs.InstallRoot);
            item.Installed = false; item.HasUpdate = false; item.InstalledVersion = null; item.InstalledExePath = null;
            item.LastPlayedLabel = "Yüklemeye Hazır";
            _repo.Save();
            ShowToast("Kaldırıldı", $"{item.Name} bilgisayardan temizlendi.", "click");
            RenderStageOnly();
        }

        private void ToggleWishlistItem(StoreItem item)
        {
            if (item == null) return;
            bool added = _repo.ToggleWishlist(item.AppId);
            ShowToast(
                added ? "İstek Listesine Eklendi" : "İstek Listesinden Çıkarıldı",
                added
                    ? $"{item.Name} Kaydedilenler → İstek Listesi bölümüne eklendi."
                    : $"{item.Name} istek listenden çıkarıldı.",
                added ? "success" : "click");
            RenderStageOnly();
        }

        private void CreateStoreDesktopShortcut()
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule?.FileName ?? Path.Combine(AppContext.BaseDirectory, "NorixLauncher.exe");
                string ico = _repo.ResolveAssetPath("norix-store.ico");
                string lnk = NorixiumShortcutService.CreateDesktopShortcut("Norix Launcher", exe, null, ico, $"NORIX LAUNCHER {NorixVersion.Tag} — Nori v1.2.3");
                ShowToast("Masaüstü Kısayolu Hazır", $"Oluşturuldu: {Path.GetFileName(lnk)}", "success");
            }
            catch (Exception ex) { ShowToast("Kısayol Hatası", ex.Message, "error"); }
        }

        private void CreateItemDesktopShortcut(StoreItem item)
        {
            try
            {
                string targetExe = (!string.IsNullOrWhiteSpace(item.InstalledExePath) && File.Exists(item.InstalledExePath))
                    ? item.InstalledExePath
                    : (Process.GetCurrentProcess().MainModule?.FileName ?? Path.Combine(AppContext.BaseDirectory, "NorixLauncher.exe"));
                string ico = _repo.ResolveAssetPath("norix-store.ico");
                string lnk = NorixiumShortcutService.CreateDesktopShortcut(item.Name, targetExe, null, ico, $"{item.Name} (NORIX LAUNCHER)");
                ShowToast("Masaüstü Kısayolu Oluşturuldu", $"{item.Name} → Masaüstüne eklendi.", "success");
            }
            catch (Exception ex) { ShowToast("Kısayol Hatası", ex.Message, "error"); }
        }

        /// <summary>
        /// Madde 1: Tasarımı Kaydedilen Temalar kitaplığına eklemek zorunda kalmadan doğrudan aktif tema olarak uygular!
        /// </summary>
        private void ApplyDraftWithoutLibrarySave()
        {
            var snap = _draftAppearance.Clone();
            _committedAppearance = snap.Clone();
            _draftAppearance = snap.Clone();
            _hasUnsavedDraft = false;
            _repo.Prefs.Appearance = _committedAppearance.Clone();
            NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
            _repo.Save();
            ShowToast("Tasarım Uygulandı", $"'{NorixThemeManager.Current.DisplayName}' aktif tema yapıldı (Kaydedilen Temalar'a eklenmedi).", "success");
            RenderStageOnly();
        }

        /// <summary>
        /// Madde 1: Tasarımı YALNIZCA Kaydedilenler → Kaydedilen Temalar kitaplığına kaydeder.
        /// </summary>
        private void SaveDraftToLibraryOnly(string sourceTag, string explicitName = null)
        {
            string finalName = explicitName;
            if (string.IsNullOrWhiteSpace(finalName))
            {
                var dlg = new SavePresetWindow(NorixThemeManager.Current.DisplayName) { Owner = this };
                if (dlg.ShowDialog() != true) return;
                finalName = dlg.PresetName;
            }

            var snap = _draftAppearance.Clone();
            snap.CustomName = finalName;

            _repo.SavedCustomizations.Insert(0, new SavedCustomizationProfile
            {
                Name = finalName, Source = sourceTag,
                SavedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                Appearance = snap
            });
            _repo.Save();
            ShowToast("Kitaplığa Kaydedildi", $"'{finalName}' yalnızca Kaydedilen Temalar'a eklendi. Aktif yapmak için 'Uygula'ya basabilirsin.", "success");
            RenderStageOnly();
        }

        private void CommitThemeDirectly(NorixAppearanceConfig cfg, string toastTitle, string toastMsg)
        {
            _committedAppearance = cfg.Clone();
            _draftAppearance = cfg.Clone();
            _hasUnsavedDraft = false;
            _repo.Prefs.Appearance = _committedAppearance.Clone();
            NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
            _repo.Save();
            ShowToast(toastTitle, toastMsg, "success");
            RenderStageOnly();
        }

        private void ApplyRestoredAccountToUi(string statusMessage)
        {
            _committedAppearance = (_repo.Prefs.Appearance ?? NorixAppearanceConfig.CreateClassicV50Look()).Clone();
            _draftAppearance = _committedAppearance.Clone();
            _hasUnsavedDraft = false;
            NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
            RebuildAiDrawerHistory();
            ShowToast("Hesap Geri Yüklendi", statusMessage, "success");
            RenderAll();
        }

        private void OpenFontStyleStudio()
        {
            NorixAudioSynth.Play("click");
            var dlg = new NorixFontStyleWindow(_draftAppearance) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _aiUndoStack.Push(_draftAppearance.Clone());
                _draftAppearance.FontFamilyName = dlg.SelectedFontFamily;
                _draftAppearance.FontWeightName = dlg.SelectedFontWeight;
                _draftAppearance.FontStyleName = dlg.SelectedFontStyle;
                _draftAppearance.FontStretchName = dlg.SelectedFontStretch;
                _draftAppearance.UiScale = dlg.SelectedUiScale;

                // Yazı stilini tüm uygulamada anında kalıcı kıl (Klasik Ayar ile yine sıfırlanabilir!)
                _committedAppearance.FontFamilyName = dlg.SelectedFontFamily;
                _committedAppearance.FontWeightName = dlg.SelectedFontWeight;
                _committedAppearance.FontStyleName = dlg.SelectedFontStyle;
                _committedAppearance.FontStretchName = dlg.SelectedFontStretch;
                _committedAppearance.UiScale = dlg.SelectedUiScale;
                _repo.Prefs.Appearance = _committedAppearance.Clone();

                NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
                _repo.Save();
                ShowToast("Yazı Stili Uygulandı", $"{dlg.SelectedFontFamily} ({dlg.SelectedFontWeight} / {dlg.SelectedFontStyle}) tüm uygulamaya uygulandı.", "success");
                RenderAll();
            }
        }

        // ======================================================================
        // NORIX AI v3.5 TAM KOMUTA VE SOHBET YÜRÜTÜCÜSÜ
        // ======================================================================
        private void ExecuteSmartAiPrompt(string prompt)
        {
            string raw = (prompt ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(raw))
                _repo.AiHistory.Add(new NorixAiChatTurn { Role = "user", Text = raw });

            var ctx = new NorixAiAppContext
            {
                CurrentDesign = _draftAppearance.ToAiState(),
                CurrentSection = _section,
                ActiveThemeName = NorixThemeManager.Current.DisplayName,
                HasUnsavedDraft = _hasUnsavedDraft,
                UsbConnected = _usbDrive != null || !string.IsNullOrWhiteSpace(_manualUsbPath),
                UsbSummary = _usbDrive != null ? $"{_usbDrive.DriveLetter} ({_usbDrive.FreeSpaceLabel} Boş)" : (!string.IsNullOrWhiteSpace(_manualUsbPath) ? "Özel Klasör" : "Bağlı değil"),
                WifiRunning = NorixKernel.Current.LanServer.IsRunning,
                WifiUrl = NorixKernel.Current.LanServer.ActiveUrl,
                InstalledCount = _repo.Items.Count(i => i.Installed),
                TotalItemCount = _repo.Items.Count,
                SavedThemeCount = _repo.SavedCustomizations.Count,
                SavedThemeNames = _repo.SavedCustomizations.Select(s => s.Name).ToList(),
                KnownItems = _repo.Items.Select(i => new NorixAiItemInfo
                {
                    AppId = i.AppId, Name = i.Name, Kind = i.Kind, Installed = i.Installed,
                    HasUpdate = i.HasUpdate, Version = i.Version, SizeLabel = i.SizeLabel, Description = i.Description
                }).ToList()
            };

            var response = NorixSmartAiEngine.ProcessCommand(raw, ctx, _repo.AiProfile, _repo.AiHistory);

            _lastAiSummary = response.Reply.Replace("**", "");
            _lastAiBadges = response.Badges ?? Array.Empty<string>();
            if (response.FollowUpSuggestions != null && response.FollowUpSuggestions.Length > 0)
                _lastAiFollowUps = response.FollowUpSuggestions;

            _repo.AiHistory.Add(new NorixAiChatTurn
            {
                Role = "assistant",
                Text = response.Reply,
                Badges = response.Badges ?? Array.Empty<string>()
            });

            bool needFullRender = false;
            bool needStageRender = false;

            foreach (var act in response.Actions)
            {
                switch (act.Kind)
                {
                    case NorixAiActionKind.ApplyDesign:
                        if (response.Design != null)
                        {
                            _aiUndoStack.Push(_draftAppearance.Clone());
                            ApplyAiDesignToDraft(response.Design, raw);
                            if (!IsOnCustomizationPage())
                                NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
                            needStageRender = true;
                        }
                        break;

                    case NorixAiActionKind.Undo:
                        UndoLastAiChange();
                        break;

                    case NorixAiActionKind.ApplyClassicV50:
                        _aiUndoStack.Push(_draftAppearance.Clone());
                        _draftAppearance = NorixAppearanceConfig.CreateClassicV50Look();
                        _hasUnsavedDraft = true;
                        NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
                        needStageRender = true;
                        break;

                    case NorixAiActionKind.RevertToLastSaved:
                        _draftAppearance = _committedAppearance.Clone();
                        _hasUnsavedDraft = false;
                        NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
                        needStageRender = true;
                        break;

                    case NorixAiActionKind.ApplyHistoryTheme:
                        var hProf = StoreRepository.GetHistoryThemes().FirstOrDefault(h => h.Id == act.Target);
                        if (hProf != null) CommitThemeDirectly(hProf.Appearance, "Geçmiş Tema Uygulandı", hProf.Name);
                        break;

                    case NorixAiActionKind.SaveTheme:
                        SaveDraftToLibraryOnly("Norix AI v3.5", string.IsNullOrWhiteSpace(act.Argument) ? null : act.Argument);
                        break;

                    case NorixAiActionKind.Navigate:
                        NavigateByRoute(act.Target);
                        needFullRender = true;
                        break;

                    case NorixAiActionKind.LaunchApp:
                        var toLaunch = _repo.Items.FirstOrDefault(i => i.AppId == act.Target);
                        if (toLaunch != null) HandleOpen(toLaunch);
                        break;

                    case NorixAiActionKind.InstallApp:
                        var toInst = _repo.Items.FirstOrDefault(i => i.AppId == act.Target);
                        if (toInst != null) HandleInstallOrUpdate(toInst);
                        break;

                    case NorixAiActionKind.ScanUsb:
                        DetectUsbDrives();
                        RebuildUsbDockCard();
                        needStageRender = true;
                        break;

                    case NorixAiActionKind.ToggleWifi:
                        var lan = NorixKernel.Current.LanServer;
                        if (act.Argument == "stop" || (act.Argument == "toggle" && lan.IsRunning)) lan.Stop();
                        else StartAndroidWifiServer();
                        needStageRender = true;
                        break;

                    case NorixAiActionKind.CreateDesktopShortcut:
                        CreateStoreDesktopShortcut();
                        break;

                    case NorixAiActionKind.CreateItemShortcut:
                        var shItem = _repo.Items.FirstOrDefault(i => i.AppId == act.Target);
                        if (shItem != null) CreateItemDesktopShortcut(shItem);
                        break;

                    case NorixAiActionKind.ResetAiMemory:
                        _repo.Save();
                        break;

                    case NorixAiActionKind.CreateFolder:
                        var nf = new LibraryFolder { Id = "fld-" + Guid.NewGuid().ToString("N")[..6], Name = string.IsNullOrWhiteSpace(act.Argument) ? "AI Koleksiyonum" : act.Argument };
                        _repo.Folders.Add(nf);
                        _selectedFolderId = nf.Id;
                        needStageRender = true;
                        break;

                    case NorixAiActionKind.RunConsoleCommand:
                        _consoleOutput = NorixKernel.Current.ExecuteConsoleCommand(act.Target);
                        break;
                }
            }

            _repo.Save();
            RebuildAiDrawerHistory();
            NorixAudioSynth.Play("ai");

            if (needFullRender) RenderAll();
            else if (needStageRender) RenderStageOnly();
            else ShowToast("Norix AI v3.5", _lastAiSummary.Split('\n')[0], "ai");
        }

        private void ApplyAiDesignToDraft(NorixAiStyleRecommendation rec, string prompt)
        {
            var (vr, vg, vb) = NorixSmartAiEngine.HslToRgb(rec.PrimaryHue, Math.Min(0.32, rec.Saturation * 0.50), rec.BaseLightness);
            var (sr, sg, sb) = NorixSmartAiEngine.HslToRgb(rec.PrimaryHue, Math.Min(0.34, rec.Saturation * 0.54), rec.BaseLightness + 0.022);
            var (cr, cg, cb) = NorixSmartAiEngine.HslToRgb(rec.PrimaryHue, Math.Min(0.36, rec.Saturation * 0.56), rec.BaseLightness + 0.048);
            var (ar, ag, ab) = NorixSmartAiEngine.HslToRgb(rec.PrimaryHue, rec.Saturation, rec.AccentLightness);
            var (a2r, a2g, a2b) = NorixSmartAiEngine.HslToRgb(rec.SecondaryHue, Math.Min(0.64, rec.Saturation), Math.Min(0.58, rec.AccentLightness));
            var (br, bg, bb) = NorixSmartAiEngine.HslToRgb(rec.PrimaryHue, Math.Min(0.42, rec.Saturation * 0.68), rec.BaseLightness + 0.16);

            _draftAppearance.UseCustomColors = true;
            _draftAppearance.CustomName = rec.Title;
            _draftAppearance.HexBgVoid = NorixThemeManager.ToHex(Color.FromRgb(vr, vg, vb));
            _draftAppearance.HexBgSidebar = NorixThemeManager.ToHex(Color.FromRgb(sr, sg, sb));
            _draftAppearance.HexSurface = NorixThemeManager.ToHex(Color.FromRgb(cr, cg, cb));
            _draftAppearance.HexAccent = NorixThemeManager.ToHex(Color.FromRgb(ar, ag, ab));
            _draftAppearance.HexAccentSecondary = NorixThemeManager.ToHex(Color.FromRgb(a2r, a2g, a2b));
            _draftAppearance.HexBorder = NorixThemeManager.ToHex(Color.FromRgb(br, bg, bb));
            _draftAppearance.BackdropStyle = rec.BackdropStyle;
            _draftAppearance.BorderTexture = rec.BorderTexture;
            _draftAppearance.GlowStrength = rec.GlowStrength;
            _draftAppearance.CornerRadius = rec.CornerRadius;
            _draftAppearance.PanelOpacity = rec.PanelOpacity;
            _draftAppearance.ParticleDensity = rec.ParticleDensity;
            _draftAppearance.BackdropDim = rec.BackdropDim;
            _draftAppearance.BorderThickness = rec.BorderThickness;
            _draftAppearance.SidebarDepth = rec.SidebarDepth;
            _draftAppearance.FontFamilyName = rec.FontFamilyName;
            _draftAppearance.CardDensity = rec.CardDensity;
            _draftAppearance.UiScale = rec.UiScale;
            _draftAppearance.SoundProfile = rec.SoundProfile;
            _draftAppearance.LightAngle = rec.LightAngle;
            _draftAppearance.FrostHighlightEffect = rec.FrostHighlightEffect;

            _lastAiSuggestions = NorixThemeManager.FindClosestCatalogThemes(rec.PrimaryHue, rec.Saturation, prompt, 3);
            _hasUnsavedDraft = true;
            NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
        }

        private void NavigateByRoute(string route)
        {
            if (string.IsNullOrWhiteSpace(route)) return;
            var parts = route.Split(':');
            _section = parts[0];
            if (_section == "ana-ekran")
                _homeSubView = parts.Length > 1 ? parts[1] : "genel";
            else if (_section == "usb-master")
                _usbTab = parts.Length > 1 ? parts[1] : "usb-master";
            else if (parts.Length > 1)
            {
                if (_section == "ayarlar") _settingsTab = parts[1];
                else if (_section == "norix-store") _norixTab = parts[1];
                else if (_section == "kaydedilenler") _savedTab = parts[1];
                else _storeTab = "magaza";
            }
        }

        private void UndoLastAiChange()
        {
            if (_aiUndoStack.Count == 0)
            {
                ShowToast("Geri Alınacak Adım Yok", "Önce AI ile bir tasarım oluştur.", "click");
                return;
            }
            _draftAppearance = _aiUndoStack.Pop();
            _hasUnsavedDraft = true;
            _lastAiSummary = "Bir önceki tasarım durumuna geri dönüldü.";
            NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
            ShowToast("Geri Alındı", "Önceki görünüm taslağına dönüldü.", "click");
            RenderStageOnly();
        }
    }
}
