# CardboardXR Screen（电脑端投屏程序）

这个程序把 Windows 电脑的**主屏幕**实时发送给 iPhone 上的 CardboardXR「PC Screen」。

## 使用步骤

1. 让电脑和 iPhone 连接在**同一个局域网**（同一个路由器/Wi-Fi）。
2. 双击 `CardboardXRScreen.exe`，保持这个黑色窗口开着。
   - 第一次运行时 Windows 可能询问防火墙权限，选择允许私有网络。
   - 本机已经添加了只允许本地子网访问 TCP 9090 的防火墙规则。
3. 窗口会列出电脑的 IPv4 地址。选择带 `LAN` 标记的那一个，例如 `192.168.1.23`。
   - 不要输入 `127.0.0.1`。
   - 如果电脑上有 VPN / Hyper-V 虚拟网卡，会列出多个地址；选和手机同一网段的那个。
4. 在 iPhone 上：
   - 打开 CardboardXR → 应用库 → **PC Screen**；
   - 点 **Set PC IP**，输入电脑窗口显示的 IP（端口默认 9090，不用输入）；
   - 点 **Connect**。
5. 第一次连接时，iOS 会询问「本地网络」权限，必须允许。若误点了拒绝，去：
   - 设置 → 隐私与安全性 → 本地网络 → CardboardXR；
   - 或者点应用里的 Settings 按钮跳转到本应用的设置页。
6. 连接成功后，电脑屏幕会出现在房间里的屏幕上。点 Reconnect 可重新连接；IP 变了就重新点 Set PC IP。

## 可选参数

```powershell
CardboardXRScreen.exe --width 1280 --fps 20 --quality 65
CardboardXRScreen.exe --width 1920 --quality 60
```

- `--width`：编码目标宽度，默认 1920；只缩小不放大。想更流畅可以降到 1280。
- `--fps`：目标帧率，默认 20；实际帧率受电脑性能和编码速度限制。
- `--quality`：JPEG 质量 30–95，默认 65。
- `--port`：默认 9090；如果改动，iPhone 的 Set PC IP 要输入 `IP:端口`。

在测试机上，1920×1080、质量 65 的实际发送帧率约每秒 9–10 帧；这是 JPEG 捕获、缩放和编码的 CPU 开销。
这个功能优先保证屏幕文字清晰度和局域网实时性；如果觉得卡顿，用 1280 宽度会略快。

## 注意

- 只捕获主显示器。
- 不会捕获鼠标指针（GDI `CopyFromScreen` 的限制）。
- DRM/受保护内容、部分独占全屏窗口可能显示为黑色。
- 电脑休眠、锁屏或发送程序关闭后，App 会显示连接中断并自动重试；电脑醒来后通常会重新连上。
- 如果 IP 是 `169.254.x.x`，通常是没有获取到 DHCP，请检查电脑网络。
- 防火墙规则命令（本机已执行过）：

```powershell
New-NetFirewallRule -DisplayName "CardboardXR Screen (TCP 9090)" -Direction Inbound -Protocol TCP -LocalPort 9090 -RemoteAddress LocalSubnet -Action Allow -Profile Any
```

## 源码

`CardboardXRScreen.cs` 是完整源码。使用 Windows 自带的 .NET Framework 4.x 编译器即可重新生成：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /platform:anycpu /optimize+ `
  /out:CardboardXRScreen.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll CardboardXRScreen.cs
```
