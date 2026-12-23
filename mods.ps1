# Parte que necesita administrador: instala Windhawk y sus mods. La llama instalar.ps1.
#   -Prueba <carpeta>  descarga y compila ahi, y escribe en HKCU\Software\LiquidGlassPrueba;
#                      no toca Windhawk ni el sistema.
param([string]$Prueba)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$config = Get-Content (Join-Path $PSScriptRoot 'ajustes.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$windhawk = Join-Path $env:ProgramFiles 'Windhawk'
$exe = Join-Path $windhawk 'windhawk.exe'

if (-not (Test-Path $exe)) {
    if ($Prueba) { throw 'La prueba necesita Windhawk instalado.' }
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        # En un Windows recien instalado winget existe, pero tarda en registrarse para el usuario
        'Registrando winget...'
        try { Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe } catch { Write-Host $_ }
    }
    if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
        throw 'No esta winget. Instala Windhawk desde https://windhawk.net y vuelve a ejecutar.'
    }
    'Instalando Windhawk...'
    winget install -e --id RamenSoftware.Windhawk --source winget --version $config.windhawk --silent --accept-package-agreements --accept-source-agreements
    $code = $LASTEXITCODE
    if (-not (Test-Path $exe)) {
        throw ('No se pudo instalar Windhawk (winget termino con el codigo 0x{0:X8}). Instala la version {1} desde https://windhawk.net y vuelve a ejecutar.' -f $code, $config.windhawk)
    }
    Start-Sleep 5
}

$ini = @{}
Get-Content (Join-Path $windhawk 'windhawk.ini') | ForEach-Object { if ($_ -match '^(\w+)=(.*)$') { $ini[$Matches[1]] = $Matches[2] } }
if ($ini.Portable -ne '0') { throw 'Este instalador no admite Windhawk portable.' }
function Resolve-Dir($p) { $p = [Environment]::ExpandEnvironmentVariables($p); if ([IO.Path]::IsPathRooted($p)) { $p } else { Join-Path $windhawk $p } }
$compiler = Resolve-Dir $ini.CompilerPath
$engine = Resolve-Dir $ini.EnginePath
$realData = Resolve-Dir $ini.AppDataPath
# Windhawk 2.0 no trae el compilador salvo que se pida al instalarlo
if (-not (Test-Path (Join-Path $compiler 'bin\clang++.exe'))) {
    throw 'Este Windhawk no tiene el compilador de mods. Agrega sus herramientas de desarrollo con el instalador de Windhawk y vuelve a ejecutar.'
}

if ($Prueba) {
    $data = $Prueba
    $hive = [Microsoft.Win32.Registry]::CurrentUser
    $enginePath = 'Software\LiquidGlassPrueba'
} else {
    $data = $realData
    $hive = [Microsoft.Win32.Registry]::LocalMachine
    $enginePath = 'SOFTWARE\Windhawk\Engine'
}
$modsPath = "$enginePath\Mods"
$dllDir = Join-Path $data 'Engine\Mods\64'
$srcDir = Join-Path $data 'ModsSource'
New-Item -ItemType Directory -Force $dllDir, $srcDir | Out-Null

# Bibliotecas que los mods compilados necesitan junto a ellos
foreach ($lib in @(@('libc++.dll', 'libc++.whl'), @('libunwind.dll', 'libunwind.whl'), @('windhawk-mod-shim.dll', 'windhawk-mod-shim.dll'))) {
    $from = Join-Path $compiler "x86_64-w64-mingw32\bin\$($lib[0])"
    $to = Join-Path $dllDir $lib[1]
    if ((Test-Path $from) -and -not (Test-Path $to)) { Copy-Item $from $to }
}

