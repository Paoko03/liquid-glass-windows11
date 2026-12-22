# Compila AutoOcultar.cs con el compilador que trae Windows, lo deja en el Inicio
# del usuario y lo arranca. Sin administrador y sin instalar nada.
# Para quitarlo: AutoOcultar.exe /detener  y borrar el acceso directo de shell:startup.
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
Start-Sleep -Seconds 1

& $csc /nologo /target:winexe /optimize+ "/out:$exe" /r:System.Windows.Forms.dll $source
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar AutoOcultar.cs' }

$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
$shortcut.TargetPath = $exe
$shortcut.Arguments = ''
$shortcut.WorkingDirectory = $PSScriptRoot
$shortcut.Save()

# El repintado del panel del Explorador ya no hace falta: lo cubre File Explorer Styler
Remove-Item (Join-Path $startup 'LiquidGlass explorador.lnk') -ErrorAction SilentlyContinue
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object CommandLine -match 'explorador\.ps1"? -Vigilar' |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }

Start-Process $exe
"Instalado: $exe"
