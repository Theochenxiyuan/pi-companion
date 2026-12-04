[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [switch]$SkipInstall,
    [switch]$SkipTests,
    [switch]$SkipTypecheck,
    [switch]$CleanInstall
)

$ErrorActionPreference = 'Stop'
$stopwatch = [Diagnostics.Stopwatch]::StartNew()
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$chatDirectory = Join-Path $repositoryRoot 'src\PiCompanion.Chat'
$webSearchExtensionDirectory = Join-Path $repositoryRoot 'src\PiCompanion.WebSearchExtension'
$extensionTestsPath = Join-Path $repositoryRoot 'tests\PiCompanion.Extension.Tests\pi-companion-extension.test.mjs'
$solutionPath = Join-Path $repositoryRoot 'PiCompanion.sln'
$localDotnet = Join-Path $env:LOCALAPPDATA 'PiCompanionTools\dotnet\dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localDotnet) { $localDotnet } else { (Get-Command dotnet).Source }
$nodeCommand = (Get-Command node).Source
$npmCmd = Get-Command npm.cmd -ErrorAction SilentlyContinue | Select-Object -First 1
$npmCommand = if ($null -ne $npmCmd) { $npmCmd.Source } else { (Get-Command npm).Source }
$isCi = ($env:CI -eq 'true') -or ($env:CI -eq '1')

& (Join-Path $PSScriptRoot 'check-script-encoding.ps1')

& $nodeCommand (Join-Path $PSScriptRoot 'generate-design-tokens.mjs') --check
if ($LASTEXITCODE -ne 0) { throw "Design token check failed with exit code $LASTEXITCODE." }

& $nodeCommand (Join-Path $PSScriptRoot 'lint-styles.mjs')
if ($LASTEXITCODE -ne 0) { throw "Style lint failed with exit code $LASTEXITCODE." }

$npmJobScript = {
    param(
        [string]$WorkingDirectory,
        [string]$NpmExe,
        [string]$NodeExe,
        [bool]$SkipInstallFlag,
        [bool]$CleanInstallFlag,
        [bool]$IsCiFlag,
        [bool]$SkipTypecheckFlag,
        [bool]$SkipTestsFlag,
        [string]$BuildMode,
        [string]$StageLabel
    )

    $ErrorActionPreference = 'Stop'

    function Invoke-NativeStep {
        param(
            [Parameter(Mandatory)] [string]$FilePath,
            [Parameter(Mandatory)] [string[]]$Arguments,
            [Parameter(Mandatory)] [string]$FailureMessage
        )
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            & $FilePath @Arguments 2>&1 | ForEach-Object {
                if ($_ -is [System.Management.Automation.ErrorRecord]) {
                    $_.Exception.Message
                }
                else {
                    [string]$_
                }
            }
            $exitCode = $LASTEXITCODE
        }
        finally {
            $ErrorActionPreference = $previous
        }
        if ($exitCode -ne 0) {
            throw "$FailureMessage (exit code $exitCode)."
        }
    }

    Set-Location -LiteralPath $WorkingDirectory
    [Environment]::CurrentDirectory = $WorkingDirectory

    if (-not $SkipInstallFlag) {
        $lockFilePath = Join-Path $WorkingDirectory 'package-lock.json'
        $nodeModulesDir = Join-Path $WorkingDirectory 'node_modules'
        $stampPath = Join-Path $nodeModulesDir '.package-lock.sha256'
        $lockHash = (Get-FileHash -LiteralPath $lockFilePath -Algorithm SHA256).Hash

        $needsInstall = $IsCiFlag -or $CleanInstallFlag -or (-not (Test-Path -LiteralPath $nodeModulesDir -PathType Container))
        if (-not $needsInstall) {
            if (Test-Path -LiteralPath $stampPath -PathType Leaf) {
                $recordedHash = (Get-Content -LiteralPath $stampPath -Raw).Trim()
                if ($recordedHash -ne $lockHash) {
                    $needsInstall = $true
                }
            }
            else {
                $needsInstall = $true
            }
        }

        if ($needsInstall) {
            Write-Output "[$StageLabel] Running npm ci..."
            Invoke-NativeStep -FilePath $NpmExe -Arguments @('ci') -FailureMessage "$StageLabel npm ci failed"
            if (Test-Path -LiteralPath $nodeModulesDir -PathType Container) {
                [IO.File]::WriteAllText($stampPath, $lockHash, [Text.UTF8Encoding]::new($false))
            }
        }
        else {
            Write-Output "[$StageLabel] Skipping npm ci (node_modules matches package-lock.json)."
        }
    }
    else {
        Write-Output "[$StageLabel] Skipping npm ci (-SkipInstall)."
    }

    if ($SkipTypecheckFlag) {
        if ($BuildMode -eq 'web-search') {
            Write-Output "[$StageLabel] Running esbuild bundle (-SkipTypecheck)..."
            Invoke-NativeStep -FilePath $NodeExe -Arguments @('scripts/build.mjs') -FailureMessage "$StageLabel build failed"
        }
        else {
            Write-Output "[$StageLabel] Running Vite build (-SkipTypecheck)..."
            Invoke-NativeStep -FilePath $NodeExe -Arguments @('./node_modules/vite/bin/vite.js', 'build') -FailureMessage "$StageLabel Vite build failed"
        }
    }
    else {
        Write-Output "[$StageLabel] Running npm run build..."
        Invoke-NativeStep -FilePath $NpmExe -Arguments @('run', 'build') -FailureMessage "$StageLabel build failed"
    }

    if (-not $SkipTestsFlag) {
        Write-Output "[$StageLabel] Running npm test..."
        Invoke-NativeStep -FilePath $NpmExe -Arguments @('test') -FailureMessage "$StageLabel tests failed"
    }
}

