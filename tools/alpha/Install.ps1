param([string]$GameDir)
$ErrorActionPreference = 'Stop'
if (!$GameDir) { $GameDir = (Read-Host 'Path to the folder containing CasualtiesUnknown.exe').Trim('"') }
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
if (Get-Process -Name CasualtiesUnknown -ErrorAction SilentlyContinue) { throw 'Exit the game first.' }
$assembly = Join-Path $GameDir 'CasualtiesUnknown_Data/Managed/Assembly-CSharp.dll'
if (!(Test-Path -LiteralPath (Join-Path $GameDir 'CasualtiesUnknown.exe')) -or
    (Get-FileHash -LiteralPath $assembly).Hash -ne 'd6ca378a16a08a47c7f74cdad0535d98f426b654fcec1f88255b0ecdd636825c') {
    throw 'Requires the stock official Windows 1.0.1 build.'
}
foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SHA256SUMS.txt')) {
    $hash,$name = $line -split '  ',2
    if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $name)).Hash -ne $hash) { throw "Checksum failure in $name" }
}
$root = Join-Path $GameDir 'BepInEx'
$plugins = Join-Path $root 'plugins'
$dest = Join-Path $plugins 'CUNeural'
if ((Test-Path $dest) -or ((Test-Path $plugins) -and
    (Get-ChildItem -LiteralPath $plugins -Filter 'CUNeural*.dll' -Recurse))) {
    throw 'Existing CUNeural installation detected. Move it outside BepInEx before installing.'
}
if (!(Test-Path (Join-Path $root 'core/BepInEx.dll'))) {
    foreach ($f in @('BepInEx','winhttp.dll','doorstop_config.ini','.doorstop_version')) {
        if (Test-Path (Join-Path $GameDir $f)) { throw "Existing loader files found ($f). Check manually." }
    }
    $zip = Join-Path $PSScriptRoot 'BepInEx_win_x64_5.4.23.6.zip'
    if (!(Test-Path $zip)) {
        $zip = Join-Path ([IO.Path]::GetTempPath()) ("cu-" + [guid]::NewGuid() + ".zip")
        Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip' -OutFile $zip
    }
    if ((Get-FileHash $zip).Hash -ne '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755') { throw 'Loader checksum failed' }
    Expand-Archive -LiteralPath $zip -DestinationPath $GameDir
}
if ((Get-FileHash (Join-Path $root 'core/BepInEx.dll')).Hash -ne '780f175821781c14fdc349bf214603b7bab594ac556aecb1f6679b80248133f0') { throw 'Expected BepInEx 5.4.23.6 x64.' }
$cfg = Join-Path $root 'config/BepInEx.cfg'
if (Test-Path $cfg) {
    if (!(Select-String -LiteralPath $cfg -Pattern '^\s*HideManagerGameObject\s*=\s*true\s*$')) {
        throw 'Set HideManagerGameObject = true in BepInEx/config/BepInEx.cfg and retry. Existing settings preserved.'
    }
} else {
    New-Item -Type Directory -Force -Path (Split-Path $cfg) | Out-Null
    Set-Content -LiteralPath $cfg -Value @('[Chainloader]','HideManagerGameObject = true') -Encoding ASCII
}
New-Item -Type Directory -Force -Path $plugins | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BepInEx/plugins/CUNeural') -Destination $dest -Recurse
Write-Host "Installed in $dest. Launch offline. F10 toggles shared stop."
