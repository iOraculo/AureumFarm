param(
    [switch]$RunTests
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "Compilador C# (.NET Framework 4.x) não encontrado em $csc"
}

$outDir = Join-Path $root "bin\Release"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $outDir "Resources") | Out-Null

$sources = @(
    "Program.cs",
    "Forms\MainWindowForm.cs",
    "Forms\AureumFarmForm.cs",
    "Forms\FarmMiniHudForm.cs",
    "Forms\ScreenRegionSelectorForm.cs",
    "Model\FarmDigitOcr.cs",
    "Model\FarmSessionTracker.cs",
    "Model\GameClient.cs",
    "Model\ProcessMemoryReader.cs",
    "Utils\FontManager.cs",
    "Utils\LocalizationManager.cs",
    "Utils\Logger.cs",
    "Utils\ModernControls.cs",
    "Utils\ThemeManager.cs"
) | ForEach-Object { Join-Path $root $_ }

$exePath = Join-Path $outDir "AureumFarm.exe"
$iconPath = Join-Path $root "Resources\aureumfarm.ico"
$manifestPath = Join-Path $root "app.manifest"
$fontReg = Join-Path $root "Resources\Fonts\GoogleSans-Regular.ttf"
$fontBold = Join-Path $root "Resources\Fonts\GoogleSans-Bold.ttf"

$args = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/utf8output",
    "/out:$exePath",
    "/win32icon:$iconPath",
    "/win32manifest:$manifestPath",
    "/resource:$fontReg,AureumFarm.Resources.Fonts.GoogleSans-Regular.ttf",
    "/resource:$fontBold,AureumFarm.Resources.Fonts.GoogleSans-Bold.ttf",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Windows.Forms.dll"
) + $sources

Write-Host "Compilando AureumFarm.exe..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Copy-Item (Join-Path $root "supported_servers.json") (Join-Path $outDir "supported_servers.json") -Force
Copy-Item $iconPath (Join-Path $outDir "Resources\aureumfarm.ico") -Force
Write-Host "Build concluído com sucesso: $exePath"

if ($RunTests) {
    $testDir = Join-Path $root "bin\Tests"
    New-Item -ItemType Directory -Force -Path $testDir | Out-Null
    $testExe = Join-Path $testDir "AureumFarm.Tests.exe"

    $testSources = @(
        "Tests\AureumFarmSelfTests.cs",
        "Model\FarmDigitOcr.cs",
        "Model\FarmSessionTracker.cs",
        "Model\GameClient.cs",
        "Model\ProcessMemoryReader.cs",
        "Utils\LocalizationManager.cs",
        "Utils\Logger.cs"
    ) | ForEach-Object { Join-Path $root $_ }

    $testArgs = @(
        "/nologo",
        "/target:exe",
        "/utf8output",
        "/out:$testExe",
        "/r:System.dll",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Web.Extensions.dll",
        "/r:System.Windows.Forms.dll"
    ) + $testSources

    Write-Host "Compilando testes unitários..."
    & $csc @testArgs
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    Write-Host "Executando testes unitários..."
    & $testExe
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
