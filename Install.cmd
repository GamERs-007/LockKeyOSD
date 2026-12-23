@echo off
setlocal EnableExtensions
title Lock Key OSD - Install
set "SOURCE=%~dp0NumLockOSD.exe"
set "APPDIR=%LOCALAPPDATA%\NumLockOSD"
set "OUTPUT=%APPDIR%\NumLockOSD.exe"
if not exist "%SOURCE%" (
    echo NumLockOSD.exe was not found. Extract the complete Windows release ZIP first.
    pause
    exit /b 1
)
if /I "%SOURCE%"=="%OUTPUT%" goto RUN
if not exist "%APPDIR%" mkdir "%APPDIR%"
if not exist "%APPDIR%" (
    echo Could not create the app folder.
    pause
    exit /b 1
)
echo Installing Lock Key OSD...
copy /Y "%SOURCE%" "%APPDIR%\NumLockOSD.new.exe" >nul
if errorlevel 1 (
    echo Unable to copy the application.
    pause
    exit /b 1
)
move /Y "%APPDIR%\NumLockOSD.new.exe" "%OUTPUT%" >nul
if errorlevel 1 (
    echo Close any running version from its tray menu, then run Install.cmd again.
    pause
    exit /b 1
)
:RUN
start "" "%OUTPUT%"
exit /b 0
