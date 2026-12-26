# 会忆0.3.1

把对话、录音或一篇文章整理成分层笔记、表格和结构图。你也可以从一个想法开始检索新闻、撰写文章、编辑图文卡。

**[下载 Windows 安装版](https://github.com/manbooumajilimanbo/-/releases/download/v0.3.1/Huiyi-0.3.1-Setup-win-x64.exe)**　·　[免安装 ZIP](https://github.com/manbooumajilimanbo/-/releases/download/v0.3.1/Huiyi-0.3.1-Portable-win-x64.zip)　·　[版本说明与校验值](https://github.com/manbooumajilimanbo/-/releases/tag/v0.3.1)

适用于 Windows 10 / 11 x64。下载无需登录 GitHub，也无需 ChatGPT 账号。安装程序可选择目录并创建桌面快捷方式。使用便携版请完整解压，再双击「会忆0.3.1.exe」。程序未做代码签名，下载后可用发布页的 SHA256SUMS.txt 核对文件。

![会忆首页](会忆0.3.1/界面/home-light.png)

## 第一次用

1. 点「查看示例」可以离线体验。使用 AI 整理、写作或转写时，请在「DeepSeek 设置」填写自己的 API 密钥。接口可用性和费用取决于你的 DeepSeek 账号。
2. 在首页粘贴对话、一条文章链接或导入录音。可以在「其他要求」填入“列出三个要点，每点不超过 50 字”。普通网页需有可直接读取的 HTTPS 正文。
3. 公众号或小红书链接会打开平台阅读页。按官网提示登录或验证，核对正文后再点「开始整理」。遇到图文笔记，可逐张点「识别当前配图」补充文字。请只处理有权使用的内容，发布前在官网核对并确认。
4. 在「联网资料与写作」查看新闻、热点或选择本地资料二次创作。在结果页编辑图文卡后，可以导出 Word、TXT 和 PNG。
5. 在「自定义」切换深浅色，导入图片、拖动取景框并调整缩放。生成的预览图会包含工作区正在显示的文字。

<details>
<summary>查看背景取景与实时预览</summary>

![背景取景示例](会忆0.3.1/界面/theme-crop.png)
</details>

## 运行环境与隐私

需要 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48) 或更高版本。平台阅读使用 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)，图片文字识别使用 Windows 本机中文文字识别组件。平台限制、页面改版或链接过期可能导致无法读取，可手动粘贴正文。

发布包不含任何用户密钥、登录状态、个人记录、背景图或导出文件。本机设置和记录由当前 Windows 用户加密保存。选择整理的文字、音频及要求会发送给 DeepSeek。录音、导出文件和浏览器数据保存在本机。分享软件请使用上方的下载链接，避免转发自己使用过的整个程序目录。

## 版本回溯

| 版本 | 主要功能 | 发布与源码 |
| --- | --- | --- |
| **会忆0.3.1** | 链接总结、配图文字识别、新闻热点、背景取景与新版导出 | [下载](https://github.com/manbooumajilimanbo/-/releases/tag/v0.3.1) · [源码](https://github.com/manbooumajilimanbo/-/tree/v0.3.1) |
| 拾言0.3.0 | 分层纪要、热点追问、Markdown 编辑和联网写作 | [下载](https://github.com/manbooumajilimanbo/-/releases/tag/v0.3.0) · [源码](https://github.com/manbooumajilimanbo/-/tree/v0.3.0) |
| 拾言0.2.1 | 图文卡编辑、文章生成和导出定位 | [下载](https://github.com/manbooumajilimanbo/-/releases/tag/v0.2.1) · [源码](https://github.com/manbooumajilimanbo/-/tree/v0.2.1) |
| 拾言0.1.0 | 多智能体对话与录音整理 | [下载](https://github.com/manbooumajilimanbo/-/releases/tag/v0.1.0) · [源码](https://github.com/manbooumajilimanbo/-/tree/v0.1.0) |

历史版本按新编号展示。为便于复核，历史源码快照、下载包和校验值保持原样，包内可能显示旧编号。旧标签 v1.0、v2.1、v3.0 仍可用于定位历史提交。

[使用说明](会忆0.3.1/源码/使用说明.txt)　·　[从源码构建](会忆0.3.1/README.md)　·　[MIT 许可证](会忆0.3.1/LICENSE)

本仓库基于 XDU 大创项目。第三方组件遵循各自的许可证。

Contributions are welcome!
