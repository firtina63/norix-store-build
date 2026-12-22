namespace Norix.Engine.Core
{
    /// <summary>
    /// Norix 4 basamaklı özel sürüm sistemi:
    /// - 1. Sayı (5): Kalıcı ana nesil (değişmez).
    /// - 2. Sayı (7): Ciddi / sert büyük güncellemeler (Nori v1.2.3 geçişi, NORIX LAUNCHER yeniden markalama, bağlı Android NORIX STORE).
    /// - 3. Sayı (0): Arayüz, ana ekran, buton düzeni ve orta ölçekli güncellemeler.
    /// - 4. Sayı (0): Normalde 0 iken gizlenir; kod sistemi, hata düzeltme veya hafif güncellemelerde görünür ve artar.
    /// </summary>
    public static class NorixVersion
    {
        public const int BaseGeneration = 5;
        public const int SeriousUpdate = 7;
        public const int FeatureUpdate = 0;
        public const int PatchOrHotfix = 1;

        public static string Display =>
            PatchOrHotfix > 0
                ? $"{BaseGeneration}.{SeriousUpdate}.{FeatureUpdate}.{PatchOrHotfix}"
                : $"{BaseGeneration}.{SeriousUpdate}.{FeatureUpdate}";

        public static string Tag => "v" + Display;

        /// <summary>
        /// Sol üst logo altında yalnızca ortadaki iki sayıyı gösterir (örn. 7.0).
        /// </summary>
        public static string SidebarShortDisplay => $"{SeriousUpdate}.{FeatureUpdate}";
    }
}
