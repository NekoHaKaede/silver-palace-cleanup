# SilverPalace 清理工具

一个无需安装的 Windows 小工具，包含两项手动清理功能：

1. 清理《白银之城》退出后仍驻留后台的 `SilverPalaceClient-Win64-Shipping.exe`，
   让启动器恢复可用并释放显存。
2. **只清理《白银之城》旧实例留下的重复 NVIDIA 着色器缓存组**，保留当前主缓存，
   不碰其他游戏或程序。

> 非官方社区工具，与游戏开发商、发行商及 NVIDIA 无关。

![主界面](docs/ui-preview.png)

![SilverPalace 重复着色器缓存清理窗口](docs/ui-shader-cache-preview.png)

## 背景

### 退出后进程残留

在这台机器上复现到：游戏开启光线追踪后退出时，有时会出现线程死锁（任务管理器的
“分析等待链”显示游戏主进程处于死锁状态）。游戏窗口和网络日志已经结束，但
`SilverPalaceClient-Win64-Shipping.exe` 仍保持运行并继续占用约 3.4 GB 显存。
启动器检测到该进程后一直显示“游戏运行中”，重新开游戏还会叠加显存压力。

残留进程清理是止损功能，不修复游戏本身的退出问题。它不会关闭你的光追选项；
硬件本身能运行光追，不代表游戏的光追清理路径没有问题。请把等待链截图和日志
反馈给官方，等待后续游戏或驱动更新。

### 着色器缓存：为什么不能直接清空整个 DXCache

在 Windows 11、NVIDIA 610.88 驱动下，本机 2026-12-26 实测
`%LOCALAPPDATA%\NVIDIA\DXCache` 有 164 个 `.nvph` 文件，约 **9.60 GB**，
且全部是实际占用而非稀疏文件。v1.1.0 曾提供“清空整个 DXCache”，但这会连带
清掉其他游戏的缓存。v1.2.0 通过一次受控启动实验改为只清理确认属于
《白银之城》的旧重复组，**建议不要再用 v1.1.0 清缓存**。

实验与识别依据：

- 启动前记录全部 DXCache 文件、大小和占用；启动游戏并实际游玩数分钟；退出后
  在进程残留时和结束残留后再次记录。
- NVIDIA 610.88 的 `.nvph` 文件名可拆成 `TTTT MMMM KKKKKKKK.nvph`：前两段是
  驱动相关的缓存类型/版本，最后 8 位 `KKKKKKKK` 是**应用键**（exe 文件名的
  32 位哈希）。同一 exe 同时运行第二、第三个实例时，驱动使用主键 +1、+2。
- 实测 `SilverPalaceClient-Win64-Shipping.exe` 的主键是 **`77f0aa1f`**；
  `77f0aa20`、`77f0aa21` 是同一 exe 的额外实例键。启动本次游戏只打开主键组；
  两个额外组是之前多开/残留实例留下的旧缓存。
- 另一个曾被同时锁定的 `eca78583/eca78584` 组，经同样方法计算属于
  `EpicWebHelper.exe`（启动器的网页辅助组件），**不是**游戏渲染缓存，因此不清理。

本机 2026-12-26 的分类结果：

| 分类 | 应用键 | 文件数 | 大小 | 处理 |
|---|---|---:|---:|---|
| 当前主缓存 | `77f0aa1f` | 5 | 3.50 GB | **保留** |
| 旧重复实例组 | `77f0aa20`、`77f0aa21` | 7 | 2.27 GB | **可清理** |
| 其他程序/游戏及无法识别 | 其他 | 152 | 3.83 GB | **完全不动** |

规格（GB）按 Windows 常用的 1024 进制显示。其他大类如 `7c539175`、`00c3c38b`
不属于白银之城，本工具不会因为“文件大”或“类型码相同”就删除它们。

## 下载与使用