# Primero se descarga y compila todo; los ajustes se escriben solo si no fallo nada
$plan = foreach ($mod in $config.mods) {
    $id = $mod.id; $version = $mod.version
    $source = Join-Path $srcDir "$id.wh.cpp"
    $download = "$source.descarga"
    Invoke-WebRequest "https://mods.windhawk.net/mods/$id/$version.wh.cpp" -OutFile $download -UseBasicParsing
    if ((Get-FileHash $download -Algorithm SHA256).Hash -ne $mod.sha256) {
        Remove-Item $download
        throw "El codigo de $id $version no coincide con el que se probo. No se instala."
    }
    $meta = @{ include = @(); exclude = @(); compilerOptions = @() }
    foreach ($line in Get-Content $download -Encoding UTF8) {
        if ($line -match '==/WindhawkMod==') { break }
        if ($line -match '^//\s*@(include|exclude|compilerOptions)\s+(.+?)\s*$') { $meta[$Matches[1]] += $Matches[2] }
    }

    $key = $hive.OpenSubKey("$modsPath\$id")
    $current = if ($key -and $key.GetValue('Version') -eq $version) { $key.GetValue('LibraryFileName') }
    if ($current -and (Test-Path (Join-Path $dllDir $current))) {
        $dll = $current
        Write-Host "$id $version ya estaba compilado"
    } else {
        Write-Host "Compilando $id $version..."
        $dll = '{0}_{1}_{2}.dll' -f $id, $version, (Get-Random -Minimum 100000 -Maximum 999999)
        $options = @($meta.compilerOptions | ForEach-Object { $_ -split '\s+' } | Where-Object { $_ })
        $arguments = @('-std=c++23', '-O2', '-shared', '-DUNICODE', '-D_UNICODE',
            '-DWINVER=0x0A00', '-D_WIN32_WINNT=0x0A00', '-D_WIN32_IE=0x0A00', '-DNTDDI_VERSION=0x0A000008',
            '-D__USE_MINGW_ANSI_STDIO=0', '-DWH_MOD', "-DWH_MOD_ID=L\`"$id\`"", "-DWH_MOD_VERSION=L\`"$version\`"",
            (Join-Path $engine '64\windhawk.lib'), '-x', 'c++', $download, '-include', 'windhawk_api.h',
            '-target', 'x86_64-w64-mingw32', '-Wl,--export-all-symbols', '-o', (Join-Path $dllDir $dll)) + $options
        Push-Location $compiler
        try {
            # clang escribe avisos por stderr: solo cuenta el codigo de salida
            $ErrorActionPreference = 'Continue'
            $output = & (Join-Path $compiler 'bin\clang++.exe') @arguments 2>&1
            $code = $LASTEXITCODE
            $ErrorActionPreference = 'Stop'
        } finally { Pop-Location }
        if ($code -ne 0) { $output | Select-Object -Last 20 | Write-Host; throw "No se pudo compilar $id." }
    }
    Move-Item $download $source -Force
    [pscustomobject]@{ Mod = $mod; Dll = $dll; Include = $meta.include -join '|'; Exclude = $meta.exclude -join '|' }
}

if (-not $Prueba -and (Test-Path 'HKLM:\SOFTWARE\Windhawk\Engine\Mods')) {
    $backup = Join-Path $data ('copia-antes-LiquidGlass-{0:yyyyMMdd-HHmmss}.reg' -f (Get-Date))
    reg export 'HKLM\SOFTWARE\Windhawk\Engine\Mods' $backup /y | Out-Null
    "Copia de los ajustes anteriores: $backup"
}

$now = [int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
foreach ($item in $plan) {
    $key = $hive.CreateSubKey("$modsPath\$($item.Mod.id)")
    $key.SetValue('LibraryFileName', $item.Dll)
    $key.SetValue('Include', $item.Include)
    $key.SetValue('Exclude', $item.Exclude)
    $key.SetValue('Architecture', 'x86-64')
    $key.SetValue('Version', $item.Mod.version)
    $key.SetValue('Disabled', 0, 'DWord')
    $key.DeleteSubKeyTree('Settings', $false)
    $settings = $key.CreateSubKey('Settings')
    foreach ($s in $item.Mod.ajustes) {
        if ($s.t -eq 'DWord') { $settings.SetValue($s.n, [int]$s.v, 'DWord') } else { $settings.SetValue($s.n, [string]$s.v, 'String') }
    }
    $key.SetValue('SettingsChangeTime', $now, 'DWord')
    $settings.Close(); $key.Close()
}

# Windhawk no entra en procesos criticos como dwm.exe (esquinas redondeadas) si no estan en
# su lista de inclusion. Se agregan sin quitar los que ya hubiera.
$key = $hive.CreateSubKey("$enginePath\Settings")
$included = @("$($key.GetValue('Include'))" -split '\|' | Where-Object { $_ })
$missing = @($config.inclusion | Where-Object { $_ -notin $included })
if ($missing) { $key.SetValue('Include', (($included + $missing) -join '|')) }
$key.Close()

# Para que los mods aparezcan en la ventana de Windhawk
$profilePath = Join-Path $data 'userprofile.json'
$userProfile = if (Test-Path $profilePath) { Get-Content $profilePath -Raw -Encoding UTF8 | ConvertFrom-Json } else { [pscustomobject]@{} }
if (-not $userProfile.mods) { $userProfile | Add-Member mods ([pscustomobject]@{}) -Force }
foreach ($mod in $config.mods) { $userProfile.mods | Add-Member $mod.id ([pscustomobject]@{ version = $mod.version }) -Force }
[IO.File]::WriteAllText($profilePath, ($userProfile | ConvertTo-Json -Depth 10), (New-Object Text.UTF8Encoding $false))

if (-not $Prueba) { & $exe -restart -tray-only }
"Mods listos: $(@($plan).Count)"
