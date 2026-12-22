using System.Windows;
using System.Windows.Media;
using WpfPath = System.Windows.Shapes.Path;

namespace Norix.Engine.UI
{
    public static class NorixIcons
    {
        public const string Home = "M3,10.5 L12,3 L21,10.5 V20 A1,1 0 0 1 20,21 H15 V14 H9 V21 H4 A1,1 0 0 1 3,20 Z";
        public const string Settings = "M12,15 A3,3 0 1 0 12,9 A3,3 0 1 0 12,15 Z M19.4,15 A1.65,1.65 0 0 0 19.73,16.82 L19.79,16.88 A2,2 0 1 1 16.96,19.71 L16.9,19.65 A1.65,1.65 0 0 0 15.08,19.32 A1.65,1.65 0 0 0 14.08,20.83 V21 A2,2 0 1 1 10.08,21 V20.91 A1.65,1.65 0 0 0 9,19.4 A1.65,1.65 0 0 0 7.18,19.73 L7.12,19.79 A2,2 0 1 1 4.29,16.96 L4.35,16.9 A1.65,1.65 0 0 0 4.68,15.08 A1.65,1.65 0 0 0 3.17,14.08 H3 A2,2 0 1 1 3,10.08 H3.09 A1.65,1.65 0 0 0 4.6,9 A1.65,1.65 0 0 0 4.27,7.18 L4.21,7.12 A2,2 0 1 1 7.04,4.29 L7.1,4.35 A1.65,1.65 0 0 0 8.92,4.68 H9 A1.65,1.65 0 0 0 10,3.17 V3 A2,2 0 1 1 14,3 V3.09 A1.65,1.65 0 0 0 15,4.6 A1.65,1.65 0 0 0 16.82,4.27 L16.88,4.21 A2,2 0 1 1 19.71,7.04 L19.65,7.1 A1.65,1.65 0 0 0 19.32,8.92 V9 A1.65,1.65 0 0 0 20.83,10 H21 A2,2 0 1 1 21,14 H20.91 A1.65,1.65 0 0 0 19.4,15 Z";
        public const string StoreBag = "M6,7 L4,20 H20 L18,7 Z M9,7 V5 A3,3 0 0 1 15,5 V7";
        public const string Gamepad = "M6,9 H18 A4,4 0 0 1 22,13 L21,17.5 A2.5,2.5 0 0 1 18.5,20 L16,17.5 H8 L5.5,20 A2.5,2.5 0 0 1 3,17.5 L2,13 A4,4 0 0 1 6,9 Z M6,13 H10 M8,11 V15 M16.5,12.5 H16.6 M18.5,14.5 H18.6";
        public const string AppsGrid = "M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z";
        public const string Folder = "M3,6 A2,2 0 0 1 5,4 H9 L11,6.5 H19 A2,2 0 0 1 21,8.5 V18 A2,2 0 0 1 19,20 H5 A2,2 0 0 1 3,18 Z";
        public const string Bookmark = "M6,3 H18 V21 L12,16.5 L6,21 Z";
        public const string Usb = "M7,8 H17 V19 A2,2 0 0 1 15,21 H9 A2,2 0 0 1 7,19 Z M9,8 V3 H15 V8 M10.5,12 V15 M13.5,12 V15";
        public const string Wifi = "M5,12.55 A11,11 0 0 1 19,12.55 M8.5,16.05 A6,6 0 0 1 15.5,16.05 M12,19.5 H12.01";
        public const string Search = "M11,19 A8,8 0 1 0 11,3 A8,8 0 1 0 11,19 Z M21,21 L16.65,16.65";
        public const string Play = "M6,4 L20,12 L6,20 Z";
        public const string Download = "M12,3 V15 M7,10 L12,15 L17,10 M4,20 H20";
        public const string Refresh = "M21,12 A9,9 0 1 1 18.36,5.64 L21,8 M21,3 V8 H16";
        public const string Sparkles = "M12,2 L14.4,8.6 L21,11 L14.4,13.4 L12,20 L9.6,13.4 L3,11 L9.6,8.6 Z";
        public const string Undo = "M9,14 L4,9 L9,4 M4,9 H15 A5,5 0 0 1 15,19 H11";
        public const string Eye = "M2,12 S5.5,5 12,5 S22,12 22,12 S18.5,19 12,19 S2,12 2,12 Z M12,15 A3,3 0 1 0 12,9 A3,3 0 1 0 12,15 Z";
        public const string Copy = "M9,9 H20 V20 H9 Z M5,15 H4 A1,1 0 0 1 3,14 V4 A1,1 0 0 1 4,3 H14 A1,1 0 0 1 15,4 V5";
        public const string Trash = "M3,6 H21 M8,6 V4 H16 V6 M6,6 L7,20 H17 L18,6";
        public const string Plus = "M12,5 V19 M5,12 H19";
        public const string Check = "M4,12 L9.5,17.5 L20,6.5";
        public const string Close = "M6,6 L18,18 M18,6 L6,18";
        public const string Minimize = "M5,12 H19";
        public const string Maximize = "M5,5 H19 V19 H5 Z";
        public const string Sliders = "M4,6 H20 M4,12 H20 M4,18 H20 M8,4 V8 M16,10 V14 M10,16 V20";
        public const string Terminal = "M4,17 L10,11 L4,5 M12,19 H20";
        public const string Send = "M22,2 L11,13 M22,2 L15,22 L11,13 L2,9 Z";
        public const string Shortcut = "M10,14 L21,3 M15,3 H21 V9 M18,14 V19 A2,2 0 0 1 16,21 H5 A2,2 0 0 1 3,19 V8 A2,2 0 0 1 5,6 H10";
        public const string Cpu = "M7,7 H17 V17 H7 Z M9,3 V7 M15,3 V7 M9,17 V21 M15,17 V21 M3,9 H7 M3,15 H7 M17,9 H21 M17,15 H21";
        public const string FontType = "M4,7 V4 H20 V7 M9,20 H15 M12,4 V20";
        public const string Chat = "M21,15 A2,2 0 0 1 19,17 H7 L3,21 V5 A2,2 0 0 1 5,3 H19 A2,2 0 0 1 21,5 Z";

        public static WpfPath Create(string pathData, Brush stroke, double size = 16, double strokeThickness = 1.8, bool filled = false)
        {
            return new WpfPath
            {
                Data = Geometry.Parse(pathData),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Stroke = filled ? null : stroke,
                Fill = filled ? stroke : null,
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                SnapsToDevicePixels = true
            };
        }
    }
}
