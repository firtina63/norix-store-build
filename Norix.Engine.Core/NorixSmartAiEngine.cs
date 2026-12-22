using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Norix.Engine.Core
{
    public enum NorixAiActionKind
    {
        None,
        ApplyDesign,
        Navigate,
        LaunchApp,
        InstallApp,
        SaveTheme,
        RevertToLastSaved,
        ApplyClassicV50,
        ApplyHistoryTheme,
        Undo,
        ScanUsb,
        ToggleWifi,
        CreateDesktopShortcut,
        CreateItemShortcut,
        CreateFolder,
        RunConsoleCommand,
        AnalyzeDesign,
        ResetAiMemory
    }

    public sealed class NorixAiAction
    {
        public NorixAiActionKind Kind { get; init; }
        public string Target { get; init; } = string.Empty;
        public string Argument { get; init; } = string.Empty;
    }

    public sealed class NorixAiItemInfo
    {
        public string AppId { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Kind { get; init; } = "oyun";
        public bool Installed { get; init; }
        public bool HasUpdate { get; init; }
        public string Version { get; init; } = "1.0.0";
        public string SizeLabel { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
    }

    public sealed class NorixAiAppContext
    {
        public NorixAiCurrentState CurrentDesign { get; init; } = new();
        public string CurrentSection { get; init; } = "ana-ekran";
        public string ActiveThemeName { get; init; } = "Klasik Tema (v5.0 Görünümü)";
        public bool HasUnsavedDraft { get; init; }
        public bool UsbConnected { get; init; }
        public string UsbSummary { get; init; } = "Bağlı değil";
        public bool WifiRunning { get; init; }
        public string WifiUrl { get; init; } = string.Empty;
        public int InstalledCount { get; init; }
        public int TotalItemCount { get; init; }
        public int SavedThemeCount { get; init; }
        public List<string> SavedThemeNames { get; init; } = new();
        public List<NorixAiItemInfo> KnownItems { get; init; } = new();
    }

    public sealed class NorixAiChatTurn
    {
        public string Role { get; set; } = "user"; // user | assistant
        public string Text { get; set; } = string.Empty;
        public string Time { get; set; } = DateTime.Now.ToString("HH:mm");
        public string[] Badges { get; set; } = Array.Empty<string>();
    }

    public sealed class NorixAiUserProfile
    {
        public string UserName { get; set; } = string.Empty;
        public int TotalInteractions { get; set; }
        public List<double> PreferredHues { get; set; } = new();
        public List<string> LikedTags { get; set; } = new();
        public List<string> DislikedTags { get; set; } = new();
        public float PreferredGlow { get; set; } = 0.80f;
        public int PreferredRadius { get; set; } = 11;
        public bool PrefersCalmEyeComfort { get; set; }
        public string LastIntent { get; set; } = string.Empty;
        public string LastMentionedAppId { get; set; } = string.Empty;
        public string LastEditDirection { get; set; } = string.Empty;
    }

    public sealed class NorixAiCurrentState
    {
        public double PrimaryHue { get; set; } = 192;
        public double SecondaryHue { get; set; } = 266;
        public double Saturation { get; set; } = 0.65;
        public double AccentLightness { get; set; } = 0.54;
        public double BaseLightness { get; set; } = 0.052;
        public string BackdropStyle { get; set; } = "Derin Uzay";
        public string BorderTexture { get; set; } = "Mat Titanyum";
        public float GlowStrength { get; set; } = 0.85f;
        public int CornerRadius { get; set; } = 11;
        public int PanelOpacity { get; set; } = 94;
        public int ParticleDensity { get; set; } = 28;
        public int BackdropDim { get; set; } = 14;
        public int BorderThickness { get; set; } = 1;
        public int SidebarDepth { get; set; } = 75;
        public string FontFamilyName { get; set; } = "Segoe UI";
        public string CardDensity { get; set; } = "Dengeli";
        public float UiScale { get; set; } = 1.0f;
        public string SoundProfile { get; set; } = "Kristal";
        public int LightAngle { get; set; } = 135;
        public bool FrostHighlightEffect { get; set; }
    }

    public sealed class NorixAiStyleRecommendation
    {
        public string Title { get; init; } = string.Empty;
        public string Explanation { get; init; } = string.Empty;
        public string HarmonyLabel { get; init; } = "Dengeli";
        public double ContrastRatio { get; init; } = 12.0;
        public bool IsIterativeEdit { get; init; }
        public double PrimaryHue { get; init; }
        public double SecondaryHue { get; init; }
        public double Saturation { get; init; }
        public double AccentLightness { get; init; }
        public double BaseLightness { get; init; }
        public string BackdropStyle { get; init; } = "Derin Uzay";
        public string BorderTexture { get; init; } = "Mat Titanyum";
        public float GlowStrength { get; init; } = 0.80f;
        public int CornerRadius { get; init; } = 11;
        public int PanelOpacity { get; init; } = 93;
        public int ParticleDensity { get; init; } = 28;
        public int BackdropDim { get; init; } = 14;
        public int BorderThickness { get; init; } = 1;
        public int SidebarDepth { get; init; } = 75;
        public string FontFamilyName { get; init; } = "Segoe UI";
        public string CardDensity { get; init; } = "Dengeli";
        public float UiScale { get; set; } = 1.0f;
        public string SoundProfile { get; init; } = "Kristal";
        public int LightAngle { get; init; } = 135;
        public bool FrostHighlightEffect { get; init; }
        public string[] AppliedTags { get; init; } = Array.Empty<string>();
    }

    public sealed class NorixAiResponse
    {
        public string Reply { get; init; } = string.Empty;
        public NorixAiStyleRecommendation Design { get; init; }
        public List<NorixAiAction> Actions { get; init; } = new();
        public string[] Badges { get; init; } = Array.Empty<string>();
        public string[] FollowUpSuggestions { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// Norix AI v3.5 — Norixium Bilişsel Çevrimdışı Yapay Zeka Motoru.
    /// Yetenekler:
    /// - Türkçe yazım hatası toleransı (Levenshtein bulanık eşleştirme + ek/kök çözümleme)
    /// - Zamir ve konuşma bağlamı hafızası ("onu aç", "bunun kısayolunu yap", "bir tık daha", "beğendim/beğenmedim")
    /// - Kişisel tercih & isim hafızası (NorixiumVault içinde kalıcı)
    /// - Olumsuzluk & kısıt algılama ("kırmızı olmasın ama sıcak olsun", "parçacık istemiyorum")
    /// - Durumsal ruh hali algılama ("gece oyun oynayacağım", "kod yazacağım", "odaklanmam lazım")
    /// - Çoklu bileşik niyetler ("mor şimşek tema yap, köşeleri yuvarla ve Gece Katanası diye kaydet")
    /// - Bağlamsal Soru-Cevap (yüklü oyunlar, güncellemeler, tema sayısı, Norixium mimarisi, hesaplama, oyun önerisi)
    /// - WCAG 2.1 kontrast & renk harmonisi analizi.
    /// </summary>
    public static class NorixSmartAiEngine
    {
        private static readonly Random Rng = new();
        private static readonly string[] AllBackdrops = { "Derin Uzay", "İnce Izgara", "Yumuşak Parıltı", "Dalga Işığı", "Kristal Doku", "Işık Sızıntısı", "Düz Koyu" };
        private static readonly string[] AllFonts = { "Segoe UI", "Consolas", "Tahoma", "Verdana" };
        private static readonly string[] AllDensities = { "Ferah", "Dengeli", "Kompakt" };
        private static readonly string[] AllSounds = { "Kristal", "Mekanik", "Yumuşak" };

        private static readonly (string Name, string[] Stems, double Hue, double Sat, double AccL)[] ColorLexicon =
        {
            ("Kızıl", new[] { "kirmizi", "kizil", "yakut", "kan", "ates", "lav", "kor", "bordo", "al" }, 6, 0.72, 0.56),
            ("Turuncu", new[] { "turuncu", "bakir", "volkan", "gunbatimi", "kayisi", "mandalina" }, 24, 0.72, 0.56),
            ("Altın", new[] { "altin", "sari", "kehribar", "amber", "bronz", "saray", "safran", "bal", "pirinc" }, 42, 0.68, 0.56),
            ("Zümrüt", new[] { "yesil", "zumrut", "orman", "doga", "yesim", "yosun", "matrix", "nane", "cam" }, 152, 0.64, 0.50),
            ("Turkuaz", new[] { "turkuaz", "camgobegi", "cyan", "akua", "okyanus", "deniz", "lagun" }, 186, 0.72, 0.52),
            ("Buz Mavisi", new[] { "buz", "buzul", "soguk", "kutup", "kar", "gok", "gokyuzu", "ayaz", "kis" }, 202, 0.68, 0.56),
            ("Safir Mavi", new[] { "mavi", "safir", "lacivert", "su", "yagmur", "neptun", "kobalt", "indigo" }, 218, 0.68, 0.56),
            ("Mor", new[] { "mor", "ametist", "eflatun", "menekse", "lavanta", "nebula", "galaksi", "uzay", "kozmik", "simsek" }, 272, 0.68, 0.58),
            ("Pembe", new[] { "pembe", "mercan", "fusya", "erguvan", "kiraz", "safak", "sakura", "magenta" }, 334, 0.68, 0.58),
            ("Gümüş Gri", new[] { "gri", "gumus", "titanyum", "celik", "metal", "platin", "siyah", "karbon", "grafit", "antrasit" }, 210, 0.16, 0.58)
        };

        private static readonly (string Label, string[] Keys, string Backdrop, string Border, string Sound, int Radius, float Glow, int Particles, bool Frost, double Hue, double SecHue, double Sat)[] Archetypes =
        {
            ("Mor Şimşek & Katana", new[] { "katana", "samuray", "simsek", "yildirim", "firtina", "yoru", "anime" }, "Kristal Doku", "Gece Karbonu", "Mekanik", 8, 1.04f, 40, false, 274, 198, 0.72),
            ("Kızıl Burç Kuşatması", new[] { "kizil burc", "kale", "ortacag", "sovalye", "savas", "kusatma", "ejderha" }, "Yumuşak Parıltı", "Kızıl Çelik", "Mekanik", 7, 0.96f, 38, false, 8, 38, 0.70),
            ("Siberpunk Neon", new[] { "siber", "cyber", "cyberpunk", "futuristik", "gelecek", "sci-fi", "neon", "synthwave", "vaporwave" }, "İnce Izgara", "Gece Karbonu", "Mekanik", 6, 1.05f, 38, false, 188, 318, 0.74),
            ("Odak & Kodlama Terminali", new[] { "terminal", "hacker", "matrix", "kod", "yazilim", "retro", "konsol", "odak", "calis" }, "İnce Izgara", "Zümrüt Alaşım", "Mekanik", 5, 0.70f, 12, false, 152, 188, 0.58),
            ("Kozmik Galaksi", new[] { "uzay", "galaksi", "kozmik", "nebula", "yildiz", "evren", "gece", "astroloji" }, "Derin Uzay", "Gece Karbonu", "Kristal", 12, 0.88f, 44, false, 264, 196, 0.64),
            ("Altın İmparatorluk", new[] { "kraliyet", "luks", "saray", "imparator", "antik", "altin", "steampunk", "bronz", "sik" }, "Yumuşak Parıltı", "Sıcak Altın", "Mekanik", 10, 0.84f, 24, false, 40, 22, 0.64),
            ("Buzul Kristal", new[] { "buz", "buzul", "kristal", "elmas", "prizma", "kar", "kutup", "ayaz", "kis" }, "Kristal Doku", "Buzul Kristal", "Kristal", 12, 0.90f, 34, true, 198, 232, 0.66),
            ("Volkan & Kor", new[] { "ates", "kor", "lav", "volkan", "cehennem", "agresif", "guclu", "efsane" }, "Yumuşak Parıltı", "Kızıl Çelik", "Mekanik", 6, 1.00f, 42, false, 12, 36, 0.72),
            ("Huzurlu Zümrüt Orman", new[] { "huzur", "sakin", "orman", "doga", "yagmur", "dinlendirici", "zen", "rahatlatici" }, "Dalga Işığı", "Zümrüt Alaşım", "Yumuşak", 14, 0.58f, 16, false, 156, 192, 0.52),
            ("Okyanus Derinliği", new[] { "okyanus", "deniz", "derinlik", "atlantis", "su alti", "dalga" }, "Dalga Işığı", "Buzul Kristal", "Yumuşak", 13, 0.78f, 30, false, 194, 226, 0.64),
            ("Minimal Profesyonel", new[] { "minimal", "sade", "profesyonel", "temiz", "ofis", "duz", "stealth", "golge" }, "Düz Koyu", "Mat Titanyum", "Yumuşak", 10, 0.46f, 0, false, 210, 222, 0.20),
            ("Sakura & Şafak", new[] { "sakura", "safak", "gun batimi", "romantik", "pembe", "kiraz" }, "Dalga Işığı", "Mat Titanyum", "Yumuşak", 14, 0.76f, 24, false, 336, 26, 0.62),
            ("Işık Sızıntısı Efekti", new[] { "sizinti", "efekt", "buzlu cam", "cam efekt", "hata efekti" }, "Işık Sızıntısı", "Buzul Kristal", "Kristal", 12, 1.02f, 34, true, 200, 294, 0.68)
        };

        private static readonly string[] RandomAdj = { "Kozmik", "Derin", "Sakin", "Gece", "Buzul", "Gölge", "Antik", "Kuzey", "Siber", "Durgun", "Puslu", "Zümrüt", "Kristal", "Yıldız", "Fırtına" };
        private static readonly string[] RandomNoun = { "Ufuk", "Prizma", "Nebula", "Safir", "Kehribar", "Ametist", "Vadi", "Yörünge", "Körfez", "Fiyort", "Kuvars", "Alaşım", "Şimşek", "Burç" };
        private static readonly string[] NegationWords = { "degil", "olmasin", "olmadan", "istemiyorum", "istemem", "yok", "kapat", "kaldir", "cikart", "olma", "yapma", "kapali", "haric" };

        // ======================================================================
        // ANA AKILLI İŞLEME NOKTASI
        // ======================================================================
        public static NorixAiResponse ProcessCommand(string userInput, NorixAiAppContext ctx, NorixAiUserProfile profile, IReadOnlyList<NorixAiChatTurn> history)
        {
            string raw = (userInput ?? string.Empty).Trim();
            string norm = NormalizeTurkish(raw);
            var tokens = Tokenize(norm);
            profile ??= new NorixAiUserProfile();
            profile.TotalInteractions++;
            string addr = string.IsNullOrWhiteSpace(profile.UserName) ? "" : $"{profile.UserName}, ";

            // 0. BOŞ GİRDİ -> Öğrenilmiş zevke göre akıllı sentez
            if (string.IsNullOrWhiteSpace(norm))
            {
                var design = GenerateSmartDesign(string.Empty, ctx.CurrentDesign, profile);
                return new NorixAiResponse
                {
                    Reply = $"{addr}zevk profiline ve renk harmonisi kurallarına göre yeni bir tasarım sentezledim: **{design.Title}** ({design.HarmonyLabel}). Kontrast oranı **{design.ContrastRatio:0.0}:1 (AAA)**.",
                    Design = design,
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyDesign } },
                    Badges = new[] { design.HarmonyLabel, design.BackdropStyle, $"Kontrast {design.ContrastRatio:0.0}:1" },
                    FollowUpSuggestions = new[] { "Biraz daha koyu yap", "Köşeleri yuvarla", "Beğendim, kaydet", "Başka bir tane" }
                };
            }

            // 1. KULLANICI İSMİ ÖĞRENME ("adım X", "bana X diye hitap et", "ismim X")
            var nameMatch = Regex.Match(raw, @"(?:benim\s+adım|adım|adim|ismim|bana)\s+([A-Za-zÇĞİÖŞÜçğıöşü]{2,20})(?:\s+(?:de|diye\s+hitap\s+et|diyebilirsin))?", RegexOptions.IgnoreCase);
            if (nameMatch.Success && !ContainsPhrase(norm, "tema", "klasor", "kaydet"))
            {
                string nm = char.ToUpperInvariant(nameMatch.Groups[1].Value[0]) + nameMatch.Groups[1].Value[1..];
                profile.UserName = nm;
                return new NorixAiResponse
                {
                    Reply = $"Memnun oldum **{nm}**! Bunu Norixium Vault hafızama kaydettim, bundan sonra sana adınla hitap edeceğim. Bugün ne tasarlayalım veya hangi oyunu açalım?",
                    Badges = new[] { "Hafıza Güncellendi", nm },
                    FollowUpSuggestions = new[] { "Tasarımımı analiz et", "Mor şimşek tema yap", "Hangi oyunlar yüklü?", "Sistem durumunu göster" }
                };
            }

            // 2. HAFIZA SIFIRLAMA / ZEVK PROFİLİ SORGUSU
            if (ContainsPhrase(norm, "hafizani sifirla", "profili sifirla", "beni unut"))
            {
                profile.UserName = string.Empty;
                profile.PreferredHues.Clear();
                profile.LikedTags.Clear();
                profile.DislikedTags.Clear();
                profile.PrefersCalmEyeComfort = false;
                profile.LastMentionedAppId = string.Empty;
                return new NorixAiResponse
                {
                    Reply = "Kişisel zevk profilimi ve konuşma hafızamı sıfırladım. Tertemiz bir başlangıç yapabiliriz!",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ResetAiMemory } },
                    Badges = new[] { "Hafıza Sıfırlandı" },
                    FollowUpSuggestions = new[] { "Yeni bir tema üret", "Neler yapabilirsin?" }
                };
            }

            if (ContainsPhrase(norm, "benim zevkim", "hangi renkleri seviyorum", "beni taniyor musun", "hakkimda ne biliyorsun"))
            {
                string favColor = profile.PreferredHues.Count > 0 ? HueToTurkishColorName(profile.PreferredHues.Average()) : "Henüz belirlenmedi";
                string liked = profile.LikedTags.Count > 0 ? string.Join(", ", profile.LikedTags.TakeLast(5)) : "Henüz kaydedilmedi";
                string nameLine = string.IsNullOrWhiteSpace(profile.UserName) ? "Henüz adını söylemedin ('bana X de' yazabilirsin)." : $"Adın: **{profile.UserName}**.";
                return new NorixAiResponse
                {
                    Reply = $"**Norix AI v3.5 Kişisel Hafıza Profili:**\n" +
                            $"• {nameLine} Toplam **{profile.TotalInteractions}** etkileşimimiz oldu.\n" +
                            $"• **Ağırlıklı Renk Eğilimin:** `{favColor}` • **Ortalama Parlama:** `%{(int)(profile.PreferredGlow * 100)}` • **Köşe Tercihi:** `{profile.PreferredRadius}px`\n" +
                            $"• **Göz Konforu Modu:** `{(profile.PrefersCalmEyeComfort ? "Sakin & Göz Dostu" : "Dengeli / Canlı")}`\n" +
                            $"• **Beğendiğin Stiller:** `{liked}`",
                    Badges = new[] { favColor, $"{profile.TotalInteractions} Etkileşim" },
                    FollowUpSuggestions = new[] { "Zevkime göre tema üret", "Tasarımımı analiz et", "Hafızanı sıfırla" }
                };
            }

            // 3. OLUMLU / OLUMSUZ GERİ BİLDİRİM ("beğendim", "harika oldu", "beğenmedim", "başka bir tane")
            if (ContainsPhrase(norm, "begendim", "harika oldu", "super oldu", "cok guzel", "mukemmel", "efsane olmus") && !ContainsPhrase(norm, "begenmedim", "degil"))
            {
                if (!string.IsNullOrWhiteSpace(profile.LastIntent) && !profile.LikedTags.Contains(profile.LastIntent))
                    profile.LikedTags.Add(profile.LastIntent);
                bool alsoSave = ContainsPhrase(norm, "kaydet");
                var actList = new List<NorixAiAction>();
                if (alsoSave) actList.Add(new NorixAiAction { Kind = NorixAiActionKind.SaveTheme, Argument = ExtractSaveName(raw) ?? string.Empty });

                return new NorixAiResponse
                {
                    Reply = alsoSave
                        ? $"Harika {addr}bunu beğendiğini zevk profilime işledim ve hemen **Kaydedilen Temalar** bölümüne kaydediyorum!"
                        : $"Buna çok sevindim {addr}bu tarzı beğendiğini hafızama not ettim. İstersen tek tıkla kalıcı olarak kaydedebilirim.",
                    Actions = actList,
                    Badges = new[] { "Zevk Öğrenildi", alsoSave ? "Kaydedildi" : "Onaylandı" },
                    FollowUpSuggestions = alsoSave ? new[] { "Kaydedilenler'e git", "Ana Ekran'a dön" } : new[] { "Bunu kaydet", "Biraz daha koyu yap", "Tasarımımı analiz et" }
                };
            }

            if (ContainsPhrase(norm, "begenmedim", "olmadi", "kotu oldu", "baska bir tane", "farkli bir sey", "yenisini yap") && !HasDesignKeywords(norm, tokens))
            {
                if (!string.IsNullOrWhiteSpace(profile.LastIntent) && !profile.DislikedTags.Contains(profile.LastIntent))
                    profile.DislikedTags.Add(profile.LastIntent);
                var alt = GenerateSmartDesign(string.Empty, ctx.CurrentDesign, profile);
                return new NorixAiResponse
                {
                    Reply = $"Anlaşıldı {addr}önceki yönü kenara bıraktım ve bambaşka bir atmosfer sentezledim: **{alt.Title}** ({alt.HarmonyLabel}, {alt.BackdropStyle}). Bu nasıl oldu?",
                    Design = alt,
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyDesign } },
                    Badges = new[] { "Yeni Alternatif", alt.HarmonyLabel, $"Kontrast {alt.ContrastRatio:0.0}:1" },
                    FollowUpSuggestions = new[] { "Beğendim, kaydet", "Başka bir tane", "Geri al", "Biraz daha koyu yap" }
                };
            }

            // 4. "BİR TIK DAHA" / "AYNEN DEVAM" — Son ince ayarı tekrar et!
            if (ContainsPhrase(norm, "bir tik daha", "aynen devam", "biraz daha oyle", "tekrarla") && !string.IsNullOrWhiteSpace(profile.LastEditDirection))
            {
                var rep = GenerateSmartDesign(profile.LastEditDirection, ctx.CurrentDesign, profile);
                return new NorixAiResponse
                {
                    Reply = $"Son ayarın (**{profile.LastEditDirection}**) üzerine bir kademe daha ekledim. Yeni kontrast: **{rep.ContrastRatio:0.0}:1**.",
                    Design = rep,
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyDesign } },
                    Badges = new[] { "İnce Ayar +1", $"Kontrast {rep.ContrastRatio:0.0}:1" },
                    FollowUpSuggestions = new[] { "Bir tık daha", "Bunu kaydet", "Geri al" }
                };
            }

            // 5. HIZLI MATEMATİK HESAPLAYICI ("128 * 4 kaç eder", "450 + 320")
            if (TryEvaluateQuickMath(raw, out string mathExpr, out double mathResult))
            {
                return new NorixAiResponse
                {
                    Reply = $"**Hızlı Hesap:** `{mathExpr}` = **{mathResult:0.####}**",
                    Badges = new[] { "Hesaplama", $"{mathResult:0.##}" },
                    FollowUpSuggestions = new[] { "Sistem durumunu göster", "Tasarımımı analiz et" }
                };
            }

            // 6. SELAMLAMA VE YARDIM
            if (IsPureGreeting(norm, tokens))
            {
                string greeting = $"Merhaba {addr}ben **Norix AI v3.5** (Nori v1.2.3 OmniPlatform çekirdeği üzerinde çalışan çevrimdışı asistanın). " +
                                  $"Şu an **{ctx.ActiveThemeName}** aktif, kütüphanede **{ctx.InstalledCount}/{ctx.TotalItemCount}** paket yüklü, USB: **{ctx.UsbSummary}**.\n" +
                                  $"Bana istediğin temayı tarif edebilir, \"gece oyun oynayacağım gözüm yorulmasın\" gibi durumunu anlatabilir, oyun/uygulama açtırabilir veya kütüphane hakkında soru sorabilirsin.";
                return new NorixAiResponse
                {
                    Reply = greeting,
                    Badges = new[] { "Norix AI v3.5", "Nori v1.2.3", "Hazır" },
                    FollowUpSuggestions = new[] { "Hangi oyunlar yüklü?", "Tasarımımı analiz et", "Mor şimşek katana tema yap", "Sistem durumunu göster" }
                };
            }

            if (HasAnyFuzzy(tokens, "neler yapabilirsin", "yardim", "komutlar", "ozelliklerin", "sen kimsin", "kimsin") && tokens.Count <= 6)
            {
                return new NorixAiResponse
                {
                    Reply = "Ben **Norix AI v3.5** — Nori v1.2.3 OmniPlatform çekirdeğinde tamamen çevrimdışı çalışan bilişsel asistanınım:\n" +
                            "• **Doğal Tema & Ruh Hali Sentezi:** \"mor şimşek ve altın ama göz yormasın\", \"gece oyun oynayacağım\", \"kod yazacağım odak modu\".\n" +
                            "• **Bağlamsal İnce Ayar & Hafıza:** \"biraz daha koyulaştır\", \"bir tık daha\", \"beğendim kaydet\", \"bunu Gece Sarayı diye kaydet\", \"geri al\".\n" +
                            "• **Tam Uygulama Kontrolü & Zamir Anlama:** \"Kızıl Burç ne durumda?\" → ardından \"onu aç\" veya \"bunun kısayolunu oluştur\"; \"Wi-Fi başlat\", \"USB tara\", \"Yeni klasör oluştur: Favoriler\".\n" +
                            "• **Analiz, Soru-Cevap & Konsol:** \"Hangi oyunlar yüklü?\", \"Güncelleme var mı?\", \"Tasarımımı analiz et\", \"/sys.stats\".",
                    Badges = new[] { "Norix AI v3.5", "NLP + Hafıza", "Çevrimdışı" },
                    FollowUpSuggestions = new[] { "Hangi oyunlar yüklü?", "Güncelleme var mı?", "Tasarımımı analiz et", "Mor şimşek katana tema yap" }
                };
            }

            // 7. KÜTÜPHANE, OYUN ÖNERİSİ, GÜNCELLEME, KAYITLI TEMA & NORIXIUM SORU-CEVAP
            if (TryAnswerContextualQuestion(norm, tokens, ctx, profile, out var qaResp))
                return qaResp;

            // 8. GERİ AL / KLASİK TEMA / SON KAYDEDİLEN / GEÇMİŞ TEMALAR
            if (ContainsPhrase(norm, "geri al", "az onceki", "oncekine don", "vazgec", "eski haline") && !ContainsPhrase(norm, "son kaydedilen", "klasik"))
            {
                return new NorixAiResponse
                {
                    Reply = "Anlaşıldı, bir önceki tasarım adımına geri dönüyorum.",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.Undo } },
                    Badges = new[] { "Geri Alındı" },
                    FollowUpSuggestions = new[] { "Bunu kaydet", "Biraz daha parlak yap", "Tasarımımı analiz et" }
                };
            }

            if (ContainsPhrase(norm, "klasik ayar", "klasik tema", "5.0 gorunum", "ilk haline don"))
            {
                return new NorixAiResponse
                {
                    Reply = "Özelleştirme etkilerini temizleyip **Klasik Tema (v5.0 Görünümü)** ayarına döndüm.",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyClassicV50 } },
                    Badges = new[] { "Klasik v5.0" },
                    FollowUpSuggestions = new[] { "Bunu kaydet", "Biraz daha mor yap", "Işık sızıntısı efektini dene" }
                };
            }

            if (ContainsPhrase(norm, "son kaydedilen", "varsayilani sifirla", "ayarlari sifirla"))
            {
                return new NorixAiResponse
                {
                    Reply = "Kaydedilmemiş taslak değişiklikleri temizleyip en son kaydettiğin kalıcı ayara döndüm.",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.RevertToLastSaved } },
                    Badges = new[] { "Son Kayıt" },
                    FollowUpSuggestions = new[] { "Tasarımımı analiz et", "Zevkime göre tema üret" }
                };
            }

            if (ContainsPhrase(norm, "isik sizintisi", "hata efekti") && !ContainsPhrase(norm, "degil", "olmasin", "kapat"))
            {
                return new NorixAiResponse
                {
                    Reply = "**Işık Sızıntısı (v5.0 Hata Efekti)** geçmiş temasını uyguladım — çivit ızgara, altta eflatun ufuk ve buzlu cam parıltısı aktif.",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyHistoryTheme, Target = "hist-glitch-v50" } },
                    Badges = new[] { "Işık Sızıntısı", "Buzlu Cam" },
                    FollowUpSuggestions = new[] { "Parlamayı biraz azalt", "Klasik temaya dön", "Kaydedilenler'e git" }
                };
            }

            if (ContainsPhrase(norm, "mat gece", "5.1 gorunum"))
            {
                return new NorixAiResponse
                {
                    Reply = "**Mat Gece (v5.1 Görünümü)** geçmiş temasını uyguladım.",
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.ApplyHistoryTheme, Target = "hist-matte-v51" } },
                    Badges = new[] { "Mat Gece v5.1" },
                    FollowUpSuggestions = new[] { "Biraz daha canlı yap", "Klasik temaya dön" }
                };
            }

            // 9. TASARIM ANALİZİ
            if (ContainsPhrase(norm, "analiz et", "goz yoruyor mu", "kontrast", "nasil olmus", "puanla", "degerlendir", "elestir"))
            {
                var report = AnalyzeCurrentDesign(ctx.CurrentDesign, ctx.ActiveThemeName);
                return new NorixAiResponse
                {
                    Reply = report.Summary,
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.AnalyzeDesign } },
                    Badges = report.Badges,
                    FollowUpSuggestions = report.QuickFixes
                };
            }

            // 10. SİSTEM / NORIXIUM CANLI TELEMETRİ RAPORU
            if (ContainsPhrase(norm, "sistem durum", "norixium durum", "fps", "bellek", "ram", "istatistik", "durum ne", "performans"))
            {
                double memMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
                string sysReply = $"**Nori v{NorixKernel.Current.FoundationVersion} Canlı Sistem Raporu:**\n" +
                                  $"• **Çekirdek & Paralel İşçiler:** Norixium aktif, `{NorixKernel.Current.Foundation.Jobs.WorkerCount}` DAG işçi iş parçacığı hazır.\n" +
                                  $"• **Yönetilen Bellek:** `{memMb:F1} MB` • **Aktif Tema:** `{ctx.ActiveThemeName}`" + (ctx.HasUnsavedDraft ? " *(kaydedilmemiş taslak)*" : " *(kalıcı)*") + "\n" +
                                  $"• **Kütüphane:** `{ctx.InstalledCount}/{ctx.TotalItemCount}` yüklü paket • **Kaydedilen Temalar:** `{ctx.SavedThemeCount}`\n" +
                                  $"• **USB Master:** `{ctx.UsbSummary}` • **Yerel Wi-Fi:** `{(ctx.WifiRunning ? ctx.WifiUrl : "Kapalı")}`";
                return new NorixAiResponse
                {
                    Reply = sysReply,
                    Actions = new() { new NorixAiAction { Kind = NorixAiActionKind.RunConsoleCommand, Target = "sys.stats" } },
                    Badges = new[] { $"Norixium {NorixKernel.Current.FoundationVersion}", $"{memMb:F0} MB", $"{NorixKernel.Current.Foundation.Jobs.WorkerCount} İşçi" },
                    FollowUpSuggestions = new[] { "USB sürücüleri tara", ctx.WifiRunning ? "Wi-Fi sunucusunu durdur" : "Wi-Fi sunucusunu başlat", "Norixium konsoluna git", "Masaüstüne kısayol oluştur" }
                };
            }

            // 11. DOĞRUDAN NORIXIUM KONSOL KOMUTU ("/help", "/sys.stats", "/vault.info")
            if (raw.StartsWith("/"))
            {
                string cmd = raw[1..].Trim();
                string output = NorixKernel.Current.ExecuteConsoleCommand(cmd);
                return new NorixAiResponse
                {
                    Reply = $"**Norixium Konsol Çıktısı (`{cmd}`):**\n{output}",
                    Badges = new[] { "Konsol", cmd },
                    FollowUpSuggestions = new[] { "/sys.stats", "/vault.info", "/norix.info", "/help" }
                };
            }

            // 12. SİSTEM & UYGULAMA AKSİYONLARI (ZAMİR ÇÖZÜMLEMELİ!)
            var actions = new List<NorixAiAction>();
            var replyParts = new List<string>();
            var badges = new List<string>();
            bool didNonDesignAction = false;

            if (ContainsPhrase(norm, "usb tara", "flas tara", "bellegi tara", "usb kontrol", "flas bellek"))
            {
                actions.Add(new NorixAiAction { Kind = NorixAiActionKind.ScanUsb });
                replyParts.Add("Takılı **NORIX-MASTER** USB sürücülerini tarıyorum.");
                badges.Add("USB Tarama");
                didNonDesignAction = true;
            }

            if (ContainsPhrase(norm, "wifi", "wi-fi", "sunucu"))
            {
                bool wantStop = ContainsPhrase(norm, "kapat", "durdur", "sonlandir");
                bool wantStart = ContainsPhrase(norm, "baslat", "ac", "calistir");
                if (wantStop || wantStart || ContainsPhrase(norm, "degistir"))
                {
                    actions.Add(new NorixAiAction { Kind = NorixAiActionKind.ToggleWifi, Argument = wantStop ? "stop" : (wantStart ? "start" : "toggle") });
                    replyParts.Add(wantStop ? "Yerel Wi-Fi dağıtım sunucusunu kapatıyorum." : "Android telefon bağlantısı için yerel Wi-Fi dağıtım sunucusunu başlatıyorum.");
                    badges.Add("Yerel Wi-Fi");
                    didNonDesignAction = true;
                }
            }

            // Oyun/uygulama veya zamir ("onu", "bunun") eşleştirme
            var mentionedApp = FindMentionedApp(norm, ctx.KnownItems);
            if (mentionedApp == null && ContainsPhrase(norm, "onu ", "bunu ", "bunun ", "onun ") && !string.IsNullOrWhiteSpace(profile.LastMentionedAppId))
            {
                mentionedApp = ctx.KnownItems?.FirstOrDefault(x => x.AppId == profile.LastMentionedAppId);
            }
            if (mentionedApp != null) profile.LastMentionedAppId = mentionedApp.AppId;

            // Masaüstü kısayolu (Store veya bahsedilen oyun/uygulama için!)
            if (ContainsPhrase(norm, "kisayol", "masaustu") && ContainsPhrase(norm, "olustur", "ekle", "yap", "koy"))
            {
                if (mentionedApp != null && !ContainsPhrase(norm, "norix store", "magaza"))
                {
                    actions.Add(new NorixAiAction { Kind = NorixAiActionKind.CreateItemShortcut, Target = mentionedApp.AppId });
                    replyParts.Add($"**{mentionedApp.Name}** için masaüstüne `.lnk` kısayolu oluşturuyorum.");
                    badges.Add("Kısayol: " + mentionedApp.Name);
                }
                else
                {
                    actions.Add(new NorixAiAction { Kind = NorixAiActionKind.CreateDesktopShortcut, Target = "norix-store" });
                    replyParts.Add("**NorixiumShortcutService** ile masaüstüne özel ikonlu NORIX LAUNCHER kısayolu (`.lnk`) oluşturuyorum.");
                    badges.Add("Masaüstü Kısayolu");
                }
                didNonDesignAction = true;
            }

            if (ContainsPhrase(norm, "klasor olustur", "klasor ac", "klasor ekle"))
            {
                string folderName = ExtractNamedEntity(raw, "klasör", "klasor") ?? "AI Koleksiyonum";
                actions.Add(new NorixAiAction { Kind = NorixAiActionKind.CreateFolder, Argument = folderName });
                replyParts.Add($"Kitaplığa **'{folderName}'** adında yeni bir klasör ekliyorum.");
                badges.Add("Yeni Klasör");
                didNonDesignAction = true;
            }

            if (mentionedApp != null)
            {
                bool wantLaunch = ContainsPhrase(norm, "ac", "baslat", "oyna", "calistir");
                bool wantInstall = ContainsPhrase(norm, "yukle", "indir", "kur", "guncelle");
                if (wantLaunch || wantInstall)
                {
                    if (wantInstall && !wantLaunch)
                    {
                        actions.Add(new NorixAiAction { Kind = NorixAiActionKind.InstallApp, Target = mentionedApp.AppId });
                        replyParts.Add($"**{mentionedApp.Name}** (v{mentionedApp.Version}) paketinin kurulum/güncelleme işlemini başlatıyorum.");
                        badges.Add("Kurulum: " + mentionedApp.Name);
                    }
                    else
                    {
                        actions.Add(new NorixAiAction { Kind = NorixAiActionKind.LaunchApp, Target = mentionedApp.AppId });
                        replyParts.Add($"**{mentionedApp.Name}** başlatılıyor.");
                        badges.Add("Başlat: " + mentionedApp.Name);
                    }
                    didNonDesignAction = true;
                }
            }

            // Sayfa Yönlendirme (bileşik cümlede de çalışır: "mor tema yap ve Ana Ekrana dön")
            string navTarget = DetectNavigationIntent(norm);
            bool hasDesign = HasDesignKeywords(norm, tokens);

            if (!string.IsNullOrEmpty(navTarget) && (!hasDesign || ContainsPhrase(norm, "don", "git", "gec")))
            {
                actions.Add(new NorixAiAction { Kind = NorixAiActionKind.Navigate, Target = navTarget });
                replyParts.Add($"Seni **{DescribeNavTarget(navTarget)}** ekranına götürüyorum.");
                badges.Add(DescribeNavTarget(navTarget));
                didNonDesignAction = true;
            }

            bool wantsSave = ContainsPhrase(norm, "kaydet", "sakla");
            string saveName = wantsSave ? ExtractSaveName(raw) : null;

            if (wantsSave && !hasDesign && !didNonDesignAction)
            {
                actions.Add(new NorixAiAction { Kind = NorixAiActionKind.SaveTheme, Argument = saveName ?? string.Empty });
                return new NorixAiResponse
                {
                    Reply = string.IsNullOrWhiteSpace(saveName)
                        ? $"{addr}mevcut görünümü kalıcı hale getirip **Kaydedilen Temalar** bölümüne ekliyorum."
                        : $"{addr}mevcut görünümü **'{saveName}'** adıyla kalıcı olarak **Kaydedilen Temalar** bölümüne kaydediyorum.",
                    Actions = actions,
                    Badges = new[] { "Kaydedildi" },
                    FollowUpSuggestions = new[] { "Kaydedilenler'e git", "Zevkime göre tema üret", "Tasarımımı analiz et" }
                };
            }

            if (didNonDesignAction && !hasDesign)
            {
                return new NorixAiResponse
                {
                    Reply = string.Join(" ", replyParts),
                    Actions = actions,
                    Badges = badges.Distinct().Take(4).ToArray(),
                    FollowUpSuggestions = mentionedApp != null
                        ? new[] { $"{mentionedApp.Name} hakkında bilgi ver", "Bunun kısayolunu oluştur", "Ana Ekran'a dön" }
                        : new[] { "Ana Ekran'a dön", "Tasarımımı analiz et", "Mor şimşek tema yap" }
                };
            }

            // 13. AKILLI TASARIM SENTEZİ & YİNELEMELİ DÜZENLEME
            var generated = GenerateSmartDesign(raw, ctx.CurrentDesign, profile);
            actions.Insert(0, new NorixAiAction { Kind = NorixAiActionKind.ApplyDesign });

            if (generated.IsIterativeEdit) profile.LastEditDirection = raw;

            if (wantsSave)
            {
                actions.Add(new NorixAiAction { Kind = NorixAiActionKind.SaveTheme, Argument = saveName ?? generated.Title });
                replyParts.Add($"Tasarımı **'{saveName ?? generated.Title}'** adıyla doğrudan Kaydedilen Temalar'a da ekliyorum.");
            }

            string designMsg = generated.Explanation;
            if (replyParts.Count > 0) designMsg += "\n" + string.Join(" ", replyParts);

            badges.Insert(0, generated.HarmonyLabel);
            badges.Add($"Kontrast {generated.ContrastRatio:0.0}:1");
            if (generated.IsIterativeEdit) badges.Add("İnce Ayar");

            UpdateUserProfile(profile, generated);

            var followUps = generated.IsIterativeEdit
                ? new[] { "Bir tık daha", "Beğendim, kaydet", "Geri al", "Tasarımımı analiz et" }
                : new[] { "Biraz daha koyu yap", "Köşeleri yuvarla", "Beğendim, kaydet", "Başka bir tane" };

            return new NorixAiResponse
            {
                Reply = designMsg,
                Design = generated,
                Actions = actions,
                Badges = badges.Distinct().Take(4).ToArray(),
                FollowUpSuggestions = followUps
            };
        }

        // ======================================================================
        // BAĞLAMSAL SORU-CEVAP MOTORU (KÜTÜPHANE, GÜNCELLEME, NORIXIUM, ÖNERİ)
        // ======================================================================
        private static bool TryAnswerContextualQuestion(string norm, List<string> tokens, NorixAiAppContext ctx, NorixAiUserProfile profile, out NorixAiResponse response)
        {
            response = null;

            // A. Yüklü oyun/uygulamalar listesi
            if (ContainsPhrase(norm, "hangi oyunlar", "hangi uygulamalar", "neler yuklu", "kutuphanemde ne var", "yuklu paket"))
            {
                var inst = (ctx.KnownItems ?? new List<NorixAiItemInfo>()).Where(i => i.Installed).ToList();
                var notInst = (ctx.KnownItems ?? new List<NorixAiItemInfo>()).Where(i => !i.Installed).ToList();
                string listInst = inst.Count > 0 ? string.Join("\n", inst.Select(i => $"• **{i.Name}** (v{i.Version} • {(i.HasUpdate ? "Güncelleme var!" : "Güncel")})")) : "• Henüz yüklü paket yok.";
                string listAvail = notInst.Count > 0 ? "\nYüklemeye hazır: " + string.Join(", ", notInst.Select(i => i.Name)) : "";
                if (inst.Count > 0) profile.LastMentionedAppId = inst[0].AppId;

                response = new NorixAiResponse
                {
                    Reply = $"Kütüphanende şu an **{inst.Count}/{ctx.TotalItemCount}** paket yüklü:\n{listInst}{listAvail}",
                    Badges = new[] { $"{inst.Count} Yüklü", $"{notInst.Count} Hazır" },
                    FollowUpSuggestions = inst.Count > 0
                        ? new[] { $"{inst[0].Name} aç", "Kütüphaneye git", "Güncelleme var mı?" }
                        : new[] { "Oyunlar mağazasına git", "Uygulamalar mağazasına git" }
                };
                return true;
            }

            // B. Güncelleme kontrolü
            if (ContainsPhrase(norm, "guncelleme var mi", "guncel mi", "yeni surum var mi"))
            {
                var upd = (ctx.KnownItems ?? new List<NorixAiItemInfo>()).Where(i => i.HasUpdate).ToList();
                if (upd.Count > 0)
                {
                    profile.LastMentionedAppId = upd[0].AppId;
                    response = new NorixAiResponse
                    {
                        Reply = $"Evet, **{upd.Count}** paket için güncelleme hazır:\n" +
                                string.Join("\n", upd.Select(i => $"• **{i.Name}** → `v{i.Version}` hazır.")) +
                                $"\nİstersen **\"{upd[0].Name} güncelle\"** veya **\"onu güncelle\"** yazman yeterli!",
                        Badges = new[] { $"{upd.Count} Güncelleme" },
                        FollowUpSuggestions = new[] { $"{upd[0].Name} güncelle", "Yama notlarına git", "Ana Ekran'a dön" }
                    };
                }
                else
                {
                    response = new NorixAiResponse
                    {
                        Reply = $"Tüm yüklü oyun ve uygulamaların şu an en güncel sürümünde! ({NorixKernel.HostAppName} {NorixVersion.Tag} • Nori v{NorixKernel.Current.FoundationVersion})",
                        Badges = new[] { "Tümü Güncel" },
                        FollowUpSuggestions = new[] { "Yama notlarına git", "Hangi oyunlar yüklü?" }
                    };
                }
                return true;
            }

            // C. Belirli bir oyun/uygulama hakkında bilgi sorma ("Kızıl Burç hakkında", "Fırtına ne durumda")
            if (ContainsPhrase(norm, "hakkinda", "ne durumda", "nedir", "ozellikleri", "bilgi ver") && !ContainsPhrase(norm, "norixium", "sistem"))
            {
                var app = FindMentionedApp(norm, ctx.KnownItems);
                if (app != null)
                {
                    profile.LastMentionedAppId = app.AppId;
                    string st = app.Installed ? (app.HasUpdate ? "Yüklü (Güncelleme Hazır)" : "Yüklü & Güncel") : $"Yüklü değil ({app.SizeLabel})";
                    response = new NorixAiResponse
                    {
                        Reply = $"**{app.Name}** (`v{app.Version}` • {st})\n{app.Description}",
                        Badges = new[] { app.Kind == "oyun" ? "Oyun" : "Uygulama", $"v{app.Version}" },
                        FollowUpSuggestions = app.Installed
                            ? new[] { "Onu aç", "Bunun kısayolunu oluştur", "Kütüphaneye git" }
                            : new[] { "Onu yükle", "Oyunlar mağazasına git" }
                    };
                    return true;
                }
            }

            // D. Oyun / tema önerisi
            if (ContainsPhrase(norm, "oyun oner", "ne oynasam", "canim sikildi") && !ContainsPhrase(norm, "tema", "renk"))
            {
                var games = (ctx.KnownItems ?? new List<NorixAiItemInfo>()).Where(i => i.Kind == "oyun").ToList();
                var pick = games.Count > 0 ? games[Rng.Next(games.Count)] : null;
                if (pick != null)
                {
                    profile.LastMentionedAppId = pick.AppId;
                    response = new NorixAiResponse
                    {
                        Reply = $"Sana şu an **{pick.Name}** önerebilirim: {pick.Description}\nBaşlatmamı istersen **\"onu aç\"** yazman yeterli!",
                        Badges = new[] { "Oyun Önerisi", pick.Installed ? "Yüklü" : pick.SizeLabel },
                        FollowUpSuggestions = new[] { pick.Installed ? "Onu aç" : "Onu yükle", "Bunun havasına uygun tema yap", "Başka oyun öner" }
                    };
                    return true;
                }
            }

            // E. Kaç tema var / kayıtlı temalarım
            if (ContainsPhrase(norm, "kac tema", "kayitli tema", "kaydedilen tema"))
            {
                string savedList = ctx.SavedThemeNames != null && ctx.SavedThemeNames.Count > 0
                    ? string.Join(", ", ctx.SavedThemeNames.Take(6))
                    : "Henüz kayıtlı özel teman yok.";
                response = new NorixAiResponse
                {
                    Reply = $"{NorixKernel.HostAppName}'da **1.304** katalog teması, **12** öne çıkan tema, **4** çıkarılamaz Geçmiş Tema ve senin kaydettiğin **{ctx.SavedThemeCount}** kişisel tema bulunuyor.\n• **Kaydedilenler:** {savedList}",
                    Badges = new[] { "1.304+ Tema", $"{ctx.SavedThemeCount} Kayıtlı" },
                    FollowUpSuggestions = new[] { "Kaydedilenler'e git", "Özelleştirme ekranına git", "Zevkime göre tema üret" }
                };
                return true;
            }

            // F. Norixium mimarisi & klavye kısayolları
            if (ContainsPhrase(norm, "norixium nedir", "taban nedir", "vault nedir", "ses motoru"))
            {
                response = new NorixAiResponse
                {
                    Reply = "**Nori v1.2.3 OmniPlatform**, sıfır harici paketli 8 projeli evrensel yerli motor tabanıdır:\n" +
                            "• **Norixium.Core:** DAG İş Zamanlayıcı, SparseSet ECS, CVar Konsol, Chrome Trace Profiler ve atomik `.bak` kurtarmalı `NorixiumVault`.\n" +
                            "• **Norixium.Audio:** 64 kanallı gerçek zamanlı 3B DSP ses motoru + Biquad + Stereo Reverb.\n" +
                            "• **Norixium.Shell:** DWM Mica/Acrylic pencere kabuğu (`F11` tam ekran) ve COM `.lnk` masaüstü kısayol servisi.\n" +
                            "• **Norixium.RHI / Physics / Network:** OpenGL 4.5 RHI, RenderGraph, Swept CCD Fizik ve LAN çok oyunculu ağ katmanı.",
                    Badges = new[] { "Norixium v1.0", "8 Proje", "Sıfır NuGet" },
                    FollowUpSuggestions = new[] { "Norixium konsoluna git", "/sys.stats", "Sistem durumunu göster" }
                };
                return true;
            }

            if (ContainsPhrase(norm, "kisayollar neler", "klavye kisayol"))
            {
                response = new NorixAiResponse
                {
                    Reply = $"**{NorixKernel.HostAppName} {NorixVersion.Tag} Klavye Kısayolları:**\n" +
                            "• **`Ctrl + K`** → Norix AI v3.5 Sohbet & Komuta Çekmecesini her ekrandan aç/kapat.\n" +
                            "• **`F11`** → Tam Ekran moduna geç / çık (NorixiumShellWindow).\n" +
                            "• **`Esc`** → Açık AI çekmecesini kapat.\n" +
                            "• **`/komut`** → AI sohbetinden doğrudan Norixium Geliştirici Konsolu komutu çalıştır (örn. `/sys.stats`).",
                    Badges = new[] { "Ctrl+K", "F11", "/komut" },
                    FollowUpSuggestions = new[] { "Sistem durumunu göster", "Norixium konsoluna git" }
                };
                return true;
            }

            return false;
        }

        // ======================================================================
        // AKILLI TASARIM ÜRETİCİ (NEGATION + FUZZY + MOOD + ÖĞRENİLMİŞ TERCİHLER)
        // ======================================================================
        public static NorixAiStyleRecommendation GenerateSmartDesign(string prompt, NorixAiCurrentState current = null, NorixAiUserProfile profile = null)
        {
            string raw = (prompt ?? string.Empty).Trim();
            string norm = NormalizeTurkish(raw);
            var tokens = Tokenize(norm);
            var tags = new List<string>();

            // A. BOŞ VEYA "RASTGELE" / "ZEVKİME GÖRE"
            if (string.IsNullOrWhiteSpace(norm) || (ContainsPhrase(norm, "rastgele", "surpriz", "farkli bir", "zevkime gore") && FindColorsWithNegation(norm, tokens).Positive.Count == 0))
            {
                double h1;
                bool useLearned = profile != null && profile.PreferredHues.Count >= 2 && (ContainsPhrase(norm, "zevkime") || Rng.NextDouble() < 0.45);
                if (useLearned)
                {
                    double fav = profile.PreferredHues[Rng.Next(profile.PreferredHues.Count)];
                    h1 = (fav + Rng.Next(-26, 27) + 360) % 360.0;
                }
                else
                {
                    h1 = Rng.Next(0, 360);
                }

                int harmonyIdx = Rng.Next(0, 4);
                string harmonyName;
                double h2;
                switch (harmonyIdx)
                {
                    case 0: harmonyName = "Tamamlayıcı"; h2 = (h1 + 175 + Rng.Next(-12, 13)) % 360; break;
                    case 1: harmonyName = "Analog"; h2 = (h1 + 38 + Rng.Next(-10, 11)) % 360; break;
                    case 2: harmonyName = "Üçlü Harmoni"; h2 = (h1 + 120) % 360; break;
                    default: harmonyName = "Bölünmüş Harmoni"; h2 = (h1 + 150) % 360; break;
                }

                double sat = Math.Round(0.42 + Rng.NextDouble() * 0.30, 2);
                double accL = Math.Round(0.50 + Rng.NextDouble() * 0.08, 2);
                double baseL = Math.Round(0.044 + Rng.NextDouble() * 0.022, 3);
                string backdrop = AllBackdrops[Rng.Next(AllBackdrops.Length)];
                string border = PickBorderForHue(h1, sat);
                string font = AllFonts[Rng.Next(AllFonts.Length)];
                string density = AllDensities[Rng.Next(AllDensities.Length)];
                string sound = AllSounds[Rng.Next(AllSounds.Length)];
                float glow = profile != null && profile.PrefersCalmEyeComfort
                    ? (float)Math.Round(0.44 + Rng.NextDouble() * 0.24, 2)
                    : (float)Math.Round(0.55 + Rng.NextDouble() * 0.48, 2);
                int radius = Rng.Next(5, 16);
                int opacity = Rng.Next(86, 98);
                int particles = backdrop == "Düz Koyu" ? 0 : Rng.Next(14, 46);
                int dim = Rng.Next(6, 22);
                int thick = Rng.Next(1, 3);
                int depth = Rng.Next(55, 92);
                int angle = Rng.Next(0, 8) * 45;
                bool frost = backdrop == "Işık Sızıntısı" || Rng.Next(0, 6) == 0;
                string title = $"AI: {RandomAdj[Rng.Next(RandomAdj.Length)]} {RandomNoun[Rng.Next(RandomNoun.Length)]}";

                double contrast = ComputeContrastForBase(h1, sat, baseL);
                return new NorixAiStyleRecommendation
                {
                    Title = title, HarmonyLabel = harmonyName, ContrastRatio = contrast, IsIterativeEdit = false,
                    Explanation = $"**{title}** ({harmonyName}) oluşturuldu • {backdrop}, {border}, vurgu %{(int)(glow * 100)}, kontrast {contrast:0.0}:1.",
                    PrimaryHue = h1, SecondaryHue = h2, Saturation = sat, AccentLightness = accL, BaseLightness = baseL,
                    BackdropStyle = backdrop, BorderTexture = border, GlowStrength = glow, CornerRadius = radius,
                    PanelOpacity = opacity, ParticleDensity = particles, BackdropDim = dim, BorderThickness = thick,
                    SidebarDepth = depth, FontFamilyName = font, CardDensity = density, UiScale = 1.0f,
                    SoundProfile = sound, LightAngle = angle, FrostHighlightEffect = frost,
                    AppliedTags = new[] { harmonyName, backdrop, border }
                };
            }

            // B. OLUMSUZLUK + ÇOKLU RENK + ARKETİP + DURUMSAL RUH HALİ ANALİZİ
            var (posColors, negColors) = FindColorsWithNegation(norm, tokens);
            var matchedArch = FindBestArchetype(norm, tokens);
            bool hasRelativeVerb = ContainsPhrase(norm, "daha ", "biraz", "azalt", "artir", "buyut", "kucult", "yuvarla", "keskinlestir", "karart", "aydinlat", "yumusat", "seffaflastir", "degistir", "kis", "ac");

            bool iterative = current != null && hasRelativeVerb && matchedArch.Label == null && posColors.Count <= 1;

            double hue = iterative ? current.PrimaryHue : 194;
            double secHue = iterative ? current.SecondaryHue : 266;
            double satVal = iterative ? current.Saturation : 0.62;
            double accLight = iterative ? current.AccentLightness : 0.54;
            double baseLight = iterative ? current.BaseLightness : 0.050;
            string bStyle = iterative ? current.BackdropStyle : "Derin Uzay";
            string bTex = iterative ? current.BorderTexture : "Mat Titanyum";
            float glowVal = iterative ? current.GlowStrength : 0.80f;
            int radVal = iterative ? current.CornerRadius : 11;
            int opVal = iterative ? current.PanelOpacity : 94;
            int partVal = iterative ? current.ParticleDensity : 28;
            int dimVal = iterative ? current.BackdropDim : 14;
            int thickVal = iterative ? current.BorderThickness : 1;
            int depthVal = iterative ? current.SidebarDepth : 75;
            string fontVal = iterative ? current.FontFamilyName : "Segoe UI";
            string densVal = iterative ? current.CardDensity : "Dengeli";
            float scaleVal = iterative ? current.UiScale : 1.0f;
            string sndVal = iterative ? current.SoundProfile : "Kristal";
            int angVal = iterative ? current.LightAngle : 135;
            bool frostVal = iterative ? current.FrostHighlightEffect : false;
            string harmony = "Akıllı Uyum";
            string titleOut = iterative ? "AI İnce Ayar" : "Özel AI Tasarımı";

            if (!iterative && matchedArch.Label != null)
            {
                bStyle = matchedArch.Backdrop;
                bTex = matchedArch.Border;
                sndVal = matchedArch.Sound;
                radVal = matchedArch.Radius;
                glowVal = matchedArch.Glow;
                partVal = matchedArch.Particles;
                frostVal = matchedArch.Frost;
                hue = (matchedArch.Hue + Rng.Next(-9, 10) + 360) % 360;
                secHue = (matchedArch.SecHue + Rng.Next(-10, 11) + 360) % 360;
                satVal = matchedArch.Sat;
                titleOut = matchedArch.Label;
                tags.Add(matchedArch.Label);
            }

            if (posColors.Count >= 2)
            {
                var c1 = posColors[0];
                var c2 = posColors[1];
                hue = c1.Hue; secHue = c2.Hue;
                satVal = Math.Max(c1.Sat, c2.Sat);
                accLight = (c1.AccL + c2.AccL) / 2.0;
                bTex = PickBorderForHue(hue, satVal);
                harmony = "Çift Renk Sentezi";
                titleOut = $"{c1.Name} & {c2.Name}";
                tags.Add($"{c1.Name} + {c2.Name}");
            }
            else if (posColors.Count == 1)
            {
                var c1 = posColors[0];
                if (iterative)
                {
                    hue = LerpHue(hue, c1.Hue, 0.55);
                    tags.Add($"{c1.Name} tonuna yaklaştırıldı");
                }
                else
                {
                    hue = c1.Hue;
                    secHue = (c1.Hue + 42) % 360;
                    satVal = c1.Sat; accLight = c1.AccL;
                    bTex = PickBorderForHue(hue, satVal);
                    harmony = "Analog Harmoni";
                    if (matchedArch.Label == null) titleOut = $"{c1.Name} Atmosferi";
                    tags.Add(c1.Name);
                }
            }
            else if (negColors.Count > 0 && !iterative && matchedArch.Label == null)
            {
                double avoidHue = negColors[0].Hue;
                hue = (avoidHue + 150 + Rng.Next(-20, 21) + 360) % 360;
                secHue = (hue + 40) % 360;
                bTex = PickBorderForHue(hue, satVal);
                titleOut = $"{negColors[0].Name} Dışı Dengeli Tema";
                tags.Add($"{negColors[0].Name} hariç tutuldu");
            }
            else if (!iterative && matchedArch.Label == null)
            {
                int hSeed = Math.Abs(norm.GetHashCode());
                hue = (hSeed + Rng.Next(0, 24)) % 360;
                secHue = (hue + 48) % 360;
                bTex = PickBorderForHue(hue, satVal);
                titleOut = $"AI: {char.ToUpperInvariant(raw[0])}{raw[1..Math.Min(raw.Length, 18)]}";
                harmony = "Özgün Sentez";
            }

            foreach (var neg in negColors)
            {
                if (HueDistance(hue, neg.Hue) < 28) { hue = (hue + 44) % 360; tags.Add($"{neg.Name} filtrelendi"); }
                if (HueDistance(secHue, neg.Hue) < 28) secHue = (secHue + 48) % 360;
            }

            // C. İNCE AYAR & OLUMSUZLUK DUYARLI NİTELİKLER
            bool brightNegated = IsConceptNegated(norm, "parlak", "canli", "parlama", "isik");
            bool darkRequested = ContainsPhrase(norm, "daha koyu", "koyulastir", "karart", "simsiyah", "cok koyu", "gecelestir", "karanlik", "gece oyun");
            bool brightRequested = !brightNegated && ContainsPhrase(norm, "daha parlak", "aydinlat", "canli", "enerjik", "parlasin", "parlak");

            if (darkRequested)
            {
                baseLight = Math.Max(0.024, baseLight - 0.018);
                dimVal = Math.Min(45, dimVal + 12);
                glowVal = Math.Max(0.35f, glowVal - 0.14f);
                tags.Add("Daha Koyu");
            }
            if (brightRequested)
            {
                satVal = Math.Min(0.78, satVal + 0.10);
                accLight = Math.Min(0.60, accLight + 0.04);
                glowVal = Math.Min(1.25f, glowVal + 0.22f);
                dimVal = Math.Max(0, dimVal - 8);
                tags.Add("Canlı Işık");
            }
            if (brightNegated || ContainsPhrase(norm, "parlamayi azalt", "goz", "yorulmasin", "rahat", "yumusat", "mat", "yormayan", "sakin"))
            {
                satVal = Math.Min(satVal, 0.46);
                glowVal = Math.Min(glowVal, 0.50f);
                partVal = Math.Min(partVal, 16);
                frostVal = false;
                dimVal = Math.Max(dimVal, 18);
                tags.Add("Göz Konforu");
            }

            if (ContainsPhrase(norm, "yuvarlak", "yuvarla", "oval")) { radVal = Math.Min(18, iterative ? radVal + 4 : 16); tags.Add("Yuvarlak Köşe"); }
            if (ContainsPhrase(norm, "keskin", "koseli", "sert", "kare")) { radVal = Math.Max(3, iterative ? radVal - 4 : 4); tags.Add("Keskin Köşe"); }
            if (ContainsPhrase(norm, "seffaf", "buzlu cam", "cam efekt")) { opVal = 82; frostVal = true; tags.Add("Buzlu Cam"); }
            if (ContainsPhrase(norm, "opak", "kati")) { opVal = 99; frostVal = false; tags.Add("Opak Yüzey"); }
            if (ContainsPhrase(norm, "yaziyi buyut", "buyuk yazi", "yazi buyuk", "buyut")) { scaleVal = Math.Min(1.15f, scaleVal + 0.06f); tags.Add("Büyük Yazı"); }
            if (ContainsPhrase(norm, "yaziyi kucult", "kucuk yazi", "kompakt") && !IsConceptNegated(norm, "kucuk")) { scaleVal = Math.Max(0.88f, scaleVal - 0.05f); densVal = "Kompakt"; tags.Add("Kompakt"); }
            if (ContainsPhrase(norm, "ferah", "genis")) { densVal = "Ferah"; tags.Add("Ferah"); }

            if (IsConceptNegated(norm, "parcacik", "yildiz", "efekt") || ContainsPhrase(norm, "parcacik yok", "parcaciksiz", "duz koyu"))
            {
                partVal = 0;
                if (ContainsPhrase(norm, "duz koyu", "arka plani kapat")) bStyle = "Düz Koyu";
                tags.Add("Parçacıksız");
            }
            else if (ContainsPhrase(norm, "parcacik azalt", "az parcacik", "parcaciklari az")) { partVal = Math.Min(12, Math.Max(4, partVal / 2)); tags.Add("Az Parçacık"); }
            else if (ContainsPhrase(norm, "bol parcacik", "parcacik artir", "cok yildiz")) { partVal = 52; tags.Add("Yoğun Parçacık"); }

            if (ContainsPhrase(norm, "izgara", "grid")) { bStyle = "İnce Izgara"; tags.Add("İnce Izgara"); }
            else if (ContainsPhrase(norm, "dalga")) { bStyle = "Dalga Işığı"; tags.Add("Dalga Işığı"); }
            else if (ContainsPhrase(norm, "kristal doku")) { bStyle = "Kristal Doku"; tags.Add("Kristal Doku"); }
            else if (ContainsPhrase(norm, "sizinti")) { bStyle = "Işık Sızıntısı"; frostVal = true; tags.Add("Işık Sızıntısı"); }
            else if (ContainsPhrase(norm, "arka plani degistir", "arka plan degistir"))
            {
                int idx = Array.IndexOf(AllBackdrops, bStyle);
                bStyle = AllBackdrops[(idx + 1) % AllBackdrops.Length];
                tags.Add("Arka Plan: " + bStyle);
            }

            if (ContainsPhrase(norm, "consolas", "kod yazi", "terminal yazi", "kod yazacagim")) { fontVal = "Consolas"; tags.Add("Consolas"); }
            else if (ContainsPhrase(norm, "verdana")) { fontVal = "Verdana"; tags.Add("Verdana"); }
            if (IsConceptNegated(norm, "ses") || ContainsPhrase(norm, "sessiz", "sesi kapat")) { sndVal = "Sessiz"; tags.Add("Sessiz"); }
            else if (ContainsPhrase(norm, "mekanik")) { sndVal = "Mekanik"; tags.Add("Mekanik Ses"); }
            else if (ContainsPhrase(norm, "kristal ses")) { sndVal = "Kristal"; tags.Add("Kristal Ses"); }

            double finalContrast = ComputeContrastForBase(hue, satVal, baseLight);
            string tagSummary = tags.Count > 0 ? string.Join(" • ", tags.Distinct().Take(5)) : $"{bStyle} • {bTex}";
            string explanation = iterative
                ? $"Mevcut tasarımını isteğine göre ince ayarladım (**{tagSummary}**). Okunabilirlik kontrastı **{finalContrast:0.0}:1**."
                : $"**'{raw}'** isteğini analiz ettim → **{titleOut}** ({harmony}) oluşturuldu: {tagSummary}. Kontrast **{finalContrast:0.0}:1 (AAA)**.";

            return new NorixAiStyleRecommendation
            {
                Title = titleOut, HarmonyLabel = harmony, ContrastRatio = finalContrast, IsIterativeEdit = iterative,
                Explanation = explanation, PrimaryHue = hue, SecondaryHue = secHue, Saturation = satVal,
                AccentLightness = accLight, BaseLightness = baseLight, BackdropStyle = bStyle, BorderTexture = bTex,
                GlowStrength = glowVal, CornerRadius = radVal, PanelOpacity = opVal, ParticleDensity = partVal,
                BackdropDim = dimVal, BorderThickness = thickVal, SidebarDepth = depthVal, FontFamilyName = fontVal,
                CardDensity = densVal, UiScale = scaleVal, SoundProfile = sndVal, LightAngle = angVal,
                FrostHighlightEffect = frostVal, AppliedTags = tags.Distinct().ToArray()
            };
        }

        private static (string Summary, string[] Badges, string[] QuickFixes) AnalyzeCurrentDesign(NorixAiCurrentState cur, string themeName)
        {
            double contrast = ComputeContrastForBase(cur.PrimaryHue, cur.Saturation, cur.BaseLightness);
            double hueDiff = HueDistance(cur.PrimaryHue, cur.SecondaryHue);
            string harmonyType = hueDiff < 25 ? "Monokrom" : (hueDiff < 70 ? "Analog" : (hueDiff > 150 ? "Tamamlayıcı" : "Dinamik Kontrast"));
            string wcag = contrast >= 7.0 ? "AAA (Mükemmel)" : (contrast >= 4.5 ? "AA (İyi)" : "Düşük");

            var notes = new List<string>();
            var fixes = new List<string>();

            if (cur.GlowStrength > 0.95f) { notes.Add("Vurgu ışığı yüksek — uzun kullanımda göz yorabilir."); fixes.Add("Parlamayı azalt"); }
            else notes.Add("Işık parlaklığı uzun süreli kullanım için dengeli.");

            if (cur.ParticleDensity > 40) { notes.Add("Parçacık yoğunluğu yüksek; daha sade bir arka plan isteyebilirsin."); fixes.Add("Parçacıkları azalt"); }
            if (cur.CornerRadius <= 5) { notes.Add("Keskin/teknik köşe geometrisi baskın."); fixes.Add("Köşeleri yuvarla"); }
            else if (cur.CornerRadius >= 15) { notes.Add("Yumuşak/modern yuvarlak köşe geometrisi baskın."); fixes.Add("Köşeleri keskinleştir"); }

            if (fixes.Count < 3) fixes.Add("Biraz daha koyu yap");
            fixes.Add("Bunu kaydet");

            string summary = $"**Tasarım Analizi — {themeName}**\n" +
                             $"• **Okunabilirlik (WCAG):** `{contrast:0.0}:1` — **{wcag}**\n" +
                             $"• **Renk Harmonisi:** `{harmonyType}` (Birincil {cur.PrimaryHue:0}° ↔ İkincil {cur.SecondaryHue:0}°)\n" +
                             $"• **Atmosfer:** `{cur.BackdropStyle}` • `{cur.BorderTexture}` • Köşe `{cur.CornerRadius}px` • Vurgu `%{(int)(cur.GlowStrength * 100)}`\n" +
                             $"• **AI Değerlendirmesi:** {string.Join(" ", notes)}";

            return (summary, new[] { $"WCAG {wcag.Split(' ')[0]}", harmonyType, $"{contrast:0.0}:1" }, fixes.Distinct().Take(4).ToArray());
        }

        private static bool TryEvaluateQuickMath(string raw, out string expr, out double result)
        {
            expr = string.Empty; result = 0;
            var m = Regex.Match(raw, @"(-?\d+(?:[.,]\d+)?)\s*([+\-*/xX×÷])\s*(-?\d+(?:[.,]\d+)?)");
            if (!m.Success) return false;
            if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double a)) return false;
            if (!double.TryParse(m.Groups[3].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double b)) return false;
            string op = m.Groups[2].Value;
            expr = $"{a} {op} {b}";
            switch (op)
            {
                case "+": result = a + b; return true;
                case "-": result = a - b; return true;
                case "*": case "x": case "X": case "×": result = a * b; return true;
                case "/": case "÷": if (Math.Abs(b) < 1e-12) return false; result = a / b; return true;
                default: return false;
            }
        }

        private static string HueToTurkishColorName(double hue)
        {
            double h = ((hue % 360.0) + 360.0) % 360.0;
            if (h < 18 || h >= 345) return "Kızıl / Yakut";
            if (h < 35) return "Turuncu / Bakır";
            if (h < 65) return "Altın / Kehribar";
            if (h < 165) return "Zümrüt / Yeşil";
            if (h < 200) return "Turkuaz / Camgöbeği";
            if (h < 245) return "Safir / Buz Mavisi";
            if (h < 305) return "Mor / Ametist";
            return "Pembe / Mercan";
        }

        // ======================================================================
        // TÜRKÇE NLP, BULANIK EŞLEŞTİRME, OLUMSUZLUK VE NİYET YARDIMCILARI
        // ======================================================================
        public static string NormalizeTurkish(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s.ToLowerInvariant())
            {
                sb.Append(ch switch
                {
                    'ı' => 'i', 'İ' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c',
                    _ => ch
                });
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static List<string> Tokenize(string norm) =>
            Regex.Matches(norm, @"[a-z0-9.]+").Select(m => m.Value).ToList();

        private static bool FuzzyWordMatch(string token, string stem)
        {
            if (token.Length < 3 || stem.Length < 3) return token == stem;
            if (token.StartsWith(stem, StringComparison.Ordinal) || stem.StartsWith(token, StringComparison.Ordinal)) return true;
            if (token.Contains(stem, StringComparison.Ordinal)) return true;
            if (Math.Abs(token.Length - stem.Length) > 2) return false;
            int maxDist = stem.Length >= 6 ? 2 : 1;
            string prefix = token.Length > stem.Length + 1 ? token[..Math.Min(token.Length, stem.Length + 1)] : token;
            return Levenshtein(prefix, stem) <= maxDist;
        }

        private static int Levenshtein(string a, string b)
        {
            int n = a.Length, m = b.Length;
            var d = new int[n + 1, m + 1];
            for (int i = 0; i <= n; i++) d[i, 0] = i;
            for (int j = 0; j <= m; j++) d[0, j] = j;
            for (int i = 1; i <= n; i++)
                for (int j = 1; j <= m; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[n, m];
        }

        private static bool IsPureGreeting(string norm, List<string> tokens)
        {
            if (tokens.Count > 4) return false;
            return tokens.Any(t => t is "merhaba" or "selam" or "slm" or "sa" or "hey" or "naber" or "nasilsin" or "gunaydin" or "iyigeceler");
        }

        private static bool ContainsPhrase(string norm, params string[] phrases) =>
            phrases.Any(p => norm.Contains(p, StringComparison.Ordinal));

        private static bool HasAnyFuzzy(List<string> tokens, params string[] targets)
        {
            string joined = string.Join(" ", tokens);
            foreach (var tg in targets)
            {
                if (tg.Contains(' ')) { if (joined.Contains(tg, StringComparison.Ordinal)) return true; }
                else if (tokens.Any(t => FuzzyWordMatch(t, tg))) return true;
            }
            return false;
        }

        private static bool IsConceptNegated(string norm, params string[] stems)
        {
            var tokens = Tokenize(norm);
            for (int i = 0; i < tokens.Count; i++)
            {
                if (stems.Any(st => FuzzyWordMatch(tokens[i], st)))
                {
                    for (int j = i + 1; j <= Math.Min(tokens.Count - 1, i + 3); j++)
                        if (NegationWords.Any(nw => tokens[j].StartsWith(nw, StringComparison.Ordinal))) return true;
                }
            }
            return false;
        }

        private static (List<(string Name, double Hue, double Sat, double AccL)> Positive, List<(string Name, double Hue)> Negative) FindColorsWithNegation(string norm, List<string> tokens)
        {
            var pos = new List<(int Pos, string Name, double Hue, double Sat, double AccL)>();
            var neg = new List<(string Name, double Hue)>();

            foreach (var c in ColorLexicon)
            {
                int foundIdx = -1;
                for (int i = 0; i < tokens.Count; i++)
                    if (c.Stems.Any(st => FuzzyWordMatch(tokens[i], st))) { foundIdx = i; break; }
                if (foundIdx < 0) continue;

                bool negated = false;
                for (int j = foundIdx + 1; j <= Math.Min(tokens.Count - 1, foundIdx + 2); j++)
                    if (NegationWords.Any(nw => tokens[j].StartsWith(nw, StringComparison.Ordinal))) { negated = true; break; }
                if (negated) neg.Add((c.Name, c.Hue));
                else pos.Add((foundIdx, c.Name, c.Hue, c.Sat, c.AccL));
            }
            return (pos.OrderBy(x => x.Pos).Select(x => (x.Name, x.Hue, x.Sat, x.AccL)).ToList(), neg);
        }

        private static (string Label, string[] Keys, string Backdrop, string Border, string Sound, int Radius, float Glow, int Particles, bool Frost, double Hue, double SecHue, double Sat) FindBestArchetype(string norm, List<string> tokens)
        {
            int bestScore = 0;
            var best = default((string Label, string[] Keys, string Backdrop, string Border, string Sound, int Radius, float Glow, int Particles, bool Frost, double Hue, double SecHue, double Sat));

            foreach (var a in Archetypes)
            {
                int score = 0;
                foreach (var k in a.Keys)
                {
                    if (k.Contains(' ')) { if (norm.Contains(k, StringComparison.Ordinal)) score += 3; }
                    else if (tokens.Any(t => FuzzyWordMatch(t, k))) score += 2;
                }
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        private static bool HasDesignKeywords(string norm, List<string> tokens)
        {
            if (FindColorsWithNegation(norm, tokens).Positive.Count > 0) return true;
            if (FindBestArchetype(norm, tokens).Label != null) return true;
            return ContainsPhrase(norm, "tema", "renk", "arka plan", "kose", "parlama", "koyu", "parlak", "seffaf", "opak", "parcacik", "yazi", "goz", "izgara", "dalga", "kristal", "rastgele", "yumusat", "karart", "aydinlat", "yuvarla", "keskin", "zevkime");
        }

        private static string DetectNavigationIntent(string norm)
        {
            if (!ContainsPhrase(norm, "git", "ac", "goster", "gec", "don", "sayfa")) return string.Empty;
            if (ContainsPhrase(norm, "ana ekran", "anasayfa", "basa don")) return "ana-ekran";
            if (ContainsPhrase(norm, "istek liste", "wishlist")) return "kaydedilenler:istek-listesi";
            if (ContainsPhrase(norm, "kaydedilen", "gecmis tema")) return "kaydedilenler:ozellestirme";
            if (ContainsPhrase(norm, "kutuphane", "kitaplik")) return "ana-ekran:kutuphane";
            if (ContainsPhrase(norm, "yama not", "guncelleme not")) return "ana-ekran:yama-notlari";
            if (ContainsPhrase(norm, "yayimla", "paketle")) return "usb-master:yayimla";
            if (ContainsPhrase(norm, "usb master", "usb sayfa")) return "usb-master:usb-master";
            if (ContainsPhrase(norm, "oyunlar", "oyun magaza")) return "oyunlar:magaza";
            if (ContainsPhrase(norm, "uygulamalar", "uygulama magaza")) return "uygulamalar:magaza";
            if (ContainsPhrase(norm, "konsol", "norixium", "kaynak kod", "motor")) return "norix-store:norix-store";
            if (ContainsPhrase(norm, "studyo", "manuel ozellestir")) return "norix-store:ozellestirme";
            if (ContainsPhrase(norm, "sistem ayar")) return "ayarlar:sistem";
            if (ContainsPhrase(norm, "ayarlar", "ozellestirme")) return "ayarlar:ozellestirme";
            return string.Empty;
        }

        private static string DescribeNavTarget(string nav) => nav switch
        {
            "ana-ekran" => "Ana Ekran",
            "kaydedilenler:istek-listesi" => "Kaydedilenler / İstek Listesi",
            "kaydedilenler:ozellestirme" => "Kaydedilenler / Özelleştirme",
            "ana-ekran:kutuphane" => "Ana Ekran / Kütüphane & Kitaplık",
            "ana-ekran:yama-notlari" => "Yama Notları",
            "usb-master:yayimla" => "USB Master / Yayımla (.NRXPKG)",
            "usb-master:usb-master" => "USB Master & Yerel Wi-Fi",
            "oyunlar:magaza" => "Oyun Mağazası",
            "uygulamalar:magaza" => "Uygulama Mağazası",
            "norix-store:norix-store" => "Norixium Motor & Konsol",
            "norix-store:ozellestirme" => "Görünüm & Atmosfer Stüdyosu",
            "ayarlar:sistem" => "Sistem Ayarları",
            _ => "Ayarlar / Özelleştirme"
        };

        private static NorixAiItemInfo FindMentionedApp(string norm, List<NorixAiItemInfo> items)
        {
            if (items == null) return null;
            foreach (var it in items)
            {
                string nName = NormalizeTurkish(it.Name);
                string firstWord = nName.Split(' ')[0];
                if (norm.Contains(nName, StringComparison.Ordinal) ||
                    norm.Contains(NormalizeTurkish(it.AppId.Replace('-', ' ')), StringComparison.Ordinal) ||
                    (firstWord.Length >= 4 && norm.Contains(firstWord, StringComparison.Ordinal)))
                    return it;
            }
            return null;
        }

        private static string ExtractSaveName(string raw)
        {
            var m1 = Regex.Match(raw, @"(?:bunu|temayı|temayi|ayarı|ayari)?\s*[""']?([A-Za-zÇĞİÖŞÜçğıöşü0-9 _\-]{2,32})[""']?\s+(?:diye|adıyla|adiyla|olarak|ismiyle)\s+kaydet", RegexOptions.IgnoreCase);
            if (m1.Success) return m1.Groups[1].Value.Trim();
            var m2 = Regex.Match(raw, @"kaydet\s*[:\-]\s*([A-Za-zÇĞİÖŞÜçğıöşü0-9 _\-]{2,32})", RegexOptions.IgnoreCase);
            if (m2.Success) return m2.Groups[1].Value.Trim();
            return null;
        }

        private static string ExtractNamedEntity(string raw, params string[] anchors)
        {
            var m = Regex.Match(raw, @"[:\-]\s*([A-Za-zÇĞİÖŞÜçğıöşü0-9 _\-]{2,32})");
            if (m.Success) return m.Groups[1].Value.Trim();
            foreach (var a in anchors)
            {
                var m2 = Regex.Match(raw, $@"([A-Za-zÇĞİÖŞÜçğıöşü0-9 _\-]{{2,28}})\s+(?:diye|adında|adinda)\s+{a}", RegexOptions.IgnoreCase);
                if (m2.Success) return m2.Groups[1].Value.Trim();
            }
            return null;
        }

        private static void UpdateUserProfile(NorixAiUserProfile profile, NorixAiStyleRecommendation design)
        {
            if (profile == null || design == null) return;
            profile.PreferredHues.Add(design.PrimaryHue);
            while (profile.PreferredHues.Count > 16) profile.PreferredHues.RemoveAt(0);
            profile.PreferredGlow = (profile.PreferredGlow * 0.7f) + (design.GlowStrength * 0.3f);
            profile.PreferredRadius = (int)Math.Round(profile.PreferredRadius * 0.7 + design.CornerRadius * 0.3);
            if (design.GlowStrength <= 0.56f) profile.PrefersCalmEyeComfort = true;
            profile.LastIntent = design.Title;
        }

        private static double HueDistance(double a, double b)
        {
            double d = Math.Abs(((a - b) % 360.0 + 360.0) % 360.0);
            return Math.Min(d, 360.0 - d);
        }

        private static double LerpHue(double a, double b, double t)
        {
            double diff = ((b - a + 540.0) % 360.0) - 180.0;
            return ((a + diff * t) % 360.0 + 360.0) % 360.0;
        }

        private static string PickBorderForHue(double hue, double sat)
        {
            if (sat < 0.22) return "Mat Titanyum";
            if (hue < 25 || hue > 340) return "Kızıl Çelik";
            if (hue >= 25 && hue < 65) return "Sıcak Altın";
            if (hue >= 120 && hue < 175) return "Zümrüt Alaşım";
            if (hue >= 175 && hue < 230) return "Buzul Kristal";
            return "Gece Karbonu";
        }

        public static double ComputeContrastForBase(double hue, double sat, double baseL)
        {
            var (r, g, b) = HslToRgb(hue, Math.Min(0.36, sat * 0.56), baseL + 0.050);
            double bgLum = RelativeLuminance(r, g, b);
            double fgLum = RelativeLuminance(244, 247, 252);
            return (Math.Max(bgLum, fgLum) + 0.05) / (Math.Min(bgLum, fgLum) + 0.05);
        }

        private static double RelativeLuminance(byte r, byte g, byte b)
        {
            static double Lin(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
        }

        public static (byte R, byte G, byte B) HslToRgb(double h, double s, double l)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            s = Math.Clamp(s, 0.0, 1.0);
            l = Math.Clamp(l, 0.0, 1.0);
            double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = l - c / 2.0;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return ((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        public static (byte R, byte G, byte B) ClampForEyeComfort(byte r, byte g, byte b, bool isBackground)
        {
            double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            if (isBackground && lum > 0.16)
            {
                double factor = 0.13 / Math.Max(0.01, lum);
                return ((byte)(r * factor), (byte)(g * factor), (byte)(b * factor));
            }
            if (!isBackground && lum > 0.80)
            {
                double factor = 0.76 / lum;
                return ((byte)(r * factor), (byte)(g * factor), (byte)(b * factor));
            }
            if (!isBackground && lum < 0.25)
                return ((byte)Math.Min(255, r + 48), (byte)Math.Min(255, g + 48), (byte)Math.Min(255, b + 48));
            return (r, g, b);
        }

        public static (double H, double S, double L) RgbToHsl(byte r, byte g, byte b)
        {
            double rd = r / 255.0, gd = g / 255.0, bd = b / 255.0;
            double max = Math.Max(rd, Math.Max(gd, bd));
            double min = Math.Min(rd, Math.Min(gd, bd));
            double h = 0, s, l = (max + min) / 2.0;
            double d = max - min;
            if (d < 0.0001) { h = 0; s = 0; }
            else
            {
                s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
                if (max == rd) h = ((gd - bd) / d + (gd < bd ? 6 : 0)) * 60.0;
                else if (max == gd) h = ((bd - rd) / d + 2) * 60.0;
                else h = ((rd - gd) / d + 4) * 60.0;
            }
            return (h, s, l);
        }
    }
}
