<#
.SYNOPSIS
    安装 6Zip 的 MSIX 安装包（自动信任随附的自签名证书）。
.DESCRIPTION
    6Zip 目前使用自签名证书签名，安装前需要把随附的 6Zip.cer 导入本机
    “受信任的人”证书存储，然后通过 Add-AppxPackage 安装 MSIX。
    本脚本会自动请求管理员权限（UAC），并完成以上步骤；安装完成后自动启动 6Zip。
    从 Release 页面下载后，请将 6Zip_*.msix、6Zip.cer（可连同本脚本和 SHA256SUMS.txt）
    放在同一文件夹，然后运行：
        powershell -ExecutionPolicy Bypass -File .\Install-Msix.ps1
    从仓库运行时（证书位于 certs\6ZipDev.cer）也可以直接运行：
        pwsh -File tools\Install-Msix.ps1
.PARAMETER MsixPath
    MSIX 文件路径。未指定时自动在当前脚本目录或 artifacts 目录中查找最新的 6Zip_*.msix。
.PARAMETER CertificatePath
    DER 编码的 .cer 公钥证书路径。未指定时自动查找 6Zip.cer / certs\6ZipDev.cer。
.PARAMETER Uninstall
    卸载 6Zip（不会删除已导入的受信任证书）。
.PARAMETER NoLaunch
    安装完成后不自动启动 6Zip。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-Msix.ps1
.EXAMPLE
    pwsh -File tools\Install-Msix.ps1 -MsixPath artifacts\6Zip_0.30.0.32_x64.msix -NoLaunch
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$MsixPath,
    [string]$CertificatePath,
    [switch]$Uninstall,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
$packageName = 'SixZip.Desktop'

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Find-DefaultFile {
    param(
        [string]$ScriptDirectory,
        [string]$Filter,
        [string[]]$RelativeDirectories
    )
    $paths = @($ScriptDirectory)
    foreach ($rel in $RelativeDirectories) {
        $paths += (Join-Path $ScriptDirectory $rel)
    }
    $found = @()
    foreach ($dir in $paths) {
        if ($dir -and (Test-Path -LiteralPath $dir)) {
            $found += Get-ChildItem -LiteralPath $dir -Filter $Filter -File -ErrorAction SilentlyContinue
        }
    }
    return ($found | Sort-Object LastWriteTime -Descending | Select-Object -First 1)
}

# ---------------------------------------------------------------------------
# Resolve inputs relative to the current (possibly non-elevated) session.
# ---------------------------------------------------------------------------
$scriptDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path

if (-not $Uninstall) {
    if ($MsixPath) {
        if (-not (Test-Path -LiteralPath $MsixPath)) {
            throw "找不到 MSIX 文件：$MsixPath"
        }
        $MsixPath = (Resolve-Path -LiteralPath $MsixPath).Path
    } else {
        $found = Find-DefaultFile -ScriptDirectory $scriptDirectory -Filter '6Zip_*.msix' -RelativeDirectories @('artifacts', '..\artifacts')
        if (-not $found) {
            throw '未找到 6Zip_*.msix。请指定 -MsixPath，或把 MSIX 放在脚本同一目录 / artifacts 目录中。'
        }
        $MsixPath = $found.FullName
    }

    if ($CertificatePath) {
        if (-not (Test-Path -LiteralPath $CertificatePath)) {
            throw "找不到证书文件：$CertificatePath"
        }
        $CertificatePath = (Resolve-Path -LiteralPath $CertificatePath).Path
    } else {
        $foundCert = Find-DefaultFile -ScriptDirectory $scriptDirectory -Filter '6Zip*.cer' -RelativeDirectories @('artifacts', '..\artifacts', '..\certs', 'certs')
        if (-not $foundCert) {
            throw '未找到证书文件（6Zip.cer）。请从 Release 页面下载 6Zip.cer，或指定 -CertificatePath。'
        }
        $CertificatePath = $foundCert.FullName
    }
}

# ---------------------------------------------------------------------------
# Elevate when needed.
# ---------------------------------------------------------------------------
if (-not (Test-IsAdministrator)) {
    Write-Host '安装 6Zip 需要管理员权限，正在请求提升（请在 UAC 对话框中点击“是”）…' -ForegroundColor Yellow
    $argumentList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $MyInvocation.MyCommand.Path + '"'))
    if ($MsixPath) { $argumentList += @('-MsixPath', ('"' + $MsixPath + '"')) }
    if ($CertificatePath) { $argumentList += @('-CertificatePath', ('"' + $CertificatePath + '"')) }
    if ($Uninstall) { $argumentList += '-Uninstall' }
    if ($NoLaunch) { $argumentList += '-NoLaunch' }

    $windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    try {
        $process = Start-Process -FilePath $windowsPowerShell -Verb RunAs -ArgumentList $argumentList -Wait -PassThru
        exit $process.ExitCode
    } catch {
        Write-Host '未获得管理员权限，操作已取消。' -ForegroundColor Yellow
        exit 1
    }
}

