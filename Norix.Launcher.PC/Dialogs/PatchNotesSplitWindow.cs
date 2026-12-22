using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Norix.Engine.Core;
using Norix.Engine.UI;
using Norix.Store.PC.Models;
using Norix.Store.PC.Services;

namespace Norix.Store.PC.Dialogs
{
    /// <summary>
    /// Norix Store → Norix Store altındaki uzun 'Yama Notları' şeridine tıklandığında
    /// ortada açılan, üstte ortalı 'Yama Notları' başlıklı ve tam ortadan ikiye bölünmüş ekran:
    /// Sol: Oyun & Uygulama Yama Notları | Sağ: Norix Store Yama Notları.
    /// </summary>
    public sealed class PatchNotesSplitWindow : Window
    {
        public PatchNotesSplitWindow(List<StoreItem> items)
        {
            var pal = NorixThemeManager.Current;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 960;
            Height = 600;
            Background = NorixThemeManager.FreezeBrush(pal.BgVoid);

            var rootGrid = new Grid();
            rootGrid.Children.Add(new NorixBackdropCanvas());

            var dock = new DockPanel { Margin = new Thickness(20, 16, 20, 18) };

            // ÜST BAŞLIK (Tam Ortalı 'Yama Notları' + Sağda Kapat)
            var hdrGrid = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 14) };
            hdrGrid.Children.Add(new TextBlock
            {
                Text = "Yama Notları",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(19),
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            var bClose = NorixUiFactory.CreateButton("Kapat", NorixTone.Danger, () => Close(), NorixIcons.Close, 30, 11.2);
            bClose.HorizontalAlignment = HorizontalAlignment.Right;
            bClose.VerticalAlignment = VerticalAlignment.Center;
            hdrGrid.Children.Add(bClose);
            DockPanel.SetDock(hdrGrid, Dock.Top);
            dock.Children.Add(hdrGrid);

            // ORTADAN İKİYE BÖLÜNMÜŞ ALAN
            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // SOL: OYUN & UYGULAMA YAMA NOTLARI
            var leftStack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            leftStack.Children.Add(new TextBlock
            {
                Text = "OYUN & UYGULAMA YAMA NOTLARI",
                Foreground = NorixThemeManager.FreezeBrush(pal.Accent),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(13.5),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            foreach (var it in items)
            {
                var cardStack = new StackPanel();
                cardStack.Children.Add(new TextBlock
                {
                    Text = $"{it.Name}  (v{it.Version})",
                    Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                    FontWeight = FontWeights.Bold,
                    FontSize = NorixThemeManager.ScaleFont(12.6),
                    Margin = new Thickness(0, 0, 0, 6)
                });
                foreach (var u in it.Updates)
                {
                    cardStack.Children.Add(new TextBlock
                    {
                        Text = $"● {u.Version}  •  {u.Date}",
                        Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                        FontWeight = FontWeights.Bold,
                        FontSize = 11.2
                    });
                    cardStack.Children.Add(new TextBlock
                    {
                        Text = u.Notes,
                        Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                        FontSize = 11.4,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(10, 2, 0, 8)
                    });
                }
                var c = NorixUiFactory.CreateGlassCard(cardStack, padding: new Thickness(12, 10, 12, 8));
                c.Margin = new Thickness(0, 0, 0, 10);
                leftStack.Children.Add(c);
            }

            var leftScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = leftStack };
            var leftHost = NorixUiFactory.CreateGlassCard(leftScroll, padding: new Thickness(14));
            Grid.SetColumn(leftHost, 0);
            split.Children.Add(leftHost);

            // ORTA AYIRICI ÇİZGİ
            var midLine = new Border
            {
                Width = 1.4,
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 145))
            };
            Grid.SetColumn(midLine, 1);
            split.Children.Add(midLine);

            // SAĞ: NORIX LAUNCHER YAMA NOTLARI
            var rightStack = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            rightStack.Children.Add(new TextBlock
            {
                Text = $"NORIX LAUNCHER YAMA NOTLARI ({NorixVersion.Tag})",
                Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = NorixThemeManager.ScaleFont(13.5),
                FontWeight = FontWeights.ExtraBold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            foreach (var u in StoreRepository.CoreUpdates)
            {
                var uStack = new StackPanel();
                uStack.Children.Add(new TextBlock
                {
                    Text = $"● {u.Version}  [{u.Badge}]  —  {u.Date}",
                    Foreground = NorixThemeManager.FreezeBrush(pal.Gold),
                    FontWeight = FontWeights.Bold,
                    FontSize = 11.8,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                foreach (var ch in u.Changes)
                {
                    uStack.Children.Add(new TextBlock
                    {
                        Text = "• " + ch,
                        Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                        FontSize = 11.3,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(6, 2, 0, 4)
                    });
                }
                var c = NorixUiFactory.CreateGlassCard(uStack, padding: new Thickness(12, 10, 12, 8));
                c.Margin = new Thickness(0, 0, 0, 10);
                rightStack.Children.Add(c);
            }

            var rightScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = rightStack };
            var rightHost = NorixUiFactory.CreateGlassCard(rightScroll, padding: new Thickness(14));
            Grid.SetColumn(rightHost, 2);
            split.Children.Add(rightHost);

            dock.Children.Add(split);
            rootGrid.Children.Add(dock);

            Content = new Border
            {
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.6),
                Child = rootGrid
            };
        }
    }
}
