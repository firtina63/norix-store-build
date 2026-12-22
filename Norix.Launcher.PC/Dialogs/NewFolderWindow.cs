using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Norix.Engine.UI;
using Norix.Store.PC.Models;

namespace Norix.Store.PC.Dialogs
{
    public sealed class NewFolderWindow : Window
    {
        public string FolderName => _txt.Text.Trim();
        public List<string> SelectedItemIds => _selected.ToList();

        private readonly TextBox _txt;
        private readonly HashSet<string> _selected = new();

        public NewFolderWindow(List<StoreItem> items)
        {
            var pal = NorixThemeManager.Current;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 460; Height = 440;
            Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);

            var dock = new DockPanel { Margin = new Thickness(20) };

            var top = new StackPanel();
            top.Children.Add(new TextBlock
            {
                Text = "Yeni Kitaplık Klasörü Oluştur",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 15, FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 10)
            });
            var input = NorixUiFactory.CreateTextInput("", "Klasör adı (örn. Strateji Oyunlarım)", out _txt, NorixIcons.Folder, 34);
            input.Margin = new Thickness(0, 0, 0, 12);
            top.Children.Add(input);
            top.Children.Add(new TextBlock
            {
                Text = "Bu klasöre eklenecek oyun ve uygulamaları seç:",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 11.5, Margin = new Thickness(0, 0, 0, 8)
            });
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var bCancel = NorixUiFactory.CreateButton("İptal", NorixTone.Default, () => { DialogResult = false; Close(); }, null, 34);
            bCancel.Margin = new Thickness(0, 0, 8, 0);
            var bOk = NorixUiFactory.CreateButton("Oluştur", NorixTone.Emerald, () => { if (!string.IsNullOrWhiteSpace(FolderName)) { DialogResult = true; Close(); } }, NorixIcons.Check, 34);
            btns.Children.Add(bCancel);
            btns.Children.Add(bOk);
            DockPanel.SetDock(btns, Dock.Bottom);
            dock.Children.Add(btns);

            var listStack = new StackPanel { Margin = new Thickness(6) };
            foreach (var it in items)
            {
                string id = it.AppId;
                listStack.Children.Add(NorixUiFactory.CreateToggleField($"{it.Name} ({(it.Kind == "oyun" ? "Oyun" : "Uygulama")})", false, ch =>
                {
                    if (ch) _selected.Add(id); else _selected.Remove(id);
                }));
            }

            var scroll = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(pal.Surface),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1),
                Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = listStack }
            };
            dock.Children.Add(scroll);

            Content = new Border { BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent), BorderThickness = new Thickness(1.4), Child = dock };
        }
    }
}
