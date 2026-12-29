<div align="center">
  <img src="src/SixZip.App/Assets/AppLogo.png" width="96" alt="6Zip 图标" />
  <h1>6Zip</h1>
  <p><strong>0.30.0 Build 32</strong> · 基于 7-Zip 26.06 的 Windows 压缩包浏览与解压工具</p>
  <p>
    <a href="https://github.com/YonochiP/6-zip/releases/latest">下载最新版本</a> ·
    <a href="LICENSE">AGPL-3.0 许可证</a> ·
    <a href="THIRD-PARTY-NOTICES.md">第三方组件声明</a>
  </p>
</div>

![主页](docs/screenshots/home.png)

6Zip 是一款使用 **WinUI 3（Windows App SDK 2.7.2）** 与 **.NET 10** 构建的现代 Windows 压缩包工具，内置官方 **7-Zip 26.06** 作为解压引擎。0.30 版本聚焦于**浏览压缩包**与**解压**两件事：打开常见格式、快速查看内容、选择合适的方式安全解压。

> 当前为 0.30 早期预览版，仅支持**浏览与解压**。创建压缩包、添加文件、删除文件、编辑等入口会提示“正在开发中”。

## 界面预览

| 压缩包浏览（大图标视图） | 列表视图 |
| --- | --- |
| ![浏览](docs/screenshots/archive-browse.png) | ![列表视图](docs/screenshots/archive-list.png) |

| 搜索文件 | 解压完成提示 |
| --- | --- |
| ![搜索](docs/screenshots/archive-search.png) | ![解压完成](docs/screenshots/extract-done.png) |

| 解压进度 | 嵌套 TAR.GZ 透明浏览 |
| --- | --- |
| ![进度](docs/screenshots/extract-progress.png) | ![TAR.GZ](docs/screenshots/tar-gz.png) |

| 关于 6Zip | 平铺视图 |
| --- | --- |
| ![关于](docs/screenshots/about.png) | ![平铺视图](docs/screenshots/archive-tiles.png) |

## 功能特性

### 浏览

- 支持 7-Zip 可读取的常见压缩格式：`zip` / `zipx` / `jar` / `apk`、`7z`、`rar` / `cbr`、分卷压缩包（`partN.rar`、`*.7z.001` 等，自动解析首个分卷）、`tar`、`tgz` / `tar.gz`、`tbz2` / `tar.bz2`、`txz` / `tar.xz`、`gz`、`bz2`、`xz`、`lzma`、`lz`（LZIP，使用 SharpCompress 回退）、`dmg`、`iso`、`cab`、`pkg`、`xar`、`rpm`、`msi`、`cpio`、`lzh`、`arj`、`swf` 等。
- **嵌套 tar 透明浏览**：`.tar.gz` / `.tar.xz` / `.tar.bz2` 等自动解包外层后直接展示 tar 内容，无需手动二次解压。
- 三种视图：**大图标视图**（默认）、列表视图（名称 / 修改日期 / 大小 / 压缩后大小）、平铺视图，状态自动记忆。
- 搜索框实时按路径过滤压缩包内文件；状态栏显示文件/文件夹数量、所选数量与压缩包大小。
- 面包屑路径导航、加密文件锁形标记、空文件夹与嵌套目录支持。
- 可将窗口置顶；支持将压缩包直接拖放到窗口打开，也支持从命令行传入压缩包路径。

### 解压

- **解压**（默认）：在压缩包旁边创建同名文件夹并解压其中；若目标文件夹已存在且非空，会先弹出确认。
- **智能解压**：如果压缩包只有一个顶层项目，则直接解压到当前目录；否则与默认解压一致。
- **高级解压**：自定义目标文件夹、是否解压到子文件夹（默认勾选，子文件夹名默认为压缩包名）、覆盖策略（覆盖 / 跳过 / 自动重命名）、压缩包密码、解压完成后打开文件夹（默认关闭）。
- **测试**：调用 `7z t` 校验压缩包完整性并显示结果。
- 加密压缩包：支持密码对话框（可显示/隐藏密码）、密码错误提示与重试；同一压缩包在同一次会话中记住密码。
- 解压过程显示进度浮层（当前文件、百分比、进度条），可随时**取消**；完成后通过 InfoBar 显示结果并可一键“打开文件夹”。
- **路径安全**：解压前校验所有条目路径，阻止 `..`、绝对路径、符号链接等路径穿越攻击。
- 结果与错误信息本地化提示；中文界面。

### 外观与界面

