[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$chatDirectory = Join-Path $repositoryRoot 'src\PiCompanion.Chat'
$webSearchExtensionDirectory = Join-Path $repositoryRoot 'src\PiCompanion.WebSearchExtension'
$solutionPath = Join-Path $repositoryRoot 'PiCompanion.sln'
$localDotnet = Join-Path $env:LOCALAPPDATA 'PiCompanionTools\dotnet\dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { (Get-Command dotnet).Source }

& (Join-Path $PSScriptRoot 'check-script-encoding.ps1')

& node (Join-Path $PSScriptRoot 'generate-design-tokens.mjs') --check
if ($LASTEXITCODE -ne 0) { throw "Design token check failed with exit code $LASTEXITCODE." }

& node (Join-Path $PSScriptRoot 'lint-styles.mjs')
if ($LASTEXITCODE -ne 0) { throw "Style lint failed with exit code $LASTEXITCODE." }

Push-Location $webSearchExtensionDirectory
try {
    & npm ci
    if ($LASTEXITCODE -ne 0) { throw "Web Search Extension npm ci failed with exit code $LASTEXITCODE." }

    & npm run build
    if ($LASTEXITCODE -ne 0) { throw "Web Search Extension build failed with exit code $LASTEXITCODE." }

    & npm test
    if ($LASTEXITCODE -ne 0) { throw "Web Search Extension tests failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

Push-Location $chatDirectory
try {
    & npm ci
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed with exit code $LASTEXITCODE." }

    & npm run build
    if ($LASTEXITCODE -ne 0) { throw "Agent Chat build failed with exit code $LASTEXITCODE." }

    & npm test
    if ($LASTEXITCODE -ne 0) { throw "Agent Chat tests failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

& node --test (Join-Path $repositoryRoot 'tests\PiCompanion.Extension.Tests\pi-companion-extension.test.mjs')
if ($LASTEXITCODE -ne 0) { throw "Pi Companion Extension tests failed with exit code $LASTEXITCODE." }

& $dotnetCommand restore $solutionPath
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed with exit code $LASTEXITCODE." }

& $dotnetCommand build $solutionPath --configuration $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE." }

& $dotnetCommand test --solution $solutionPath --configuration $Configuration --no-build
if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE." }

Write-Host "Pi Companion $Configuration desktop and tests completed successfully."
