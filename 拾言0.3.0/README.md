# 拾言0.3.0

这个目录保留历史版本的构建方式。为便于对照发布包和校验值，历史构建输出仍沿用当时的文件名。新版请看[会忆0.3.1](../会忆0.3.1/README.md)。

在 Windows x64 上安装 .NET Framework 4.8 或更高版本和 64 位 PowerShell 7。使用系统 .NET Framework 的 C# 编译器和 WPF 程序集。无需提供 API 密钥。

在仓库根目录运行以下命令。

```powershell
pwsh -NoProfile -File .\拾言0.3.0\build.ps1 -Check
```

脚本从 [NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3967.48) 下载 Microsoft.Web.WebView2 1.0.3967.48，并校验固定的 SHA-256。离线时可通过 `-WebViewPackage` 提供已下载的同版本 .nupkg 文件。WebView2 的许可与声明随安装版和便携版分发。

`-Check` 需要交互式 Windows 桌面和中文字体。测试在独立临时目录内使用示例数据和模拟服务，检查分层纪要、图文卡编辑、撤销、自动保存、自选 ZIP 路径、PNG、安装目录和快捷方式。只需构建时可省略该参数。

生成的三个分发文件位于 `拾言0.3.0/dist` 目录。

- `Shiyan-3.0-Setup-win-x64.exe` 为当前用户安装，可创建桌面快捷方式。
- `Shiyan-3.0-Portable-win-x64.zip` 包含应用、三个 WebView2 组件、使用说明和许可证文件。
- `SHA256SUMS.txt` 记录两个包的 SHA-256。可用 PowerShell 的 `Get-FileHash` 比对。

测试产生的截图、示例记录、浏览器目录和本机设置不应提交或分发。正式版本只分发构建脚本列出的文件。构建过程未对程序做代码签名。
