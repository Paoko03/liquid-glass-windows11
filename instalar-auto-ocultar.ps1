# Compila AutoOcultar.cs con el compilador que trae Windows, lo deja para que arranque
# al iniciar sesion y lo abre. Sin administrador y sin instalar nada.
# Para quitarlo: AutoOcultar.exe /detener, borrar la tarea programada "LiquidGlass barra"
# y el acceso directo "Ocultar barra" del escritorio.
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'AutoOcultar.cs'
$exe = Join-Path $PSScriptRoot 'AutoOcultar.exe'
$startup = [Environment]::GetFolderPath('Startup')
$link = Join-Path $startup 'LiquidGlass auto-ocultar.lnk'

$csc = @("$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
         "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw 'Falta .NET Framework 4 (csc.exe).' }

# Cierra la version anterior (el exe o el script) antes de sobrescribir
try { [void][Threading.EventWaitHandle]::OpenExisting('Local\LiquidGlass.AutoOcultar.Detener').Set() } catch { }
for ($i = 0; $i -lt 40 -and (Get-Process AutoOcultar -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
Start-Sleep -Milliseconds 500

& $csc /nologo /target:winexe /optimize+ "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll $source
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar AutoOcultar.cs' }

function Save-Shortcut($path, $arguments, $hotkey) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
    $shortcut.TargetPath = $exe
    $shortcut.Arguments = $arguments
    $shortcut.WorkingDirectory = $PSScriptRoot
    if ($hotkey) { $shortcut.Hotkey = $hotkey }
    $shortcut.Save()
}

# Windows abre los programas de la carpeta Inicio al final y de a uno (con muchos, tarda
# minutos). Una tarea programada parte apenas se inicia sesion.
$taskName = 'LiquidGlass barra'
$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
try {
    Register-ScheduledTask -TaskName $taskName -Force -ErrorAction Stop `
        -Action (New-ScheduledTaskAction -Execute $exe -WorkingDirectory $PSScriptRoot) `
        -Trigger (New-ScheduledTaskTrigger -AtLogOn -User $user) `
        -Principal (New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive) `
        -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit 0 -Priority 5 -MultipleInstances Queue) | Out-Null
    Remove-Item $link -ErrorAction SilentlyContinue
    $task = $true
} catch {
    "No se pudo crear la tarea programada ($_). Se usa la carpeta Inicio, que tarda mas."
    Save-Shortcut $link
    $task = $false
}
# Ctrl+Alt+H tambien oculta o muestra la barra
Save-Shortcut (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ocultar barra.lnk') '/alternar' 'Ctrl+Alt+H'

# El repintado del panel del Explorador ya no hace falta: lo cubre File Explorer Styler
Remove-Item (Join-Path $startup 'LiquidGlass explorador.lnk') -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object CommandLine -match 'explorador\.ps1"? -Vigilar' |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }

if ($task) { Start-ScheduledTask $taskName } else { Start-Process $exe }
"Instalado: $exe"
