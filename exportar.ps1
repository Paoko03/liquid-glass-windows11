# Vuelve a generar ajustes.json con los mods y ajustes de este equipo.
$ErrorActionPreference = 'Stop'
$ids = 'windows-11-taskbar-styler', 'windows-11-start-menu-styler', 'windows-11-notification-center-styler',
       'windows-11-file-explorer-styler', 'taskbar-icon-size', 'taskbar-notification-icon-spacing',
       'custom-corner-radius', 'lock-screen-clock-styler', 'windows-11-settings-styler'
$tmp = Join-Path $env:TEMP 'lg-fuente.cpp'
$mods = foreach ($id in $ids) {
    $key = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey("SOFTWARE\Windhawk\Engine\Mods\$id")
    $version = $key.GetValue('Version')
    Invoke-WebRequest "https://mods.windhawk.net/mods/$id/$version.wh.cpp" -OutFile $tmp -UseBasicParsing
    $settings = $key.OpenSubKey('Settings')
    [ordered]@{
        id      = $id
        version = $version
        sha256  = (Get-FileHash $tmp -Algorithm SHA256).Hash
        ajustes = @(foreach ($name in ($settings.GetValueNames() | Sort-Object)) {
            [ordered]@{ n = $name; t = "$($settings.GetValueKind($name))"; v = $settings.GetValue($name) }
        })
    }
}
Remove-Item $tmp
# custom-corner-radius actua en dwm.exe, que Windhawk excluye si no esta en su lista de inclusion
$json = [ordered]@{ windhawk = '1.7.3'; inclusion = @('dwm.exe'); mods = @($mods) } | ConvertTo-Json -Depth 6
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'ajustes.json'), $json, (New-Object Text.UTF8Encoding $false))
"ajustes.json: $(@($mods).Count) mods"
