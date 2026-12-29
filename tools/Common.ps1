<#
.SYNOPSIS
    Shared helpers for the 6Zip build and packaging scripts.
#>

Set-StrictMode -Version Latest

$script:RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

function Get-RepoRoot {
    return $script:RepoRoot
}

function Find-WinApp {
    <#
    .SYNOPSIS
        Locates winapp.exe (from the Microsoft.Windows.SDK.BuildTools.WinApp NuGet package).
    #>
    param([string]$ExplicitPath)

    if ($ExplicitPath) {
        if (-not (Test-Path -LiteralPath $ExplicitPath)) {
            throw "winapp.exe was not found at '$ExplicitPath'."
        }
        return (Resolve-Path -LiteralPath $ExplicitPath).Path
    }

    $command = Get-Command 'winapp.exe' -ErrorAction SilentlyContinue
    if ($command) {
        return $command.Source
    }

    $nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
    $packageDir = Join-Path $nugetRoot 'microsoft.windows.sdk.buildtools.winapp'
    if (Test-Path -LiteralPath $packageDir) {
        $candidates = Get-ChildItem -LiteralPath $packageDir -Directory |
            Sort-Object { [version]($_.Name -replace '[^0-9.]', '') } -Descending |
            ForEach-Object { Join-Path $_.FullName 'tools\win-x64\winapp.exe' } |
            Where-Object { Test-Path -LiteralPath $_ }

        $candidate = $candidates | Select-Object -First 1
        if ($candidate) {
            return $candidate
        }
    }

    throw 'winapp.exe was not found. Build SixZip.App once (dotnet build) so that the Microsoft.Windows.SDK.BuildTools.WinApp package is restored, or pass -WinAppPath.'
}

function Invoke-Checked {
    <#
    .SYNOPSIS
        Runs a native command, echoes its output and throws when the exit code is non-zero.
    #>
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$ArgumentList = @(),
        [string]$ErrorMessage = ''
    )

    & $FilePath @ArgumentList
    if ($LASTEXITCODE -ne 0) {
        $detail = if ($ErrorMessage) { $ErrorMessage } else { "Command failed with exit code ${LASTEXITCODE}: $FilePath" }
        throw $detail
    }
}
