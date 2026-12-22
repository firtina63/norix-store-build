@echo off
chcp 65001 >nul
title NORIX LAUNCHER v5.7.0.1 Tek Parca EXE Uretici
echo NORIX LAUNCHER v5.7.0.1 (Nori v1.2.3) tek parca tasinabilir NorixLauncher.exe uretiliyor...
dotnet publish Norix.Launcher.PC\Norix.Launcher.PC.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\Cikti-PC-EXE
if errorlevel 1 (
  echo.
  echo [HATA] PC EXE uretimi basarisiz oldu!
  pause
  exit /b 1
)
echo.
echo [HAZIR!] Cikti-PC-EXE klasorundeki NorixLauncher.exe dosyasini calistirabilirsin.
pause
exit /b 0
