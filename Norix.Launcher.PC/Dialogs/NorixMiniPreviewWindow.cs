using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Norix.Engine.UI;

namespace Norix.Store.PC.Dialogs
{
    /// <summary>
    /// Kaydedilenler → 'Önizle' için GPU hızlandırmalı minyatür Norix Store önizleme penceresi.
    /// </summary>
    public sealed class NorixMiniPreviewWindow : Window
    {
        public NorixMiniPreviewWindow(NorixAppearanceConfig cfg, NorixThemePalette pal)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 780; Height = 500;
            Background = NorixThemeManager.FreezeBrush(pal.BgVoid);

            var outer = new Grid();
            outer.Children.Add(new NorixBackdropCanvas { OverridePalette = pal, OverrideConfig = cfg });

            var dock = new DockPanel { Margin = new Thickness(18) };

            var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var bClose = NorixUiFactory.CreateButton("Önizlemeyi Kapat", NorixTone.Primary, () => Close(), NorixIcons.Close, 32, 11.5);
            DockPanel.SetDock(bClose, Dock.Right);
            footer.Children.Add(bClose);
            footer.Children.Add(new TextBlock
            {
                Text = $"Minyatür Önizleme  •  {pal.DisplayName}  •  {cfg.BackdropStyle}  •  Köşe: {cfg.CornerRadius}px",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = new FontFamily(cfg.FontFamilyName),
                FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);

            // Minyatür Norix Store Kabuğu
            var shellGrid = new Grid();
            shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) });
            shellGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var side = new Border
            {
                Background = NorixThemeManager.FreezeBrush(pal.BgSidebar),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(0, 0, cfg.BorderThickness, 0),
                Padding = new Thickness(10, 14, 10, 12)
            };
            var sideStack = new StackPanel();
            sideStack.Children.Add(new TextBlock { Text = "NORIX LAUNCHER", Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontWeight = FontWeights.Bold, FontSize = 12, FontFamily = new FontFamily(cfg.FontFamilyName) });
            sideStack.Children.Add(new TextBlock { Text = "v5.7.0 Önizleme", Foreground = NorixThemeManager.FreezeBrush(pal.Accent), FontSize = 9.5, Margin = new Thickness(0, 2, 0, 14) });

            string[] navs = { "Ana Ekran", "Ayarlar", "Norix Store", "Oyunlar", "Uygulamalar", "Kaydedilenler" };
            for (int i = 0; i < navs.Length; i++)
            {
                bool act = i == 0;
                sideStack.Children.Add(new Border
                {
                    Height = 26, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(8, 0, 8, 0),
                    CornerRadius = new CornerRadius(Math.Min(9, cfg.CornerRadius)),
                    Background = NorixThemeManager.FreezeBrush(act ? NorixThemeManager.WithAlpha(pal.Accent, 44) : pal.Surface),
                    BorderBrush = NorixThemeManager.FreezeBrush(act ? pal.Accent : pal.Border),
                    BorderThickness = new Thickness(act ? 1.2 : 0.8),
                    Child = new TextBlock
                    {
                        Text = navs[i], Foreground = NorixThemeManager.FreezeBrush(act ? pal.TextPrimary : pal.TextMuted),
                        FontSize = 10.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
                    }
                });
            }
            side.Child = sideStack;
            Grid.SetColumn(side, 0);
            shellGrid.Children.Add(side);

            var rightGrid = new Grid();
            rightGrid.Children.Add(new NorixBackdropCanvas { OverridePalette = pal, OverrideConfig = cfg });
            var rightStack = new StackPanel { Margin = new Thickness(16) };

            // Mini Hero
            var heroBg = new LinearGradientBrush(pal.SurfaceElevated, pal.BgVoid, 125);
            var hero = new Border
            {
                Height = 148, CornerRadius = new CornerRadius(cfg.CornerRadius),
                Background = heroBg, BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(cfg.BorderThickness), Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            hs.Children.Add(new TextBlock { Text = pal.DisplayName, Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontSize = 16, FontWeight = FontWeights.Bold, FontFamily = new FontFamily(cfg.FontFamilyName) });
            hs.Children.Add(new TextBlock { Text = $"Arka Plan: {cfg.BackdropStyle}  •  Kenarlık: {cfg.BorderTexture}  •  Vurgu: %{(int)(cfg.GlowStrength * 100)}", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 10.5, Margin = new Thickness(0, 5, 0, 12) });
            hs.Children.Add(new Border
            {
                Width = 98, Height = 28, HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(Math.Min(8, cfg.CornerRadius)),
                Background = NorixThemeManager.FreezeBrush(pal.Emerald),
                Child = new TextBlock { Text = "▶  OYNA", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            hero.Child = hs;
            rightStack.Children.Add(hero);

            // 3 Mini Kart
            var cards = new UniformGrid { Columns = 3, Rows = 1 };
            for (int c = 0; c < 3; c++)
            {
                var st = new StackPanel();
                st.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Left, Background = NorixThemeManager.FreezeBrush(c == 1 ? pal.AccentSecondary : pal.Accent), Margin = new Thickness(0, 0, 0, 44) });
                st.Children.Add(new TextBlock { Text = $"Örnek Kart {c + 1}", Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary), FontWeight = FontWeights.Bold, FontSize = 11 });
                st.Children.Add(new TextBlock { Text = "Canlı Önizleme", Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted), FontSize = 9.5, Margin = new Thickness(0, 2, 0, 0) });

                cards.Children.Add(new Border
                {
                    Height = 138, Margin = new Thickness(c == 0 ? 0 : 6, 0, c == 2 ? 0 : 6, 0),
                    Padding = new Thickness(12), CornerRadius = new CornerRadius(cfg.CornerRadius),
                    Background = NorixThemeManager.FreezeBrush(pal.Surface),
                    BorderBrush = NorixThemeManager.FreezeBrush(c == 0 ? pal.Accent : pal.Border),
                    BorderThickness = new Thickness(cfg.BorderThickness),
                    Child = st
                });
            }
            rightStack.Children.Add(cards);
            rightGrid.Children.Add(rightStack);
            Grid.SetColumn(rightGrid, 1);
            shellGrid.Children.Add(rightGrid);

            var previewFrame = new Border
            {
                CornerRadius = new CornerRadius(cfg.CornerRadius + 2),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.3),
                ClipToBounds = true,
                Child = shellGrid
            };
            dock.Children.Add(previewFrame);
            outer.Children.Add(dock);

            Content = new Border { BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent), BorderThickness = new Thickness(1.4), Child = outer };
        }
    }
}
