param(
    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "publish/$Runtime"
$staging = Join-Path $root "publish/.staging-$Runtime"

if (Test-Path $staging) {
    Remove-Item $staging -Recurse -Force
}

dotnet publish (Join-Path $root 'src/EquipmentMan.App/EquipmentMan.App.csproj') `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $staging

$exe = Join-Path $staging 'EquipmentMan.exe'
if (-not (Test-Path $exe)) {
    throw "Publish failed: $exe not found"
}

# Only replace the exe: settings.json and logs in the output folder belong to the user.
New-Item -ItemType Directory -Force -Path $output | Out-Null
Copy-Item $exe $output -Force
Get-ChildItem $output -Filter '*.pdb' -ErrorAction SilentlyContinue | Remove-Item -Force
Remove-Item $staging -Recurse -Force

$size = [math]::Round((Get-Item (Join-Path $output 'EquipmentMan.exe')).Length / 1MB, 1)
Write-Host "Published: $(Join-Path $output 'EquipmentMan.exe') ($size MB)" -ForegroundColor Green
