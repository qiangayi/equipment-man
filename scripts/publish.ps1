param(
    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "publish/$Runtime"

dotnet publish (Join-Path $root 'src/EquipmentMan.App/EquipmentMan.App.csproj') `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o $output

$exe = Join-Path $output 'EquipmentMan.exe'
if (-not (Test-Path $exe)) {
    throw "发布失败，没有找到 $exe"
}

$size = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "已发布: $exe ($size MB)" -ForegroundColor Green
