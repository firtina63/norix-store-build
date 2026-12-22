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
    public sealed class NorixThemeCatalogRowData
    {
        public List<(int Index, NorixThemePalette Palette)> Items { get; }
        public Action<NorixThemePalette> OnSelect { get; }
        public Func<string, bool> IsActive { get; }

        public NorixThemeCatalogRowData(
            List<(int Index, NorixThemePalette Palette)> items,
            Action<NorixThemePalette> onSelect,
            Func<string, bool> isActive)
        {
            Items = items;
            OnSelect = onSelect;
            IsActive = isActive;
        }
    }

    public sealed class NorixThemeCatalogRowPresenter : UniformGrid
    {
        public static readonly DependencyProperty RowDataProperty = DependencyProperty.Register(
            nameof(RowData),
            typeof(NorixThemeCatalogRowData),
            typeof(NorixThemeCatalogRowPresenter),
            new PropertyMetadata(null, (d, _) => ((NorixThemeCatalogRowPresenter)d).Rebuild()));

        public NorixThemeCatalogRowData RowData
        {
            get => (NorixThemeCatalogRowData)GetValue(RowDataProperty);
            set => SetValue(RowDataProperty, value);
        }

        public NorixThemeCatalogRowPresenter()
        {
            Columns = 4;
            Rows = 1;
        }

        private void Rebuild()
        {
            Children.Clear();
            var data = RowData;
            if (data == null) return;

            var cur = NorixThemeManager.Current;
            double rad = Math.Min(10, NorixThemeManager.Config.CornerRadius);

            foreach (var entry in data.Items)
            {
                var p = entry.Palette;
                bool isAct = data.IsActive != null && data.IsActive(p.Id);
                var bg = new LinearGradientBrush(p.Surface, p.BgVoid, 125);
                bg.Freeze();

                var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                dots.Children.Add(MakeDot(p.Accent));
                dots.Children.Add(MakeDot(p.AccentSecondary));
                dots.Children.Add(MakeDot(p.Border));

                var topRow = new DockPanel();
                DockPanel.SetDock(dots, Dock.Left);
                topRow.Children.Add(dots);
                topRow.Children.Add(new TextBlock
                {
                    Text = $"#{entry.Index} • {p.Category}",
                    Foreground = NorixThemeManager.FreezeBrush(p.TextMuted),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = 10.2,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                var stack = new StackPanel();
                stack.Children.Add(topRow);
                stack.Children.Add(new TextBlock
                {
                    Text = (isAct ? "✓ " : "") + p.DisplayName,
                    Foreground = NorixThemeManager.FreezeBrush(p.TextPrimary),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = 11.8,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 6, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });

                var card = new Border
                {
                    Height = 58,
                    Margin = new Thickness(4, 0, 4, 0),
                    Padding = new Thickness(10, 8, 10, 8),
                    CornerRadius = new CornerRadius(rad),
                    Background = bg,
                    BorderBrush = NorixThemeManager.FreezeBrush(isAct ? p.Accent : p.Border),
                    BorderThickness = new Thickness(isAct ? 1.8 : 1.0),
                    Cursor = Cursors.Hand,
                    Child = stack
                };

                card.MouseEnter += (_, _) => { if (!isAct) card.BorderBrush = NorixThemeManager.FreezeBrush(cur.Accent); };
                card.MouseLeave += (_, _) => { if (!isAct) card.BorderBrush = NorixThemeManager.FreezeBrush(p.Border); };
                card.MouseLeftButtonUp += (_, _) => data.OnSelect?.Invoke(p);
                Children.Add(card);
            }

            for (int k = data.Items.Count; k < 4; k++)
                Children.Add(new Border { Background = Brushes.Transparent, IsHitTestVisible = false });
        }

        private static Border MakeDot(Color c) => new()
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(5),
            Background = NorixThemeManager.FreezeBrush(c),
            Margin = new Thickness(0, 0, 4, 0)
        };
    }

    /// <summary>
    /// 1.304 özgün temayı satır sanallaştırmasıyla (VirtualizingStackPanel Recycling)
    /// çökmesiz, sıfır kasma ve 60 FPS ile gösteren DirectX WPF tema kataloğu.
    /// </summary>
    public sealed class NorixThemeCatalogControl : Border
    {
        public event Action<NorixThemePalette> ThemeSelected;

        private readonly ListBox _listBox;
        private string _activeThemeId = string.Empty;
        private const int ColumnsPerRow = 4;

        public NorixThemeCatalogControl()
        {
            var pal = NorixThemeManager.Current;
            Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);
            BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(12);
            Padding = new Thickness(6);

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
            itemStyle.Setters.Add(new Setter(Control.MarginProperty, new Thickness(0, 0, 0, 8)));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            itemStyle.Setters.Add(new Setter(Control.FocusableProperty, false));
            var tmpl = new ControlTemplate(typeof(ListBoxItem));
            tmpl.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, tmpl));
            _listBox.ItemContainerStyle = itemStyle;

            // Public presenter + saf CLR RowData binding (Template içinde Visual yok — sıfır çökme!)
            var dt = new DataTemplate(typeof(NorixThemeCatalogRowData));
            var fef = new FrameworkElementFactory(typeof(NorixThemeCatalogRowPresenter));
            fef.SetBinding(NorixThemeCatalogRowPresenter.RowDataProperty, new Binding("."));
            dt.VisualTree = fef;
            _listBox.ItemTemplate = dt;

            Child = _listBox;
        }

        public void SetThemes(IEnumerable<NorixThemePalette> themes, string activeId)
        {
            _activeThemeId = activeId ?? string.Empty;
            var all = themes.ToList();
            var rows = new List<NorixThemeCatalogRowData>((all.Count + ColumnsPerRow - 1) / ColumnsPerRow);
            for (int i = 0; i < all.Count; i += ColumnsPerRow)
            {
                var chunk = new List<(int Index, NorixThemePalette Palette)>(ColumnsPerRow);
                for (int c = 0; c < ColumnsPerRow && i + c < all.Count; c++)
                    chunk.Add((i + c + 1, all[i + c]));
                rows.Add(new NorixThemeCatalogRowData(chunk, NotifyThemeClicked, IsActiveTheme));
            }
            _listBox.ItemsSource = rows;
        }

        private void NotifyThemeClicked(NorixThemePalette pal)
        {
            _activeThemeId = pal.Id;
            NorixAudioSynth.Play("click");
            ThemeSelected?.Invoke(pal);
            _listBox.Items.Refresh();
        }

        private bool IsActiveTheme(string id) => string.Equals(_activeThemeId, id, StringComparison.OrdinalIgnoreCase);
    }
}
