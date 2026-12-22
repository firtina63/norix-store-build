using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Norix.Engine.Core;

namespace Norix.Engine.UI
{
    public sealed class NorixThemePalette
    {
        public string Id { get; set; } = "norix-classic-v50";
        public string DisplayName { get; set; } = "Klasik Tema (v5.0 Görünümü)";
        public string Category { get; set; } = "Klasik";
        public Color BgVoid { get; set; } = Color.FromRgb(6, 10, 20);
        public Color BgSidebar { get; set; } = Color.FromRgb(10, 16, 30);
        public Color Surface { get; set; } = Color.FromRgb(16, 24, 43);
        public Color SurfaceElevated { get; set; } = Color.FromRgb(24, 36, 62);
        public Color Accent { get; set; } = Color.FromRgb(0, 224, 248);
        public Color AccentSecondary { get; set; } = Color.FromRgb(132, 84, 240);
        public Color Gold { get; set; } = Color.FromRgb(245, 185, 66);
        public Color Emerald { get; set; } = Color.FromRgb(16, 185, 129);
        public Color Danger { get; set; } = Color.FromRgb(239, 68, 68);
        public Color TextPrimary { get; set; } = Color.FromRgb(244, 247, 252);
        public Color TextMuted { get; set; } = Color.FromRgb(148, 163, 184);
        public Color Border { get; set; } = Color.FromRgb(46, 68, 102);

        public NorixThemePalette Clone() => (NorixThemePalette)MemberwiseClone();
    }

    public sealed class NorixAppearanceConfig
    {
        public string ThemeId { get; set; } = "norix-classic-v50";
        public string CustomName { get; set; } = "Klasik Tema (v5.0 Görünümü)";
        public bool UseCustomColors { get; set; }
        public string HexBgVoid { get; set; } = "#060A14";
        public string HexBgSidebar { get; set; } = "#0A101E";
        public string HexSurface { get; set; } = "#10182B";
        public string HexAccent { get; set; } = "#00E0F8";
        public string HexAccentSecondary { get; set; } = "#8454F0";
        public string HexBorder { get; set; } = "#2E4466";

        public string BackdropStyle { get; set; } = "Derin Uzay";
        public string BorderTexture { get; set; } = "Mat Titanyum";
        public float GlowStrength { get; set; } = 0.88f;
        public int CornerRadius { get; set; } = 11;
        public int PanelOpacity { get; set; } = 94;
        public int ParticleDensity { get; set; } = 30;
        public int LightAngle { get; set; } = 135;
        public int BackdropDim { get; set; } = 12;
        public int BorderThickness { get; set; } = 1;
        public int SidebarDepth { get; set; } = 78;
        public bool FrostHighlightEffect { get; set; }
        public string WindowBackdrop { get; set; } = "Klasik Koyu"; // Klasik Koyu | Mica | Acrylic
        public string FontFamilyName { get; set; } = "Segoe UI";
        public string FontWeightName { get; set; } = "Normal";
        public string FontStyleName { get; set; } = "Normal";
        public string FontStretchName { get; set; } = "Normal";
        public bool FontShadowEnabled { get; set; }
        public string CardDensity { get; set; } = "Dengeli";
        public float UiScale { get; set; } = 1.0f;
        public bool SoundEnabled { get; set; } = true;
        public string SoundProfile { get; set; } = "Kristal";

        public NorixAppearanceConfig Clone() => (NorixAppearanceConfig)MemberwiseClone();

        public NorixAiCurrentState ToAiState()
        {
            var pal = NorixThemeManager.Current;
            var (h1, s1, l1) = NorixSmartAiEngine.RgbToHsl(pal.Accent.R, pal.Accent.G, pal.Accent.B);
            var (h2, _, _) = NorixSmartAiEngine.RgbToHsl(pal.AccentSecondary.R, pal.AccentSecondary.G, pal.AccentSecondary.B);
            var (_, _, bl) = NorixSmartAiEngine.RgbToHsl(pal.BgVoid.R, pal.BgVoid.G, pal.BgVoid.B);
            return new NorixAiCurrentState
            {
                PrimaryHue = h1, SecondaryHue = h2, Saturation = Math.Max(0.2, s1),
                AccentLightness = Math.Clamp(l1, 0.42, 0.62), BaseLightness = Math.Clamp(bl, 0.03, 0.09),
                BackdropStyle = BackdropStyle, BorderTexture = BorderTexture,
                GlowStrength = GlowStrength, CornerRadius = CornerRadius, PanelOpacity = PanelOpacity,
                ParticleDensity = ParticleDensity, BackdropDim = BackdropDim, BorderThickness = BorderThickness,
                SidebarDepth = SidebarDepth, FontFamilyName = FontFamilyName, CardDensity = CardDensity,
                UiScale = UiScale, SoundProfile = SoundProfile, LightAngle = LightAngle,
                FrostHighlightEffect = FrostHighlightEffect
            };
        }

