<#
.SYNOPSIS
    构建、签名并打包 6Zip 的 MSIX 安装包。
.DESCRIPTION
    流程：
      1. （可选）运行 SixZip.Core 单元测试
      2. 以 Release 配置发布 SixZip.App（自包含 .NET 10 + Windows App SDK 2.7.2）
      3. 组装 MSIX 布局（程序文件、XBF、资源、清单、7-Zip 26.06、应用图标）
      4. 使用 winapp 打包并用开发证书签名，输出到 artifacts\
      5. 复制公钥证书并生成 SHA256SUMS.txt
    若签名证书不存在，会自动调用 tools\New-DevCert.ps1 生成。
.EXAMPLE
    pwsh -File tools\Build-Msix.ps1
.EXAMPLE
    pwsh -File tools\Build-Msix.ps1 -SkipTests -CertificatePath certs\6ZipDev.pfx
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64')]
    [string]$Architecture = 'x64',
    [string]$Configuration = 'Release',
    [string]$CertificatePath,
    [string]$CertificatePassword = '6zip-dev-cert',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts'),
    [string]$WinAppPath,
    [switch]$SkipTests,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Common.ps1')

$repoRoot = Get-RepoRoot
$appProject = Join-Path $repoRoot 'src\SixZip.App\SixZip.App.csproj'
$testProject = Join-Path $repoRoot 'tests\SixZip.Core.Tests\SixZip.Core.Tests.csproj'
$appDirectory = Join-Path $repoRoot 'src\SixZip.App'

if (-not $CertificatePath) {
    $CertificatePath = Join-Path $repoRoot 'certs\6ZipDev.pfx'
}
if (-not (Test-Path -LiteralPath $CertificatePath)) {
    Write-Host "未找到签名证书，自动生成开发证书：$CertificatePath" -ForegroundColor Yellow
    & (Join-Path $PSScriptRoot 'New-DevCert.ps1') -PfxPath $CertificatePath -Password $CertificatePassword -WinAppPath $WinAppPath
    if ($LASTEXITCODE -ne 0) { throw '生成开发证书失败。' }
}
$CertificatePath = (Resolve-Path -LiteralPath $CertificatePath).Path
$cerPath = [IO.Path]::ChangeExtension($CertificatePath, '.cer')
if (-not (Test-Path -LiteralPath $cerPath)) {
    throw "找不到公钥证书 $cerPath。请重新运行 tools\New-DevCert.ps1 -Force 生成证书。"
}

$winapp = Find-WinApp -ExplicitPath $WinAppPath
$dotnet = (Get-Command 'dotnet' -ErrorAction Stop).Source
$rid = "win-$Architecture"

Write-Host '==> [1/5] 运行核心单元测试' -ForegroundColor Cyan
if (-not $SkipTests) {
    Invoke-Checked -FilePath $dotnet -ArgumentList @('test', $testProject, '-c', $Configuration, '--nologo', '-v', 'q') -ErrorMessage '单元测试失败。'
} else {
    Write-Host '    已跳过测试（-SkipTests）。'
}

$tfms = [regex]::Matches((Get-Content -LiteralPath $appProject -Raw), '<TargetFramework>([^<]+)</TargetFramework>')
if ($tfms.Count -eq 0) { throw '无法从 SixZip.App.csproj 读取 TargetFramework。' }
$tfm = $tfms[0].Groups[1].Value

Write-Host '==> [2/5] 构建 SixZip.App（Release，自包含）' -ForegroundColor Cyan
if (-not $SkipBuild) {
    $buildArgs = @(
        'build', $appProject,
        '-c', $Configuration,
        ("-p:Platform=$Architecture"),
        ("-p:RuntimeIdentifier=$rid"),
        '--nologo', '-v', 'q'
    )
    Invoke-Checked -FilePath $dotnet -ArgumentList $buildArgs -ErrorMessage 'SixZip.App 构建失败。'
} else {
    Write-Host '    已跳过构建（-SkipBuild），使用现有构建输出。'
}

