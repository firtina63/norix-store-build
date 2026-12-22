# Norixium (Nori) v1.2.1 OmniPlatform — .NET 8 + OpenTK 4.9.4 + C++20 (GLFW/GLAD) + Godot 4.8 (C#)

Tek bir ortak sıfır-NuGet motor çekirdeğini **dört farklı yürütme/render katmanıyla** (Windows Native WGL/WPF, Çapraz Platform OpenTK 4.9.4, Saf C++20 + GLFW 3.4 + GLAD ve Godot 4.8 .NET Forward+) birleştiren **Norixium (Nori) v1.2.1 OmniPlatform** mimarisi.

## 4 Yürütme Modu — Tek Çekirdek
1. **Çevrimdışı Sıfır-NuGet Çekirdek (`Norixium.CoreOnly.sln`, 11 proje + 26/26 test):** `Abstractions`, `Core`, `Physics`, `Network`, `HybridAI`, `Voxel`, `NativeBridge`, `RHI`, `Audio`, `Shell`, `Tests`.
2. **Çapraz Platform OpenTK 4.9.4 (`Norixium.sln`, 13 proje):** `Norixium.Platform.OpenTK` + gün/gece atmosferli ve C++20 hızlandırmalı oynanabilir `samples/Nori.VoxelSandbox`.
3. **C++20 Native Core + GLFW/GLAD (`native/CMakeLists.txt`):**
   - `norixium_native_core` (`DLL`/`.so`/`.dylib`): C# `Norixium.NativeBridge` tarafından otomatik yüklenen sıfır-GC C++20 arazi, gürültü ve 3B DDA hızlandırıcısı (yoksa güvenli C# yedek çalışır).
   - `norixium_native_tests`: C++20 native çekirdek birim testi.
   - `NoriCppEngine`: Aynı C++20 çekirdeği, 16 blok türü, 18 katmanlı `GL_TEXTURE_2D_ARRAY`, gün/gece döngüsü, köşe AO ve 60 Hz Swept AABB fiziği kullanan bağımsız C++20 + GLFW 3.4 + GLAD motoru.
4. **Godot 4.8 .NET / C# (`godot/Nori.Godot4/project.godot`):** Kod kopyalamadan doğrudan `Norixium.Core`, `Norixium.Physics`, `Norixium.Voxel`, `Norixium.NativeBridge`, `Norixium.Network` ve `Norixium.HybridAI` projelerine bağlanan tam Godot 4.8 Forward+ projesi (`VoxelAtlasPacker` 5×4 RGBA8 atlas + CCW→CW `ArrayMesh` + `ProceduralSkyMaterial` + gölgeli `DirectionalLight3D` + `NorixiumVault`/`RegionArchive` kaydı).

## v1.2.1 Yenilikleri (v1.2'nin Tüm Özellikleri Korunarak)
- **`Norixium.NativeBridge` (`net8.0`, Sıfır NuGet):** `norixium_native_core` için C ABI P/Invoke köprüsü + otomatik C# fallback.
- **`VoxelAtmosphere`:** OpenTK, C++20 ve Godot 4 arasında ortak gün/gece saati, güneş yönü, gökyüzü/sis renkleri (`T`: saat önayarı, `Shift+T`: otomatik döngü).
- **`VoxelAtlasPacker`:** 18 katmanlı prosedürel dokuları 5×4 top-down RGBA8 atlasa paketler ve OpenGL CCW indekslerini Godot 4 CW sarımına çevirir.
- **26 Otomatik Test (`Norixium.Tests`):** v1.2'deki 22 teste ek olarak `NativeBridge`, `VoxelAtlasPacker`/CW dönüşümü, `VoxelAtmosphere` ve çoklu platform bütünlüğü testleri.