        public static NorixAppearanceConfig CreateClassicV50Look() => new()
        {
            ThemeId = "norix-classic-v50",
            CustomName = "Klasik Tema (v5.0 Görünümü)",
            UseCustomColors = true,
            HexBgVoid = "#060A14", HexBgSidebar = "#0A101E", HexSurface = "#10182B",
            HexAccent = "#00E0F8", HexAccentSecondary = "#8454F0", HexBorder = "#2E4466",
            BackdropStyle = "Derin Uzay", BorderTexture = "Mat Titanyum",
            GlowStrength = 0.88f, CornerRadius = 11, PanelOpacity = 94, ParticleDensity = 30,
            LightAngle = 135, BackdropDim = 12, BorderThickness = 1, SidebarDepth = 78,
            FrostHighlightEffect = false, FontFamilyName = "Segoe UI", FontWeightName = "Normal", FontStyleName = "Normal", FontStretchName = "Normal", FontShadowEnabled = false, CardDensity = "Dengeli",
            UiScale = 1.0f, SoundEnabled = true, SoundProfile = "Kristal"
        };

        public static NorixAppearanceConfig CreateObsidianV52Look() => new()
        {
            ThemeId = "norix-obsidian-v52",
            CustomName = "Obsidyen (v5.2 Görünümü)",
            UseCustomColors = true,
            HexBgVoid = "#070B13", HexBgSidebar = "#0B111D", HexSurface = "#11192A",
            HexAccent = "#22D3EE", HexAccentSecondary = "#A855F7", HexBorder = "#344662",
            BackdropStyle = "Derin Uzay", BorderTexture = "Mat Titanyum",
            GlowStrength = 0.85f, CornerRadius = 11, PanelOpacity = 94, ParticleDensity = 28,
            LightAngle = 135, BackdropDim = 15, BorderThickness = 1, SidebarDepth = 75,
            FrostHighlightEffect = false, FontFamilyName = "Segoe UI", FontWeightName = "Normal", FontStyleName = "Normal", FontStretchName = "Normal", FontShadowEnabled = false, CardDensity = "Dengeli",
            UiScale = 1.0f, SoundEnabled = true, SoundProfile = "Kristal"
        };

        public static NorixAppearanceConfig CreateMatteV51Look() => new()
        {
            ThemeId = "norix-matte-v51",
            CustomName = "Mat Gece (v5.1 Görünümü)",
            UseCustomColors = true,
            HexBgVoid = "#090D15", HexBgSidebar = "#0D121D", HexSurface = "#121A28",
            HexAccent = "#38BDD4", HexAccentSecondary = "#8B72D6", HexBorder = "#2E3C54",
            BackdropStyle = "Derin Uzay", BorderTexture = "Mat Titanyum",
            GlowStrength = 0.65f, CornerRadius = 11, PanelOpacity = 92, ParticleDensity = 22,
            LightAngle = 135, BackdropDim = 20, BorderThickness = 1, SidebarDepth = 70,
            FrostHighlightEffect = false, FontFamilyName = "Segoe UI", FontWeightName = "Normal", FontStyleName = "Normal", FontStretchName = "Normal", FontShadowEnabled = false, CardDensity = "Dengeli",
            UiScale = 1.0f, SoundEnabled = true, SoundProfile = "Kristal"
        };

