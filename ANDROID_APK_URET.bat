@echo off
chcp 65001 >nul
title NORIX STORE Android APK Uretici (Nori v1.2.3)
echo Android NORIX STORE v5.7.0.1 (Nori v1.2.3) .APK paketi derleniyor...
echo (Not: Ilk seferde .NET 8 Android workload kurulu degilse asagidaki komutu Yonetici CMD'de calistir:
echo   dotnet workload install android)
echo.
dotnet publish Norix.Store.Android\Norix.Store.Android.csproj -c Release -f net8.0-android -o .\Cikti-Android-APK
if errorlevel 1 (
  echo.
  echo [BILGI] Yerel PC'de Android SDK/Workload kurulu degilse:
  echo   1) Yonetici CMD ile 'dotnet workload install android' kurup tekrar dene, VEYA
  echo   2) Bu klasoru GitHub'a yukle -> .github\workflows\build-norix-android-apk.yml otomatik APK uretir!
  echo   3) APK kurmadan hemen denemek icin PC'de NORIX LAUNCHER -> USB Master'dan Wi-Fi'yi baslatip
  echo      telefon tarayicisindan http://PC-IP:4646 adresini ac!
  pause
  exit /b 1
)
echo.
echo [HAZIR!] Cikti-Android-APK klasorundeki *-Signed.apk dosyasini Android telefonuna atip kurabilirsin!
pause
exit /b 0
