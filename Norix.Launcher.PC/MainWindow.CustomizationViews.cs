using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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
        // A. AYARLAR → ÖZELLEŞTİRME
        // ======================================================================
        private UIElement BuildAyarlarOzellestirmeView()
        {
            var pal = NorixThemeManager.Current;
            var cfg = _draftAppearance;
            var root = new StackPanel();

            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 1. SOL: HAZIR TEMALAR (3 Sütun × 4 Satır)
            var leftStack = new StackPanel();
            leftStack.Children.Add(new TextBlock
            {
                Text = "Hazır Temalar",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var presetGrid = new UniformGrid { Columns = 3, Rows = 4 };
            foreach (var preset in NorixThemeManager.FeaturedPresets.Take(12))
            {
                var p = preset;
                bool isAct = !cfg.UseCustomColors && cfg.ThemeId == p.Id;
                var bg = new LinearGradientBrush(p.Surface, p.BgVoid, 125); bg.Freeze();

                var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
                dots.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(5.5), Background = NorixThemeManager.FreezeBrush(p.Accent), Margin = new Thickness(0, 0, 5, 0) });
                dots.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(5.5), Background = NorixThemeManager.FreezeBrush(p.AccentSecondary) });

                var st = new StackPanel();
                st.Children.Add(dots);
                st.Children.Add(new TextBlock
                {
                    Text = (isAct ? "✓ " : "") + p.DisplayName,
                    Foreground = NorixThemeManager.FreezeBrush(p.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(11.6),
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                st.Children.Add(new TextBlock
                {
                    Text = p.Category,
                    Foreground = NorixThemeManager.FreezeBrush(p.TextMuted),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = 10,
                    Margin = new Thickness(0, 2, 0, 0)
                });

                var card = new Border
                {
                    Height = 76,
                    Margin = new Thickness(4),
                    Padding = new Thickness(11, 9, 11, 9),
                    CornerRadius = new CornerRadius(Math.Min(10, cfg.CornerRadius)),
                    Background = bg,
                    BorderBrush = NorixThemeManager.FreezeBrush(isAct ? p.Accent : p.Border),
                    BorderThickness = new Thickness(isAct ? 1.8 : 1.0),
                    Cursor = Cursors.Hand,
                    Child = st
                };
                card.MouseEnter += (_, _) => { if (!isAct) card.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent); };
                card.MouseLeave += (_, _) => { if (!isAct) card.BorderBrush = NorixThemeManager.FreezeBrush(p.Border); };
                card.MouseLeftButtonUp += (_, _) =>
                {
                    NorixAudioSynth.Play("click");
                    cfg.UseCustomColors = false;
                    cfg.FrostHighlightEffect = false;
                    cfg.ThemeId = p.Id;
                    cfg.CustomName = p.DisplayName;
                    ApplyDraftRefresh();
                    ShowToast("Önizleme Uygulandı", $"{p.DisplayName} — Aktif yapmak için 'Uygula'ya veya kitaplığa eklemek için 'Kaydet'e bas.", "click");
                };
                presetGrid.Children.Add(card);
            }
            leftStack.Children.Add(presetGrid);

            var leftBox = NorixUiFactory.CreateGlassCard(leftStack);
            Grid.SetColumn(leftBox, 0);
            topGrid.Children.Add(leftBox);

            // 2. SAĞ: Kaydırılabilir 'Görünüm & Atmosfer' + hemen altında 'Kaydet'
            var rightCol = new DockPanel();
            var rightActionGrid = new UniformGrid { Columns = 2, Rows = 1, Margin = new Thickness(0, 10, 0, 0) };
            var bApplyRight = NorixUiFactory.CreateButton("Uygula", NorixTone.Emerald, ApplyDraftWithoutLibrarySave, NorixIcons.Check, 38, 12.2);
            bApplyRight.Margin = new Thickness(0, 0, 5, 0);
            var bSaveRight = NorixUiFactory.CreateButton("Kaydet", NorixTone.Primary, () => SaveDraftToLibraryOnly("Ayarlar / Özelleştirme"), NorixIcons.Folder, 38, 12.2);
            bSaveRight.Margin = new Thickness(5, 0, 0, 0);
            rightActionGrid.Children.Add(bApplyRight);
            rightActionGrid.Children.Add(bSaveRight);
            DockPanel.SetDock(rightActionGrid, Dock.Bottom);
            rightCol.Children.Add(rightActionGrid);

            var rInner = new StackPanel();
            rInner.Children.Add(new TextBlock
            {
                Text = "Görünüm & Atmosfer",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(13.5),
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var controlsStack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            controlsStack.Children.Add(NorixUiFactory.CreateDropdownField("Arka Plan Efekti", new[] { "Derin Uzay", "İnce Izgara", "Yumuşak Parıltı", "Dalga Işığı", "Kristal Doku", "Işık Sızıntısı", "Düz Koyu" }, cfg.BackdropStyle, v => { cfg.BackdropStyle = v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateDropdownField("Kenarlık Dokusu", new[] { "Mat Titanyum", "Kızıl Çelik", "Sıcak Altın", "Gece Karbonu", "Buzul Kristal", "Zümrüt Alaşım" }, cfg.BorderTexture, v => { cfg.BorderTexture = v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Vurgu Işığı", 10, 135, cfg.GlowStrength * 100, "%", v => { cfg.GlowStrength = (float)(v / 100.0); ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Köşe Yuvarlaklığı", 3, 18, cfg.CornerRadius, "px", v => { cfg.CornerRadius = (int)v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Panel Opaklığı", 74, 100, cfg.PanelOpacity, "%", v => { cfg.PanelOpacity = (int)v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Parçacık Yoğunluğu", 0, 60, cfg.ParticleDensity, "", v => { cfg.ParticleDensity = (int)v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Kenarlık Kalınlığı", 1, 3, cfg.BorderThickness, "px", v => { cfg.BorderThickness = (int)v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateToggleField("Buzlu Cam Parıltı Efekti", cfg.FrostHighlightEffect, v => { cfg.FrostHighlightEffect = v; ApplyDraftRefresh(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateDropdownField("Kart Yoğunluğu", new[] { "Ferah", "Dengeli", "Kompakt" }, cfg.CardDensity, v => { cfg.CardDensity = v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateDropdownField("Yazı Tipi", new[] { "Segoe UI", "Consolas", "Tahoma", "Verdana" }, cfg.FontFamilyName, v => { cfg.FontFamilyName = v; ApplyDraftRefresh(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateSliderField("Arayüz Ölçeği", 88, 115, cfg.UiScale * 100, "%", v => { cfg.UiScale = (float)(v / 100.0); ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateDropdownField("Ses Profili", new[] { "Kristal", "Mekanik", "Yumuşak", "Sessiz" }, cfg.SoundProfile, v => { cfg.SoundProfile = v; ApplyDraftQuiet(); }));
            controlsStack.Children.Add(NorixUiFactory.CreateToggleField("Arayüz Sesleri", cfg.SoundEnabled, v => { cfg.SoundEnabled = v; ApplyDraftQuiet(); }));

            rInner.Children.Add(new ScrollViewer { Height = 296, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = controlsStack });
            rightCol.Children.Add(NorixUiFactory.CreateGlassCard(rInner));

            Grid.SetColumn(rightCol, 2);
            topGrid.Children.Add(rightCol);
            root.Children.Add(topGrid);

            // 3. AKILLI TASARIM YAPAY ZEKA ŞERİDİ (AI v2.0)
            var aiCard = BuildSmartAiRibbon();
            aiCard.Margin = new Thickness(0, 0, 0, 18);
            root.Children.Add(aiCard);

            // 3B. KAYDIRMASIZ YATAY HIZLI ÖZELLEŞTİRME ŞERİDİ (En sağda 'Yazı Stili'!)
            root.Children.Add(BuildQuickCustomizationStrip());

            // 4. ORTALANMIŞ 'Daha Fazla Tema Seçeneği' + 1.304 SANALLAŞTIRILMIŞ TEMA KATALOĞU
            root.Children.Add(new TextBlock
            {
                Text = "Daha Fazla Tema Seçeneği",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16),
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var filterBar = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var searchWrap = NorixUiFactory.CreateTextInput(_themeSearchQuery, "1.304 tema içinde ara...", out var txtSearch, NorixIcons.Search, 34);
            searchWrap.Width = 280;
            DockPanel.SetDock(searchWrap, Dock.Right);
            filterBar.Children.Add(searchWrap);

            var cbCat = new ComboBox { Width = 140, Height = 34, Margin = new Thickness(0, 0, 10, 0) };
            foreach (var c in new[] { "Tümü", "Klasik", "Serin", "Kozmik", "Doğa", "Sıcak", "Metalik", "Modern", "Minimal" }) cbCat.Items.Add(c);
            cbCat.SelectedItem = _themeCategoryFilter;
            DockPanel.SetDock(cbCat, Dock.Right);
            filterBar.Children.Add(cbCat);

            var lblCount = new TextBlock
            {
                Text = $"Toplam {NorixThemeManager.Catalog1304.Count:N0} özgün tema",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = 11.8, VerticalAlignment = VerticalAlignment.Center
            };
            filterBar.Children.Add(lblCount);
            root.Children.Add(filterBar);

            var catalog = new NorixThemeCatalogControl { Height = 440 };
            void FilterCatalog()
            {
                string q = txtSearch.Text.Trim();
                string cf = cbCat.SelectedItem as string ?? "Tümü";
                _themeSearchQuery = q;
                _themeCategoryFilter = cf;
                var matched = NorixThemeManager.Catalog1304.Where(t =>
                    (cf == "Tümü" || t.Category == cf) &&
                    (string.IsNullOrEmpty(q) || t.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Category.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
                lblCount.Text = $"{matched.Count:N0} / {NorixThemeManager.Catalog1304.Count:N0} özgün tema";
                catalog.SetThemes(matched, cfg.ThemeId);
            }
            txtSearch.TextChanged += (_, _) => FilterCatalog();
            cbCat.SelectionChanged += (_, _) => FilterCatalog();
            catalog.ThemeSelected += t =>
            {
                cfg.UseCustomColors = false;
                cfg.FrostHighlightEffect = false;
                cfg.ThemeId = t.Id;
                cfg.CustomName = t.DisplayName;
                ApplyDraftQuiet();
                ShowToast("Önizleme Uygulandı", $"{t.DisplayName} ({t.Category}) — Aktif yapmak için 'Uygula'ya veya kitaplığa eklemek için 'Kaydet'e bas.", "click");
            };
            FilterCatalog();
            root.Children.Add(catalog);

            return root;
        }

        // ======================================================================
        // B. NORIX LAUNCHER → ÖZELLEŞTİRME (GÖRÜNÜM & ATMOSFER STÜDYOSU)
        // ======================================================================
        private UIElement BuildNorixManualStudioView()
        {
            var pal = NorixThemeManager.Current;
            var cfg = _draftAppearance;
            var root = new StackPanel();

            root.Children.Add(new TextBlock
            {
                Text = "GÖRÜNÜM & ATMOSFER STÜDYOSU",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(19),
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            });

            // Madde 1: Ortada yan yana 'Klasik Ayar' + 'Uygula' (Kaydedilenler'e kaydetmek zorunda kalmadan uygular!)
            var topStudioRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
            var bClassic = NorixUiFactory.CreateButton("Klasik Ayar", NorixTone.Primary, () =>
            {
                _aiUndoStack.Push(_draftAppearance.Clone());
                _draftAppearance = NorixAppearanceConfig.CreateClassicV50Look();
                _hasUnsavedDraft = true;
                NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
                ShowToast("Klasik Ayar Önizlemesi", "Klasik görünüm ve klasik yazı tipi (Segoe UI) yüklendi. Kalıcı yapmak için 'Uygula'ya bas.", "click");
                RenderAll();
            }, NorixIcons.Refresh, 36, 12.2);
            bClassic.Width = 190;
            bClassic.Margin = new Thickness(0, 0, 12, 0);

            var bApplyStudio = NorixUiFactory.CreateButton("Uygula", NorixTone.Emerald, ApplyDraftWithoutLibrarySave, NorixIcons.Check, 36, 12.2);
            bApplyStudio.Width = 190;

            topStudioRow.Children.Add(bClassic);
            topStudioRow.Children.Add(bApplyStudio);
            root.Children.Add(topStudioRow);

            // AI v2.0 Şeridi ('AI ile Oluştur' + 'Geri Al' + 'Göz Konforu' + 3 Katalog Önerisi)
            var aiCard = BuildSmartAiRibbon();
            aiCard.Margin = new Thickness(0, 0, 0, 16);
            root.Children.Add(aiCard);

            // 2×2 TAM SAYFA MANUEL STÜDYO
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Panel 1: Basit & Detaylı Renk Paletleri
            var p1 = new StackPanel();
            p1.Children.Add(new TextBlock { Text = "Basit & Detaylı Renk Paletleri", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 8) });
            p1.Children.Add(new TextBlock { Text = "Tek Tıkla Uyumlu Basit Paletler:", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11, Margin = new Thickness(0, 0, 0, 6) });

            var quickPalettes = new (string Name, string Bg, string Side, string Surf, string Acc, string Sec, string Bdr)[]
            {
                ("Klasik Camgöbeği", "#060A14", "#0A101E", "#10182B", "#00E0F8", "#8454F0", "#2E4466"),
                ("Koyu Kehribar", "#100B08", "#17100B", "#211710", "#E59A38", "#D95D39", "#60452C"),
                ("Derin Zümrüt", "#07100D", "#0B1713", "#11231D", "#20B886", "#2E9BB8", "#265244"),
                ("Buzul Mavisi", "#080D16", "#0D1524", "#131F33", "#4AA8F0", "#7B8CE8", "#2D476E"),
                ("Gece Ametisti", "#0C0915", "#120E20", "#1A152E", "#AC7AF0", "#4AA8F0", "#473770"),
                ("Mat Grafit", "#0B0D11", "#11141A", "#181C24", "#92A6BC", "#6E8096", "#374152")
            };
            var qpGrid = new UniformGrid { Columns = 3, Rows = 2, Margin = new Thickness(-3, 0, -3, 12) };
            foreach (var qp in quickPalettes)
            {
                var q = qp;
                var qb = NorixUiFactory.CreateButton(q.Name, NorixTone.Default, () =>
                {
                    cfg.UseCustomColors = true; cfg.CustomName = q.Name;
                    cfg.HexBgVoid = q.Bg; cfg.HexBgSidebar = q.Side; cfg.HexSurface = q.Surf;
                    cfg.HexAccent = q.Acc; cfg.HexAccentSecondary = q.Sec; cfg.HexBorder = q.Bdr;
                    ApplyDraftRefresh();
                }, null, 30, 10.8);
                qb.Margin = new Thickness(3);
                qpGrid.Children.Add(qb);
            }
            p1.Children.Add(qpGrid);

            p1.Children.Add(BuildColorPickerRow("Ana Zemin Rengi", cfg.HexBgVoid, true, hex => { cfg.UseCustomColors = true; cfg.HexBgVoid = hex; ApplyDraftRefresh(); }));
            p1.Children.Add(BuildColorPickerRow("Sol Menü Rengi", cfg.HexBgSidebar, true, hex => { cfg.UseCustomColors = true; cfg.HexBgSidebar = hex; ApplyDraftRefresh(); }));
            p1.Children.Add(BuildColorPickerRow("Kart Yüzey Rengi", cfg.HexSurface, true, hex => { cfg.UseCustomColors = true; cfg.HexSurface = hex; ApplyDraftRefresh(); }));
            p1.Children.Add(BuildColorPickerRow("Ana Vurgu Rengi", cfg.HexAccent, false, hex => { cfg.UseCustomColors = true; cfg.HexAccent = hex; ApplyDraftRefresh(); }));
            p1.Children.Add(BuildColorPickerRow("İkincil Vurgu Rengi", cfg.HexAccentSecondary, false, hex => { cfg.UseCustomColors = true; cfg.HexAccentSecondary = hex; ApplyDraftRefresh(); }));
            p1.Children.Add(BuildColorPickerRow("Kenarlık Rengi", cfg.HexBorder, false, hex => { cfg.UseCustomColors = true; cfg.HexBorder = hex; ApplyDraftRefresh(); }));
            var c1 = NorixUiFactory.CreateGlassCard(p1);
            Grid.SetRow(c1, 0); Grid.SetColumn(c1, 0);
            grid.Children.Add(c1);

            // Panel 2: Arka Plan & Atmosfer Ayarları
            var p2 = new StackPanel();
            p2.Children.Add(new TextBlock { Text = "Arka Plan & Atmosfer Ayarları", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 10) });
            p2.Children.Add(NorixUiFactory.CreateDropdownField("Arka Plan Efekti", new[] { "Derin Uzay", "İnce Izgara", "Yumuşak Parıltı", "Dalga Işığı", "Kristal Doku", "Işık Sızıntısı", "Düz Koyu" }, cfg.BackdropStyle, v => { cfg.BackdropStyle = v; ApplyDraftQuiet(); }));
            p2.Children.Add(NorixUiFactory.CreateSliderField("Vurgu Işığı", 10, 135, cfg.GlowStrength * 100, "%", v => { cfg.GlowStrength = (float)(v / 100.0); ApplyDraftQuiet(); }));
            p2.Children.Add(NorixUiFactory.CreateSliderField("Parçacık Yoğunluğu", 0, 60, cfg.ParticleDensity, "", v => { cfg.ParticleDensity = (int)v; ApplyDraftQuiet(); }));
            p2.Children.Add(NorixUiFactory.CreateSliderField("Arka Plan Karartma", 0, 50, cfg.BackdropDim, "%", v => { cfg.BackdropDim = (int)v; ApplyDraftQuiet(); }));
            p2.Children.Add(NorixUiFactory.CreateSliderField("Işık Açısı", 0, 360, cfg.LightAngle, "°", v => { cfg.LightAngle = (int)v; ApplyDraftQuiet(); }));
            p2.Children.Add(NorixUiFactory.CreateToggleField("Buzlu Cam Parıltı Efekti", cfg.FrostHighlightEffect, v => { cfg.FrostHighlightEffect = v; ApplyDraftRefresh(); }));
            p2.Children.Add(NorixUiFactory.CreateDropdownField("Windows 11 DWM Cam Modu (Yeniden Açılışta)", new[] { "Klasik Koyu", "Mica", "Acrylic" }, cfg.WindowBackdrop, v => { cfg.WindowBackdrop = v; ApplyDraftQuiet(); }));
            var c2 = NorixUiFactory.CreateGlassCard(p2);
            Grid.SetRow(c2, 0); Grid.SetColumn(c2, 2);
            grid.Children.Add(c2);

            // Panel 3: Geometri, Kenarlık & Yüzeyler
            var p3 = new StackPanel();
            p3.Children.Add(new TextBlock { Text = "Geometri, Kenarlık & Yüzeyler", Foreground = NorixThemeManager.FreezeBrush(pal.Emerald), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 10) });
            p3.Children.Add(NorixUiFactory.CreateDropdownField("Kenarlık Dokusu", new[] { "Mat Titanyum", "Kızıl Çelik", "Sıcak Altın", "Gece Karbonu", "Buzul Kristal", "Zümrüt Alaşım" }, cfg.BorderTexture, v => { cfg.BorderTexture = v; ApplyDraftQuiet(); }));
            p3.Children.Add(NorixUiFactory.CreateSliderField("Kenarlık Kalınlığı", 1, 3, cfg.BorderThickness, "px", v => { cfg.BorderThickness = (int)v; ApplyDraftQuiet(); }));
            p3.Children.Add(NorixUiFactory.CreateSliderField("Köşe Yuvarlaklığı", 3, 18, cfg.CornerRadius, "px", v => { cfg.CornerRadius = (int)v; ApplyDraftQuiet(); }));
            p3.Children.Add(NorixUiFactory.CreateSliderField("Panel Opaklığı", 74, 100, cfg.PanelOpacity, "%", v => { cfg.PanelOpacity = (int)v; ApplyDraftQuiet(); }));
            p3.Children.Add(NorixUiFactory.CreateSliderField("Aktif Menü Gömülme Derinliği", 20, 100, cfg.SidebarDepth, "%", v => { cfg.SidebarDepth = (int)v; ApplyDraftQuiet(); }));
            var c3 = NorixUiFactory.CreateGlassCard(p3);
            Grid.SetRow(c3, 2); Grid.SetColumn(c3, 0);
            grid.Children.Add(c3);

            // Panel 4: Tipografi, Yerleşim & Ses
            var p4 = new StackPanel();
            p4.Children.Add(new TextBlock { Text = "Tipografi, Yerleşim & Ses", Foreground = NorixThemeManager.FreezeBrush(pal.AccentSecondary), FontWeight = FontWeights.Bold, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 10) });
            var bOpenFontP4 = NorixUiFactory.CreateButton($"Yazı Stili: {cfg.FontFamilyName} ({cfg.FontWeightName})", NorixTone.Gold, OpenFontStyleStudio, NorixIcons.FontType, 34, 11.4);
            bOpenFontP4.Margin = new Thickness(0, 0, 0, 10);
            p4.Children.Add(bOpenFontP4);
            p4.Children.Add(NorixUiFactory.CreateDropdownField("Kart Yoğunluğu", new[] { "Ferah", "Dengeli", "Kompakt" }, cfg.CardDensity, v => { cfg.CardDensity = v; ApplyDraftQuiet(); }));
            p4.Children.Add(NorixUiFactory.CreateSliderField("Arayüz Ölçeği", 88, 115, cfg.UiScale * 100, "%", v => { cfg.UiScale = (float)(v / 100.0); ApplyDraftQuiet(); }));
            p4.Children.Add(NorixUiFactory.CreateDropdownField("Ses Profili", new[] { "Kristal", "Mekanik", "Yumuşak", "Sessiz" }, cfg.SoundProfile, v => { cfg.SoundProfile = v; ApplyDraftQuiet(); }));
            p4.Children.Add(NorixUiFactory.CreateToggleField("Arayüz Sesleri Aktif", cfg.SoundEnabled, v => { cfg.SoundEnabled = v; ApplyDraftQuiet(); }));
            var c4 = NorixUiFactory.CreateGlassCard(p4);
            Grid.SetRow(c4, 2); Grid.SetColumn(c4, 2);
            grid.Children.Add(c4);

            root.Children.Add(grid);

            // EN ALTTA: Tam Ortada 'Varsayılan Ayarları Sıfırla' (en son KAYDEDİLEN ayara döner!) + Hemen Sağında 'Ayarları Kaydet'
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 6) };
            var bReset = NorixUiFactory.CreateButton("Varsayılan Ayarları Sıfırla", NorixTone.Danger, () =>
            {
                _draftAppearance = _committedAppearance.Clone();
                _hasUnsavedDraft = false;
                NorixThemeManager.ApplyConfig(_committedAppearance, notify: true);
                ShowToast("Son Kaydedilen Ayara Dönüldü", $"'{NorixThemeManager.Current.DisplayName}' geri yüklendi.", "success");
                RenderStageOnly();
            }, NorixIcons.Undo, 38, 12.2);
            bReset.Margin = new Thickness(0, 0, 14, 0);

            var bSave = NorixUiFactory.CreateButton("Kaydet", NorixTone.Primary, () => SaveDraftToLibraryOnly("Norix Launcher Stüdyo"), NorixIcons.Folder, 38, 12.2);
            footer.Children.Add(bReset);
            footer.Children.Add(bSave);
            root.Children.Add(footer);

            return root;
        }

        // ======================================================================
        // C. KAYDEDİLENLER → ÖZELLEŞTİRME
        //    1. GEÇMİŞ TEMALAR (Çıkarılamaz — En solda Klasik v5.0, sonra Obsidyen v5.2, Mat Gece v5.1, Işık Sızıntısı v5.0 Hata Efekti)
        //    2. ÖZEL TEMALAR
        //    3. Ayırıcı Çizgi + Ortalanmış 'Kaydedilen Temalar' + Kaydırılabilir Kaydedilen Temalar Alanı
        // ======================================================================
        private UIElement BuildKaydedilenlerView()
        {
            var pal = NorixThemeManager.Current;
            var root = new StackPanel();

            // BÖLÜM 1: GEÇMİŞ TEMALAR
            root.Children.Add(new TextBlock
            {
                Text = "GEÇMİŞ TEMALAR",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14.5),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var histStack = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var prof in StoreRepository.GetHistoryThemes())
                histStack.Children.Add(BuildThemeProfileCard(prof, allowDelete: false, cardWidth: 266));

            root.Children.Add(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 20),
                Content = histStack
            });

            // BÖLÜM 2: ÖZEL TEMALAR
            root.Children.Add(new TextBlock
            {
                Text = "ÖZEL TEMALAR",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(14.5),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var spCard = NorixUiFactory.CreateGlassCard(new TextBlock
            {
                Text = "Özel Temalar bölümü hazır — özel koleksiyonlar sonraki güncellemelerde buraya eklenecek.",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = NorixThemeManager.ScaleFont(12.2),
                TextWrapping = TextWrapping.Wrap
            }, padding: new Thickness(18, 22, 18, 22));
            spCard.Margin = new Thickness(0, 0, 0, 20);
            root.Children.Add(spCard);

            // AYIRICI ÇİZGİ + ORTALANMIŞ 'Kaydedilen Temalar'
            root.Children.Add(new Border
            {
                Height = 1.2,
                Background = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor()),
                Margin = new Thickness(0, 0, 0, 14)
            });

            root.Children.Add(new TextBlock
            {
                Text = "Kaydedilen Temalar",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(16),
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 14)
            });

            // AŞAĞI KAYDIRILABİLİR KAYDEDİLEN TEMALAR ALANI
            UIElement savedInner;
            if (_repo.SavedCustomizations.Count == 0)
            {
                savedInner = new TextBlock
                {
                    Text = "Henüz kaydettiğin bir tema yok.\nAyarlar → Özelleştirme veya Norix Store → Özelleştirme ekranından 'Kaydet' dediğinde tasarımların burada toplanır.",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontSize = NorixThemeManager.ScaleFont(12),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(8, 12, 8, 12)
                };
            }
            else
            {
                var swrap = new WrapPanel { Orientation = Orientation.Horizontal };
                foreach (var prof in _repo.SavedCustomizations)
                    swrap.Children.Add(BuildThemeProfileCard(prof, allowDelete: true, cardWidth: 288));
                savedInner = swrap;
            }

            var savedCard = NorixUiFactory.CreateGlassCard(new ScrollViewer
            {
                MaxHeight = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = savedInner
            }, padding: new Thickness(12));
            root.Children.Add(savedCard);

            return root;
        }

        private Border BuildThemeProfileCard(SavedCustomizationProfile prof, bool allowDelete, double cardWidth)
        {
            var pal = NorixThemeManager.Current;
            var st = new StackPanel();

            st.Children.Add(new TextBlock
            {
                Text = prof.Name,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12.6),
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            st.Children.Add(new TextBlock
            {
                Text = $"{prof.SavedAt}  •  {prof.Source}\n{prof.Appearance.BackdropStyle} • {prof.Appearance.BorderTexture}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontSize = 10.6,
                Margin = new Thickness(0, 4, 0, 10),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            // 4'lü renk şeridi
            var swGrid = new UniformGrid { Columns = 4, Rows = 1, Height = 12, Margin = new Thickness(0, 0, 0, 12) };
            var cols = new[]
            {
                NorixThemeManager.ParseHexSafe(prof.Appearance.HexBgVoid, pal.BgVoid, true),
                NorixThemeManager.ParseHexSafe(prof.Appearance.HexSurface, pal.Surface, true),
                NorixThemeManager.ParseHexSafe(prof.Appearance.HexAccent, pal.Accent, false),
                NorixThemeManager.ParseHexSafe(prof.Appearance.HexAccentSecondary, pal.AccentSecondary, false)
            };
            for (int k = 0; k < 4; k++)
                swGrid.Children.Add(new Border { CornerRadius = new CornerRadius(3), Margin = new Thickness(k == 0 ? 0 : 2, 0, k == 3 ? 0 : 2, 0), Background = NorixThemeManager.FreezeBrush(cols[k]) });
            st.Children.Add(swGrid);

            var btns = new UniformGrid { Rows = 1, Columns = allowDelete ? 3 : 2 };
            var bApply = NorixUiFactory.CreateButton("Uygula", NorixTone.Emerald, () =>
                CommitThemeDirectly(prof.Appearance, allowDelete ? "Tema Uygulandı" : "Geçmiş Tema Uygulandı", $"'{prof.Name}' aktif edildi."), null, 31, 11.2);
            bApply.Margin = new Thickness(0, 0, 4, 0);

            var bPrev = NorixUiFactory.CreateButton("Önizle", NorixTone.Primary, () => ShowMiniPreviewFor(prof.Appearance), null, 31, 11.2);
            bPrev.Margin = new Thickness(allowDelete ? 2 : 4, 0, allowDelete ? 2 : 0, 0);

            btns.Children.Add(bApply);
            btns.Children.Add(bPrev);

            if (allowDelete)
            {
                var bDel = NorixUiFactory.CreateButton("Sil", NorixTone.Danger, () =>
                {
                    _repo.SavedCustomizations.Remove(prof);
                    _repo.Save();
                    ShowToast("Silindi", $"'{prof.Name}' kaldırıldı.", "click");
                    RenderStageOnly();
                }, null, 31, 11.2);
                bDel.Margin = new Thickness(4, 0, 0, 0);
                btns.Children.Add(bDel);
            }
            st.Children.Add(btns);

            var card = NorixUiFactory.CreateGlassCard(st, padding: new Thickness(14));
            card.Width = cardWidth;
            card.Margin = new Thickness(0, 0, 12, 12);
            return card;
        }

        private void ShowMiniPreviewFor(NorixAppearanceConfig appearance)
        {
            NorixAudioSynth.Play("click");
            var backup = NorixThemeManager.Config.Clone();
            NorixThemeManager.ApplyConfig(appearance, notify: false);
            var previewPal = NorixThemeManager.Current.Clone();
            NorixThemeManager.ApplyConfig(backup, notify: false);

            var dlg = new NorixMiniPreviewWindow(appearance, previewPal) { Owner = this };
            dlg.ShowDialog();
        }

        // ======================================================================
        // AKILLI TASARIM ASİSTANI (AI v2.0 — Yinelemeli, Çok Renkli, Geri Al + 3 Öneri!)
        // ======================================================================
        private Border BuildSmartAiRibbon()
        {
            var pal = NorixThemeManager.Current;
            var st = new StackPanel();

            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var bOpenChat = NorixUiFactory.CreateButton("Tam Sohbeti Aç (Ctrl+K)", NorixTone.Ghost, () => ToggleAiDrawer(), NorixIcons.Chat, 26, 10.6);
            DockPanel.SetDock(bOpenChat, Dock.Right);
            hdr.Children.Add(bOpenChat);

            var leftHdr = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var spIco = NorixIcons.Create(NorixIcons.Sparkles, NorixThemeManager.FreezeBrush(pal.Accent), 15, 1.8);
            spIco.Margin = new Thickness(0, 0, 8, 0);
            leftHdr.Children.Add(spIco);
            leftHdr.Children.Add(new TextBlock
            {
                Text = "NORIX AI v3.5 — BİLİŞSEL TASARIM & KOMUTA ASİSTANI",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontWeight = FontWeights.ExtraBold, FontSize = 12
            });
            hdr.Children.Add(leftHdr);
            st.Children.Add(hdr);

            var inputRow = new DockPanel();
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };

            var inputWrap = NorixUiFactory.CreateTextInput("", "Doğal Türkçe yaz (örn. 'mor şimşek ve altın ama göz yormasın', 'biraz daha koyulaştır', 'bunu Gece Sarayı diye kaydet')...", out var txtPrompt, null, 36);
            txtPrompt.KeyDown += (_, e) => { if (e.Key == Key.Enter) ExecuteSmartAiPrompt(txtPrompt.Text); };

            var bGen = NorixUiFactory.CreateButton("AI ile Oluştur", NorixTone.Gold, () => ExecuteSmartAiPrompt(txtPrompt.Text), NorixIcons.Sparkles, 36, 12);
            bGen.Margin = new Thickness(10, 0, 6, 0);

            var bAnalyze = NorixUiFactory.CreateButton("Analiz Et", NorixTone.Primary, () => ExecuteSmartAiPrompt("mevcut tasarımımı analiz et"), NorixIcons.Eye, 36, 11.2);
            bAnalyze.Margin = new Thickness(0, 0, 6, 0);

            var bUndo = NorixUiFactory.CreateButton("Geri Al", NorixTone.Default, UndoLastAiChange, NorixIcons.Undo, 36, 11.2);

            rightBtns.Children.Add(bGen);
            rightBtns.Children.Add(bAnalyze);
            rightBtns.Children.Add(bUndo);
            DockPanel.SetDock(rightBtns, Dock.Right);
            inputRow.Children.Add(rightBtns);
            inputRow.Children.Add(inputWrap);
            st.Children.Add(inputRow);

            // Hızlı Akıllı Öneri Çipleri
            if (_lastAiFollowUps != null && _lastAiFollowUps.Length > 0)
            {
                var qRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                foreach (var fq in _lastAiFollowUps.Take(4))
                {
                    string q = fq;
                    var qBtn = NorixUiFactory.CreateButton(q, NorixTone.Ghost, () => ExecuteSmartAiPrompt(q), null, 25, 10.4);
                    qBtn.Margin = new Thickness(0, 0, 6, 4);
                    qRow.Children.Add(qBtn);
                }
                st.Children.Add(qRow);
            }

            // Canlı AI Yanıtı + Rozetler + 1.304 Katalogdan En Yakın 3 Tema
            if (!string.IsNullOrWhiteSpace(_lastAiSummary))
            {
                var fbStack = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                fbStack.Children.Add(new TextBlock
                {
                    Text = "✦ " + _lastAiSummary,
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 17
                });

                if (_lastAiBadges.Length > 0)
                {
                    var bWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                    foreach (var bg in _lastAiBadges) bWrap.Children.Add(NorixUiFactory.CreatePill(bg, pal.Gold));
                    fbStack.Children.Add(bWrap);
                }

                if (_lastAiSuggestions.Count > 0)
                {
                    var sugRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                    sugRow.Children.Add(new TextBlock
                    {
                        Text = "Katalogdan Benzer Temalar:",
                        Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                        FontSize = 10.8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
                    });
                    foreach (var s in _lastAiSuggestions)
                    {
                        var theme = s;
                        var chip = NorixUiFactory.CreateButton($"{theme.DisplayName} ({theme.Category})", NorixTone.Ghost, () =>
                        {
                            _aiUndoStack.Push(_draftAppearance.Clone());
                            _draftAppearance.UseCustomColors = false;
                            _draftAppearance.FrostHighlightEffect = false;
                            _draftAppearance.ThemeId = theme.Id;
                            _draftAppearance.CustomName = theme.DisplayName;
                            ApplyDraftRefresh();
                            ShowToast("AI Önerisi Uygulandı", $"{theme.DisplayName} yüklendi.", "click");
                        }, null, 26, 10.5);
                        chip.Margin = new Thickness(0, 0, 6, 4);
                        sugRow.Children.Add(chip);
                    }
                    fbStack.Children.Add(sugRow);
                }
                st.Children.Add(fbStack);
            }

            return NorixUiFactory.CreateGlassCard(st, borderOverride: NorixThemeManager.WithAlpha(pal.Accent, 165), padding: new Thickness(16, 13, 16, 13));
        }

        private DockPanel BuildColorPickerRow(string label, string hexVal, bool isBg, Action<string> onChange)
        {
            var pal = NorixThemeManager.Current;
            var curCol = NorixThemeManager.ParseHexSafe(hexVal, isBg ? pal.BgVoid : pal.Accent, isBg);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };

            var hexBox = NorixUiFactory.CreateTextInput(hexVal, "#RRGGBB", out var tb, null, 28);
            hexBox.Width = 104;
            tb.FontFamily = new FontFamily("Consolas");
            tb.FontSize = 11.2;
            tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) onChange(tb.Text.Trim()); };
            DockPanel.SetDock(hexBox, Dock.Right);
            row.Children.Add(hexBox);

            var swatch = new Border
            {
                Width = 34, Height = 28, CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 8, 0),
                Background = NorixThemeManager.FreezeBrush(curCol),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1.2),
                Cursor = Cursors.Hand
            };
            swatch.MouseLeftButtonUp += (_, _) =>
            {
                var picker = new NorixColorPickerWindow(label, hexVal, isBg) { Owner = this };
                if (picker.ShowDialog() == true) onChange(picker.SelectedHex);
            };
            DockPanel.SetDock(swatch, Dock.Right);
            row.Children.Add(swatch);

            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.6),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            return row;
        }

        private void ApplyDraftQuiet()
        {
            _hasUnsavedDraft = true;
            NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
        }

        private void ApplyDraftRefresh()
        {
            _hasUnsavedDraft = true;
            NorixThemeManager.ApplyConfig(_draftAppearance, notify: true);
            RenderStageOnly();
        }
        // ======================================================================
        // KAYDIRMASIZ YATAY ÖZELLEŞTİRME ŞERİDİ (EN SAĞDA: 'YAZI STİLİ')
        // ======================================================================
        private UIElement BuildQuickCustomizationStrip()
        {
            var pal = NorixThemeManager.Current;
            var cfg = _draftAppearance;

            var bar = new UniformGrid { Columns = 6, Rows = 1, Margin = new Thickness(-4, 0, -4, 18) };

            Border MakeStripTile(string title, string subValue, string iconData, bool highlightGold, Action onClick)
            {
                Color accentC = highlightGold ? pal.Gold : pal.Accent;
                var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

                var topRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 5) };
                var ic = NorixIcons.Create(iconData, NorixThemeManager.FreezeBrush(accentC), 14, 1.8);
                ic.Margin = new Thickness(0, 0, 7, 0);
                topRow.Children.Add(ic);
                topRow.Children.Add(new TextBlock
                {
                    Text = title,
                    Foreground = NorixThemeManager.FreezeBrush(highlightGold ? pal.Gold : pal.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(11.6),
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                st.Children.Add(topRow);

                st.Children.Add(new TextBlock
                {
                    Text = subValue,
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = 10.2,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                var card = new Border
                {
                    Height = 62,
                    Margin = new Thickness(4, 0, 4, 0),
                    Padding = new Thickness(11, 8, 11, 8),
                    CornerRadius = new CornerRadius(Math.Min(11, cfg.CornerRadius)),
                    Background = NorixThemeManager.FreezeBrush(highlightGold ? NorixThemeManager.WithAlpha(pal.Gold, 26) : pal.Surface),
                    BorderBrush = NorixThemeManager.FreezeBrush(highlightGold ? pal.Gold : NorixThemeManager.GetFrameBorderColor()),
                    BorderThickness = new Thickness(highlightGold ? 1.4 : 1.0),
                    Cursor = Cursors.Hand,
                    Child = st
                };
                card.MouseEnter += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(accentC);
                card.MouseLeave += (_, _) => card.BorderBrush = NorixThemeManager.FreezeBrush(highlightGold ? pal.Gold : NorixThemeManager.GetFrameBorderColor());
                card.MouseLeftButtonUp += (_, _) => { NorixAudioSynth.Play("click"); onClick(); };
                return card;
            }

            string[] backdrops = { "Derin Uzay", "İnce Izgara", "Yumuşak Parıltı", "Dalga Işığı", "Kristal Doku", "Işık Sızıntısı", "Düz Koyu" };
            string[] borders = { "Mat Titanyum", "Kızıl Çelik", "Sıcak Altın", "Gece Karbonu", "Buzul Kristal", "Zümrüt Alaşım" };

            // 1. Arka Plan Efekti
            bar.Children.Add(MakeStripTile("Arka Plan", cfg.BackdropStyle, NorixIcons.Sparkles, false, () =>
            {
                int i = Array.IndexOf(backdrops, cfg.BackdropStyle);
                cfg.BackdropStyle = backdrops[(i + 1) % backdrops.Length];
                ApplyDraftRefresh();
            }));

            // 2. Köşe Şekli
            string cornerLbl = cfg.CornerRadius <= 6 ? $"Keskin ({cfg.CornerRadius}px)" : (cfg.CornerRadius >= 15 ? $"Yuvarlak ({cfg.CornerRadius}px)" : $"Dengeli ({cfg.CornerRadius}px)");
            bar.Children.Add(MakeStripTile("Köşe Şekli", cornerLbl, NorixIcons.Maximize, false, () =>
            {
                cfg.CornerRadius = cfg.CornerRadius <= 6 ? 11 : (cfg.CornerRadius >= 15 ? 4 : 16);
                ApplyDraftRefresh();
            }));

            // 3. Işık & Parıltı
            string glowLbl = cfg.GlowStrength < 0.65f ? $"Göz Konforu %{(int)(cfg.GlowStrength * 100)}" : (cfg.GlowStrength > 1.05f ? $"Canlı %{(int)(cfg.GlowStrength * 100)}" : $"Dengeli %{(int)(cfg.GlowStrength * 100)}");
            bar.Children.Add(MakeStripTile("Işık & Parıltı", glowLbl, NorixIcons.Eye, false, () =>
            {
                cfg.GlowStrength = cfg.GlowStrength < 0.65f ? 0.88f : (cfg.GlowStrength > 1.05f ? 0.48f : 1.22f);
                ApplyDraftRefresh();
            }));

            // 4. Kenarlık Dokusu
            bar.Children.Add(MakeStripTile("Kenarlık", cfg.BorderTexture, NorixIcons.Sliders, false, () =>
            {
                int i = Array.IndexOf(borders, cfg.BorderTexture);
                cfg.BorderTexture = borders[(i + 1) % borders.Length];
                ApplyDraftRefresh();
            }));

            // 5. Buzlu Cam Efekti
            bar.Children.Add(MakeStripTile("Buzlu Cam", cfg.FrostHighlightEffect ? "Aktif" : "Kapalı", NorixIcons.AppsGrid, false, () =>
            {
                cfg.FrostHighlightEffect = !cfg.FrostHighlightEffect;
                ApplyDraftRefresh();
            }));

            // 6. EN SAĞDA: YAZI STİLİ (Hazır Temalar boyutunda küçük Yazı Stili Stüdyosu açar!)
            bar.Children.Add(MakeStripTile("Yazı Stili", $"{cfg.FontFamilyName} • {cfg.FontWeightName}", NorixIcons.FontType, true, OpenFontStyleStudio));

            return bar;
        }
    }
}