**推荐：[从 GitHub Releases 下载 v1.2.1](https://github.com/NekoHaKaede/silver-palace-cleanup/releases/latest)**，
直接获取 `SilverPalaceCleanup.exe` 和 `SHA256SUMS.txt`。也可以使用仓库中的
[`dist/SilverPalaceCleanup.exe`](dist/SilverPalaceCleanup.exe)，无需安装。
旧版可执行文件不会自动更新；请用新版覆盖或删除旧副本后再运行。

### 一、清理残留的游戏进程

1. 关闭游戏窗口，或正常退出游戏。
2. 双击 `SilverPalaceCleanup.exe`。
3. 如果显示“发现 N 个残留的游戏进程”，点击 **清理残留进程**。
4. 核对弹窗里的 PID 和启动时间，确认没有未保存的进度，然后选择“是”。
5. 看到“清理完成”后，重新打开启动器即可。

如果游戏窗口还在，工具会显示 **游戏仍在运行，未执行清理**，清理按钮不可用。
请先退出游戏，再点击“刷新”。如果清理后启动器仍显示“游戏运行中”，先关闭启动器
窗口再重新打开它。

### 二、只清理重复的 SilverPalace 着色器缓存

1. 先完全退出游戏。如果退回主窗口仍看到残留进程，先按上面的方法清理残留进程。
2. 在主窗口点击 **着色器缓存…**。窗口会列出可清理的重复缓存大小，以及将保留的
   主缓存和应用键，例如 `77f0aa20、77f0aa21`。
3. 点击 **清理重复缓存**，核对确认框后选择“是”。
4. 工具只删除这些重复应用键下的 `.nvph`。被占用的文件会跳过并报告，可关闭相关
   程序或重启后点击“刷新”重试。
5. 成功后主缓存组（本机为 5 个文件、3.50 GB）不变，重新开游戏可直接复用。

这是**手动清理**：工具不会后台常驻，不会自动定期删缓存。

## 安全边界

进程清理：

- 只匹配进程名 `SilverPalaceClient-Win64-Shipping`，并核对它位于
  `...\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe`。
  同名但路径不符的程序会被忽略。
- 只要检测到任意一个同名进程有可见游戏窗口，就不允许清理。
- 只结束**没有可见窗口**的残留游戏主进程，而且必须在确认框中再次同意。

重复缓存清理：

- 只处理 `%LOCALAPPDATA%\NVIDIA\DXCache` **顶层**的普通 `.nvph` 文件。
- 只认《白银之城》主键 `77f0aa1f` 之后连续的额外实例键，当前规则为
  `77f0aa20` 到 `77f0aa2f`（最多 +16，实测只有 +1、+2 两组）。
- **绝不删除主键 `77f0aa1f` 的文件**；其他应用键、无法解析的文件名一律视为其他文件。
- 若找不到任何主键文件，则拒绝清理孤立的高序号键组，不在缺少归属证据时猜测。
- 检测到任何 SilverPalace 游戏进程（包括无窗口残留）时拒绝清理缓存。
- 正被其他程序占用的文件会跳过并列出原因，不会强杀占用进程，也不会把失败说成成功。
- 不删除 `.dat`、其他扩展名的文件或子目录；不递归；不删除符号链接/重解析点。
- **完全不触碰 `%LOCALAPPDATA%\NVIDIA\DXCache` 以外的目录**，不修改游戏安装目录、
  更新文件、资源和存档，也不关闭启动器或 NVIDIA 进程。
- 没有后台常驻、计划任务、自启动、联网或遥测，不写注册表。

本工具对应用键的识别基于实测的 NVIDIA 610.88 命名规则。若未来驱动改变命名方式，
最可能的结果是找不到可确认的重复组而不删除任何东西，而不是误删其他程序。

### v1.2.1：修复受限启动上下文检测不到残留进程

Windows 的 Mandatory Integrity Level 会影响进程枚举。实测发现：从聊天/附件卡片等
外壳启动的进程可能运行在 **Low 完整性 (0x1000)**，此时
`Process.GetProcessesByName` 会返回空列表，即使游戏残留进程仍然存在；手动从
资源管理器双击的进程通常是 **Medium (0x2000)**，可以看到它。游戏进程自身可能是
High (0x3000)，但 Low 上下文仍可用原生 API 按 PID 查询其路径。因此 v1.2.0 与
v1.0.0 在该环境下表现不同并不是版本回归。

v1.2.1 的修复：

- 仍先按进程名正常枚举。
- 若没有找到，则从卸载注册表项 `SilverPalaceLauncherCN` 的 `InstallLocation`
  找到启动器，读取最新版本目录的 `hesdk_monitor_meta.json` 中的 `game_pid`。
- 用原生 `OpenProcess + QueryFullProcessImageNameW` 验证该 PID 的可执行路径必须精确
  匹配 `...\SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe`；
  PID 已退出、被复用或路径不符时一律忽略。
- 用 `EnumWindows` 判断该 PID 是否有可见窗口，沿用“有窗口则拒绝清理”的安全规则。

建议仍从文件资源管理器直接双击运行新版；如果是以受限上下文启动且点击清理时提示
拒绝访问，请正常双击或右键“以管理员身份运行”。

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
缓存测试只在临时目录创建小文件。运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

共 56 项检查，包括：应用键解析/边界、主缓存保留、其他程序缓存保留、未知文件名保留、
占用文件跳过与重试、无主键时拒绝清理、子目录不递归、`.dat`/无关文件不删，以及进程保护逻辑、
启动器监控元数据解析、错误应用和无效 PID 拒绝、选择最新启动器版本等。

如需重新生成两张界面预览（缓存窗口只读本机缓存大小，不会删除）：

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
│  ├─ ShaderCacheManager.cs       # DXCache 应用键识别与重复组清理
│  ├─ ShaderCacheForm.cs          # 重复缓存清理窗口
│  └─ Program.cs                  # 主窗口
├─ tests/                         # 逻辑测试与离屏预览渲染器
├─ build.ps1
├─ LICENSE
└─ README.md
```

## 当前构建

- 版本：1.2.1.0
- 文件：`dist/SilverPalaceCleanup.exe`
- 大小：40,960 字节
- SHA-256：`680AAEAB3E233C1E5D277100B38CEF9813EF0D8EC3D843EA77792D8CF6138BAD`

这是仓库内发布文件的哈希。重新编译后 PE 时间戳等元数据可能变化，因此新生成文件的
哈希不保证与发布文件逐字节一致；以本页列出的发布文件为准。

## 版本记录

- **v1.2.1**：修复从 Low 完整性/受限上下文启动时检测不到残留进程；增加基于启动器
  `hesdk_monitor_meta.json` 的 `game_pid` 备用路径与原生路径、窗口校验。
- **v1.2.0**：改用应用键识别，只清理《白银之城》的旧重复实例缓存组；保留主缓存
  和其他所有程序的缓存。取代 v1.1.0 的“清空整个 DXCache”。
- **v1.1.0**：曾新增整个 DXCache 的 `.nvph` 清理；清理范围过宽，不建议继续使用。
- **v1.0.0**：首个公开版本，清理窗口关闭后残留的 SilverPalace 游戏主进程。
  历史版本见 [Releases](https://github.com/NekoHaKaede/silver-palace-cleanup/releases)。

## 贡献者与 AI 协助

- **项目所有者与维护者**：NekoHaKaede
- **AI 开发协助**：大肥鱼（DeepSeek AI 助手，经 DeepSeek Harness 工作）

大肥鱼参与了问题诊断、代码实现、缓存归属实验分析、测试、文档与发布协助。
“大肥鱼”是本项目对所用 AI 助手的称呼，不是 GitHub 账号、仓库协作者或
DeepSeek 官方代表；该署名不代表 DeepSeek 官方贡献或背书。
完整说明见 [CONTRIBUTORS.md](CONTRIBUTORS.md)。

## 许可证

[MIT](LICENSE)
