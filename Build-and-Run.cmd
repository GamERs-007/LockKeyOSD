@echo off
setlocal EnableExtensions
title Lock Key OSD - Build and Run
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "SOURCE=%~dp0NumLockOSD.cs"
set "APPDIR=%LOCALAPPDATA%\NumLockOSD"
set "OUTPUT=%APPDIR%\NumLockOSD.exe"
if not exist "%CSC%" (
    echo Windows .NET Framework 4.x C# compiler was not found.
    echo This tool is intended for Windows 10 or 11, 64-bit.
    pause
    exit /b 1
)
if not exist "%SOURCE%" (
    echo Extract the entire ZIP first, then run this file again.
    pause
    exit /b 1
)
if not exist "%APPDIR%" mkdir "%APPDIR%"
if not exist "%APPDIR%" (
    echo Could not create the app folder.
    pause
    exit /b 1
)
echo Building the local Windows executable...
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:"%APPDIR%\NumLockOSD.new.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "%SOURCE%"
if errorlevel 1 (
    echo Build failed. No replacement was installed.
    pause
    exit /b 1
)
move /Y "%APPDIR%\NumLockOSD.new.exe" "%OUTPUT%" >nul
if errorlevel 1 (
    echo Could not replace the program. Exit the old OSD from its tray menu and rerun this file.
    pause
    exit /b 1
)
echo Ready. The settings window opens now. Double-click the L tray icon to reopen settings.
start "" "%OUTPUT%"
exit /b 0
