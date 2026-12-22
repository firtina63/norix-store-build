# NORIX LAUNCHER (PC) + NORIX STORE (Android) — v5.7.0.1 (Nori v1.2.3)

## 1. PC — NORIX LAUNCHER
* Doğrudan açmak için **`CALISTIR_PC.bat`** dosyasına çift tıkla.
* Taşınabilir tek parça `NorixLauncher.exe` üretmek için **`TEK_EXE_URET_PC.bat`** çalıştır.
* Nori v1.2.3 çekirdek testlerini doğrulamak için **`NORI_123_TEST_ET.bat`** çalıştır.

## 2. Android — NORIX STORE (.APK Üretimi)
* **Yöntem A (GitHub Actions — Kurulumsuz):** Bu klasörü özel bir GitHub deposuna yükle. `.github/workflows/build-norix-android-apk.yml` otomatik çalışıp **`NorixStore-Android-v5.7.0.1-APK`** olarak imzalı `.apk` dosyasını indirilebilir halde üretir.
* **Yöntem B (Yerel PC):** Yönetici komut isteminde `dotnet workload install android` kurduktan sonra **`ANDROID_APK_URET.bat`** dosyasına çift tıkla (`Cikti-Android-APK` klasörüne imzalı `.apk` çıkar).
* **Yöntem C (APK Kurmadan Anında Test):** PC'de **NORIX LAUNCHER** → sol alttaki **NORIX-MASTER** → **Yerel Wi-Fi Sunucusunu Başlat** dediğinde ekranda yazan `http://192.168.x.x:4646` adresini telefon tarayıcısından açarak bağlı Norix Store arayüzünü anında kullanabilirsin.

## 3. PC ↔ Android Eşitleme
* PC'de **NORIX LAUNCHER** Wi-Fi sunucusunu başlat.
* Android'de **NORIX STORE** → **Bağlantı** sekmesinden **Wi-Fi'de PC Ara** (otomatik Nori UDP keşfi) veya PC IP adresini yazıp **Bağlan** de.
* Tek tıkla PC'de yayımladığın `.apk` oyun/uygulamalarını indirip kurabilir, aynı **Norix Hesap Kodu** ile tema ve istek listeni iki cihaz arasında eşitleyebilirsin.
