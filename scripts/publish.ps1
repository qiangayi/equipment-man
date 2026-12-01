param(
    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "publish/$Runtime"

# Clean the output folder so leftovers (settings.json, pdb) never ship with the portable build.
if (Test-Path $output) {
    Remove-Item $output -Recurse -Force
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
    -o $output

$exe = Join-Path $output 'EquipmentMan.exe'
if (-not (Test-Path $exe)) {
    throw "Publish failed: $exe not found"
}

$size = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "Published: $exe ($size MB)" -ForegroundColor Green
