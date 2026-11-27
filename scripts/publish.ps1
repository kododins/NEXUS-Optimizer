# NEXUS Optimizer - release publish script
# Builds, tests, publishes a self-contained win-x64 single-file app, and
# produces a distributable ZIP with a SHA256 checksum.
#
# Usage:
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\publish.ps1
#   powershell ... -File .\scripts\publish.ps1 -OutputDirectory C:\releases

[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$OutputDirectory = 'dist'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repoRoot 'NexusOptimizer.sln'
$project = Join-Path $repoRoot 'src\NexusOptimizer.csproj'
$artifactsRoot = Join-Path $repoRoot 'artifacts'
$publishStaging = Join-Path $artifactsRoot 'publish'
$packageStaging = Join-Path $artifactsRoot 'package'

function Invoke-DotNet {
    param(
        [Parameter(Mandatory = $true)][string[]]$Arguments,
        [Parameter(Mandatory = $true)][string]$Step
    )

    Write-Host "==> $Step"
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Step failed with exit code $LASTEXITCODE."
    }
}

function Remove-DirectoryIfExists {
    param([Parameter(Mandatory = $true)][string]$Path)

    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Recurse -Force
    }
}

try {
    if (-not (Test-Path -LiteralPath $solution)) {
        throw "Solution not found: $solution"
    }
    if (-not (Test-Path -LiteralPath $project)) {
        throw "Project not found: $project"
    }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw 'The dotnet CLI was not found on PATH.'
    }

    [xml]$projectXml = Get-Content -LiteralPath $project -Raw
    $version = @($projectXml.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
    if (-not $version) {
        throw 'Could not read <Version> from the project file.'
    }

    if (-not [IO.Path]::IsPathRooted($OutputDirectory)) {
        $OutputDirectory = Join-Path $repoRoot $OutputDirectory
    }
    $OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)

    Write-Host "NEXUS Optimizer $version ($Runtime, $Configuration)"
    Write-Host "Repository: $repoRoot"
    Write-Host "Output:     $OutputDirectory"

    Remove-DirectoryIfExists $publishStaging
    Remove-DirectoryIfExists $packageStaging
    New-Item -ItemType Directory -Path $publishStaging -Force | Out-Null
    New-Item -ItemType Directory -Path $packageStaging -Force | Out-Null
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

    Invoke-DotNet -Step 'Clean' -Arguments @(
        'clean', $solution, '-c', $Configuration
    )

    Invoke-DotNet -Step 'Build' -Arguments @(
        'build', $solution, '-c', $Configuration
    )

    Invoke-DotNet -Step 'Test' -Arguments @(
        'test', $solution, '-c', $Configuration, '--no-build',
        '--logger', 'console;verbosity=minimal'
    )

    Invoke-DotNet -Step 'Publish' -Arguments @(
        'publish', $project,
        '-c', $Configuration,
        '-r', $Runtime,
        '--self-contained', 'true',
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-o', $publishStaging
    )

    $publishedExe = Join-Path $publishStaging 'NexusOptimizer.exe'
    if (-not (Test-Path -LiteralPath $publishedExe)) {
        throw "Published executable not found: $publishedExe"
    }

    Copy-Item -LiteralPath $publishedExe -Destination $packageStaging
    Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination $packageStaging
    Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') -Destination $packageStaging

    $zipName = "NexusOptimizer-v$version-$Runtime.zip"
    $zipPath = Join-Path $OutputDirectory $zipName
    $checksumPath = "$zipPath.sha256"

    if (Test-Path -LiteralPath $zipPath) {
        Remove-Item -LiteralPath $zipPath -Force
    }
    if (Test-Path -LiteralPath $checksumPath) {
        Remove-Item -LiteralPath $checksumPath -Force
    }

    Write-Host "==> Create $zipName"
    Compress-Archive -Path (Join-Path $packageStaging '*') -DestinationPath $zipPath -CompressionLevel Optimal

    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksumLine = "$hash  $zipName"
    [IO.File]::WriteAllText($checksumPath, $checksumLine + [Environment]::NewLine, [Text.Encoding]::ASCII)

    $sizeMb = [Math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 2)

    Write-Host ''
    Write-Host 'Publish completed successfully.'
    Write-Host "  ZIP:      $zipPath"
    Write-Host "  Size:     $sizeMb MB"
    Write-Host "  SHA256:   $hash"
    Write-Host "  Checksum: $checksumPath"
}
catch {
    Write-Error "Publish failed: $($_.Exception.Message)"
    exit 1
}
finally {
    Remove-DirectoryIfExists $publishStaging
    Remove-DirectoryIfExists $packageStaging
    if ((Test-Path -LiteralPath $artifactsRoot) -and
        -not (Get-ChildItem -LiteralPath $artifactsRoot -Force | Select-Object -First 1)) {
        Remove-Item -LiteralPath $artifactsRoot -Force
    }
}
