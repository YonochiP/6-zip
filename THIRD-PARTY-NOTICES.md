# 第三方组件与许可声明

6Zip（以下简称“本软件”）自身源代码以 GNU Affero General Public License v3.0（AGPL-3.0）发布（见 [LICENSE](LICENSE)）。本软件在构建、运行或分发时包含或依赖以下第三方组件，其版权与许可归各自作者所有，并继续遵循各自的原许可。

## 随应用分发的组件

### 7-Zip 26.06

- 版权：Copyright (C) 1999-2026 Igor Pavlov
- 项目主页：<https://www.7-zip.org/>
- 分发形式：MSIX 包内的 `ThirdParty\7zip\7z.exe`、`ThirdParty\7zip\7z.dll` 与 `License.txt`，用于列出、解压与测试压缩包。
- 许可：主要为 **GNU LGPL-2.1-or-later**；`7z.dll` 中部分代码采用 **BSD 3-Clause**（LZFSE、ZSTD 解压相关代码）与 **BSD 2-Clause**（XXH64），RAR 解压引擎带有 **unRAR 许可限制**。
- 完整许可文本见 [`third_party/7zip/License.txt`](third_party/7zip/License.txt)，该文件也随安装包一起分发。
- unRAR 限制说明：原始 unRAR 源码不得用于重新开发 RAR 压缩算法（该算法为专有算法）。以独立形式或作为其他软件的一部分分发修改后的 unRAR 源码是允许的，但必须在文档与源码注释中明确声明该代码不得用于开发与 RAR（WinRAR）兼容的压缩（打包）工具。**6Zip 仅调用 7-Zip 读取、测试和解压 RAR 压缩包，不包含创建或修改 RAR 压缩包的功能。**
- 本项目未修改 7-Zip 二进制文件。7-Zip 源代码可从 <https://www.7-zip.org/download.html> 或 <https://github.com/ip7z/7zip> 获取。

### SharpCompress 1.0.0

- 版权：Copyright (c) 2025 Adam Hathcock
- 项目主页：<https://github.com/adamhathcock/sharpcompress>
- 分发形式：`SharpCompress.dll`，用于 LZIP（`.lz`）格式的回退读取/解压。
- 许可：MIT License（<https://licenses.nuget.org/MIT>）

### .NET 10 运行时与基础类库

- 版权：Copyright (c) .NET Foundation and Contributors
- 分发形式：自包含发布所包含的 .NET 运行时与程序集（`coreclr.dll`、`System.*.dll` 等）。
- 许可：MIT License（<https://github.com/dotnet/runtime/blob/main/LICENSE.TXT>）

### Windows App SDK 2.7.2 / WinUI 3

- 版权：Copyright (c) Microsoft Corporation
- 分发形式：自包含发布所包含的 Windows App SDK 运行时组件（`Microsoft.WindowsAppRuntime.dll`、`Microsoft.ui.xaml.dll`、`Microsoft.Windows.SDK.NET.dll` 等）以及 WebView2 加载器等。
- 许可：MIT License（Windows App SDK 与 WinUI 3）。自包含运行时中还包含 Microsoft 及第三方组件（如 WebView2、DirectML、ONNX Runtime、Widgets 等），分别遵循其随附的开源许可或 Microsoft 软件许可条款。
- 相关链接：<https://github.com/microsoft/WindowsAppSDK>、<https://learn.microsoft.com/windows/apps/windows-app-sdk/>

## 构建与测试期依赖（不随应用分发）

以下 NuGet 包仅用于构建或测试，不会作为独立组件随 6Zip 分发：

- Microsoft.Windows.SDK.BuildTools 10.0.28000.3231 — 构建工具（MakeAppx、MakePri 等）
- Microsoft.Windows.SDK.BuildTools.WinApp 0.8.0 — `winapp` 命令行工具，用于生成开发证书与打包 MSIX（MIT License）
- xunit、xunit.runner.visualstudio、Microsoft.NET.Test.Sdk、coverlet.collector — 单元测试框架（遵循各自许可）

## 字体与图标

- 界面图标使用 Windows 自带的 Segoe Fluent Icons / Segoe MDL2 Assets 字体字形，不额外分发字体文件。
- 6Zip 的应用图标与位图资源由仓库内的 `tools/Generate-Assets.ps1` 生成，属于本项目原创内容，随项目以 AGPL-3.0 发布。

## 商标

7-Zip、RAR、WinRAR、Windows、Microsoft、WinUI 等名称与商标归其各自权利人所有。本项目提及这些名称仅用于说明兼容性或描述功能，不表示任何关联、赞助或背书。
