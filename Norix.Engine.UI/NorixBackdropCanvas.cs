using System;
using System.Windows;
using System.Windows.Media;

namespace Norix.Engine.UI
{
    /// <summary>
    /// DirectX GPU hızlandırmalı Norix atmosfer arka plan çizicisi.
    /// Sıfır CPU boşta yükü, sıfır beyaz flaş, tüm 7 arka plan modunu yerel GPU'da çizer.
    /// </summary>
    public sealed class NorixBackdropCanvas : FrameworkElement
    {
        public NorixThemePalette OverridePalette { get; set; }
        public NorixAppearanceConfig OverrideConfig { get; set; }

        public NorixBackdropCanvas()
        {
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 1 || h <= 1) return;

            var pal = OverridePalette ?? NorixThemeManager.Current;
            var cfg = OverrideConfig ?? NorixThemeManager.Config;
            double glow = Math.Clamp(cfg.GlowStrength, 0.1, 1.35);

            // 1. Temel yönlü derin gradient
            var c1 = pal.BgVoid;
            var c2 = Color.FromRgb(
                (byte)Math.Min(255, pal.BgVoid.R + 7),
                (byte)Math.Min(255, pal.BgVoid.G + 11),
                (byte)Math.Min(255, pal.BgVoid.B + 19));

            double rad = cfg.LightAngle * Math.PI / 180.0;
            var baseBrush = new LinearGradientBrush(c1, c2,
                new Point(0.5 - 0.5 * Math.Cos(rad), 0.5 - 0.5 * Math.Sin(rad)),
                new Point(0.5 + 0.5 * Math.Cos(rad), 0.5 + 0.5 * Math.Sin(rad)));
            dc.DrawRectangle(baseBrush, null, new Rect(0, 0, w, h));

            if (cfg.BackdropStyle == "Işık Sızıntısı")
            {
                // Önceki hata ekranının rafine efekt hali: çivit ızgara + mor ufuk + buzlu ışık hüzmeleri
                var gridPen = new Pen(NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 26)), 1.0);
                for (double x = 0; x < w; x += 44) dc.DrawLine(gridPen, new Point(x, 0), new Point(x, h));
                for (double y = 0; y < h; y += 44) dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));

                DrawRadialAura(dc, w * 0.50, h * 1.04, Math.Max(w, h) * 0.56, NorixThemeManager.WithAlpha(pal.AccentSecondary, (byte)Math.Min(110, 62 * glow)));
                DrawRadialAura(dc, w * 0.82, h * 0.14, Math.Max(w, h) * 0.36, Color.FromArgb((byte)Math.Min(80, 38 * glow), 224, 242, 255));
                DrawRadialAura(dc, w * 0.16, h * 0.22, Math.Max(w, h) * 0.30, NorixThemeManager.WithAlpha(pal.Accent, (byte)Math.Min(90, 36 * glow)));

                var beamPen = new Pen(NorixThemeManager.FreezeBrush(Color.FromArgb(20, 232, 244, 255)), 16.0);
                dc.DrawLine(beamPen, new Point(w * 0.10, 0), new Point(w * 0.40, h));
                dc.DrawLine(beamPen, new Point(w * 0.58, 0), new Point(w * 0.88, h));

                DrawParticles(dc, w, h, pal, cfg, glow, true);
            }
            else if (cfg.BackdropStyle != "Düz Koyu")
            {
                DrawRadialAura(dc, w * 0.80, h * 0.14, Math.Max(w, h) * 0.48, NorixThemeManager.WithAlpha(pal.Accent, (byte)Math.Min(95, 34 * glow)));
                DrawRadialAura(dc, w * 0.16, h * 0.86, Math.Max(w, h) * 0.42, NorixThemeManager.WithAlpha(pal.AccentSecondary, (byte)Math.Min(85, 26 * glow)));

                if (cfg.BackdropStyle == "İnce Izgara" || cfg.BackdropStyle == "Derin Uzay")
                {
                    byte ga = cfg.BackdropStyle == "İnce Izgara" ? (byte)22 : (byte)10;
                    var pen = new Pen(NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, ga)), 1.0);
                    for (double x = 0; x < w; x += 56) dc.DrawLine(pen, new Point(x, 0), new Point(x, h));
                    for (double y = 0; y < h; y += 56) dc.DrawLine(pen, new Point(0, y), new Point(w, y));
                }
                else if (cfg.BackdropStyle == "Dalga Işığı")
                {
                    var pen = new Pen(NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 28)), 1.5);
                    for (int row = 0; row < 4; row++)
                    {
                        var geom = new StreamGeometry();
                        using (var ctx = geom.Open())
                        {
                            double baseY = h * (0.20 + row * 0.20);
                            ctx.BeginFigure(new Point(0, baseY), false, false);
                            for (int i = 1; i <= 24; i++)
                            {
                                double t = i / 24.0;
                                ctx.LineTo(new Point(t * w, baseY + Math.Sin(t * 6.0 + row * 1.3) * 24.0), true, false);
                            }
                        }
                        geom.Freeze();
                        dc.DrawGeometry(null, pen, geom);
                    }
                }
                else if (cfg.BackdropStyle == "Kristal Doku")
                {
                    var pen = new Pen(NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.Accent, 20)), 1.0);
                    for (double x = -h; x < w + h; x += 84)
                    {
                        dc.DrawLine(pen, new Point(x, 0), new Point(x + h, h));
                        dc.DrawLine(pen, new Point(x + h, 0), new Point(x, h));
                    }
                }

                DrawParticles(dc, w, h, pal, cfg, glow, false);
            }

            if (cfg.BackdropDim > 0)
            {
                byte dimA = (byte)Math.Clamp(cfg.BackdropDim * 3, 0, 150);
                dc.DrawRectangle(NorixThemeManager.FreezeBrush(Color.FromArgb(dimA, 0, 0, 0)), null, new Rect(0, 0, w, h));
            }
        }

        private static void DrawParticles(DrawingContext dc, double w, double h, NorixThemePalette pal, NorixAppearanceConfig cfg, double glow, bool iceWhite)
        {
            var rnd = new Random(5400);
            int count = Math.Clamp(cfg.ParticleDensity, 0, 60);
            double pAlpha = cfg.BackdropStyle == "Yumuşak Parıltı" ? 90 : 58;
            for (int i = 0; i < count; i++)
            {
                double sx = rnd.NextDouble() * w;
                double sy = rnd.NextDouble() * h;
                double r = 1.0 + rnd.NextDouble() * 2.1;
                var col = iceWhite && i % 3 == 0 ? Color.FromRgb(228, 244, 255) : (i % 3 == 0 ? pal.Gold : (i % 2 == 0 ? pal.Accent : pal.AccentSecondary));
                var br = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(col, (byte)Math.Clamp(pAlpha * Math.Min(1.2, glow), 10, 180)));
                dc.DrawEllipse(br, null, new Point(sx, sy), r, r);
            }
        }

        private static void DrawRadialAura(DrawingContext dc, double cx, double cy, double radius, Color centerColor)
        {
            if (radius <= 2 || centerColor.A == 0) return;
            var rb = new RadialGradientBrush(centerColor, Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B))
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = new Point(cx, cy),
                GradientOrigin = new Point(cx, cy),
                RadiusX = radius,
                RadiusY = radius
            };
            rb.Freeze();
            dc.DrawEllipse(rb, null, new Point(cx, cy), radius, radius);
        }
    }
}
