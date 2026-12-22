@echo off
chcp 65001 >nul
title Nori v1.2.3 OmniPlatform Dogrulama Testi
echo Tum PC ve Nori v1.2.3 projeleri derleniyor...
dotnet build NorixLauncherPC.sln -c Release --nologo
if errorlevel 1 (
  echo [HATA] Derleme basarisiz oldu.
  pause
  exit /b 1
)
dotnet run --project Norixium\tests\Norixium.Tests\Norixium.Tests.csproj -c Release --no-build
pause
