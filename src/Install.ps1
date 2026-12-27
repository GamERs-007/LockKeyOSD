$ErrorActionPreference='Stop'
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
$p=New-Object Security.Principal.WindowsPrincipal($id)
if (-not $p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell.exe -Verb RunAs -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File',('"' + $PSCommandPath + '"'))
    exit
}
$dir=Join-Path $env:ProgramFiles 'LockKeyOSD'
$stateFile=Join-Path $dir 'install-state.json'
$taskName='LockKeyOSD-v3-Logon'
$runPath='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$oldExe=Join-Path $env:LOCALAPPDATA 'NumLockOSD\NumLockOSD.exe'
$prefs=Join-Path $env:LOCALAPPDATA 'NumLockOSD\settings.ini'
try {
    Write-Host 'FN = combined app, elevated logon task, disable Shell Hardware Detection (AutoPlay / some scan notifications).'
    Write-Host 'OSD = ordinary lock-key OSD only; no service changes, limited logon task.'
    $mode=Read-Host 'Type FN or OSD to install (anything else cancels)'
    if ($mode -cne 'FN' -and $mode -cne 'OSD') { exit }
    if (Get-Process NumLockOSD,Fn12Bridge -ErrorAction SilentlyContinue) { throw 'Exit both previous apps from their tray menus first.' }
    if (Get-ScheduledTask -TaskName 'Fn12Bridge-Logon' -ErrorAction SilentlyContinue) { throw 'Uninstall the previous standalone Fn12Bridge first using its Uninstall.cmd.' }
    if (Test-Path $dir) { throw 'Program Files\LockKeyOSD exists. Uninstall the previous v3 install first.' }
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) { throw 'A task already uses this name. No task was overwritten.' }
    $old=(Get-ItemProperty -LiteralPath $runPath -Name NumLockOSD -ErrorAction SilentlyContinue).NumLockOSD
    if ($old -and $old -ine ('"'+$oldExe+'" --background') -and $old -ine ('"'+$oldExe+'"') -and $old -ine $oldExe) {
        throw 'An unfamiliar legacy startup value exists. No changes were made.'
    }
    $svc=Get-Service ShellHWDetection
    $reg=Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\ShellHWDetection'
    $state=@{ Fn=($mode -eq 'FN'); Start=[int]$reg.Start; DelayedAutoStart=[int]$reg.DelayedAutoStart; WasRunning=($svc.Status -eq 'Running'); LegacyRun=$old; InstalledUser=$id.Name }
    try {
        $packagedExe = Join-Path $PSScriptRoot 'NumLockOSD.exe'
        if (Test-Path -LiteralPath $packagedExe) {
            New-Item -ItemType Directory -Path $dir | Out-Null
            Copy-Item -LiteralPath $packagedExe -Destination (Join-Path $dir 'NumLockOSD.exe')
        } else {
            & (Join-Path $PSScriptRoot 'Build.ps1') -OutputDirectory $dir
        }
    } catch {
        $partial=Join-Path $dir 'NumLockOSD.exe'
        if (Test-Path $partial) { Remove-Item $partial -ErrorAction SilentlyContinue }
        if ((Test-Path $dir) -and -not (Get-ChildItem $dir -Force)) { Remove-Item $dir }
        throw
    }
    $state | ConvertTo-Json | Set-Content $stateFile -Encoding UTF8
    try {
        if ($mode -eq 'FN') {
            Stop-Service ShellHWDetection
            $svc.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
            Set-Service ShellHWDetection -StartupType Disabled
        }
        New-Item -ItemType Directory -Path (Split-Path $prefs) -Force | Out-Null
        $lines=@()
        if(Test-Path $prefs){ $lines=@(Get-Content $prefs | Where-Object { $_ -notmatch '^Fn12=' }) }
        $lines += 'Fn12=' + [int]($mode -eq 'FN')
        Set-Content $prefs -Value $lines -Encoding UTF8
        if ($old) { Remove-ItemProperty -LiteralPath $runPath -Name NumLockOSD }
        $action=New-ScheduledTaskAction -Execute (Join-Path $dir 'NumLockOSD.exe') -Argument '--background'
        $trigger=New-ScheduledTaskTrigger -AtLogOn -User $id.Name
        $level=if($mode -eq 'FN'){'Highest'}else{'Limited'}
        $taskPrincipal=New-ScheduledTaskPrincipal -UserId $id.Name -LogonType Interactive -RunLevel $level
        $settings=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew
        Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $taskPrincipal -Settings $settings | Out-Null
        Start-ScheduledTask -TaskName $taskName
        Write-Host 'Installed. Open settings by double-clicking the tray icon. Test after restarting Windows.'
    } catch {
        Write-Host 'Partial installation. Run Uninstall-LockKeyOSD.cmd to restore recorded settings.' -ForegroundColor Yellow
        throw
    }
} catch { Write-Host $_ -ForegroundColor Red; exit 1 }
finally { Read-Host 'Press Enter to close' }
