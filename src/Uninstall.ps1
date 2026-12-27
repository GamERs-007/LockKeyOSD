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
try {
    if (-not (Test-Path $stateFile)) { Write-Host 'No v3 install record. For portable testing, simply exit the tray app.'; exit }
    if ((Read-Host 'Type UNINSTALL to remove v3 and restore its previous settings') -cne 'UNINSTALL') {exit}
    $s=Get-Content $stateFile -Raw | ConvertFrom-Json
    if ($s.InstalledUser -ine $id.Name) { throw 'Run uninstall as the original installing user.' }
    if (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) {
        Stop-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
        Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
    }
    $exe=Join-Path $dir 'NumLockOSD.exe'
    Get-Process NumLockOSD -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $exe } | Stop-Process -ErrorAction SilentlyContinue
    if ($s.Fn) {
        switch ([int]$s.Start) {
            2 { Set-Service ShellHWDetection -StartupType Automatic
                if ([int]$s.DelayedAutoStart -eq 1) {
                    & sc.exe config ShellHWDetection start= delayed-auto | Out-Null
                    if ($LASTEXITCODE -ne 0) { throw 'Restore delayed startup failed.' }
                }
            }
            3 { Set-Service ShellHWDetection -StartupType Manual }
            4 { Set-Service ShellHWDetection -StartupType Disabled }
            default { throw 'Unexpected original service startup type.' }
        }
        if ([int]$s.Start -ne 4 -and ($s.WasRunning -or [int]$s.Start -eq 2)) { Start-Service ShellHWDetection }
    }
    if ($s.LegacyRun) {
        $present=(Get-ItemProperty -LiteralPath $runPath -Name NumLockOSD -ErrorAction SilentlyContinue).NumLockOSD
        if ($present -and $present -ine $s.LegacyRun) { Write-Host 'A new legacy startup entry exists; leaving it untouched.' }
        else { New-ItemProperty -LiteralPath $runPath -Name NumLockOSD -Value $s.LegacyRun -PropertyType String -Force | Out-Null }
    }
    if (Test-Path $exe) { Remove-Item $exe }
    Remove-Item $stateFile
    if (-not (Get-ChildItem $dir -Force)) { Remove-Item $dir }
    Write-Host 'Removed v3. Previous startup value restored where applicable; old app and preferences retained.'
} catch { Write-Host $_ -ForegroundColor Red; exit 1 }
finally { Read-Host 'Press Enter to close' }
