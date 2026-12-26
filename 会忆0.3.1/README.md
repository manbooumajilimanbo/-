# 构建会忆0.3.1

使用 Windows x64、64 位 PowerShell 7、.NET Framework 4.8 和 Windows 10 或 11 SDK。构建脚本使用系统 C# 编译器、WPF 以及 SDK 中的 Windows.winmd。发布包运行时无需安装 SDK。

在仓库根目录执行以下命令。

```powershell
pwsh -NoProfile -File .\会忆0.3.1\build.ps1 -Check
```

脚本从 NuGet 获取 [Microsoft.Web.WebView2 1.0.3967.48](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3967.48)，校验固定的 SHA-256。已有该版本的包时，可在命令末尾加 `-WebViewPackage .\Microsoft.Web.WebView2.1.0.3967.48.nupkg`。

`-Check` 在独立目录中使用示例数据及模拟服务测试界面、链接阅读、配图识别、图文卡编辑与导出。需交互式 Windows 桌面、中文字体、WebView2 运行时和 Windows 中文文字识别组件。测试不需要 API 密钥。省略该参数可只构建并验证两个发行包。

安装器、便携包及 SHA256SUMS.txt 位于本目录下的 dist 文件夹。构建脚本会分别解压安装包与 ZIP，比较八个发行文件并试启动两个版本。安装器默认新建目录，已有同名目录或快捷方式会保留。

仅分发两个发行包和校验文件。构建目录、测试截图、浏览器数据和用户资料均不应打包。软件没有代码签名。安装包随附 MIT 许可证以及 WebView2 许可证和声明。

[应用使用说明](源码/使用说明.txt)　·　[返回项目首页](../README.md)
