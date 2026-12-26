# 代码输入助手

Windows 便携工具。把你准备好的文本转换为键盘输入，发送到 Google Chrome 中受支持的代码编辑区或网页终端。

## 下载与使用

1. 打开 [v4.3.1 下载页](https://github.com/ghenczz/code-input-helper/releases/tag/v4.3.1)，下载 `code-input-helper-v4.3.1-windows.zip` 并解压。
2. 双击 `代码输入助手.exe`。需要 Windows 10 或 11、.NET Framework 4.8 和 Google Chrome。
3. 读取剪贴板，核对代码和输入位置，勾选确认。
4. 点击「5 秒后开始输入」，切回 Chrome 并点击目标输入区。按 F8 停止。

普通编辑区请先备份并清空内容。网页终端中的回车可能直接执行命令，请核对每一行再开始。终端识别和数据库等待均有适用范围，运行后请核对结果。

支持实操、SQL Server、头歌和 EduCoder 等符合窗口标题规则的页面。程序在本机运行，包含代码预览、行号和四档速度。

![代码输入助手 4.3.1 的窗口](docs/screenshot.png)

## 从源码构建

在 Windows PowerShell 中进入仓库目录，执行：

```powershell
.\build.ps1
```

构建脚本使用系统的 .NET Framework C# 编译器，输出位于 `dist\代码输入助手-v4.3.1`。程序与配套的 `.exe.config` 需要放在同一个目录。

## 许可证

[MIT](LICENSE)