## Hızlı Başlatma
- **Çekirdek + 26/26 Test (Windows):** `Derle_ve_Dogrula.bat`
- **OpenTK 4.9.4 3B Voxel Sandbox:** `Baslat_VoxelSandbox.bat` (Linux/macOS: `./build_and_run_sandbox.sh`)
- **C++20 Native Core DLL + GLFW/GLAD Motor:** `Derle_Cpp20_Native.bat` (Linux/macOS: `./build_cpp20_native.sh`)
- **Godot 4.8 (.NET / C#):** Godot 4.8 .NET Editörü → Import → `godot/Nori.Godot4/project.godot` → Build → **F5**


## v1.2.2 Birlesik Yenilikler (OmniPlatform v6 + ApexStudio v1.2 Tam Birlesim)
- **Hunyuan3D Ailesi + 2K PBR + Retopoloji + 22-Kemikli Auto-Rig (`ai_sidecar/nori_3d_engine.py`, `NorixiumStudioPipeline.cs`, `NorixiumAutoRigger.cs`, `NorixiumMeshProcessor.cs`):** Tek uygulama halinde cok-acili `Hunyuan3D-2mv`, `Hunyuan3D-2.0 Pro (1.1B)`, `Hunyuan3D-2.1 (3.3B)`, 14-yonlu AO, Taubin puruzsuzlestirme, arka cikinti korumasi, 2K PBR paketi ve `.GLB`/`.OBJ`/`.STL` ciktilari korunup birlestirildi.
- **Tek Tik Baslatici (`BASLAT-NORI-1.2.bat` + `Norixium.StudioLauncher`):** C# .NET 8 masaustu penceresi ve yerel REST/Web sunucusunu tek komutla acar.
- **Ultra-HD 36 Heykel Parca & Prosedurel HDRI PMREM Yansima Motoru (`web_studio/puzzle-snap.js`, `web_studio/app.js`):** 1024x1024 PBR (Albedo + Bump + Roughness) dokular, 9 noktalı oluklu kılıc/yay geometrileri, prosedurel HDRI yansima ortami, yumusak zemin temas golgesi ve canli simsek/run/kristal animasyonlari dogrudan pakete gomuludur.

## v1.2.3 Sifir-Hata & 5-Yukseltme Surumu
- **Hata Sifirlama (6/6):** `Norixium.sln` & `Norixium.CoreOnly.sln` benzersiz Proje GUID'leri (`{D1000014}` StudioLauncher), 38/38 sirali otomatik test (`Norixium.Tests`, cift `using` temizlendi), tam `requirements-ai-cuda.txt`, yerel `web_studio/vendor/` cevrimdisi yukleyici, `Heykel Kil AO` vertexColors korumasi ve `loadGlbUrl` hata geri bildirimi.
- **Yukseltme 1 (%100 Cevrimdisi + 3B Gizmo + Birlesik `.GLB`):** `TransformControls` (W/E/R) + Raycaster tikla-sec + `Sokete Miknatisla` + sifir bagimlilikli `web_studio/glb-exporter.js` (tum sahneyi tek `.GLB` olarak birlestirir).
- **Yukseltme 2 (Gercek `xatlas` UV + `Zero123++` 360° AI Boyama):** `ai_sidecar/nori_3d_engine.py` icinde `xatlas_pbr_2k` ve `zero123_360` aktif hale getirildi.
- **Yukseltme 3 (Canli 22-Kemik Iskelet & Poz Onizleme):** `SkeletonHelper` + 5 canli poz (`A-Poz`, `T-Poz`, `Nefes`, `Yurume`, `Kilic Durusu`).
- **Yukseltme 4 (Tek Tik Godot 4 / VoxelSandbox Koprusu):** `/api/v1/studio/save-combined-glb` ve `/api/v1/studio/send-to-godot` ile `.GLB` + PBR paketini tek tikla `godot/Nori.Godot4/assets/models/` ve `samples/Nori.VoxelSandbox/assets/models/` icine aktarir.
- **Yukseltme 5 (Canli Materyal & Renk Ozellestirici):** 36 Ultra-HD heykel parca icin canli Ana Renk + Vurgu/Enerji secici ve 6 tek-tik tema onayari.
