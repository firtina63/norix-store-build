@echo off
chcp 65001 >nul
title NORIX LAUNCHER v5.7.0.1 (Nori v1.2.3 OmniPlatform)
echo NORIX LAUNCHER v5.7.0.1 (Nori v1.2.3) derleniyor ve baslatiliyor...
dotnet run --project Norix.Launcher.PC\Norix.Launcher.PC.csproj
if errorlevel 1 (
  echo.
  echo [HATA] Baslatma sirasinda sorun olustu. .NET 8 Desktop SDK kurulu degilse:
  echo   winget install Microsoft.DotNet.SDK.8
  pause
)
