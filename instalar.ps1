# Instala el aspecto Liquid Glass. Se ejecuta como usuario normal (doble clic en
# Instalar.cmd); solo la parte de Windhawk pide permiso de administrador.
$ErrorActionPreference = 'Stop'

# Smart App Control bloquea los mods y AutoOcultar.exe porque se compilan aqui, sin firma.
# Va primero y solo con cmdlets: con el control activo PowerShell queda restringido.
$policy = Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue
if ($policy.VerifiedAndReputablePolicyState -eq 1) {
    throw 'Smart App Control esta activado y bloquearia los mods. No se cambio nada. Lee "Smart App Control" en README.md.'
}
if ($policy.VerifiedAndReputablePolicyState -eq 2) {
    Write-Host 'Aviso: Smart App Control esta en evaluacion. Si Windows lo activa mas adelante, bloqueara los mods.' -ForegroundColor Yellow
}

$build = [Environment]::OSVersion.Version.Build
if ($build -lt 22000) { throw "Hace falta Windows 11 (este equipo es la compilacion $build)." }
if ($env:PROCESSOR_ARCHITECTURE -ne 'AMD64') { throw 'Solo esta preparado para equipos x64.' }

'1/3  Windhawk y mods (acepta el permiso de administrador)'
$admin = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command',
    "try { & '$($PSScriptRoot -replace "'", "''")\mods.ps1'; Start-Sleep 3; exit 0 } catch { Write-Host `$_ -ForegroundColor Red; Read-Host 'Pulsa Enter para cerrar'; exit 1 }"
if ($admin.ExitCode -ne 0) { throw 'No se instalaron los mods.' }

'2/3  Ajustes de tu usuario'
$home2 = Join-Path $env:USERPROFILE 'LiquidGlass'
New-Item -ItemType Directory -Force $home2 | Out-Null
$personalize = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$search = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Search'
$values = @(
    @($personalize, 'AppsUseLightTheme', 1),
    @($personalize, 'SystemUsesLightTheme', 0),
    @($personalize, 'EnableTransparency', 1),
    @($search, 'SearchboxTaskbarMode', 1)
)
# Guarda como estaba antes, solo la primera vez, para poder desinstalar
$previous = Join-Path $home2 'antes.json'
if (-not (Test-Path $previous)) {
    $saved = @(foreach ($v in $values) { @{ ruta = $v[0]; nombre = $v[1]; valor = (Get-ItemProperty $v[0] -ErrorAction SilentlyContinue).($v[1]) } })
    ConvertTo-Json -InputObject $saved | Set-Content $previous -Encoding UTF8
}
foreach ($v in $values) {
    if (-not (Test-Path $v[0])) { New-Item $v[0] -Force | Out-Null }
    Set-ItemProperty $v[0] -Name $v[1] -Value $v[2] -Type DWord
}

'3/3  Ocultar la barra al maximizar'
Copy-Item (Join-Path $PSScriptRoot 'AutoOcultar.cs'), (Join-Path $PSScriptRoot 'instalar-auto-ocultar.ps1') $home2 -Force
& (Join-Path $home2 'instalar-auto-ocultar.ps1')

''
'Listo. Cierra sesion y vuelve a entrar para que se vea todo.'