        public static NorixAppearanceConfig CreateGlitchEffectLook() => new()
        {
            ThemeId = "norix-glitch-v50",
            CustomName = "Işık Sızıntısı (v5.0 Hata Efekti)",
            UseCustomColors = true,
            HexBgVoid = "#0E1730", HexBgSidebar = "#142042", HexSurface = "#1A2C56",
            HexAccent = "#66C8FF", HexAccentSecondary = "#D946EF", HexBorder = "#7BA8E0",
            BackdropStyle = "Işık Sızıntısı", BorderTexture = "Buzul Kristal",
            GlowStrength = 1.05f, CornerRadius = 12, PanelOpacity = 90, ParticleDensity = 34,
            LightAngle = 165, BackdropDim = 6, BorderThickness = 1, SidebarDepth = 72,
            FrostHighlightEffect = true, FontFamilyName = "Segoe UI", FontWeightName = "Normal", FontStyleName = "Normal", FontStretchName = "Normal", FontShadowEnabled = false, CardDensity = "Dengeli",
            UiScale = 1.0f, SoundEnabled = true, SoundProfile = "Kristal"
        };
    }

    public static class NorixThemeManager
    {
        public static event Action AppearanceChanged;

        public static readonly List<NorixThemePalette> FeaturedPresets = new()
        {
            new NorixThemePalette(),
            MakePalette("koz-kehribar", "Köz ve Kehribar", "Sıcak", 16, 36, 0.62, 0.54),
            MakePalette("kuzey-isigi", "Kuzey Işığı", "Serin", 176, 212, 0.60, 0.52),
            MakePalette("zumrut-vadi", "Zümrüt Vadi", "Doğa", 152, 184, 0.56, 0.50),
            MakePalette("gece-ametisti", "Gece Ametisti", "Kozmik", 272, 220, 0.56, 0.56),
            MakePalette("antik-bronz", "Antik Bronz", "Metalik", 38, 22, 0.58, 0.54),
            MakePalette("derin-safir", "Derin Safir", "Serin", 214, 248, 0.62, 0.55),
            MakePalette("siber-mercan", "Siber Mercan", "Modern", 344, 18, 0.60, 0.56),
            MakePalette("kutup-grisi", "Kutup Grisi", "Minimal", 206, 216, 0.20, 0.56),
            MakePalette("neptun-derinligi", "Neptün Derinliği", "Kozmik", 192, 232, 0.64, 0.52),
            MakePalette("golge-bakir", "Gölge Bakır", "Metalik", 24, 42, 0.52, 0.52),
            MakePalette("karanlik-yesim", "Karanlık Yeşim", "Doğa", 164, 142, 0.48, 0.50)
        };

        public static readonly List<NorixThemePalette> Catalog1304 = Build1304Catalog();

        public static NorixThemePalette Current { get; private set; } = FeaturedPresets[0].Clone();
        public static NorixAppearanceConfig Config { get; private set; } = NorixAppearanceConfig.CreateClassicV50Look();

        public static void ApplyConfig(NorixAppearanceConfig cfg, bool notify = true)
        {
            Config = (cfg ?? NorixAppearanceConfig.CreateClassicV50Look()).Clone();

            var found = FeaturedPresets.FirstOrDefault(p => p.Id.Equals(Config.ThemeId, StringComparison.OrdinalIgnoreCase))
                        ?? Catalog1304.FirstOrDefault(p => p.Id.Equals(Config.ThemeId, StringComparison.OrdinalIgnoreCase))
                        ?? FeaturedPresets[0];

            var active = found.Clone();
            if (Config.UseCustomColors)
            {
                active.BgVoid = ParseHexSafe(Config.HexBgVoid, active.BgVoid, true);
                active.BgSidebar = ParseHexSafe(Config.HexBgSidebar, active.BgSidebar, true);
                active.Surface = ParseHexSafe(Config.HexSurface, active.Surface, true);
                active.SurfaceElevated = Lighten(active.Surface, 12);
                active.Accent = ParseHexSafe(Config.HexAccent, active.Accent, false);
                active.AccentSecondary = ParseHexSafe(Config.HexAccentSecondary, active.AccentSecondary, false);
                active.Border = ParseHexSafe(Config.HexBorder, active.Border, false);
                active.DisplayName = string.IsNullOrWhiteSpace(Config.CustomName) ? "Özel Tema" : Config.CustomName;
            }
            else
            {
                Config.HexBgVoid = ToHex(active.BgVoid);
                Config.HexBgSidebar = ToHex(active.BgSidebar);
                Config.HexSurface = ToHex(active.Surface);
                Config.HexAccent = ToHex(active.Accent);
                Config.HexAccentSecondary = ToHex(active.AccentSecondary);
                Config.HexBorder = ToHex(active.Border);
                Config.CustomName = active.DisplayName;
            }

            Current = active;
            SyncApplicationResources();
            if (notify) AppearanceChanged?.Invoke();
        }

