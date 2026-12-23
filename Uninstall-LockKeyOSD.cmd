@echo off
setlocal EnableExtensions
title Lock Key OSD - Uninstall
echo This removes NumLock OSD 1.0 and Lock Key OSD 2.0.
echo It closes the app, clears its startup entry and removes its own files.
echo Other apps and files will not be removed.
echo.
choice /C YN /N /M "Continue? [Y/N] "
if errorlevel 2 exit /b 0
if not errorlevel 1 exit /b 0
echo.
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -Command "$ErrorActionPreference='Stop'; try { $dir=Join-Path $env:LOCALAPPDATA 'NumLockOSD'; $exe=Join-Path $dir 'NumLockOSD.exe'; $run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $expected1=[string][char]34+$exe+[char]34; $expected2=$expected1+' --background'; $v=Get-ItemProperty -LiteralPath $run -Name 'NumLockOSD' -ErrorAction SilentlyContinue; $ownsEntry=$null -eq $v -or $v.NumLockOSD -ieq $expected1 -or $v.NumLockOSD -ieq $expected2 -or $v.NumLockOSD -ieq $exe; if (-not $ownsEntry) { throw 'An unfamiliar startup entry uses this name. Nothing was removed; please inspect it first.' }; $running=@(Get-Process -Name 'NumLockOSD' -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $exe }); foreach ($p in $running) { Stop-Process -Id $p.Id -Force -ErrorAction Stop; if (-not $p.WaitForExit(5000)) { throw 'Could not stop Lock Key OSD. Exit it from the tray and try again.' } }; if ($null -ne $v) { Remove-ItemProperty -LiteralPath $run -Name 'NumLockOSD' -ErrorAction Stop }; $approved='HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'; if ($null -ne (Get-ItemProperty -LiteralPath $approved -Name 'NumLockOSD' -ErrorAction SilentlyContinue)) { Remove-ItemProperty -LiteralPath $approved -Name 'NumLockOSD' -ErrorAction Stop }; foreach ($name in @('NumLockOSD.exe','NumLockOSD.new.exe','settings.ini')) { $path=Join-Path $dir $name; if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force -ErrorAction Stop } }; if (Test-Path -LiteralPath $dir -PathType Container) { if (@(Get-ChildItem -LiteralPath $dir -Force).Count -eq 0) { Remove-Item -LiteralPath $dir -ErrorAction Stop } else { Write-Host 'Other files in the app folder were left untouched.' } }; Write-Host 'Lock Key OSD has been removed.' -ForegroundColor Green; exit 0 } catch { Write-Host ('Uninstall stopped: '+$_.Exception.Message) -ForegroundColor Red; exit 1 }"
set "RESULT=%ERRORLEVEL%"
echo.
if not "%RESULT%"=="0" echo The uninstall did not finish. Review the error above.
pause
exit /b %RESULT%
