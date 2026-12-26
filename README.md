# SilverPalace 清理工具

一个无需安装的 Windows 小工具，包含两项手动清理功能：

1. 清理《白银之城》退出后仍驻留后台的 `SilverPalaceClient-Win64-Shipping.exe`，
   让启动器恢复可用并释放显存。
2. 清理 NVIDIA 的 DirectX 着色器缓存（DXCache 中的 `.nvph`），释放被缓存占用的
   C 盘空间。

> 非官方社区工具，与游戏开发商、发行商及 NVIDIA 无关。

![主界面](docs/ui-preview.png)

![NVIDIA 着色器缓存清理窗口](docs/ui-shader-cache-preview.png)

## 背景

### 退出后进程残留

在这台机器上复现到：游戏开启光线追踪后退出时，有时会出现线程死锁（任务管理器的
“分析等待链”显示游戏主进程处于死锁状态）。游戏窗口和网络日志已经结束，但
`SilverPalaceClient-Win64-Shipping.exe` 仍保持运行并继续占用约 3.4 GB 显存。
启动器检测到该进程后一直显示“游戏运行中”，重新开游戏还会叠加显存压力。

残留进程清理是止损功能，不修复游戏本身的退出问题。它不会关闭你的光追选项；
硬件本身能运行光追，不代表游戏的光追清理路径没有问题。请把等待链截图和日志
反馈给官方，等待后续游戏或驱动更新。

### NVIDIA 着色器缓存占用

在 Windows 11、NVIDIA 610.88 驱动下，本机 2026-12-26 实测
`%LOCALAPPDATA%\NVIDIA\DXCache` 有 164 个 `.nvph` 文件，约 **9.60 GB**，
且全部是实际占用而非稀疏文件。长期游玩后这类驱动缓存可能积得很大。
v1.0.0 只能清理残留进程，不能清理这些缓存；v1.1.0 新增了该功能。

需要特别说明：

- `.nvph` 是 NVIDIA 驱动的 D3D12 管线缓存，由全机 DirectX 程序共享，**无法可靠地
  按游戏区分**。文件名是哈希，本机 610.88 的缓存里也没有找到可用的明文游戏名。
  因而本工具不会猜归属、也不会谎称“只删《白银之城》的缓存”，而是清理整个
  DXCache 中的 `.nvph`。
- [NVIDIA 官方支持文档](https://nvidia.custhelp.com/app/answers/detail/a_id/5735/~/deleting-nvidia-shader-cache-files)
  将删除 `DXCache` 中的缓存文件列为清理着色器缓存的方法。这些文件会在后续运行时
  按需重建，不是游戏存档。
- 清空后，各游戏/程序的首次启动可能需要重新编译着色器，出现加载变慢或几分钟的
  卡顿。这是重建缓存的正常代价，不是文件损坏。

## 下载与使用

**推荐：[从 GitHub Releases 下载 v1.1.0](https://github.com/NekoHaKaede/silver-palace-cleanup/releases/latest)**，
直接获取 `SilverPalaceCleanup.exe` 和 `SHA256SUMS.txt`。也可以使用仓库中的
[`dist/SilverPalaceCleanup.exe`](dist/SilverPalaceCleanup.exe)，无需安装。

### 一、清理残留的游戏进程

1. 关闭游戏窗口，或正常退出游戏。
2. 双击 `SilverPalaceCleanup.exe`。
3. 如果显示“发现 N 个残留的游戏进程”，点击 **清理残留进程**。
4. 核对弹窗里的 PID 和启动时间，确认没有未保存的进度，然后选择“是”。
5. 看到“清理完成”后，重新打开启动器即可。

如果游戏窗口还在，工具会显示 **游戏仍在运行，未执行清理**，清理按钮不可用。
请先退出游戏，再点击“刷新”。如果清理后启动器仍显示“游戏运行中”，先关闭启动器
窗口再重新打开它。

### 二、清理 NVIDIA 着色器缓存

1. 先完全退出游戏。如果退回主窗口仍看到残留进程，先按上面的方法清理残留进程。
2. 在主窗口点击 **着色器缓存…**。新窗口会显示 DXCache 的 `.nvph` 数量和总大小。
3. 点击 **清空 DXCache**，阅读提醒并确认。工具会再次检查没有 SilverPalace 进程。
4. 等待结果。若提示部分文件被占用，先关闭 NVIDIA App、叠加层/录制、其他游戏或
   3D 程序，再点“刷新”重试；重启电脑后也会解除占用。
5. 清理完成后可重新开游戏。首次启动会重新编译着色器，可能暂时变慢或卡顿。

这是**手动清理**：工具不会后台常驻，也不会自动定期删缓存。

## 安全边界

进程清理：

- 只匹配进程名 `SilverPalaceClient-Win64-Shipping`，并核对它位于
  `...\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe`。
  同名但路径不符的程序会被忽略。
- 只要检测到任意一个同名进程有可见游戏窗口，就不允许清理。
- 只结束**没有可见窗口**的残留游戏主进程，而且必须在确认框中再次同意。

着色器缓存清理：

- 只处理 `%LOCALAPPDATA%\NVIDIA\DXCache` **顶层**的普通 `.nvph` 文件。
- 不删除 `.dat`、其他扩展名的文件或子目录；不递归；不删除符号链接/重解析点。
- 检测到任何 SilverPalace 游戏进程（包括无窗口残留）时拒绝清理。
- 正被其他程序占用的文件会跳过并列出原因，不会强杀占用进程，也不会把失败说成成功。
- 不修改光追设置、游戏文件、存档，不关闭启动器或 NVIDIA 进程。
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

测试不会操作真正的游戏进程，也不会删除真实着色器缓存：进程测试使用临时同名替身，
缓存测试只在临时目录创建小文件，并验证占用文件被跳过、保护其他文件和子目录等行为。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

共 37 项检查，覆盖进程扫描/保护/结束，以及缓存扫描、字节统计、占用跳过、重试清理、
不误删 `.dat`/无关文件/子目录等。

如需重新生成两张界面预览（缓存窗口预览只读取本机缓存大小，不会删除）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1 -RenderPreview
```

## 项目结构

```text
.
├─ dist/                          # 可直接运行的发布文件
├─ docs/                          # 说明文档图片
├─ src/                           # C# 源码与清单
│  ├─ GameProcessManager.cs       # 残留进程扫描与结束
│  ├─ ShaderCacheManager.cs       # DXCache .nvph 扫描与清理
│  ├─ ShaderCacheForm.cs          # 着色器缓存清理窗口
│  └─ Program.cs                  # 主窗口
├─ tests/                         # 逻辑测试与离屏预览渲染器
├─ build.ps1
├─ LICENSE
└─ README.md
```

## 当前构建

- 版本：1.1.0.0
- 文件：`dist/SilverPalaceCleanup.exe`
- 大小：32,768 字节
- SHA-256：`9E11485B7C478828E50E43D119EE70C03E0CE068D9161F524689D559BD86DB48`

这是仓库内发布文件的哈希。重新编译后 PE 时间戳等元数据可能变化，因此新生成文件的
哈希不保证与发布文件逐字节一致；以本页列出的发布文件为准。

## 版本记录

- **v1.1.0**：新增 NVIDIA DXCache `.nvph` 着色器缓存扫描与手动清理。
- **v1.0.0**：首个公开版本，清理窗口关闭后残留的 SilverPalace 游戏主进程。
  历史版本见 [Releases](https://github.com/NekoHaKaede/silver-palace-cleanup/releases)。

## 许可证

[MIT](LICENSE)