        public static void SyncApplicationResources()
        {
            var app = Application.Current;
            if (app == null) return;
            var res = app.Resources;
            var p = Current;
            var frameBorder = GetFrameBorderColor();
            byte surfAlpha = (byte)Math.Clamp((int)(Config.PanelOpacity * 2.55), 185, 255);

            SetBrush(res, "NxBgVoidBrush", p.BgVoid);
            SetBrush(res, "NxBgSidebarBrush", p.BgSidebar);
            SetBrush(res, "NxSurfaceBrush", Color.FromArgb(surfAlpha, p.Surface.R, p.Surface.G, p.Surface.B));
            SetBrush(res, "NxSurfaceSolidBrush", p.Surface);
            SetBrush(res, "NxSurfaceElevBrush", p.SurfaceElevated);
            SetBrush(res, "NxAccentBrush", p.Accent);
            SetBrush(res, "NxAccentSecBrush", p.AccentSecondary);
            SetBrush(res, "NxGoldBrush", p.Gold);
            SetBrush(res, "NxEmeraldBrush", p.Emerald);
            SetBrush(res, "NxDangerBrush", p.Danger);
            SetBrush(res, "NxTextPrimaryBrush", p.TextPrimary);
            SetBrush(res, "NxTextMutedBrush", p.TextMuted);
            SetBrush(res, "NxBorderBrush", p.Border);
            SetBrush(res, "NxFrameBorderBrush", frameBorder);
            SetBrush(res, "NxAccentSoftBrush", Color.FromArgb(42, p.Accent.R, p.Accent.G, p.Accent.B));

            res["NxAccentColor"] = p.Accent;
            res["NxEmeraldColor"] = p.Emerald;
            res["NxGoldColor"] = p.Gold;
            res["NxFontFamily"] = GetFontFamily();
            res["NxFontStyle"] = GetFontStyle();
            res["NxFontStretch"] = GetFontStretch();
            res["NxFontWeight"] = GetFontWeight();
        }

        private static void SetBrush(ResourceDictionary res, string key, Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            res[key] = b;
        }

        public static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

        public static Color GetFrameBorderColor()
        {
            return Config.BorderTexture switch
            {
                "Kızıl Çelik" => Color.FromArgb(180, 224, 82, 82),
                "Sıcak Altın" => Color.FromArgb(185, 240, 185, 72),
                "Gece Karbonu" => Color.FromArgb(150, 88, 102, 132),
                "Buzul Kristal" => Color.FromArgb(185, 118, 212, 244),
                "Zümrüt Alaşım" => Color.FromArgb(180, 34, 196, 146),
                _ => Current.Border
            };
        }

        public static FontFamily GetFontFamily()
        {
            string fam = string.IsNullOrWhiteSpace(Config.FontFamilyName) ? "Segoe UI" : Config.FontFamilyName.Trim();
            try { return new FontFamily(fam); }
            catch { return new FontFamily("Segoe UI"); }
        }

        public static FontStyle GetFontStyle() => Config.FontStyleName switch
        {
            "İtalik" => FontStyles.Italic,
            "Eğik" => FontStyles.Oblique,
            _ => FontStyles.Normal
        };

        public static FontStretch GetFontStretch() => Config.FontStretchName switch
        {
            "Dar" => FontStretches.Condensed,
            "Geniş" => FontStretches.Expanded,
            _ => FontStretches.Normal
        };

        public static FontWeight GetFontWeight() => Config.FontWeightName switch
        {
            "İnce" => FontWeights.Thin,
            "Hafif" => FontWeights.Light,
            "Orta" => FontWeights.Medium,
            "Yarı Kalın" => FontWeights.SemiBold,
            "Kalın" => FontWeights.Bold,
            "Ekstra Kalın" => FontWeights.ExtraBold,
            _ => FontWeights.Normal
        };