- 自绘标题栏：左侧 Logo 与 6Zip 名称、居中页面导航（压缩包 / 主页 / 工具）、右侧系统最小化/最大化/关闭按钮。
- 三页导航：**主页**、**压缩包**、**工具**（工具页目前为“工具正在制作”占位）。
- **外观**（主页右上角）：
  - 主题：跟随系统 / 浅色 / 深色。
  - 背景材质：自动 / 云母（Mica，Windows 11）/ 亚克力（Acrylic）/ 壁纸 / 纯色。
  - 壁纸图片：选择本地图片并复制到应用数据目录；纯色背景提供 12 种预设色。
  - 高对比度模式下自动停用透明效果与壁纸，改用系统窗口背景色。
  - 一键“恢复默认外观”。
- 设置自动保存到应用本地数据目录（`settings.json`）。

### 作用范围（0.30）

| 功能 | 状态 |
| --- | --- |
| 打开 / 浏览压缩包（三种视图、搜索、文件夹导航） | ✅ |
| 解压 / 智能解压 / 高级解压 / 测试 | ✅ |
| 密码输入与重试、进度与取消、路径安全校验 | ✅ |
| 外观自定义（主题、背景材质、壁纸、纯色） | ✅ |
| 创建压缩包、添加文件、删除文件、编辑 | 🚧 提示“正在开发中” |
| 工具页（批量工具等） | 🚧 占位页 |

## 下载与安装

发布包为 **x64 MSIX**（自包含，无需单独安装 .NET 或 Windows App SDK 运行时）。

