# SilverPalace 残留进程清理

一个无需安装的 Windows 小工具：在《白银之城》退出后，手动清理仍驻留后台的
`SilverPalaceClient-Win64-Shipping.exe`，让启动器恢复可用并释放显存。

> 非官方社区工具，与游戏开发商、发行商及 NVIDIA 无关。

![工具界面预览](docs/ui-preview.png)

## 背景

在这台机器上复现到：游戏开启光线追踪后退出时，有时会出现线程死锁（任务管理器的
“分析等待链”显示游戏主进程处于死锁状态）。游戏窗口和网络日志已经结束，但
`SilverPalaceClient-Win64-Shipping.exe` 仍保持运行并继续占用约 3.4 GB 显存。
启动器检测到该进程后一直显示“游戏运行中”，重新开游戏还会叠加显存压力。

这是一个止损工具，不修复游戏本身的退出问题。它不会关闭你的光追选项；硬件本身
能运行光追，不代表游戏的光追清理路径没有问题。请把等待链截图和日志反馈给官方，
等待后续游戏或驱动更新。

## 下载与使用

**推荐：[从 GitHub Releases 下载 v1.0.0](https://github.com/NekoHaKaede/silver-palace-cleanup/releases/latest)**，
直接获取 `SilverPalaceCleanup.exe` 和 `SHA256SUMS.txt`。也可以使用仓库中的
[`dist/SilverPalaceCleanup.exe`](dist/SilverPalaceCleanup.exe)，无需安装。

1. 关闭游戏窗口，或正常退出游戏。
2. 双击 `SilverPalaceCleanup.exe`。
3. 如果显示“发现 N 个残留的游戏进程”，点击 **清理残留进程**。
4. 核对弹窗里的 PID 和启动时间，确认没有未保存的进度，然后选择“是”。
5. 看到“清理完成”后，重新打开启动器即可。

如果游戏窗口还在，工具会显示 **游戏仍在运行，未执行清理**，清理按钮不可用。
请先退出游戏，再点击“刷新”。

如果清理后启动器仍显示“游戏运行中”，先关闭启动器窗口再重新打开它。

## 安全边界

- 只匹配进程名 `SilverPalaceClient-Win64-Shipping`，并核对它位于
  `...\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe`。
  同名但路径不符的程序会被忽略。
- 只要检测到任意一个同名进程有可见游戏窗口，就不允许清理。
- 只结束**没有可见窗口**的残留游戏主进程，而且必须在确认框中再次同意。
- 不关闭启动器、NVIDIA 进程、其他程序，也不修改光追设置或游戏文件。
- 没有后台常驻、计划任务、自启动、联网或遥测，不写注册表。

`dist/SilverPalaceCleanup.exe` 是本地编译的 .NET Framework 4.8 WinForms 程序，
没有代码签名。Windows SmartScreen 或其他安全软件可能提示未知发布者或误报；
请核对下方 SHA-256，或在查看源码后按下面的方法自行编译。不要关闭安全软件。

## 从源码构建

需要 Windows 10/11 和系统自带的 .NET Framework 4.x（包含 `csc.exe`），不需要安装 SDK。
在 Windows PowerShell 中运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

输出位于 `dist/SilverPalaceCleanup.exe`。

## 测试

测试使用无害的同名替身进程，不会操作真正的游戏进程。运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

共 16 项检查：路径识别、同名但错误路径的忽略、无窗口残留扫描、启动时间记录、
带窗口进程保护、确认后终止、终止后不再报告、清理结果无错误。

如需重新生成界面预览：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1 -RenderPreview
```

## 项目结构

```text
.
├─ dist/                          # 可直接运行的发布文件
├─ docs/                          # 说明文档图片
├─ src/                           # C# 源码与清单
├─ tests/                         # 逻辑测试与离屏预览渲染器
├─ build.ps1
├─ LICENSE
└─ README.md
```

## 当前构建

- 版本：1.0.0.0
- 文件：`dist/SilverPalaceCleanup.exe`
- 大小：19,968 字节
- SHA-256：`AA456527908033358EDF33A0D308B04760E3992FA52A33FF591C2E762BA8B0D1`

这是仓库内发布文件的哈希。重新编译后 PE 时间戳等元数据可能变化，因此新生成文件的
哈希不保证与发布文件逐字节一致；以本页列出的发布文件为准。

## 许可证

[MIT](LICENSE)
