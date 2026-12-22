using System.Windows;
using System.Windows.Controls;
using Norix.Engine.UI;

namespace Norix.Store.PC.Dialogs
{
    public sealed class SavePresetWindow : Window
    {
        public string PresetName => _txt.Text.Trim();
        private readonly TextBox _txt;

        public SavePresetWindow(string suggestedName)
        {
            var pal = NorixThemeManager.Current;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 430; Height = 190;
            Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);

            var stack = new StackPanel { Margin = new Thickness(20) };
            stack.Children.Add(new TextBlock
            {
                Text = "Özelleştirmeyi Kaydet",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 15, FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            });
            stack.Children.Add(new TextBlock
            {
                Text = "Kaydedilenler → Kaydedilen Temalar bölümünde görünecek ad:",
                Foreground = NorixThemeManager.FreezeBrush(pal.TextMuted),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 11.5, Margin = new Thickness(0, 0, 0, 12)
            });

            var box = NorixUiFactory.CreateTextInput(suggestedName, "Tasarım adı...", out _txt, null, 34);
            box.Margin = new Thickness(0, 0, 0, 16);
            stack.Children.Add(box);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var bCancel = NorixUiFactory.CreateButton("İptal", NorixTone.Default, () => { DialogResult = false; Close(); }, null, 34);
            bCancel.Margin = new Thickness(0, 0, 8, 0);
            var bSave = NorixUiFactory.CreateButton("Kaydet", NorixTone.Emerald, () => { if (!string.IsNullOrWhiteSpace(PresetName)) { DialogResult = true; Close(); } }, NorixIcons.Check, 34);
            row.Children.Add(bCancel);
            row.Children.Add(bSave);
            stack.Children.Add(row);

            Content = new Border { BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent), BorderThickness = new Thickness(1.4), Child = stack };
        }
    }
}