        public static FontWeight ResolveFontWeight(string name) => name switch
        {
            "İnce" => FontWeights.Thin,
            "Hafif" => FontWeights.Light,
            "Orta" => FontWeights.Medium,
            "Yarı Kalın" => FontWeights.SemiBold,
            "Kalın" => FontWeights.Bold,
            "Ekstra Kalın" => FontWeights.ExtraBold,
            _ => FontWeights.Normal
        };

        public static FontStyle ResolveFontStyle(string name) => name switch
        {
            "İtalik" => FontStyles.Italic,
            "Eğik" => FontStyles.Oblique,
            _ => FontStyles.Normal
        };

        public static FontStretch ResolveFontStretch(string name) => name switch
        {
            "Dar" => FontStretches.Condensed,
            "Geniş" => FontStretches.Expanded,
            _ => FontStretches.Normal
        };

        public static double ScaleFont(double baseSize) => Math.Clamp(baseSize * Config.UiScale, 9.5, 34.0);

        public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        public static Color ParseHexSafe(string hex, Color fallback, bool isBackground)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return fallback;
                string clean = hex.Trim();
                if (!clean.StartsWith("#")) clean = "#" + clean;
                var obj = ColorConverter.ConvertFromString(clean);
                if (obj is Color c)
                {
                    var (r, g, b) = NorixSmartAiEngine.ClampForEyeComfort(c.R, c.G, c.B, isBackground);
                    return Color.FromRgb(r, g, b);
                }
                return fallback;
            }
            catch { return fallback; }
        }

        /// <summary>
        /// AI motorunun ürettiği hedef renge göre 1.304 tema kataloğundaki en yakın 3 temayı bulur.
        /// </summary>
        public static List<NorixThemePalette> FindClosestCatalogThemes(double targetHue, double targetSat, string prompt, int count = 3)
        {
            string p = (prompt ?? string.Empty).Trim().ToLowerInvariant();
            return Catalog1304
                .Select(t =>
                {
                    var (th, ts, _) = NorixSmartAiEngine.RgbToHsl(t.Accent.R, t.Accent.G, t.Accent.B);
                    double hueDist = Math.Min(Math.Abs(th - targetHue), 360.0 - Math.Abs(th - targetHue));
                    double satDist = Math.Abs(ts - targetSat) * 120.0;
                    double textBonus = (!string.IsNullOrEmpty(p) && p.Split(' ').Any(w => w.Length >= 3 && (t.DisplayName.Contains(w, StringComparison.OrdinalIgnoreCase) || t.Category.Contains(w, StringComparison.OrdinalIgnoreCase)))) ? -35.0 : 0.0;
                    return (Theme: t, Score: hueDist + satDist + textBonus);
                })
                .OrderBy(x => x.Score)
                .Take(count)
                .Select(x => x.Theme)
                .ToList();
        }

        private static Color Lighten(Color c, int amount) =>
            Color.FromRgb((byte)Math.Min(255, c.R + amount), (byte)Math.Min(255, c.G + amount), (byte)Math.Min(255, c.B + amount));

        private static NorixThemePalette MakePalette(string id, string name, string category, double hue, double secHue, double sat, double accentL, double baseL = 0.052)
        {
            var (vr, vg, vb) = NorixSmartAiEngine.HslToRgb(hue, Math.Min(0.36, sat * 0.56), baseL);
            var (sr, sg, sb) = NorixSmartAiEngine.HslToRgb(hue, Math.Min(0.38, sat * 0.58), baseL + 0.024);
            var (cr, cg, cb) = NorixSmartAiEngine.HslToRgb(hue, Math.Min(0.40, sat * 0.62), baseL + 0.050);
            var (er, eg, eb) = NorixSmartAiEngine.HslToRgb(hue, Math.Min(0.42, sat * 0.64), baseL + 0.084);
            var (ar, ag, ab) = NorixSmartAiEngine.HslToRgb(hue, sat, accentL);
            var (a2r, a2g, a2b) = NorixSmartAiEngine.HslToRgb(secHue, Math.Min(0.66, sat + 0.04), Math.Min(0.58, accentL + 0.02));
            var (br, bg, bb) = NorixSmartAiEngine.HslToRgb(hue, Math.Min(0.44, sat * 0.72), baseL + 0.17);

            return new NorixThemePalette
            {
                Id = id, DisplayName = name, Category = category,
                BgVoid = Color.FromRgb(vr, vg, vb), BgSidebar = Color.FromRgb(sr, sg, sb),
                Surface = Color.FromRgb(cr, cg, cb), SurfaceElevated = Color.FromRgb(er, eg, eb),
                Accent = Color.FromRgb(ar, ag, ab), AccentSecondary = Color.FromRgb(a2r, a2g, a2b),
                Border = Color.FromRgb(br, bg, bb)
            };
        }

        private static List<NorixThemePalette> Build1304Catalog()
        {
            string[] prefixes =
            {
                "Gece", "Derin", "Mat", "Gölge", "Kuzey", "Sakin", "Puslu", "Antik",
                "Karanlık", "Sıcak", "Serin", "Kozmik", "Buzul", "Dumanlı", "Durgun", "Yıldız"
            };
            string[] nouns =
            {
                "Obsidyen", "Titanyum", "Safir", "Zümrüt", "Kehribar", "Ametist", "Mercan", "Yeşim",
                "Bronz", "Bakır", "Kuvars", "Opal", "Topaz", "Oniks", "Kobalt", "İndigo",
                "Turkuaz", "Alacakaranlık", "Ufuk", "Vadi", "Zirve", "Körfez", "Fiyort", "Kanyon",
                "Sıradağ", "Okyanus", "Buzdağı", "Yörünge", "Nebula", "Kuyrukluyıldız", "Tutulma", "Şafak",
                "Günbatımı", "Rüzgar", "Yağmur", "Sis", "Kırağı", "Köz", "Kül", "Kömür",
                "Bazalt", "Granit", "Arduvaz", "Mermer", "Porselen", "Kadife", "İpek", "Keten",
                "Sedir", "Çam", "Akçaağaç", "Meşe", "Defne", "Adaçayı", "Lavanta", "Sümbül",
                "Menekşe", "Erguvan", "Kiraz", "Nar", "Safran", "Tarçın", "Kakao", "Kahve",
                "Fıstık", "Zeytin", "Yosun", "Kaya", "Çelik", "Demir", "Platin", "Gümüş",
                "Pirinç", "Nikel", "Krom", "Karbon", "Grafit", "Prizma", "Kristal", "Lapis", "Malakit"
            };
            string[] cats = { "Klasik", "Serin", "Kozmik", "Doğa", "Sıcak", "Metalik", "Modern", "Minimal" };

            var list = new List<NorixThemePalette>(1304);
            int idx = 0;
            for (int p = 0; p < prefixes.Length; p++)
            {
                for (int n = 0; n < nouns.Length; n++)
                {
                    idx++;
                    double hue = ((n * 19.5) + (p * 22.5)) % 360.0;
                    double secHue = (hue + 30.0 + (p % 5) * 14.0) % 360.0;
                    double sat = 0.28 + ((p * 7 + n * 3) % 10) * 0.036;
                    double accL = 0.48 + ((p + n * 5) % 6) * 0.018;
                    double baseL = 0.044 + ((p + n) % 4) * 0.008;
                    list.Add(MakePalette($"nrx-t-{idx:0000}", $"{prefixes[p]} {nouns[n]}", cats[(p + n) % cats.Length], hue, secHue, sat, accL, baseL));
                }
            }

            var specials = new (string Name, string Cat, double H, double H2, double S)[]
            {
                ("Kutup Sessizliği", "Minimal", 204, 222, 0.24),
                ("Okyanus Çukuru", "Serin", 198, 178, 0.56),
                ("Sonbahar Yaprağı", "Sıcak", 26, 44, 0.54),
                ("Gece Bahçesi", "Doğa", 148, 172, 0.46),
                ("Ay Işığı Gri", "Minimal", 218, 240, 0.18),
                ("Karanlık Erguvan", "Kozmik", 292, 256, 0.50),
                ("Fırtına Bulutu", "Klasik", 212, 194, 0.38),
                ("Sıcak Kehribar Mat", "Metalik", 36, 18, 0.56)
            };
            foreach (var sp in specials)
            {
                idx++;
                list.Add(MakePalette($"nrx-t-{idx:0000}", sp.Name, sp.Cat, sp.H, sp.H2, sp.S, 0.53, 0.050));
            }
            return list;
        }
    }
}
