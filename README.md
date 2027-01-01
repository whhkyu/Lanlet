<p align="center">
  <img src="web/logo.svg" width="72" alt="Lanlet">
</p>

<h1 align="center">Lanlet · 近传</h1>

<p align="center">电脑打开一个程序，手机、掌机和其他电脑就能通过浏览器互传文件。</p>
<p align="center">
  <a href="https://github.com/whhkyu/Lanlet/releases/latest/download/Lanlet-Windows.zip"><b>下载 Windows 免安装版</b></a> ·
  <a href="https://github.com/whhkyu/Lanlet/releases">版本记录</a> ·
  <a href="README.en.md">English</a> ·
  <a href="LICENSE">MIT</a>
</p>

![近传的掌机横屏界面，两台设备正在共享一份文件和一段文字](docs/transfer.png)

## 第一次互传

1. **在电脑上**解压下载的 ZIP，将 `Lanlet.exe` 放在有足够剩余空间的可写文件夹里，双击运行。主机需要 64 位 Windows 10 或 11 和系统自带的 .NET Framework 4.x。
2. **在同一局域网的另一台设备上**扫描主机页面的二维码，或在浏览器输入页面显示的短网址（通常是 `jc.local`），再填入六位连接码。手机、平板、SteamOS 掌机等设备只需浏览器。
3. **任意一端**选择或拖入文件。电脑上还可以粘贴截图，或点「发文字」分享链接。接收方在「共享文件」里点「下载」。
4. **用完后**在主机页面点「结束互传」，或从 Windows 托盘退出。只关网页会让服务继续运行。

所有成功发送的内容都会保存在主机程序旁的 `近传收件箱`，每次启动创建独立的会话目录。停止共享会撤下列表中的文件，磁盘副本仍会保留。下次启动需要重新选择要共享的文件。

## 连接和传输

| 遇到的情况 | 操作 |
| --- | --- |
| 浏览器把短网址当作搜索词 | 在地址栏输入完整的 `http://jc.local/`。如主机显示其他名称或端口，以页面为准。 |
| 设备不支持 `.local` | 点主机的「用 IP」，选择 Wi-Fi 对应的数字地址，或直接扫码。主机地址栏里的 `127.0.0.1` 仅供本机使用。 |
| 数字地址也连不上 | 检查两端能否互访，是否用了隔离的访客网络。主机切换网络后需要重开。 |
| 想暂停大文件 | 在发送页面暂停，保留页面以便继续。未完成的上传闲置 90 分钟后会被清理。 |
| 想让旧的连接码失效 | 在主机上点「更换连接码」。这也会断开已加入的设备，已共享的文件仍在本次列表里。 |

## 共享范围与隐私

Lanlet 在 Windows 主机上运行本地 HTTP 服务。网页、图标和二维码组件已内置，运行时无需云端服务或账号。上传由主机中转，**同一会话里的所有设备都可以查看和下载共享文件**。

传输使用明文 HTTP。连接码和二维码用于控制加入权限，文件内容未经加密。请仅在可信网络和可信设备之间使用，不要向公网开放端口。发送前请确认当前在线设备和已共享的内容。提交问题时请遮住二维码、连接码、设备名和私人文件名。

## 从源码构建

在 64 位 Windows 上安装 Python 3.9 或更新版本，在仓库根目录执行以下命令。构建使用本机的 .NET Framework C# 编译器和随仓库提供的二维码源码，不需要在线安装前端依赖。

```powershell
python build.py --package
```

生成的 `dist/Lanlet.exe` 可单独运行。`dist/Lanlet-Windows.zip` 包含程序、中文说明和许可文本，`dist/SHA256SUMS.txt` 记录该压缩包的校验值。

只有自动化测试需要 Python 的 `requests` 包。默认测试仅监听本机回环地址。

```powershell
python -m pip install requests
python build.py --test
python tests/backend.py
```

可选的 `python tests/lan.py` 会在本机局域网接口短暂启动服务并测试双向传输，请在可信网络下运行。

## 参与开发

- `Main.cs` 管理托盘、单实例和浏览器启动，`Relay.cs` 处理会话、文件分块和下载。
- `ShortLink.cs` 负责在首选局域网接口上临时发布短网址，`web/` 包含界面和静态资源。
- 欢迎通过 [Issues](https://github.com/whhkyu/Lanlet/issues) 反馈使用问题，或提交带复现步骤和测试结果的拉取请求。

Lanlet 原创代码采用 [MIT 许可证](LICENSE)。二维码代码来自 [qrcode-terminal](https://github.com/gtanner/qrcode-terminal) 所带的 QRCode for JavaScript，保留其 [MIT 声明](vendor/QRCode-MIT.txt) 和 [上游许可文件](vendor/qrcode-terminal-LICENSE)。
