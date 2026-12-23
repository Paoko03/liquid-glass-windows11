# Quita el aspecto: desactiva los mods, restaura tus ajustes y el ayudante.
# Windhawk queda instalado (se quita desde Configuracion > Aplicaciones).
$ErrorActionPreference = 'Stop'
$config = Get-Content (Join-Path $PSScriptRoot 'ajustes.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$data = Join-Path $env:ProgramData 'Windhawk'

# Se borran los ajustes de estos mods (con copia) para que al importar la copia anterior no se mezclen
$commands = @(
    "`$ErrorActionPreference = 'Stop'"
    "if (Test-Path 'HKLM:\SOFTWARE\Windhawk\Engine\Mods') { reg export 'HKLM\SOFTWARE\Windhawk\Engine\Mods' '$data\copia-al-desinstalar-$(Get-Date -Format yyyyMMdd-HHmmss).reg' /y | Out-Null; if (`$LASTEXITCODE) { exit 1 } }"
    foreach ($mod in $config.mods) {
        "`$k = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods\$($mod.id)'; if (Test-Path `$k) { Set-ItemProperty `$k Disabled 1 -Type DWord; Remove-Item `"`$k\Settings`" -Recurse -ErrorAction SilentlyContinue }"
    }
    'exit 0'
)
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($commands -join "`n"))
# Si se cancela el permiso, el resto se restaura igual
$modsOff = $false
try {
    $admin = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList '-NoProfile', '-EncodedCommand', $encoded
    $modsOff = $admin.ExitCode -eq 0
} catch { Write-Host $_ -ForegroundColor Red }

$home2 = Join-Path $env:USERPROFILE 'LiquidGlass'
$exe = Join-Path $home2 'AutoOcultar.exe'
if (Test-Path $exe) { & $exe /detener }
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'LiquidGlass auto-ocultar.lnk') -ErrorAction SilentlyContinue
Remove-Item (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ocultar barra.lnk') -ErrorAction SilentlyContinue
Unregister-ScheduledTask -TaskName 'LiquidGlass barra' -Confirm:$false -ErrorAction SilentlyContinue

$previous = Join-Path $home2 'antes.json'
if (Test-Path $previous) {
    foreach ($v in (Get-Content $previous -Raw -Encoding UTF8 | ConvertFrom-Json)) {
        if ($null -eq $v.valor) { Remove-ItemProperty $v.ruta -Name $v.nombre -ErrorAction SilentlyContinue }
        else { Set-ItemProperty $v.ruta -Name $v.nombre -Value $v.valor -Type DWord }
    }
}

if (-not $modsOff) {
    Write-Host 'Tus ajustes se restauraron, pero los mods siguen activos: falto el permiso de administrador. Vuelve a ejecutar Desinstalar.cmd y aceptalo.' -ForegroundColor Yellow
    return
}
# La primera copia es la de antes de instalar Liquid Glass
$backup = Get-ChildItem $data -Filter 'copia-antes-LiquidGlass-*.reg' -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -First 1
if ($backup) { "Si ya usabas Windhawk, para recuperar los ajustes anteriores de tus mods abre: $($backup.FullName)" }
'Desinstalado. Cierra sesion y vuelve a entrar.'
