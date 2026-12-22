using System;
using System.Collections.Concurrent;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Norix.Engine.UI
{
    public enum NorixTone { Default, Primary, Emerald, Gold, Danger, Ghost }

    /// <summary>
    /// Sıfır taşma, sıfır üst üste binme garantili, DirectX GPU gölgeli ve SVG ikonlu WPF bileşen fabrikası.
    /// </summary>
    public static class NorixUiFactory
    {
        private static readonly ConcurrentDictionary<string, BitmapImage> ImageCache = new(StringComparer.OrdinalIgnoreCase);

        public static BitmapImage LoadImageCached(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath)) return null;
            return ImageCache.GetOrAdd(fullPath, p =>
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(p, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { return null; }
            });
        }

        public static Border CreateGlassCard(UIElement child = null, double? customRadius = null, Color? borderOverride = null, Thickness? padding = null)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            double rad = customRadius ?? (cfg.CornerRadius + 2);
            var card = new Border
            {
                BorderThickness = new Thickness(cfg.BorderThickness),
                CornerRadius = new CornerRadius(rad),
                Padding = padding ?? new Thickness(16),
                SnapsToDevicePixels = true
            };
            card.SetResourceReference(Border.BackgroundProperty, "NxSurfaceBrush");
            if (borderOverride.HasValue)
                card.BorderBrush = NorixThemeManager.FreezeBrush(borderOverride.Value);
            else
                card.SetResourceReference(Border.BorderBrushProperty, "NxFrameBorderBrush");

            if (cfg.FrostHighlightEffect && child != null)
            {
                var grid = new Grid();
                var sheen = new Border
                {
                    Height = 28,
                    VerticalAlignment = VerticalAlignment.Top,
                    CornerRadius = new CornerRadius(Math.Max(2, rad - 1), Math.Max(2, rad - 1), 0, 0),
                    IsHitTestVisible = false,
                    Background = new LinearGradientBrush(Color.FromArgb(46, 234, 245, 255), Color.FromArgb(0, 234, 245, 255), 90)
                };
                grid.Children.Add(sheen);
                grid.Children.Add(child);
                card.Child = grid;
            }
            else
            {
                card.Child = child;
            }

            return card;
        }

        public static Border CreateButton(string text, NorixTone tone, Action onClick, string iconPath = null, double height = 36, double fontSize = 12.2, bool filledIcon = false)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;
            double rad = Math.Min(10, cfg.CornerRadius);

            Color c1, c2, borderC, txtC, hoverC1;
            switch (tone)
            {
                case NorixTone.Emerald:
                    c1 = Color.FromRgb(22, 186, 134); c2 = Color.FromRgb(13, 128, 96); hoverC1 = Color.FromRgb(32, 214, 156);
                    borderC = Color.FromRgb(94, 238, 190); txtC = Colors.White; break;
                case NorixTone.Primary:
                    c1 = NorixThemeManager.WithAlpha(pal.Accent, 86); c2 = Color.FromRgb(14, 54, 82); hoverC1 = NorixThemeManager.WithAlpha(pal.Accent, 132);
                    borderC = pal.Accent; txtC = Colors.White; break;
                case NorixTone.Gold:
                    c1 = NorixThemeManager.WithAlpha(pal.Gold, 80); c2 = Color.FromRgb(64, 42, 16); hoverC1 = NorixThemeManager.WithAlpha(pal.Gold, 126);
                    borderC = pal.Gold; txtC = Color.FromRgb(254, 242, 204); break;
                case NorixTone.Danger:
                    c1 = NorixThemeManager.WithAlpha(pal.Danger, 72); c2 = Color.FromRgb(48, 16, 22); hoverC1 = NorixThemeManager.WithAlpha(pal.Danger, 118);
                    borderC = NorixThemeManager.WithAlpha(pal.Danger, 200); txtC = Color.FromRgb(254, 206, 210); break;
                case NorixTone.Ghost:
                    c1 = Color.FromArgb(24, 255, 255, 255); c2 = Color.FromArgb(12, 255, 255, 255); hoverC1 = Color.FromArgb(46, 255, 255, 255);
                    borderC = NorixThemeManager.WithAlpha(pal.Border, 175); txtC = pal.TextPrimary; break;
                default:
                    c1 = pal.SurfaceElevated; c2 = pal.BgSidebar; hoverC1 = Color.FromRgb((byte)Math.Min(255, pal.SurfaceElevated.R + 12), (byte)Math.Min(255, pal.SurfaceElevated.G + 14), (byte)Math.Min(255, pal.SurfaceElevated.B + 18));
                    borderC = pal.Border; txtC = pal.TextPrimary; break;
            }

            var normalBg = new LinearGradientBrush(c1, c2, 90); normalBg.Freeze();
            var hoverBg = new LinearGradientBrush(hoverC1, c2, 90); hoverBg.Freeze();

            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (!string.IsNullOrEmpty(iconPath))
            {
                var ic = NorixIcons.Create(iconPath, NorixThemeManager.FreezeBrush(txtC), 13.5, 1.8, filledIcon);
                ic.Margin = new Thickness(0, 0, string.IsNullOrEmpty(text) ? 0 : 7, 0);
                sp.Children.Add(ic);
            }
            if (!string.IsNullOrEmpty(text))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = text,
                    Foreground = NorixThemeManager.FreezeBrush(txtC),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(fontSize),
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            var btn = new Border
            {
                Height = height,
                Padding = new Thickness(string.IsNullOrEmpty(text) ? 6 : 14, 0, string.IsNullOrEmpty(text) ? 6 : 14, 0),
                CornerRadius = new CornerRadius(rad),
                Background = normalBg,
                BorderBrush = NorixThemeManager.FreezeBrush(borderC),
                BorderThickness = new Thickness(1.1),
                Cursor = Cursors.Hand,
                Child = sp,
                SnapsToDevicePixels = true
            };

            if (tone == NorixTone.Emerald && cfg.GlowStrength > 0.3f)
            {
                btn.Effect = new DropShadowEffect
                {
                    Color = pal.Emerald,
                    BlurRadius = 18 * Math.Min(1.1, cfg.GlowStrength),
                    ShadowDepth = 0,
                    Opacity = 0.42
                };
            }

            btn.MouseEnter += (_, _) =>
            {
                btn.Background = hoverBg;
                if (tone == NorixTone.Default) btn.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            };
            btn.MouseLeave += (_, _) =>
            {
                btn.Background = normalBg;
                if (tone == NorixTone.Default) btn.BorderBrush = NorixThemeManager.FreezeBrush(borderC);
            };
            btn.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                NorixAudioSynth.Play("click");
                onClick?.Invoke();
            };

            return btn;
        }

        public static Border CreatePill(string text, Color accent)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(0, 0, 7, 0),
                Background = NorixThemeManager.FreezeBrush(Color.FromArgb(205, 10, 16, 28)),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(accent, 160)),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = text,
                    Foreground = NorixThemeManager.FreezeBrush(accent),
                    FontFamily = NorixThemeManager.GetFontFamily(),
                    FontSize = NorixThemeManager.ScaleFont(10.2),
                    FontWeight = FontWeights.Bold
                }
            };
        }

        public static Border CreateTextInput(string value, string placeholder, out TextBox textBox, string leadingIcon = null, double height = 34)
        {
            var pal = NorixThemeManager.Current;
            var cfg = NorixThemeManager.Config;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (!string.IsNullOrEmpty(leadingIcon))
            {
                var ic = NorixIcons.Create(leadingIcon, NorixThemeManager.FreezeBrush(pal.TextMuted), 14, 1.7);
                ic.Margin = new Thickness(10, 0, 6, 0);
                Grid.SetColumn(ic, 0);
                grid.Children.Add(ic);
            }

            var ph = new TextBlock
            {
                Text = placeholder ?? string.Empty,
                Foreground = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.TextMuted, 145)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(string.IsNullOrEmpty(leadingIcon) ? 10 : 2, 0, 10, 0),
                IsHitTestVisible = false,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Visibility = string.IsNullOrEmpty(value) ? Visibility.Visible : Visibility.Collapsed
            };
            Grid.SetColumn(ph, 1);

            var tb = new TextBox
            {
                Text = value ?? string.Empty,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                CaretBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                SelectionBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 110)),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12),
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(string.IsNullOrEmpty(leadingIcon) ? 10 : 2, 0, 10, 0)
            };
            tb.TextChanged += (_, _) => ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumn(tb, 1);

            grid.Children.Add(ph);
            grid.Children.Add(tb);

            var wrap = new Border
            {
                Height = height,
                CornerRadius = new CornerRadius(Math.Min(10, cfg.CornerRadius)),
                Background = NorixThemeManager.FreezeBrush(pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor()),
                BorderThickness = new Thickness(1.1),
                Child = grid
            };

            tb.GotFocus += (_, _) => wrap.BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            tb.LostFocus += (_, _) => wrap.BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());

            textBox = tb;
            return wrap;
        }

        public static StackPanel CreateDropdownField(string label, string[] options, string current, Action<string> onChange)
        {
            var pal = NorixThemeManager.Current;
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            sp.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.2),
                Margin = new Thickness(0, 0, 0, 5)
            });

            var cb = new ComboBox
            {
                Height = 33,
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(12)
            };
            foreach (var o in options) cb.Items.Add(o);
            cb.SelectedItem = current;
            if (cb.SelectedIndex < 0 && cb.Items.Count > 0) cb.SelectedIndex = 0;
            cb.SelectionChanged += (_, _) =>
            {
                if (cb.SelectedItem is string s)
                {
                    NorixAudioSynth.Play("click");
                    onChange(s);
                }
            };
            sp.Children.Add(cb);
            return sp;
        }

        public static StackPanel CreateSliderField(string label, double min, double max, double val, string unit, Action<double> onChange, double step = 1)
        {
            var pal = NorixThemeManager.Current;
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var lblVal = new TextBlock
            {
                Text = $"{Math.Round(val)}{unit}",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = new FontFamily("Consolas"),
                FontSize = NorixThemeManager.ScaleFont(11.2),
                FontWeight = FontWeights.Bold
            };
            DockPanel.SetDock(lblVal, Dock.Right);
            hdr.Children.Add(lblVal);
            hdr.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.2),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            sp.Children.Add(hdr);

            var sl = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Clamp(val, min, max),
                IsSnapToTickEnabled = true,
                TickFrequency = step,
                Height = 22
            };
            sl.ValueChanged += (_, e) =>
            {
                lblVal.Text = $"{Math.Round(e.NewValue)}{unit}";
                onChange(e.NewValue);
            };
            sp.Children.Add(sl);
            return sp;
        }

        public static Border CreateToggleField(string label, bool initial, Action<bool> onChange)
        {
            var pal = NorixThemeManager.Current;
            bool state = initial;

            var dot = new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 3, 0),
                Background = NorixThemeManager.FreezeBrush(state ? pal.Accent : pal.TextMuted)
            };

            var pill = new Border
            {
                Width = 38, Height = 20, CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(state ? NorixThemeManager.WithAlpha(pal.Accent, 72) : pal.BgVoid),
                BorderBrush = NorixThemeManager.FreezeBrush(state ? pal.Accent : pal.Border),
                BorderThickness = new Thickness(1.1),
                Child = dot,
                Margin = new Thickness(0, 0, 10, 0)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(pill);
            row.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(11.8),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var host = new Border
            {
                Background = Brushes.Transparent,
                Padding = new Thickness(0, 4, 0, 4),
                Margin = new Thickness(0, 0, 0, 6),
                Cursor = Cursors.Hand,
                Child = row
            };

            host.MouseLeftButtonUp += (_, _) =>
            {
                state = !state;
                NorixAudioSynth.Play("click");
                dot.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                dot.Background = NorixThemeManager.FreezeBrush(state ? NorixThemeManager.Current.Accent : NorixThemeManager.Current.TextMuted);
                pill.Background = NorixThemeManager.FreezeBrush(state ? NorixThemeManager.WithAlpha(NorixThemeManager.Current.Accent, 72) : NorixThemeManager.Current.BgVoid);
                pill.BorderBrush = NorixThemeManager.FreezeBrush(state ? NorixThemeManager.Current.Accent : NorixThemeManager.Current.Border);
                onChange(state);
            };
            return host;
        }
    }
}