1. 打开 [Releases](https://github.com/YonochiP/6-zip/releases) 页面，下载：
   - `6Zip_0.30.0.32_x64.msix`
   - `6Zip.cer`（自签名代码签名证书的公钥）
   - `SHA256SUMS.txt`
   - 可选的 `Install-Msix.ps1`
2. 将 `6Zip_0.30.0.32_x64.msix`、`6Zip.cer`、`Install-Msix.ps1` 放在同一文件夹，右键 PowerShell 运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\Install-Msix.ps1
```

安装脚本会自动请求管理员权限（UAC），将 `6Zip.cer` 导入本机“受信任的人”证书存储，然后安装 MSIX 并启动 6Zip。

<details>
<summary>手动安装步骤</summary>

1. 以管理员身份打开 PowerShell，导入证书：

   ```powershell
   Import-Certificate -FilePath .\6Zip.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
   ```

2. 安装并启动：

   ```powershell
   Add-AppxPackage -Path .\6Zip_0.30.0.32_x64.msix
   explorer.exe shell:AppsFolder\SixZip.Desktop_rmx6h4qr2bqb8!App
   ```

如果安装时报 `0x800B0109`（根证书不受信任），请再把证书导入 `Cert:\LocalMachine\Root` 后重试。安装脚本会自动处理这一步。

</details>

> **关于证书**：本项目目前没有商业代码签名证书，MSIX 使用自签名开发证书签名，因此首次安装需要信任随附的 `6Zip.cer`。证书主题为 `CN=SixZip`，有效期 5 年；`6Zip.cer` 仅包含公钥，私钥不会公开或提交到仓库。
>
> 系统要求：Windows 10 1809（17763）或更高版本，x64；推荐 Windows 11（云母背景与完整标题栏自定义在 Windows 11 上效果最佳）。Windows 10 上自动使用亚克力（Acrylic）背景。

## 使用说明

- **打开压缩包**：主页点击“浏览”，或在“压缩包”页点击“浏览压缩包”，或直接把压缩包拖入窗口；也可以从命令行传入路径。
- **浏览**：双击文件夹进入，使用面包屑返回上级；双击文件不会启动外部程序（0.30 范围）。
- **解压**：点击工具栏中的“解压”主按钮执行默认解压，点击右侧下拉箭头可选择“解压 / 智能解压 / 高级解压 / 测试”。
- **密码**：遇到加密压缩包会弹出密码框；输错会给出提示并允许重新输入。
- **视图与搜索**：工具栏“视图”切换列表 / 大图标 / 平铺；搜索框输入关键字即时过滤。
- **置顶**：工具栏右侧“置顶”按钮切换窗口始终置顶。
- **关闭压缩包**：点击文件列表上方的 “×” 按钮。

## 从源码构建

### 环境要求

- Windows 11 x64（构建 x64 包；Windows 10 可用于运行）
- [.NET SDK 10.0.300+](https://dotnet.microsoft.com/)
- 首次还原 NuGet 包时可访问网络（Windows App SDK 2.7.2、Windows SDK BuildTools、SharpCompress、xunit 等）

### 构建与测试

```powershell
# 1. 运行核心单元测试（65 项）
dotnet test tests\SixZip.Core.Tests\SixZip.Core.Tests.csproj

# 2. 构建并运行调试版（需开启 Windows 开发者模式，然后注册 AppX 清单）
dotnet build src\SixZip.App\SixZip.App.csproj -c Debug -p:Platform=x64
Add-AppxPackage -Register src\SixZip.App\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\AppX\AppxManifest.xml
```

### 生成 MSIX

```powershell
# 可选：生成新的自签名证书（certs\6ZipDev.pfx / .cer）；不运行则 Build-Msix 自动生成
pwsh -File tools\New-DevCert.ps1

# 运行测试 → Release 发布 → 组装布局 → winapp 打包 + 签名 → artifacts\
pwsh -File tools\Build-Msix.ps1
```

产物位于 `artifacts\`：

| 文件 | 说明 |
| --- | --- |
| `6Zip_0.30.0.32_x64.msix` | MSIX 安装包（已签名） |
| `6Zip.cer` | 自签名证书公钥（随 Release 分发） |
| `SHA256SUMS.txt` | 安装包与证书的 SHA-256 校验值 |
| `layout\` | MSIX 打包所用的布局目录（可删除） |

安装本机构建的包（需要管理员权限）：

```powershell
pwsh -File tools\Install-Msix.ps1
```

> 仓库不会提交 `artifacts\`、`certs\` 中的私钥、`bin\`、`obj\` 等构建产物。`Build-Msix.ps1` 需要 `winapp.exe`（来自 `Microsoft.Windows.SDK.BuildTools.WinApp` NuGet 包），构建一次应用后会自动定位。

### 工具脚本

| 脚本 | 作用 |
| --- | --- |
| `tools/Generate-Assets.ps1` | 使用 System.Drawing 重新生成应用图标、磁贴与启动画面 PNG |
| `tools/New-DevCert.ps1` | 生成 CN=SixZip 的自签名代码签名证书（PFX + CER） |
| `tools/Build-Msix.ps1` | 测试、发布、打包并签名 MSIX，生成校验值 |
| `tools/Install-Msix.ps1` | 提权导入证书、安装 MSIX 并启动（支持 `-Uninstall`、`-NoLaunch`） |

## 仓库结构

```text
6Zip.sln
Directory.Build.props            公共版本号 / 版权信息（0.30.0 Build 32）
src/
  SixZip.Core/                   解压核心库（无 UI 依赖）
    Archives/                    引擎服务、会话、格式识别、分卷解析、解压规划、路径安全、LZIP 回退
    SevenZip/                    7-Zip 进程封装与输出解析（列表 / 进度 / 错误）
  SixZip.App/                    WinUI 3 桌面应用
    Views/                       HomeView / ArchiveView / ToolsView
    Dialogs/                     PasswordDialog / AdvancedExtractDialog / AboutDialog
    Services/                    AppearanceService / SettingsService / FilePickerService / DialogHelper 等
    Models/                      EntryRow / AppSettings / ColorSwatch 等
tests/
  SixZip.Core.Tests/             65 项 xUnit 测试（解析、路径安全、分卷、解压、集成测试）
third_party/
  7zip/                          官方 7-Zip 26.06（7z.exe、7z.dll、License.txt）
tools/                           证书、构建、打包、安装与资源生成脚本
docs/screenshots/                README 截图
```

## 技术细节

- **解压引擎**：调用随包内置的官方 `7z.exe` / `7z.dll`（26.06），通过 `-slt` 列表输出与进度输出解析构建目录树、进度与错误映射；对 `.lz` 等使用 SharpCompress 1.0.0 作为回退。
- **路径安全**：`PathSafety` 在解压规划阶段拒绝绝对路径、`..` 穿越、非法字符与符号链接条目；解压时校验目标路径始终位于目标目录内。
- **主题与背景**：`AppearanceService` 负责主题、Mica / Acrylic、壁纸与纯色背景，并监听 `UISettings.ColorValuesChanged` 与 `AccessibilitySettings.HighContrast` 以在高对比度模式下关闭透明与壁纸。
- **单实例界面**：三个页面视图在主窗口中各创建一次，通过 `Visibility` 切换以保留状态；设置通过 `SettingsService` 持久化。
- **崩溃日志**：未处理异常会写入 `%LOCALAPPDATA%\6Zip\logs\crash.log`。

## 已知限制

- 0.30 仅支持浏览与解压；创建、添加、删除、编辑与批量工具尚未实现，相关按钮会提示“正在开发中”。
- MSIX 使用自签名证书签名，需要按上文信任证书后才能安装；部分安全软件可能会对自签名包给出提示。
- 仅提供简体中文界面。
- Windows 10 上自绘标题栏依赖系统标题栏自定义能力；若系统不支持，会自动隐藏自绘标题栏并使用系统标题栏。
- 受限于 7-Zip 与系统环境，个别专有格式（如部分加密或分卷镜像）可能无法读取。

## 许可

- 6Zip 自身代码采用 [GNU Affero General Public License v3.0](LICENSE)（AGPL-3.0）发布。
- 第三方组件（7-Zip、SharpCompress、.NET、Windows App SDK 等）的版权与许可见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) 与 [`third_party/7zip/License.txt`](third_party/7zip/License.txt)。
