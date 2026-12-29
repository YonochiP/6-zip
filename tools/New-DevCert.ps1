<#
.SYNOPSIS
    为 6Zip 生成侧载安装用的自签名代码签名证书。
.DESCRIPTION
    调用 winapp cert generate 创建与 Package.appxmanifest 中 Publisher（CN=SixZip）一致的
    自签名代码签名证书，同时导出：
      - certs\6ZipDev.pfx  私钥（用于 MSIX 签名，已被 .gitignore 排除，请勿提交或公开）
      - certs\6ZipDev.cer  公钥证书（随 Release 一起分发，用于安装前信任）
    证书默认有效期 5 年。若已有证书，需要 -Force 才会覆盖。
.EXAMPLE
    pwsh -File tools\New-DevCert.ps1
.EXAMPLE
    pwsh -File tools\New-DevCert.ps1 -Force -ValidDays 1825
#>
[CmdletBinding()]
param(
    [string]$ManifestPath = (Join-Path $PSScriptRoot '..\src\SixZip.App\Package.appxmanifest'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\certs'),
    [string]$PfxPath,
    [string]$Password = '6zip-dev-cert',
    [int]$ValidDays = 1825,
    [string]$WinAppPath,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Common.ps1')

if (-not (Test-Path -LiteralPath $ManifestPath)) {
    throw "找不到清单文件：$ManifestPath"
}
$ManifestPath = (Resolve-Path -LiteralPath $ManifestPath).Path

if (-not $PfxPath) {
    $PfxPath = Join-Path $OutputDirectory '6ZipDev.pfx'
}
$OutputDirectory = Split-Path -Parent $PfxPath
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

if ((Test-Path -LiteralPath $PfxPath) -and -not $Force) {
    Write-Host "证书已存在：$PfxPath（使用 -Force 可重新生成）" -ForegroundColor Yellow
    exit 0
}

$winapp = Find-WinApp -ExplicitPath $WinAppPath
$arguments = @(
    'cert', 'generate',
    '--manifest', $ManifestPath,
    '--output', $PfxPath,
    '--password', $Password,
    '--valid-days', $ValidDays,
    '--if-exists', 'Overwrite',
    '--export-cer',
    '--json'
)

Invoke-Checked -FilePath $winapp -ArgumentList $arguments -ErrorMessage '生成开发证书失败。'

$cerPath = [IO.Path]::ChangeExtension($PfxPath, '.cer')
Write-Host ''
Write-Host '开发证书已生成：' -ForegroundColor Green
Write-Host "  私钥 PFX（请勿提交）：$PfxPath"
Write-Host "  公钥 CER（随 Release 分发）：$cerPath"
Write-Host "  证书密码：$Password"
Write-Host '提示：安装脚本 tools\Install-Msix.ps1 会将公钥证书导入本机“受信任的人”存储后再安装 MSIX。'
