param([string]$OutputDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (-not (Test-Path $csc)) { throw 'Windows .NET Framework 4.x C# compiler not found.' }
$wpf = Join-Path $framework 'WPF'
$refs=@('/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.ServiceProcess.dll','/r:Microsoft.CSharp.dll',
 ('/r:'+(Join-Path $wpf 'UIAutomationClient.dll')),('/r:'+(Join-Path $wpf 'UIAutomationTypes.dll')),('/r:'+(Join-Path $wpf 'WindowsBase.dll')))
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$exe=Join-Path $OutputDirectory 'NumLockOSD.exe'
$src=@('NumLockOSD.cs','FnLockController.cs','Overlay.cs','ToastCoordinator.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $csc /nologo /target:winexe /platform:x64 /optimize+ ("/out:"+$exe) $refs $src
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exe)) { throw 'Build failed.' }
Write-Host "Built: $exe"
