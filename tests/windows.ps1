param([string]$Installer, [string]$Version)
$ErrorActionPreference = 'Stop'

# --== PATHS ==--
$app = Join-Path $env:LOCALAPPDATA 'Programs\AFK Notifier'
$exe = Join-Path $app 'AFKNotifier.exe'
$data = Join-Path $env:LOCALAPPDATA 'AFK Notifier'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'AFK Notifier.lnk'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B7C41E52-9D06-4A3B-A1F8-63E2D05C7A94}_is1'
$setup = (Resolve-Path $Installer).Path
New-Item -ItemType Directory -Force shots | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

# --== HELPERS ==--
# -= Stop on the first thing that is wrong =-
function Check($ok, $what) {
    if (-not $ok) { Shot 'failed'; throw "FAILED: $what" }
    Write-Host "ok  $what"
}

# -= Picture of the whole screen =-
function Shot($name) {
    $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $i = New-Object Drawing.Bitmap $b.Width, $b.Height
    $g = [Drawing.Graphics]::FromImage($i)
    $g.CopyFromScreen(0, 0, 0, 0, $i.Size)
    $i.Save("$pwd\shots\$name.png")
}

# -= Wait until something is true =-
function Until($test, $seconds = 40) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) { if (& $test) { return $true }; Start-Sleep -Milliseconds 300 }
    return $false
}

# -= Running copy with its window up =-
function Window { Get-Process AFKNotifier -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } }

function Install {
    $p = Start-Process $setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait
    Check ($p.ExitCode -eq 0) "installer exits with 0 (got $($p.ExitCode))"
}

# --== SETUP WINDOW ==--
$p = Start-Process $setup -PassThru
Start-Sleep 5
Shot 'setup'
Get-Process | Where-Object { $_.Name -like 'AFK-Notifier Installer*' } | Stop-Process -Force

# --== INSTALL OVER AN OLD COPY ==--
New-Item -ItemType Directory -Force $app | Out-Null
Set-Content (Join-Path $app 'leftover.dll') 'old'
Install
Check (-not (Test-Path (Join-Path $app 'leftover.dll'))) 'old files are gone'
foreach ($f in 'AFKNotifier.exe', 'AFKNotifier.Updater.exe', 'RecognizerWorker\AFKNotifier.RecognizerWorker.exe', 'RecognizerWorker\libvosk.dll', 'Fonts\3270-Regular.ttf') {
    Check (Test-Path (Join-Path $app $f)) "$f is installed"
}
Check ((New-Object -ComObject WScript.Shell).CreateShortcut($link).TargetPath -eq $exe) 'Start Menu shortcut opens the app'
Check ((Get-ItemProperty $key).DisplayVersion -eq $Version) "Installed apps lists $Version"

# --== START ==--
Set-ItemProperty $key DisplayVersion '0.0.1'
Start-Process $link
Check (Until { Window }) 'the app opens from the shortcut'
Start-Sleep 4
Shot 'app'
Check ((Get-ItemProperty $key).DisplayVersion -eq $Version) 'the app corrects the listed version after an update'

# --== INSTALL WHILE RUNNING ==--
Install
Check (-not (Get-Process AFKNotifier -ErrorAction SilentlyContinue)) 'the installer closes a running copy'

# --== THE APP'S OWN UPDATER ==--
$from = Join-Path $env:TEMP 'afk-update\payload'
New-Item -ItemType Directory -Force $from | Out-Null
Copy-Item "$app\*" $from -Recurse -Exclude 'unins*'
Set-Content (Join-Path $from 'updated.txt') 'new'
$updater = Join-Path $env:TEMP 'afk-updater.exe'
Copy-Item (Join-Path $app 'AFKNotifier.Updater.exe') $updater
Start-Process $updater "--pid 999999 --source `"$from`" --target `"$app`" --exe `"$exe`"" -Wait:$false
Check (Until { Window }) 'the updater starts the app again'
Check (Test-Path (Join-Path $app 'updated.txt')) 'the updater can write to the install folder'

# --== UNINSTALL ==--
New-Item -ItemType Directory -Force $data | Out-Null
Set-Content (Join-Path $data 'keep.txt') 'mine'
$un = (Get-ItemProperty $key).UninstallString.Trim('"')
Start-Process $un '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait
Check (Until { -not (Test-Path $app) }) 'uninstall removes the folder, updated files too'
Check (-not (Test-Path $key)) 'uninstall removes the Installed apps entry'
Check (-not (Test-Path $link)) 'uninstall removes the shortcut'
Check (Test-Path (Join-Path $data 'keep.txt')) 'uninstall keeps the settings'
