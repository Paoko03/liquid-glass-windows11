# Quita el aspecto: desactiva los mods, restaura tus ajustes y el ayudante.
# Windhawk queda instalado (se quita desde Configuracion > Aplicaciones).
$ErrorActionPreference = 'Stop'
$config = Get-Content (Join-Path $PSScriptRoot 'ajustes.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$commands = foreach ($mod in $config.mods) {
    "`$k = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods\$($mod.id)'; if (Test-Path `$k) { Set-ItemProperty `$k Disabled 1 -Type DWord }"
}
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($commands -join "`n"))
Start-Process powershell.exe -Verb RunAs -Wait -ArgumentList '-NoProfile', '-EncodedCommand', $encoded

$home2 = Join-Path $env:USERPROFILE 'LiquidGlass'
$exe = Join-Path $home2 'AutoOcultar.exe'
if (Test-Path $exe) { & $exe /detener }
Remove-Item (Join-Path ([Environment]::GetFolderPath('Startup')) 'LiquidGlass auto-ocultar.lnk') -ErrorAction SilentlyContinue

$previous = Join-Path $home2 'antes.json'
if (Test-Path $previous) {
    foreach ($v in (Get-Content $previous -Raw -Encoding UTF8 | ConvertFrom-Json)) {
        if ($null -eq $v.valor) { Remove-ItemProperty $v.ruta -Name $v.nombre -ErrorAction SilentlyContinue }
        else { Set-ItemProperty $v.ruta -Name $v.nombre -Value $v.valor -Type DWord }
    }
}
'Desinstalado. Cierra sesion y vuelve a entrar.'
