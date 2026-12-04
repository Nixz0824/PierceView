<div align="center">

<img src="assets/brand/pierceview-logo-128.png" width="96" height="96" alt="寸镜 PierceView Logo">

# 寸镜 / PierceView

**按住 `F8`，看穿并操作最多四层后台窗口——思路留在当前应用，不频繁 `Alt+Tab`。**  
*Hold `F8` to peek through and interact with up to four background layers—without leaving your foreground app.*

[![Latest Release](https://img.shields.io/github/v/release/Nixz0824/PierceView?label=Release&color=111111&style=flat-square)](https://github.com/Nixz0824/PierceView/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-111111?style=flat-square&logo=windows)](https://github.com/Nixz0824/PierceView/releases/latest)
[![Windows CI](https://img.shields.io/github/actions/workflow/status/Nixz0824/PierceView/ci.yml?branch=main&label=Windows%20CI&style=flat-square)](https://github.com/Nixz0824/PierceView/actions/workflows/ci.yml)
[![License](https://img.shields.io/badge/License-PolyForm%20Noncommercial%201.0.0-4E4C47?style=flat-square)](LICENSE)
[![Interactive Demo](https://img.shields.io/badge/Demo-Interactive%20Site-111111?style=flat-square)](https://nixz0824.github.io/PierceView/)

[**下载 / Download**](#download) · [**快速开始 / Quick Start**](#quick-start) · [**v2.4.0 亮点 / Highlights**](#highlights) · [**工作原理 / How It Works**](#how-it-works) · [**安全与游戏避让 / Safety**](#safety) · [**构建 / Build**](#build)

</div>

![寸镜 PierceView：按住 F8 查看并操作后台窗口 / Hold F8 to view and interact with the window behind](assets/readme/hero.svg)

> [!TIP]
> **当前公开版本 / Current release:** [`v2.4.0 GPU Edition`](https://github.com/Nixz0824/PierceView/releases/tag/v2.4.0)（绿色单文件 74.83 MB，无需安装 .NET 运行时，GPU 不可用时自动回退 CPU）  
> **稳定纯 CPU 回退版 / Stable CPU fallback:** [`v2.1.0 CPU Edition`](https://github.com/Nixz0824/PierceView/releases/tag/v2.1.0) · **在线交互体验页 / Live Demo:** <https://nixz0824.github.io/PierceView/>

---

## 为什么是寸镜 / Why PierceView

很多次 `Alt+Tab` 并不是为了真正切换任务，只是想瞄一眼后台页面上的数字、AI 回复进度、参考文档或聊天消息。寸镜（PierceView）在鼠标周围打开一块**圆角羽化矩形透视区**，按真实屏幕边界同时重建宿主后方最多四层窗口，让你留在当前工作窗口即可**查看、滚动、点击、提升深层窗口或原生拖放**；松开热键，前台立刻还原。

Many `Alt+Tab` trips are not real context switches—you only need a number, an AI progress line, a reference note, or a message from another app. PierceView opens a **rounded feathered rectangular portal** around your cursor, reconstructing up to four background layers at their real screen bounds so you can **view, scroll, click, promote deeper windows, or drag-and-drop** natively without leaving your foreground app. Release the key to restore immediately.

| 场景 / Scenario | 寸镜体验 / With PierceView |
|---|---|
| **少切换 / Fewer context switches** | 对照文档、查看 AI 生成进度、瞄一眼终端日志或消息通知时，视线与焦点始终留在当前窗口。<br>*Check docs, AI progress, terminal logs, or chats without breaking focus.* |
| **不只看，还能真操作 / Real interaction** | 透视区内支持真实鼠标滚轮、点击与文本选择，并尽量维持宿主前台顺序。<br>*Scroll, click, and select natively through the portal while preserving foreground order.* |
| **点击深层即换位 / Click-to-promote** | 最多同时呈现宿主后方 `-1` 至 `-4` 四层；点击可见的深层窗口可把它换到宿主正后方的新 `-1`，绝不盖过当前应用。<br>*View up to four layers (`-1` to `-4`); click any visible deeper layer to move it directly behind the host.* |
| **原生跨应用拖放 / Native drag-and-drop** | 当两端应用和权限兼容时，可在后台直接抓起图片、文字或文件，松开热键后直接落入当前应用。<br>*Start dragging text, images, or files behind the portal, release the key, and drop into your foreground app.* |

---

<a id="highlights"></a>
## v2.4.0 核心亮点 / What's New in 2.4.0

| 模块 / Area | 2.4.0 升级内容 / Highlights |
|---|---|
| **紧凑 GPU 管线 / Compact GPU Pipeline** | 将 SwapChain 收缩为紧贴透视框尺寸并配合 `IDCompositionVisual::SetOffsetX/Y` 定位，显存与像素填充开销降低 **95%+**；新增 HLSL Early-Out 着色器、`smoothstep` 边缘羽化、DXGI 设备丢失自恢复，以及 Win11 捕获黄框自动抑制。 |
| **现代设置与双语切换 / Modern UI & `中 / EN`** | 全新深/浅色自适应无边框现代设置界面与首次启动欢迎引导卡；顶部新增一键 `中 / EN` 即时双语切换与实时多层视觉预览，完全消除原生白标题栏违和感。 |
| **游戏与反作弊智能避让 / Game Safety Guard** | 内置非侵入式 `GameSafetyGuard`（仅读取公开 D3D 全屏状态与只读进程名，零句柄打开、零注入、零读内存），智能区分常驻反作弊服务与活动游戏/全屏 D3D；支持**自动完全退出（默认最安全）**、**自动暂停并恢复**、**仅提醒并拦截**三档策略。 |
| **自定义热键与灵活操控 / Hotkeys & Modes** | 支持自由捕获自定义触发键（含功能键与鼠标侧键 `X1`/`X2`）、**按住开启 / 单击开关**双模式、会话内 `Ctrl + (+ / -)` 实时缩放透视框，以及重复启动 EXE 自动唤醒设置窗口。 |
| **更新提醒与脱敏反馈 / Updates & Feedback** | 内置只读 GitHub Releases 新版本检查（仅访问官方 API，可关闭，绝不静默下载执行），并提供一键预填脱敏诊断信息的 GitHub Issue 反馈入口与诊断复制。 |
| **崩溃自愈与瘦身打包 / Recovery & Packaging** | 新增 `SessionRecoveryLedger` 崩溃残留自愈账本与托盘「立即恢复所有窗口」；启用单文件压缩与原生多尺寸图标，发布 EXE 体积从 `180.2 MB` 降至 **`74.83 MB`（-58.5%）**。 |

---

<a id="download"></a>
## 下载 / Download

**系统要求 / Requirements:** Windows 10 (19041+) / Windows 11 x64。绿色便携，无需安装 .NET 运行时，无需管理员权限。  
*Windows 10 (19041+) / Windows 11 x64. Portable single-file app—no .NET install or administrator privileges required.*

| 文件 / File | 大小 / Size | 用途 / Purpose | SHA256 |
|---|---:|---|---|
| [**PierceView-v2.4.0-gpu-win-x64.exe**](https://github.com/Nixz0824/PierceView/releases/download/v2.4.0/PierceView-v2.4.0-gpu-win-x64.exe) | 74.83 MB | **推荐 / Recommended**：四层 GPU 透视 + 现代双语界面 + 游戏避让 + CPU 自动回退 | `4A007F960EEB8D478DA6001775F076695733BDA1343539ACE9277EDF63BE8E39` |
| [PierceView-v2.4.0-gpu-win-x64.zip](https://github.com/Nixz0824/PierceView/releases/download/v2.4.0/PierceView-v2.4.0-gpu-win-x64.zip) | 69.47 MB | 便携压缩包（含 README 与 LICENSE）/ Portable ZIP package | `0B2CCE2C8323EF140FD09FCBAEE47C72E03BA7D4B832598B31E4AC10E085C486` |
| [PierceView-v2.1.0-cpu-win-x64.zip](https://github.com/Nixz0824/PierceView/releases/download/v2.1.0/PierceView-v2.1.0-cpu-win-x64.zip) | — | 轻量纯 CPU 稳定回退压缩包 / Lightweight 2.1.0 CPU ZIP | `CCD0E3124950C5F13F6A7167662D923F6A34549CE963A37AD6A69F3B0209A0CB` |
| [PierceView-v2.1.0-cpu-win-x64.exe](https://github.com/Nixz0824/PierceView/releases/download/v2.1.0/PierceView-v2.1.0-cpu-win-x64.exe) | — | 轻量纯 CPU 单文件版 / Lightweight 2.1.0 CPU single-file | `122FDD80EB3888E5FB703D8D309574E6A7908EF180E5A89C862F4DB79D84D7BC` |

> [!NOTE]
> **关于 Windows SmartScreen 提示 / About Windows SmartScreen**  
> 当前公开版本尚未购买商业 Authenticode 代码签名证书，首次运行可能弹出“Windows 已保护你的电脑 / 未知发布者”。请**仅从本仓库 [GitHub Releases](https://github.com/Nixz0824/PierceView/releases) 下载**，在 PowerShell 中运行 `Get-FileHash .\PierceView-v2.4.0-gpu-win-x64.exe -Algorithm SHA256` 核对上表哈希一致后，点击 **「更多信息」→「仍要运行」**。来源不确定时切勿运行。  
> *Builds are currently unsigned (no Authenticode certificate). Download only from official [GitHub Releases](https://github.com/Nixz0824/PierceView/releases), verify the SHA256 checksum with `Get-FileHash`, then click **More info → Run anyway**.*

---

<a id="quick-start"></a>
## 快速开始 / Quick Start

1. **下载即用 / Download & Run** — 下载 `PierceView-v2.4.0-gpu-win-x64.exe`（或解压 `.zip`）直接双击运行，无需安装，无需管理员权限。
2. **首次欢迎引导 / First-Run Onboarding** — 首次启动会弹出简洁的欢迎引导卡介绍核心手势与安全提示；之后运行将静默常驻右下角系统托盘。
3. **开启透视 / Open the Portal** — 将鼠标停在目标位置，按住 `F8`（默认）即可打开圆角羽化透视框，查看、滚动、点击或拖放后台内容，松开立即恢复。
4. **实时调节与切换 / Live Controls** — 透视开启时按 `Ctrl + (+ / -)` 可实时缩放框体大小；可在设置中切换**鼠标侧键（X1/X2）**或**单击开关模式**。
5. **设置与托盘管理 / Settings & Tray** — 双击托盘图标（或再次双击 EXE）即可打开现代设置窗口，顶栏支持一键 `中 / EN` 切换；右键托盘可查看当前渲染后端（GPU/CPU）、**立即恢复所有窗口**、检查更新、问题反馈或完全退出。如需开机自启，可在设置页点击「打开开机启动文件夹」手动放入快捷方式（寸镜绝不修改系统注册表）。

---

<a id="how-it-works"></a>
## 如何工作与 GPU 管线 / How It Works & GPU Pipeline

![寸镜 PierceView 工作流程：停留当前窗口、按住 F8、查看滚动点击、松开恢复 / PierceView workflow: stay, hold F8, interact, release](assets/readme/workflow.svg)

寸镜 2.4 采用 **`Windows.Graphics.Capture (WGC) → D3D11 常驻纹理 → HLSL 遮挡与羽化着色器 → 紧凑 DirectComposition 表面`** 渲染管线，最多独立捕获宿主后方 `-1` 至 `-4` 四个顶层窗口：

- **真实遮挡重建（非半透明叠图）**：GPU 按每个窗口的真实屏幕坐标与 Z-order 逐像素重建遮挡，浅层遮盖处显示浅层，露出空隙处自然展现更深层，并由 Early-Out 着色器跳过透明边缘计算。
- **点击深层窗口受限提升**：点击透视框内可见的深层窗口时，寸镜只将其无激活地换到宿主正后方的新 `-1`，宿主始终保持最前；随后点击、滚轮与拖放自动跟随新的真实输入层级。
- **动态补位与无缝回退**：会话中若有来源窗口关闭或最小化，自动从更深候选中补位（上限仍严格为四层）；当环境不支持 WGC/D3D11 或设备异常时，自动回退到稳定的 `2.1.0` 单层 CPU/DWM 管线。

*PierceView 2.4 uses a `WGC → persistent D3D11 textures → HLSL occlusion & feather shader → compact DirectComposition surface` pipeline for up to four layers (`-1` to `-4`). It reconstructs real screen-space occlusion (never alpha-stacking screenshots), promotes clicked visible deep layers directly behind the host without stealing foreground focus, backfills closed/minimized sources automatically, and falls back to the stable 2.1.0 CPU/DWM pipeline whenever GPU capture is unavailable.*

![寸镜 PierceView 2.4.0 GPU 引擎：四层遮挡重建、深层提升、输入同步、动态补位与紧凑管线 / PierceView 2.4.0 GPU Engine](assets/readme/gpu-edition-upgrade.svg)

---

## 核心能力一览 / Feature Overview

| 能力 / Capability | 2.4.0 GPU 版本行为 / Version 2.4.0 Behavior |
|---|---|
| **四层遮挡重建 / 4-Layer Reconstruction** | 圆角羽化矩形按真实边界同时显示宿主后方 `-1` 至 `-4`；超过 `-4` 不识别。<br>*Reconstructs up to `-1` through `-4` at real bounds; deeper layers are ignored.* |
| **深层提升与输入同步 / Promotion & Input Sync** | 点击可见深层窗口仅提升至宿主后方新 `-1`，点击、滚轮和拖放实时同步跟随。<br>*Clicking a visible deeper layer promotes it behind the host; click, wheel, and drag follow immediately.* |
| **动态补位 / Dynamic Backfill** | 会话中来源关闭或最小化时自动从更深窗口补齐，同时复用已有 WGC 会话。<br>*Closed or minimized sources backfill automatically while reusing active WGC sessions.* |
| **紧凑 GPU 与自动回退 / Compact GPU & Fallback** | 紧凑透视框尺寸 SwapChain + DirectComposition 偏移；支持 DXGI 设备丢失自恢复与 2.1.0 CPU 自动回退。<br>*Portal-sized SwapChain with visual offset, DXGI device-lost recovery, and automatic 2.1.0 CPU fallback.* |
| **自定义热键与模式 / Hotkey & Modes** | 支持键盘功能键与鼠标侧键 `X1`/`X2`、按住 / 单击开关双模式、`Ctrl + / -` 实时调尺寸。<br>*Custom keyboard/mouse `X1`/`X2` triggers, Hold/Toggle modes, and live `Ctrl + / -` resizing.* |
| **现代设置与双语 / Modern UI & Bilingual** | 深/浅色自适应无边框设置页、首次欢迎引导、实时预览，以及顶栏一键 `中 / EN` 切换。<br>*Adaptive dark/light borderless Settings, first-run onboarding, live preview, and instant `中 / EN` toggle.* |
| **游戏智能避让 / Game Safety Guard** | 非侵入式检测活动全屏 D3D 游戏与反作弊进程，默认自动恢复窗口并安全退出（可切换自动暂停或仅提醒）。<br>*Non-invasive D3D fullscreen & anti-cheat detection with Auto-Exit (default), Auto-Pause, or Notify-Only.* |
| **更新提醒与脱敏反馈 / Updates & Feedback** | 可选只读 GitHub Releases API 更新提醒（不静默下载）；一键预填脱敏系统/版本诊断的 Issue 反馈。<br>*Optional read-only GitHub Releases check (never auto-downloads) and sanitized one-click feedback.* |
| **崩溃自愈 / Crash Recovery** | 正常退出、系统注销、异常及托盘菜单共享统一窗口恢复路径，并由本地账本支持异常中断后重启自愈。<br>*Unified window restore path plus local `active-session.json` crash recovery on next launch.* |

---

<a id="safety"></a>
## 兼容性、游戏保护与安全模型 / Compatibility, Game Safety & Security

> [!IMPORTANT]
> **游戏与反作弊安全规则 / Game & Anti-Cheat Safety Rule**  
> 寸镜 2.4 已内置**非侵入式游戏与反作弊智能避让**（默认检测到活动游戏/全屏 D3D 或反作弊启动时自动恢复窗口并安全退出，绝不打开目标进程句柄、绝不注入或读内存）。  
> **仍强烈建议在启动任何游戏、游戏启动器或反作弊服务（如 Vanguard、EAC、BattlEye、FACEIT 等，不限于网游）前从托盘完全退出寸镜。**  
> *PierceView 2.4 ships with a non-invasive Game Safety Guard (defaulting to auto-exit on active games/fullscreen D3D/anti-cheat without ever opening target handles, injecting, or reading memory). Even so, **always exit PierceView completely from the tray before launching any game, launcher, or anti-cheat service**.*

### 窗口兼容性 / Window Compatibility

- **通常兼容良好**：传统 Win32、WinForms、WPF、常规 Chromium / Edge / Chrome 浏览器页面与普通 Electron 桌面应用。
- **可能只有点击无画面或不可用**：显式无重定向窗口（`WS_EX_NOREDIRECTIONBITMAP`）、DRM/HDCP 受保护视频、硬件 Overlay、独立 D3D 子表面（如部分视频客户端）、独占全屏、UAC 安全桌面、其他虚拟桌面的隐藏窗口，以及管理员权限更高的窗口。

### 透明安全边界 / Security Boundaries

- **权限最小化**：以普通用户权限（`asInvoker`、`uiAccess=false`）本地运行，不请求管理员权限。
- **零侵入承诺**：不注入 DLL、不读写其他进程内存、不创建远程线程、不模拟输入、不安装内核驱动、不注册 `WH_KEYBOARD_LL` / `WH_MOUSE_LL` 全局低级钩子、不上传任何遥测，也不写入系统注册表自启动项。
- **严格网络白名单**：仅在 `UpdateChecker.cs` 中向唯一官方只读端点 `https://api.github.com/repos/Nixz0824/PierceView/releases/latest` 发起 HTTPS `GET` 检查新版本（可在设置中关闭），绝不静默下载或执行远程文件。
- **诚实告知**：因本工具会临时使用窗口 region、扩展样式（`WS_EX_NOACTIVATE`）、Z-order、WGC/D3D11/DirectComposition 与回退 DWM thumbnail，无法承诺与所有安全软件零冲突。

完整边界说明请查阅 [**兼容性说明 / Compatibility**](docs/COMPATIBILITY.md) 与 [**安全模型 / Security Model**](docs/SECURITY.md)。

---

## 已知限制 / Known Limitations

- **形状范围**：2.4 多层 GPU 路径固定使用圆角羽化矩形；圆形透视仍属于 2.1/2.2 单层路线。
- **四层上限**：仅解析宿主后方最多 `-1` 至 `-4` 四层；在透视框内完全被浅层遮挡、不可见的深层窗口无法直接点击提升。
- **特殊渲染表面**：部分无重定向、DRM 受保护或独立 D3D 子表面窗口可能仅接受点击而无捕获画面。
- **原生拖放依赖**：跨应用拖放取决于两端应用的原生 OLE/HTML5 格式与权限等级一致，并非所有组合都支持。
- **未签名提示**：当前开源构建未做商业代码签名，首次运行可能出现 Windows SmartScreen 提示。

---

<a id="build"></a>
## 本地构建与诊断 / Build & Diagnostics

需要 **Windows 10/11** 与 **.NET 8 SDK**。*Requires Windows 10/11 and the .NET 8 SDK.*

```powershell
# 1. 编译 Release 版本 / Build Release
dotnet build .\src\WindowPortal\WindowPortal.csproj -c Release

# 2. 运行 42 项纯逻辑自检 + 递归静态安全与白名单审计 / Run 42 self-tests & static security audit
pwsh -File .\tests\run-non-gui-tests.ps1

# 3. 托盘启动与退出冒烟测试 / Tray lifecycle smoke test
pwsh -File .\tests\tray-smoke-test.ps1

# 4. 本地一键打包单文件压缩 EXE、便携 ZIP 与 SHA256SUMS.txt / Build release artifacts
pwsh -File .\scripts\build-release.ps1
```

GUI 子系统构建建议通过 `dotnet` 运行 DLL 诊断命令，以获得稳定的控制台输出：

```powershell
dotnet .\src\WindowPortal\bin\Release\net8.0-windows10.0.19041.0\PierceView.dll --self-test
dotnet .\src\WindowPortal\bin\Release\net8.0-windows10.0.19041.0\PierceView.dll --gpu-probe
dotnet .\src\WindowPortal\bin\Release\net8.0-windows10.0.19041.0\PierceView.dll --version
dotnet .\src\WindowPortal\bin\Release\net8.0-windows10.0.19041.0\PierceView.dll --list-windows
```

---

## 文档、参与与许可 / Documentation, Contributing & License

| 文档 / Document | 说明 / Description |
|---|---|
| [架构说明 / Architecture](docs/ARCHITECTURE.md) | 2.4 四层 GPU 遮挡重建、紧凑 SwapChain、输入同步、游戏避让与 CPU 回退 |
| [兼容性说明 / Compatibility](docs/COMPATIBILITY.md) | 适用窗口类型、四层规则、常见现象排查与游戏边界 |
| [安全模型 / Security Model](docs/SECURITY.md) | 系统 API 清单、只读更新白名单、恢复边界与安全漏洞报告方式 |
| [变更记录 / Changelog](CHANGELOG.md) | 完整版本演进历史（含 `v2.4.0` 全部更新细节） |
| [贡献指南 / Contributing](CONTRIBUTING.md) | 问题反馈模板、开发边界与提交流程 |
| [产品交互体验页 / Landing Site](landing/README.md) | 在线演示站源码（<https://nixz0824.github.io/PierceView/>） |

提交 Issue 前请先阅读 [贡献指南 / Contributing](CONTRIBUTING.md)，推荐使用托盘「问题反馈」自动预填脱敏版本与环境信息，并避免上传含私人桌面内容的截图或日志。

---

### 许可协议 / License

本项目采用 [**PolyForm Noncommercial License 1.0.0**](LICENSE)：**允许个人学习与非商业使用；禁止任何商业用途**（含出售、依赖本软件核心功能的商业产品或服务、商业支持与面向销售的研发等）。商业使用须事先取得版权方书面许可。

This project is licensed under the [**PolyForm Noncommercial License 1.0.0**](LICENSE): **personal and noncommercial use is permitted; commercial use is not** (including selling the software, commercial products/services whose value substantially depends on it, commercial support, and development intended for sale). Commercial use requires prior written permission from the copyright holder.