# Use the build output folder (not "dotnet publish"): it keeps the complete WinUI layout
# (XBF, Views/Dialogs XBF, AppxManifest.xml, resources.pri, ThirdParty\7zip). All XBF
# payloads are embedded in resources.pri, which is what the packaged MSIX carries.
$buildOutput = Join-Path $appDirectory "bin\$Architecture\$Configuration\$tfm\$rid"
if (-not (Test-Path -LiteralPath (Join-Path $buildOutput 'SixZip.exe'))) {
    throw "找不到构建输出：$buildOutput。请去掉 -SkipBuild 重新运行。"
}

Write-Host '==> [3/5] 组装 MSIX 布局' -ForegroundColor Cyan
if (-not (Test-Path -LiteralPath $OutputDirectory)) {
    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
}
$layout = Join-Path $OutputDirectory 'layout'
if (Test-Path -LiteralPath $layout) {
    Remove-Item -LiteralPath $layout -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $layout | Out-Null

& robocopy $buildOutput $layout /E /XD AppX publish /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "复制构建输出失败（robocopy 退出码 $LASTEXITCODE）。" }

$layoutAssets = Join-Path $layout 'Assets'
New-Item -ItemType Directory -Force -Path $layoutAssets | Out-Null
Copy-Item -Path (Join-Path $appDirectory 'Assets\*.png') -Destination $layoutAssets -Force

$manifestPath = Join-Path $layout 'AppxManifest.xml'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "布局中缺少 AppxManifest.xml：$manifestPath"
}
[xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8
$packageVersion = [string]$manifest.Package.Identity.Version
$publisher = [string]$manifest.Package.Identity.Publisher
Write-Host "    包版本：$packageVersion；发布者：$publisher；架构：$Architecture"

Write-Host '==> [4/5] 打包并签名 MSIX' -ForegroundColor Cyan
$msixName = "6Zip_${packageVersion}_${Architecture}.msix"
$msixPath = Join-Path $OutputDirectory $msixName
if (Test-Path -LiteralPath $msixPath) {
    Remove-Item -LiteralPath $msixPath -Force
}

Invoke-Checked -FilePath $winapp -ArgumentList @(
    'package', $layout,
    '--cert', $CertificatePath,
    '--cert-password', $CertificatePassword,
    '--output', $msixPath
) -ErrorMessage 'MSIX 打包或签名失败。'

if (-not (Test-Path -LiteralPath $msixPath)) {
    throw "未生成预期的 MSIX：$msixPath"
}

Write-Host '==> [5/5] 复制证书并生成校验值' -ForegroundColor Cyan
$artifactCert = Join-Path $OutputDirectory '6Zip.cer'
Copy-Item -LiteralPath $cerPath -Destination $artifactCert -Force

$msixHash = (Get-FileHash -LiteralPath $msixPath -Algorithm SHA256).Hash
$certHash = (Get-FileHash -LiteralPath $artifactCert -Algorithm SHA256).Hash
$checksumPath = Join-Path $OutputDirectory 'SHA256SUMS.txt'
$checksumLines = @(
    "$msixHash  $msixName",
    "$certHash  6Zip.cer"
)
[IO.File]::WriteAllLines($checksumPath, $checksumLines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host ''
Write-Host 'MSIX 构建完成：' -ForegroundColor Green
Write-Host ("  MSIX   : {0} ({1:N1} MB)" -f $msixPath, ((Get-Item -LiteralPath $msixPath).Length / 1MB))
Write-Host "  SHA256 : $msixHash"
Write-Host "  证书   : $artifactCert（$([IO.Path]::GetFileName($artifactCert))，SHA256 $certHash）"
Write-Host "  校验值 : $checksumPath"
Write-Host '提示：本机测试请以管理员身份运行 tools\Install-Msix.ps1 安装并信任自签名证书。'
