<#
Builds dist\CursedBongo-<version>.zip: unzip it into the Bongo Cat game folder and you're done.

Contents: BepInEx 5 (x64), the doorstop config pointing at BepInEx\unstripped_corlib, the unstripped
Windows Mono class libraries (Bongo Cat ships stripped ones that crash BepInEx), and the plugin.

  .\scripts\package.ps1 -UnityEditor "C:\Program Files\Unity\Hub\Editor\6000.3.8f1"
#>
param(
    [string]$Version = "1.0.0",
    [string]$UnityEditor = "C:\Program Files\Unity\Hub\Editor\6000.3.8f1",
    [string]$BepInExVersion = "5.4.23.6",
    [string]$GameDir = ""   # empty: the build finds Bongo Cat in your Steam libraries
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path $root "dist\work"
$zip = Join-Path $root "dist\CursedBongo-$Version.zip"

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $work | Out-Null

# 1. BepInEx
$bepZip = Join-Path $root "dist\BepInEx_win_x64_$BepInExVersion.zip"
if (-not (Test-Path $bepZip)) {
    Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v$BepInExVersion/BepInEx_win_x64_$BepInExVersion.zip" -OutFile $bepZip
}
Expand-Archive $bepZip -DestinationPath $work
Remove-Item (Join-Path $work "changelog.txt") -ErrorAction SilentlyContinue

# 2. Point doorstop at the unstripped libraries
$ini = Join-Path $work "doorstop_config.ini"
(Get-Content $ini -Raw) -replace '(?m)^dll_search_path_override =\s*$', 'dll_search_path_override = BepInEx\unstripped_corlib' |
    Set-Content $ini -NoNewline
if (-not (Select-String -Path $ini -Pattern '^dll_search_path_override = BepInEx\\unstripped_corlib' -Quiet)) { throw "doorstop override not set" }

# 3. Unstripped Windows Mono class libraries (Mono's class libraries are MIT licensed)
$src = Join-Path $UnityEditor "Editor\Data\MonoBleedingEdge\lib\mono\unityjit-win32"
if (-not (Test-Path "$src\mscorlib.dll")) { throw "No unityjit-win32 libraries in $src" }
$corlib = New-Item -ItemType Directory -Force (Join-Path $work "BepInEx\unstripped_corlib")
$libs = "Mono.Security", "mscorlib", "System.Configuration", "System.Core", "System.Data", "System",
        "System.Drawing", "System.Numerics", "System.Runtime.Serialization", "System.Xml", "System.Xml.Linq"
foreach ($l in $libs) { Copy-Item "$src\$l.dll" $corlib }

# 4. The plugin
$gameArg = if ($GameDir) { @("-p:GameDir=$GameDir") } else { @() }
dotnet build (Join-Path $root "src\CursedBongo") -c Release @gameArg | Out-Null
if ($LASTEXITCODE -ne 0) { throw "build failed" }
$out = Join-Path $root "src\CursedBongo\bin\Release\net472"
$plugins = New-Item -ItemType Directory -Force (Join-Path $work "BepInEx\plugins\CursedBongo")
Copy-Item "$out\CursedBongo.dll", "$out\CursedBongo.Core.dll" $plugins
Copy-Item (Join-Path $root "INSTALL.txt") $work

if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path (Join-Path $work "*") -DestinationPath $zip
Remove-Item $work -Recurse -Force
Write-Host "Built $zip"
