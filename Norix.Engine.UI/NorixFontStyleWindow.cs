using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Norix.Engine.UI
{
    public sealed class NorixFontStyleEntry
    {
        public int Index { get; init; }
        public string Title { get; init; } = string.Empty;
        public string FamilyName { get; init; } = "Segoe UI";
        public string WeightName { get; init; } = "Normal";
        public string StyleName { get; init; } = "Normal";
        public string StretchName { get; init; } = "Normal";
        public string Category { get; init; } = "Modern";
        public Action<NorixFontStyleEntry> OnPick { get; init; }
        public Func<NorixFontStyleEntry, bool> IsSelected { get; init; }
    }

    public sealed class NorixFontStyleRowPresenter : Border
    {
        public static readonly DependencyProperty EntryProperty = DependencyProperty.Register(
            nameof(Entry),
            typeof(NorixFontStyleEntry),
            typeof(NorixFontStyleRowPresenter),
            new PropertyMetadata(null, (d, _) => ((NorixFontStyleRowPresenter)d).Rebuild()));

        public NorixFontStyleEntry Entry
        {
            get => (NorixFontStyleEntry)GetValue(EntryProperty);
            set => SetValue(EntryProperty, value);
        }

        private void Rebuild()
        {
            var e = Entry;
            if (e == null) { Child = null; return; }

            var pal = NorixThemeManager.Current;
            bool selected = e.IsSelected != null && e.IsSelected(e);

            CornerRadius = new CornerRadius(8);
            Padding = new Thickness(10, 7, 10, 7);
            Margin = new Thickness(0, 0, 4, 5);
            Background = NorixThemeManager.FreezeBrush(selected ? NorixThemeManager.WithAlpha(pal.Accent, 42) : pal.Surface);
            BorderBrush = NorixThemeManager.FreezeBrush(selected ? pal.Accent : pal.Border);
            BorderThickness = new Thickness(selected ? 1.4 : 0.9);
            Cursor = Cursors.Hand;

            FontFamily ff;
            try { ff = new FontFamily(e.FamilyName); } catch { ff = new FontFamily("Segoe UI"); }

            var dock = new DockPanel();
            var catPill = new TextBlock
            {
                Text = e.Category,
                Foreground = NorixThemeManager.FreezeBrush(selected ? pal.Gold : pal.TextMuted),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.8,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            DockPanel.SetDock(catPill, Dock.Right);
            dock.Children.Add(catPill);

            var st = new StackPanel();
            st.Children.Add(new TextBlock
            {
                Text = (selected ? "✓ " : "") + e.Title,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = ff,
                FontWeight = NorixThemeManager.ResolveFontWeight(e.WeightName),
                FontStyle = NorixThemeManager.ResolveFontStyle(e.StyleName),
                FontStretch = NorixThemeManager.ResolveFontStretch(e.StretchName),
                FontSize = 13.2,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            st.Children.Add(new TextBlock
            {
                Text = $"{e.FamilyName}  •  {e.WeightName} / {e.StyleName} / {e.StretchName}",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 9.8,
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            dock.Children.Add(st);
            Child = dock;

            MouseLeftButtonUp -= OnClick;
            MouseLeftButtonUp += OnClick;
        }

        private void OnClick(object sender, MouseButtonEventArgs args)
        {
            if (Entry != null)
            {
                NorixAudioSynth.Play("click");
                Entry.OnPick?.Invoke(Entry);
            }
        }
    }

    /// <summary>
    /// Hazır Temalar kartı boyutunda (~710x510) açılan, tüm uygulamadaki yazı tipini ve
    /// tipografi ayarlarını (Kalınlık, Eğiklik, Genişlik, Boyut Ölçeği) canlı önizlemeyle yöneten
    /// devasa sanallaştırılmış Yazı Stili Stüdyosu.
    /// </summary>
    public sealed class NorixFontStyleWindow : Window
    {
        public string SelectedFontFamily { get; private set; }
        public string SelectedFontWeight { get; private set; }
        public string SelectedFontStyle { get; private set; }
        public string SelectedFontStretch { get; private set; }
        public float SelectedUiScale { get; private set; }

        private static readonly string[] Weights = { "İnce", "Hafif", "Normal", "Orta", "Yarı Kalın", "Kalın", "Ekstra Kalın" };
        private static readonly string[] Styles = { "Normal", "İtalik", "Eğik" };
        private static readonly string[] Stretches = { "Dar", "Normal", "Geniş" };
        private static readonly Random Rng = new();

        private readonly List<NorixFontStyleEntry> _allEntries;
        private readonly ListBox _listBox;
        private readonly TextBlock _lblCount;
        private readonly TextBlock _prevTitle;
        private readonly TextBlock _prevBody;
        private readonly TextBlock _prevMeta;
        private readonly ComboBox _cbWeight;
        private readonly ComboBox _cbStyle;
        private readonly ComboBox _cbStretch;
        private readonly Slider _slScale;
        private readonly TextBlock _lblScaleVal;
        private bool _updatingControls;

        public NorixFontStyleWindow(NorixAppearanceConfig current)
        {
            var pal = NorixThemeManager.Current;
            SelectedFontFamily = string.IsNullOrWhiteSpace(current.FontFamilyName) ? "Segoe UI" : current.FontFamilyName;
            SelectedFontWeight = string.IsNullOrWhiteSpace(current.FontWeightName) ? "Normal" : current.FontWeightName;
            SelectedFontStyle = string.IsNullOrWhiteSpace(current.FontStyleName) ? "Normal" : current.FontStyleName;
            SelectedFontStretch = string.IsNullOrWhiteSpace(current.FontStretchName) ? "Normal" : current.FontStretchName;
            SelectedUiScale = Math.Clamp(current.UiScale, 0.85f, 1.20f);

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 720;
            Height = 520;
            Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);

            _allEntries = BuildMassiveFontCatalog();

            var rootDock = new DockPanel { Margin = new Thickness(16) };

            // ÜST BAŞLIK
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var bClose = NorixUiFactory.CreateButton("", NorixTone.Ghost, () => { DialogResult = false; Close(); }, NorixIcons.Close, 28, 11);
            bClose.Width = 28;
            DockPanel.SetDock(bClose, Dock.Right);
            hdr.Children.Add(bClose);

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var fIco = NorixIcons.Create(NorixIcons.FontType, NorixThemeManager.FreezeBrush(pal.Gold), 16, 1.8);
            fIco.Margin = new Thickness(0, 0, 8, 0);
            titleRow.Children.Add(fIco);
            titleRow.Children.Add(new TextBlock
            {
                Text = "YAZI STİLİ STÜDYOSU",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontSize = 14.5, FontWeight = FontWeights.ExtraBold, VerticalAlignment = VerticalAlignment.Center
            });
            _lblCount = new TextBlock
            {
                Text = $"  •  {_allEntries.Count:N0} Yazı Stili + Sınırsız Kombinasyon",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontSize = 10.8, VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(_lblCount);
            hdr.Children.Add(titleRow);
            DockPanel.SetDock(hdr, Dock.Top);
            rootDock.Children.Add(hdr);

            // ALT BUTONLAR
            var foot = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var bCancel = NorixUiFactory.CreateButton("İptal", NorixTone.Default, () => { DialogResult = false; Close(); }, null, 34, 11.4);
            bCancel.Margin = new Thickness(0, 0, 8, 0);
            var bApply = NorixUiFactory.CreateButton("Tüm Uygulamaya Uygula", NorixTone.Emerald, () => { DialogResult = true; Close(); }, NorixIcons.Check, 34, 11.8);
            rightBtns.Children.Add(bCancel);
            rightBtns.Children.Add(bApply);
            DockPanel.SetDock(rightBtns, Dock.Right);
            foot.Children.Add(rightBtns);

            var leftBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var bClassic = NorixUiFactory.CreateButton("Klasik (Segoe UI)", NorixTone.Primary, () =>
            {
                SelectedFontFamily = "Segoe UI";
                SelectedFontWeight = "Normal";
                SelectedFontStyle = "Normal";
                SelectedFontStretch = "Normal";
                SelectedUiScale = 1.0f;
                SyncControlsAndPreview();
            }, NorixIcons.Refresh, 34, 11);
            bClassic.Margin = new Thickness(0, 0, 8, 0);

            var bRand = NorixUiFactory.CreateButton("Rastgele Stil", NorixTone.Gold, () =>
            {
                if (_allEntries.Count == 0) return;
                var pick = _allEntries[Rng.Next(_allEntries.Count)];
                SelectedFontFamily = pick.FamilyName;
                SelectedFontWeight = pick.WeightName;
                SelectedFontStyle = pick.StyleName;
                SelectedFontStretch = pick.StretchName;
                SyncControlsAndPreview();
            }, NorixIcons.Sparkles, 34, 11);
            leftBtns.Children.Add(bClassic);
            leftBtns.Children.Add(bRand);
            foot.Children.Add(leftBtns);
            DockPanel.SetDock(foot, Dock.Bottom);
            rootDock.Children.Add(foot);

            // ORTA İKİ SÜTUN: SOL (ARAMA + SANALLAŞTIRILMIŞ LİSTE) | SAĞ (CANLI ÖNİZLEME + TAM YAZI AYARLARI)
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.28, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // SOL SÜTUN
            var leftDock = new DockPanel();
            var filterDock = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var cbCat = new ComboBox { Width = 122, Height = 32, Margin = new Thickness(6, 0, 0, 0) };
            foreach (var c in new[] { "Tümü", "Sistem", "Modern", "Kod / Mono", "Klasik / Serif", "Sanat / Oyun", "Kombinasyon" }) cbCat.Items.Add(c);
            cbCat.SelectedIndex = 0;
            DockPanel.SetDock(cbCat, Dock.Right);
            filterDock.Children.Add(cbCat);

            var searchWrap = NorixUiFactory.CreateTextInput("", "Yazı tipi veya stil ara...", out var txtSearch, NorixIcons.Search, 32);
            filterDock.Children.Add(searchWrap);
            DockPanel.SetDock(filterDock, Dock.Top);
            leftDock.Children.Add(filterDock);

            _listBox = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                SelectionMode = SelectionMode.Single
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(_listBox, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(_listBox, ScrollBarVisibility.Auto);
            ScrollViewer.SetCanContentScroll(_listBox, true);
            VirtualizingPanel.SetIsVirtualizing(_listBox, true);
            VirtualizingPanel.SetVirtualizationMode(_listBox, VirtualizationMode.Recycling);

            var itemStyle = new Style(typeof(ListBoxItem));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(Control.FocusableProperty, false));
            var tmpl = new ControlTemplate(typeof(ListBoxItem));
            tmpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, tmpl));
            _listBox.ItemContainerStyle = itemStyle;

            var dt = new DataTemplate(typeof(NorixFontStyleEntry));
            var fef = new FrameworkElementFactory(typeof(NorixFontStyleRowPresenter));
            fef.SetBinding(NorixFontStyleRowPresenter.EntryProperty, new Binding("."));
            dt.VisualTree = fef;
            _listBox.ItemTemplate = dt;

            var listBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6),
                Child = _listBox
            };
            leftDock.Children.Add(listBorder);
            Grid.SetColumn(leftDock, 0);
            split.Children.Add(leftDock);

            // SAĞ SÜTUN: CANLI ÖNİZLEME + DETAYLI YAZI AYARLARI
            var rightStack = new StackPanel();

            var prevStack = new StackPanel();
            prevStack.Children.Add(new TextBlock { Text = "CANLI ÖNİZLEME", Foreground = NorixThemeManager.FreezeBrush(pal.Gold), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });
            _prevTitle = new TextBlock { Text = "NORIX LAUNCHER — Kızıl Burç", Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };
            _prevBody = new TextBlock { Text = "Aa Bb Cc Çç Ğğ İı Öö Şş Üü 0123456789\nTüm başlıklar, kartlar ve menüler bu stilde görünür.", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11.4, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };
            _prevMeta = new TextBlock { Text = "", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontSize = 10, Margin = new Thickness(0, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            prevStack.Children.Add(_prevTitle);
            prevStack.Children.Add(_prevBody);
            prevStack.Children.Add(_prevMeta);

            var prevBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 150)),
                BorderThickness = new Thickness(1.1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 12),
                Child = prevStack
            };
            rightStack.Children.Add(prevBox);

            // Kalınlık
            rightStack.Children.Add(MakeFieldLabel("Yazı Kalınlığı (Weight)", pal));
            _cbWeight = MakeCombo(Weights, SelectedFontWeight, v => { SelectedFontWeight = v; RefreshPreviewOnly(); });
            rightStack.Children.Add(_cbWeight);

            // Eğiklik
            rightStack.Children.Add(MakeFieldLabel("Yazı Eğikliği (Style)", pal));
            _cbStyle = MakeCombo(Styles, SelectedFontStyle, v => { SelectedFontStyle = v; RefreshPreviewOnly(); });
            rightStack.Children.Add(_cbStyle);

            // Genişlik
            rightStack.Children.Add(MakeFieldLabel("Harf Genişliği (Stretch)", pal));
            _cbStretch = MakeCombo(Stretches, SelectedFontStretch, v => { SelectedFontStretch = v; RefreshPreviewOnly(); });
            rightStack.Children.Add(_cbStretch);

            // Ölçek
            var scHdr = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            _lblScaleVal = new TextBlock { Text = $"{(int)Math.Round(SelectedUiScale * 100)}%", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontFamily = new FontFamily("Consolas"), FontSize = 11, FontWeight = FontWeights.Bold };
            DockPanel.SetDock(_lblScaleVal, Dock.Right);
            scHdr.Children.Add(_lblScaleVal);
            scHdr.Children.Add(new TextBlock { Text = "Yazı Boyutu Ölçeği", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 11 });
            rightStack.Children.Add(scHdr);

            _slScale = new Slider { Minimum = 85, Maximum = 120, Value = Math.Round(SelectedUiScale * 100), IsSnapToTickEnabled = true, TickFrequency = 1, Height = 22 };
            _slScale.ValueChanged += (_, e) =>
            {
                if (_updatingControls) return;
                SelectedUiScale = (float)(e.NewValue / 100.0);
                _lblScaleVal.Text = $"{(int)Math.Round(e.NewValue)}%";
                RefreshPreviewOnly();
            };
            rightStack.Children.Add(_slScale);

            Grid.SetColumn(rightStack, 2);
            split.Children.Add(rightStack);
            rootDock.Children.Add(split);

            void ApplyFilter()
            {
                string q = txtSearch.Text.Trim();
                string cat = cbCat.SelectedItem as string ?? "Tümü";
                var filtered = _allEntries.Where(e =>
                    (cat == "Tümü" || e.Category == cat) &&
                    (string.IsNullOrEmpty(q) ||
                     e.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     e.FamilyName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     e.WeightName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                     e.Category.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
                _lblCount.Text = $"  •  {filtered.Count:N0} / {_allEntries.Count:N0} Yazı Stili";
                _listBox.ItemsSource = filtered;
            }

            txtSearch.TextChanged += (_, _) => ApplyFilter();
            cbCat.SelectionChanged += (_, _) => ApplyFilter();

            ApplyFilter();
            SyncControlsAndPreview();

            Content = new Border
            {
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.5),
                Child = rootDock
            };
        }

        private List<NorixFontStyleEntry> BuildMassiveFontCatalog()
        {
            var list = new List<NorixFontStyleEntry>(4096);
            int idx = 0;

            var sysFonts = Fonts.SystemFontFamilies
                .Select(f => f.Source)
                .Where(s => !string.IsNullOrWhiteSpace(s) && !s.StartsWith("@"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (sysFonts.Count == 0)
                sysFonts = new List<string> { "Segoe UI", "Consolas", "Tahoma", "Verdana", "Arial", "Georgia", "Calibri", "Cambria", "Trebuchet MS", "Impact" };

            bool IsSel(NorixFontStyleEntry e) =>
                string.Equals(e.FamilyName, SelectedFontFamily, StringComparison.OrdinalIgnoreCase) &&
                e.WeightName == SelectedFontWeight &&
                e.StyleName == SelectedFontStyle &&
                e.StretchName == SelectedFontStretch;

            void Pick(NorixFontStyleEntry e)
            {
                SelectedFontFamily = e.FamilyName;
                SelectedFontWeight = e.WeightName;
                SelectedFontStyle = e.StyleName;
                SelectedFontStretch = e.StretchName;
                SyncControlsAndPreview();
            }

            // 1. Tüm gerçek kurulu Windows sistem yazı tipleri (Normal)
            foreach (var f in sysFonts)
            {
                idx++;
                list.Add(new NorixFontStyleEntry
                {
                    Index = idx,
                    Title = f,
                    FamilyName = f,
                    WeightName = "Normal",
                    StyleName = "Normal",
                    StretchName = "Normal",
                    Category = ClassifyFont(f),
                    OnPick = Pick,
                    IsSelected = IsSel
                });
            }

            // 2. Zengin tipografi kombinasyon kataloğu (Her kurulu font × Seçkin Ağırlık/Eğiklik/Genişlik stilleri -> binlerce hazır stil!)
            var styleTemplates = new (string Suffix, string W, string S, string St)[]
            {
                ("İnce Zarif", "Hafif", "Normal", "Normal"),
                ("Yarı Kalın Modern", "Yarı Kalın", "Normal", "Normal"),
                ("Güçlü Kalın", "Kalın", "Normal", "Normal"),
                ("Ekstra Kalın Vitrin", "Ekstra Kalın", "Normal", "Normal"),
                ("Akıcı İtalik", "Normal", "İtalik", "Normal"),
                ("Kalın İtalik", "Kalın", "İtalik", "Normal"),
                ("Eğik Dinamik", "Orta", "Eğik", "Normal"),
                ("Dar Kompakt", "Normal", "Normal", "Dar"),
                ("Dar Kalın", "Kalın", "Normal", "Dar"),
                ("Geniş Sinematik", "Orta", "Normal", "Geniş"),
                ("Geniş Ekstra Kalın", "Ekstra Kalın", "Normal", "Geniş"),
                ("Geniş İtalik", "Yarı Kalın", "İtalik", "Geniş")
            };

            foreach (var f in sysFonts)
            {
                foreach (var tpl in styleTemplates)
                {
                    idx++;
                    list.Add(new NorixFontStyleEntry
                    {
                        Index = idx,
                        Title = $"{f} — {tpl.Suffix}",
                        FamilyName = f,
                        WeightName = tpl.W,
                        StyleName = tpl.S,
                        StretchName = tpl.St,
                        Category = "Kombinasyon",
                        OnPick = Pick,
                        IsSelected = IsSel
                    });
                }
            }

            return list;
        }

        private static string ClassifyFont(string name)
        {
            string l = name.ToLowerInvariant();
            if (l.Contains("mono") || l.Contains("consolas") || l.Contains("courier") || l.Contains("cascadia") || l.Contains("lucida console"))
                return "Kod / Mono";
            if (l.Contains("serif") || l.Contains("times") || l.Contains("georgia") || l.Contains("cambria") || l.Contains("palatino") || l.Contains("constantia") || l.Contains("garamond") || l.Contains("sitka"))
                return "Klasik / Serif";
            if (l.Contains("script") || l.Contains("comic") || l.Contains("impact") || l.Contains("ink") || l.Contains("gabriola") || l.Contains("print") || l.Contains("stencil") || l.Contains("bauhaus") || l.Contains("chiller") || l.Contains("mistral") || l.Contains("papyrus"))
                return "Sanat / Oyun";
            if (l.Contains("segoe") || l.Contains("calibri") || l.Contains("arial") || l.Contains("verdana") || l.Contains("tahoma") || l.Contains("bahnschrift") || l.Contains("candara") || l.Contains("corbel") || l.Contains("trebuchet"))
                return "Modern";
            return "Sistem";
        }

        private void SyncControlsAndPreview()
        {
            _updatingControls = true;
            _cbWeight.SelectedItem = SelectedFontWeight;
            _cbStyle.SelectedItem = SelectedFontStyle;
            _cbStretch.SelectedItem = SelectedFontStretch;
            _slScale.Value = Math.Round(SelectedUiScale * 100);
            _lblScaleVal.Text = $"{(int)Math.Round(SelectedUiScale * 100)}%";
            _updatingControls = false;
            RefreshPreviewOnly();
            _listBox.Items.Refresh();
        }

        private void RefreshPreviewOnly()
        {
            FontFamily ff;
            try { ff = new FontFamily(SelectedFontFamily); } catch { ff = new FontFamily("Segoe UI"); }
            var fw = NorixThemeManager.ResolveFontWeight(SelectedFontWeight);
            var fs = NorixThemeManager.ResolveFontStyle(SelectedFontStyle);
            var fst = NorixThemeManager.ResolveFontStretch(SelectedFontStretch);

            _prevTitle.FontFamily = ff;
            _prevTitle.FontWeight = fw == FontWeights.Normal ? FontWeights.Bold : fw;
            _prevTitle.FontStyle = fs;
            _prevTitle.FontStretch = fst;
            _prevTitle.FontSize = Math.Clamp(16 * SelectedUiScale, 12, 22);

            _prevBody.FontFamily = ff;
            _prevBody.FontWeight = fw;
            _prevBody.FontStyle = fs;
            _prevBody.FontStretch = fst;
            _prevBody.FontSize = Math.Clamp(11.4 * SelectedUiScale, 9.5, 16);

            _prevMeta.Text = $"{SelectedFontFamily} • {SelectedFontWeight} • {SelectedFontStyle} • {SelectedFontStretch} • %{(int)Math.Round(SelectedUiScale * 100)}";
        }

        private static TextBlock MakeFieldLabel(string text, NorixThemePalette pal) => new()
        {
            Text = text,
            Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
            FontSize = 10.8,
            Margin = new Thickness(0, 0, 0, 4)
        };

        private ComboBox MakeCombo(string[] items, string selected, Action<string> onChange)
        {
            var cb = new ComboBox { Height = 31, Margin = new Thickness(0, 0, 0, 9), FontSize = 11.4 };
            foreach (var it in items) cb.Items.Add(it);
            cb.SelectedItem = selected;
            if (cb.SelectedIndex < 0 && cb.Items.Count > 0) cb.SelectedIndex = 0;
            cb.SelectionChanged += (_, _) =>
            {
                if (_updatingControls) return;
                if (cb.SelectedItem is string s) { NorixAudioSynth.Play("click"); onChange(s); }
            };
            return cb;
        }
    }
}