$nodeTestJobScript = {
    param(
        [string]$WorkingDirectory,
        [string]$NodeExe,
        [string]$TestFile
    )
    $ErrorActionPreference = 'Stop'
    Set-Location -LiteralPath $WorkingDirectory
    [Environment]::CurrentDirectory = $WorkingDirectory
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $NodeExe --test $TestFile 2>&1 | ForEach-Object {
            if ($_ -is [System.Management.Automation.ErrorRecord]) {
                $_.Exception.Message
            }
            else {
                [string]$_
            }
        }
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($exitCode -ne 0) {
        throw "Pi Companion Extension tests failed (exit code $exitCode)."
    }
}

$dotnetRestoreJobScript = {
    param(
        [string]$WorkingDirectory,
        [string]$DotnetExe,
        [string]$SolutionFile
    )
    $ErrorActionPreference = 'Stop'
    Set-Location -LiteralPath $WorkingDirectory
    [Environment]::CurrentDirectory = $WorkingDirectory
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $DotnetExe restore $SolutionFile 2>&1 | ForEach-Object {
            if ($_ -is [System.Management.Automation.ErrorRecord]) {
                $_.Exception.Message
            }
            else {
                [string]$_
            }
        }
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    if ($exitCode -ne 0) {
        throw "dotnet restore failed (exit code $exitCode)."
    }
}

$parallelTasks = [System.Collections.Generic.List[hashtable]]::new()

$parallelTasks.Add(@{
    Name = 'WebSearchExtension'
    Job = (Start-Job -ScriptBlock $npmJobScript -ArgumentList @(
        $webSearchExtensionDirectory,
        $npmCommand,
        $nodeCommand,
        [bool]$SkipInstall,
        [bool]$CleanInstall,
        [bool]$isCi,
        [bool]$SkipTypecheck,
        [bool]$SkipTests,
        'web-search',
        'WebSearchExtension'
    ))
})

$parallelTasks.Add(@{
    Name = 'PiCompanion.Chat'
    Job = (Start-Job -ScriptBlock $npmJobScript -ArgumentList @(
        $chatDirectory,
        $npmCommand,
        $nodeCommand,
        [bool]$SkipInstall,
        [bool]$CleanInstall,
        [bool]$isCi,
        [bool]$SkipTypecheck,
        [bool]$SkipTests,
        'chat',
        'PiCompanion.Chat'
    ))
})

if (-not $SkipTests) {
    $parallelTasks.Add(@{
        Name = 'Extension.Tests'
        Job = (Start-Job -ScriptBlock $nodeTestJobScript -ArgumentList @(
            $repositoryRoot,
            $nodeCommand,
            $extensionTestsPath
        ))
    })
}

$parallelTasks.Add(@{
    Name = 'DotnetRestore'
    Job = (Start-Job -ScriptBlock $dotnetRestoreJobScript -ArgumentList @(
        $repositoryRoot,
        $dotnetCommand,
        $solutionPath
    ))
})

Write-Host "Running $($parallelTasks.Count) independent build stages in parallel..." -ForegroundColor Cyan

try {
    $remaining = @($parallelTasks)
    while ($remaining.Count -gt 0) {
        $activeJobs = @($remaining | ForEach-Object { $_.Job })
        [void](Wait-Job -Job $activeJobs -Any)

        $nextRemaining = @()
        foreach ($entry in $remaining) {
            $job = $entry.Job
            if ($job.State -eq 'Running' -or $job.State -eq 'NotStarted') {
                $nextRemaining += $entry
                continue
            }

            Write-Host "--- [$($entry.Name)] ---" -ForegroundColor DarkCyan
            $output = Receive-Job -Job $job -ErrorAction SilentlyContinue
            if ($null -ne $output) {
                $output | ForEach-Object { Write-Host $_ }
            }

            if ($job.State -eq 'Failed' -or $job.State -eq 'Stopped') {
                $reason = $null
                if ($job.ChildJobs.Count -gt 0 -and $null -ne $job.ChildJobs[0].JobStateInfo.Reason) {
                    $reason = $job.ChildJobs[0].JobStateInfo.Reason.Message
                }
                if ([string]::IsNullOrWhiteSpace($reason)) {
                    $reason = "Job ended in state '$($job.State)'."
                }
                foreach ($other in $nextRemaining) {
                    Stop-Job -Job $other.Job -ErrorAction SilentlyContinue
                    Remove-Job -Job $other.Job -Force -ErrorAction SilentlyContinue
                }
                Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
                throw "Parallel stage '$($entry.Name)' failed: $reason"
            }

            Remove-Job -Job $job -Force -ErrorAction SilentlyContinue
        }
        $remaining = $nextRemaining
    }
}
finally {
    foreach ($entry in $parallelTasks) {
        if ($null -ne $entry.Job) {
            Stop-Job -Job $entry.Job -ErrorAction SilentlyContinue
            Remove-Job -Job $entry.Job -Force -ErrorAction SilentlyContinue
        }
    }
}

& $dotnetCommand build $solutionPath --configuration $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE." }

if (-not $SkipTests) {
    & $dotnetCommand test --solution $solutionPath --configuration $Configuration --no-build
    if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE." }
}

$stopwatch.Stop()
Write-Host ("Pi Companion {0} desktop build{1} completed successfully in {2:N1}s." -f $Configuration, $(if ($SkipTests) { ' (tests skipped)' } else { ' and tests' }), $stopwatch.Elapsed.TotalSeconds) -ForegroundColor Green
