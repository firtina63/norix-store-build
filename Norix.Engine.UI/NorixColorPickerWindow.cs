using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Norix.Engine.Core;

namespace Norix.Engine.UI
{
    /// <summary>
    /// %100 karanlık, yerel WPF HSV renk seçici penceresi (beyaz Windows ColorDialog kullanmaz!).
    /// </summary>
    public sealed class NorixColorPickerWindow : Window
    {
        public string SelectedHex { get; private set; }
        private readonly bool _isBackground;
        private readonly Border _preview;
        private readonly TextBox _hexBox;
        private double _h, _s, _l;
        private bool _syncing;

        public NorixColorPickerWindow(string title, string initialHex, bool isBackground)
        {
            _isBackground = isBackground;
            SelectedHex = initialHex;
            var pal = NorixThemeManager.Current;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 380;
            Height = 350;
            Background = NorixThemeManager.FreezeBrush(pal.BgSidebar);

            var initCol = NorixThemeManager.ParseHexSafe(initialHex, isBackground ? pal.BgVoid : pal.Accent, isBackground);
            (_h, _s, _l) = NorixSmartAiEngine.RgbToHsl(initCol.R, initCol.G, initCol.B);

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = NorixThemeManager.FreezeBrush(pal.TextPrimary),
                FontFamily = NorixThemeManager.GetFontFamily(),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 12)
            });

            _preview = new Border
            {
                Height = 46,
                CornerRadius = new CornerRadius(10),
                Background = NorixThemeManager.FreezeBrush(initCol),
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Border),
                BorderThickness = new Thickness(1.2),
                Margin = new Thickness(0, 0, 0, 12)
            };
            root.Children.Add(_preview);

            var hexWrap = NorixUiFactory.CreateTextInput(NorixThemeManager.ToHex(initCol), "#RRGGBB", out _hexBox, null, 32);
            hexWrap.Margin = new Thickness(0, 0, 0, 12);
            _hexBox.TextChanged += (_, _) =>
            {
                if (_syncing) return;
                if (_hexBox.Text.Trim().Length == 7)
                {
                    var c = NorixThemeManager.ParseHexSafe(_hexBox.Text, initCol, _isBackground);
                    _preview.Background = NorixThemeManager.FreezeBrush(c);
                    SelectedHex = NorixThemeManager.ToHex(c);
                }
            };
            root.Children.Add(hexWrap);

            void UpdateFromHsl()
            {
                var (r, g, b) = NorixSmartAiEngine.HslToRgb(_h, _s, _l);
                (r, g, b) = NorixSmartAiEngine.ClampForEyeComfort(r, g, b, _isBackground);
                var col = Color.FromRgb(r, g, b);
                SelectedHex = NorixThemeManager.ToHex(col);
                _preview.Background = NorixThemeManager.FreezeBrush(col);
                _syncing = true;
                if (_hexBox.Text != SelectedHex) _hexBox.Text = SelectedHex;
                _syncing = false;
            }

            root.Children.Add(NorixUiFactory.CreateSliderField("Renk Tonu (Hue)", 0, 359, _h, "°", v => { _h = v; UpdateFromHsl(); }));
            root.Children.Add(NorixUiFactory.CreateSliderField("Doygunluk", 0, 100, _s * 100, "%", v => { _s = v / 100.0; UpdateFromHsl(); }));
            root.Children.Add(NorixUiFactory.CreateSliderField("Parlaklık", isBackground ? 3 : 28, isBackground ? 16 : 74, _l * 100, "%", v => { _l = v / 100.0; UpdateFromHsl(); }));

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            var bCancel = NorixUiFactory.CreateButton("İptal", NorixTone.Default, () => { DialogResult = false; Close(); }, null, 34);
            bCancel.Margin = new Thickness(0, 0, 8, 0);
            var bOk = NorixUiFactory.CreateButton("Rengi Uygula", NorixTone.Emerald, () => { DialogResult = true; Close(); }, NorixIcons.Check, 34);
            btns.Children.Add(bCancel);
            btns.Children.Add(bOk);
            root.Children.Add(btns);

            Content = new Border
            {
                BorderBrush = NorixThemeManager.FreezeBrush(pal.Accent),
                BorderThickness = new Thickness(1.4),
                Child = root
            };
        }
    }
}