# ---------------------------------------------------------------------------
# Elevated section.
# ---------------------------------------------------------------------------
if ($Uninstall) {
    $packages = @(Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue)
    if ($packages.Count -eq 0) {
        Write-Host '未检测到已安装的 6Zip。'
        exit 0
    }
    foreach ($package in $packages) {
        Write-Host "正在卸载 $($package.PackageFullName) …"
        Remove-AppxPackage -Package $package.PackageFullName -ErrorAction Stop
    }
    Write-Host '6Zip 已卸载。' -ForegroundColor Green
    exit 0
}

# Verify checksum when SHA256SUMS.txt sits next to the MSIX.
$sumsPath = Join-Path (Split-Path -Parent $MsixPath) 'SHA256SUMS.txt'
if (Test-Path -LiteralPath $sumsPath) {
    $msixName = [IO.Path]::GetFileName($MsixPath)
    $line = Get-Content -LiteralPath $sumsPath -ErrorAction SilentlyContinue |
        Where-Object { $_ -match ('\s' + [regex]::Escape($msixName) + '$') } |
        Select-Object -First 1
    if ($line) {
        $expected = ($line -split '\s+')[0].ToUpperInvariant()
        $actual = (Get-FileHash -LiteralPath $MsixPath -Algorithm SHA256).Hash
        if ($expected -ne $actual) {
            throw "MSIX 校验值不匹配，文件可能已损坏。期望 $expected，实际 $actual。"
        }
        Write-Host "SHA256 校验通过：$actual"
    }
}

$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($CertificatePath)
Write-Host "证书主题：$($cert.Subject)"
Write-Host "证书指纹：$($cert.Thumbprint)"

# Trust the self-signed certificate for app package deployment.
Import-Certificate -FilePath $CertificatePath -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
Write-Host '已把证书导入本机“受信任的人”存储。'

$existing = @(Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue)
foreach ($package in $existing) {
    if ($package.IsDevelopmentMode) {
        Write-Host "移除开发模式注册的旧包 $($package.PackageFullName) …"
        Remove-AppxPackage -Package $package.PackageFullName -ErrorAction SilentlyContinue
    }
}

function Add-SixZipPackage {
    Add-AppxPackage -Path $MsixPath -ForceApplicationShutdown -ErrorAction Stop
}

Write-Host "正在安装 $([IO.Path]::GetFileName($MsixPath)) …"
$installed = $false
try {
    Add-SixZipPackage
    $installed = $true
} catch {
    $firstError = $_.Exception.Message
    Write-Host "首次安装失败：$firstError" -ForegroundColor Yellow

    # Some machines require the self-signed certificate to be trusted as a root as well.
    if ($firstError -match '0x800B0109|0x800B010A|证书|trusted') {
        Write-Host '把证书同时导入本机“受信任的根证书颁发机构”后重试…' -ForegroundColor Yellow
        try {
            Import-Certificate -FilePath $CertificatePath -CertStoreLocation 'Cert:\LocalMachine\Root' | Out-Null
            Add-SixZipPackage
            $installed = $true
        } catch {
            Write-Host "重试失败：$($_.Exception.Message)" -ForegroundColor Red
        }
    }

    if (-not $installed) {
        # Reinstalling the same version over a build signed by a different certificate can fail;
        # remove the old package and try once more.
        $current = @(Get-AppxPackage -Name $packageName -ErrorAction SilentlyContinue)
        if ($current.Count -gt 0) {
            Write-Host '移除已安装的旧版本后重试（应用设置可能保留在系统清理队列中）…' -ForegroundColor Yellow
            foreach ($package in $current) {
                Remove-AppxPackage -Package $package.PackageFullName -ErrorAction SilentlyContinue
            }
            try {
                Add-SixZipPackage
                $installed = $true
            } catch {
                Write-Host "安装失败：$($_.Exception.Message)" -ForegroundColor Red
            }
        }
    }
}

if (-not $installed) {
    Write-Host '6Zip 安装失败。请确认系统已开启“开发者模式”或“旁加载应用”，并查看上方错误信息。' -ForegroundColor Red
    exit 1
}

$package = Get-AppxPackage -Name $packageName | Sort-Object { [version]$_.Version } -Descending | Select-Object -First 1
Write-Host ''
Write-Host '6Zip 安装成功！' -ForegroundColor Green
Write-Host "  包名：$($package.PackageFullName)"
Write-Host "  版本：$($package.Version)"
Write-Host "  位置：$($package.InstallLocation)"

if (-not $NoLaunch) {
    Start-Process -FilePath 'explorer.exe' -ArgumentList ("shell:AppsFolder\$($package.PackageFamilyName)!App")
    Write-Host '已启动 6Zip。'
}
exit 0
