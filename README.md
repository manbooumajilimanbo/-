# 拾言 2.1

用文本或录音整理对话，从一个想法开始检索资料、撰写文章、制作图文卡。拾言是 Windows 桌面应用，使用 DeepSeek 接口。

以下两个下载链接指向队友已发布的原版 v2.1。融合版请使用当前分支构建。

**[下载安装版](https://github.com/manbooumajilimanbo/-/releases/download/v2.1/Shiyan-2.1-Setup-win-x64.exe)**　·　[下载免安装版](https://github.com/manbooumajilimanbo/-/releases/download/v2.1/Shiyan-2.1-Portable-win-x64.zip)　·　[校验值与版本说明](https://github.com/manbooumajilimanbo/-/releases/tag/v2.1)

## 开始使用

1. 在 Windows 10 或 11 x64 上运行安装向导，选择有写入权限的文件夹。使用便携版时，请完整解压 ZIP，再双击“拾言2.1.exe”。两个版本均未做代码签名。
2. 打开“查看示例”体验图文卡编辑。要使用 AI 功能，请在“设置 DeepSeek”中填写自己的 API 密钥。模型和工具的可用性、计费由 DeepSeek 账户及服务决定。
3. 在“新建整理”中输入对话，或在“联网资料与写作”中输入选题。完成后可查看总结、要点、表格、结构图和文章，直接拖动图文卡文字或修改文案、字号和背景色。
4. 点击“导出全部”后先选择 ZIP 的保存位置。完成提示可以打开文件夹、复制路径或定位 ZIP。只想保存当前图文卡时，点击“导出本页 PNG”。

需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 或更高版本。内置网页阅读需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。可在官方页面登录后手动选取有权使用的正文。发布前请自行核对来源和内容，并在平台编辑器中确认提交。

![使用示例数据编辑图文卡](拾言/界面预览.png)

## 数据与隐私

- 下载包不含 API 密钥、登录数据、录音、历史记录或个人导出文件。配置与记录由当前 Windows 用户加密保存。换电脑或用户需要重新配置。
- 任务输入、音频及选择用于写作的历史片段会发送到 DeepSeek。浏览网页和检索资料需要联网。请确认有权使用相关资料。
- 录音、导出文件和浏览器数据保存在本机程序目录下。导出包可能包含原文。分享软件时请使用此页的下载链接，避免直接分享使用过的程序目录。

## 源码与版本

本分支 `integrate-shiyan-2.1` 融合了 v2.1 的研究与图文卡编辑，以及分层纪要、热点对话和公众号 Markdown 编辑。队友原版的发布快照为 [v2.1](https://github.com/manbooumajilimanbo/-/tree/v2.1)。可通过 [v1.0 源码](https://github.com/manbooumajilimanbo/-/tree/v1.0) 或 [1.0 发布页](https://github.com/manbooumajilimanbo/-/releases/tag/v1.0) 回溯旧版。

[构建与测试](拾言/README.md)　·　[使用说明](拾言/使用说明.txt)　·　[更新记录](拾言/CHANGELOG.md)　·　[MIT 许可证](拾言/LICENSE)

本项目是基于 XDU 大创项目的仓库。拾言源码依照 MIT 许可证发布，第三方组件遵循各自的许可证。
