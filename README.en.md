# Lanlet · 近传

Share files, screenshots and text between browsers on the same local network. Run one portable program on a Windows PC. Phones, handhelds and other computers can join from a browser. The interface is in Simplified Chinese.

[Download the portable Windows ZIP](https://github.com/whhkyu/Lanlet/releases/latest/download/Lanlet-Windows.zip) · [简体中文](README.md) · [MIT license](LICENSE)

![Two devices sharing a ZIP file and a text note](docs/transfer.png)

## Send your first file

1. Extract the ZIP to a writable folder on a 64-bit Windows 10 or 11 PC with .NET Framework 4.x. Run `Lanlet.exe`. Leave space for incoming files.
2. Scan the QR code from another device on the same network, or type the displayed address (usually `http://jc.local/`) into its browser and enter the six-digit code. If the name fails to resolve, choose **IP 地址** on the host to see its numeric address.
3. Choose **选择文件** to send files or **发送文字** to send text. You can also drop files or paste screenshots. Select **下载** on the receiving device to download.
4. Choose **结束互传** on the host or quit from the system tray when finished. Closing the browser alone keeps the host running.

The host saves a copy of each completed transfer in a session folder under `近传收件箱` beside the executable. Stopping sharing keeps those copies on disk. Uploads can be paused and resumed while the sending tab stays open. Inactive uploads expire after 90 minutes.

## Manage local files

Only the host can open **本地历史** to search current and previous sessions. Use the trash icon for one file or select several and choose **删除**. Select all applies to the current page of up to 100 items. The folder icon opens the inbox.

Confirming permanently deletes selected inbox files without using the Recycle Bin and stops sharing them. Originals outside the inbox and downloads on other devices are unaffected. Files in use or changed since the last refresh are skipped. The list is built from the session folders, so review any files you put there manually.

## Remember a device

After the first connection, match the four characters beside **本机** on the guest with the entry under **在线设备** on the host. Choose **信任** and confirm on the host. Keep both pages open until **已信任此设备** appears. The same browser can now rejoin at the same address for 90 days, including after leaving the session or restarting the host.

Select the shield icon next to **在线设备** on the host to revoke an online or offline browser. A guest can also select **取消对本机的信任** to forget its own approval. Changing the PIN disconnects temporary guests and keeps trusted browsers connected.

Use this only for personal browsers. Trusted guests can see future shared files. Browser profiles, operating systems, IP addresses and local names may have different cookies. Private browsing or clearing cookies can require pairing again. The host keeps names, token digests and expiry times under %LOCALAPPDATA%\Lanlet for the current Windows user.

## Privacy

Every participant can download every item shared in the current session. The host relays files over **unencrypted HTTP**. The short code and QR link control access. Only use Lanlet on a trusted network with trusted participants. Keep the service off the public internet. Avoid posting QR codes, access codes, device names or private filenames in bug reports.

## Build and test on Windows

With Python 3.9+ and the Windows .NET Framework compiler, run `python build.py --package`. The app and ZIP appear in `dist/`. All browser assets and QR modules are included locally.

The loopback tests require the Python `requests` package.

```powershell
python -m pip install requests
python build.py --test
python tests/backend.py
python tests/trust.py
python tests/history.py
```

For an optional network test, `python tests/lan.py` temporarily starts a listener on local network interfaces. Use a trusted LAN.

Lanlet is released under the [MIT license](LICENSE). The bundled QR code modules retain their [original license](vendor/QRCode-MIT.txt) and [upstream notices](vendor/qrcode-terminal-LICENSE).
