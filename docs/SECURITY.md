# 寸镜 / PierceView 2.4 安全模型

Security model for **PierceView 2.4 GPU Edition**. Bilingual Chinese & English reference covering privileges, system APIs, read-only update check allowlist, game safety guard, and recovery boundaries.

## 报告安全问题 / Reporting a security issue

请不要在公开 Issue 中发布利用细节、令牌、私人桌面内容或可执行样本。优先使用 GitHub 仓库 **Security → Report a vulnerability** 提交私密报告；如果该入口尚未启用，只创建一条不含敏感细节的 Issue，请求建立私密沟通渠道。

Do not post exploit details, tokens, private desktop content, or executable samples in a public issue. Prefer **Security → Report a vulnerability** in the GitHub repository. If private reporting is not enabled yet, open an issue only to request a private contact channel and omit all sensitive details.

报告应包含受影响版本与 SHA256、Windows 版本、最小复现条件、潜在影响，以及问题是否需要游戏或安全软件参与。请勿使用真实游戏账号进行高风险验证。

Include the affected version and SHA256, Windows version, minimal conditions, potential impact, and whether games or security software are involved. Do not use a real game account for risky verification.

## 当前结论 / Summary

寸镜是本地、普通用户权限（`asInvoker`）的窗口工具。它不注入 DLL、不读取或写入其他进程内存、不创建远程线程、不安装驱动、不模拟输入、不采集或上传任何遥测、不设置 Windows 自启动，也不安装全局低级键盘或鼠标钩子。

PierceView is a local, standard-user (`asInvoker`) window utility. It does not inject DLLs, read or write other-process memory, create remote threads, install drivers, synthesize input, collect or upload telemetry, configure Windows autostart, or install global low-level keyboard/mouse hooks.

**关于更新检查的严格白名单网络边界：** 为提供新版本提醒，寸镜仅在专用的 `UpdateChecker.cs` 中对唯一官方只读端点 `https://api.github.com/repos/Nixz0824/PierceView/releases/latest` 发起 HTTPS `GET` 请求（可在设置中随时关闭启动检查）。它不发送任何用户数据、不静默下载或执行远程二进制文件；问题反馈与版本下载均由用户默认浏览器打开官方 GitHub 页面。

**Strict read-only update allowlist:** For release notifications, PierceView permits read-only HTTPS `GET` requests solely inside `UpdateChecker.cs` to the pinned official endpoint `https://api.github.com/repos/Nixz0824/PierceView/releases/latest` (startup checking can be disabled in Settings). No user data is transmitted, and no remote binary is ever downloaded or executed automatically; downloads and issue feedback open official GitHub pages in the user's browser.

这不等于“不会与任何安全软件冲突”。寸镜会临时修改窗口 region、扩展样式和 Z-order，并使用 Windows Graphics Capture、D3D11、DirectComposition 或回退的 DWM thumbnail；未签名 EXE 还可能触发 SmartScreen 信誉提示。

This does not guarantee zero conflict with every security product. PierceView temporarily adjusts window regions, extended styles, and Z-order, and uses WGC, D3D11, DirectComposition, or fallback DWM thumbnails; unsigned builds may also trigger SmartScreen prompts.

## 使用的系统能力 / System capabilities used

- `GetAsyncKeyState` + `GetLastInputInfo`：轮询用户选择的触发键状态并在空闲时降频省电，不注册全局键盘/鼠标钩子。Polls the configured trigger key and throttles while idle without global hooks.
- `SetWindowRgn`：为宿主窗口创建并移动鼠标中心的小型交互孔（interaction aperture）。Creates and moves a small cursor-centered interaction aperture on the host window.
- Windows Graphics Capture + D3D11 + DirectComposition：优先捕获最多四个后台窗口，在 GPU 中按真实边界重建遮挡、圆角裁剪与平滑羽化。Captures up to four background windows and reconstructs real bounds, rounded clipping, and smooth feathering on the GPU.
- DWM thumbnail + `PrintWindow`/`BitBlt` + `UpdateLayeredWindowIndirect`：GPU 不可用或设备丢失时的 CPU 自动回退。Automatic CPU fallback when GPU capture is unavailable or lost.
- `SetWindowLongPtr(WS_EX_NOACTIVATE)`：临时避免最多四个来源窗口因鼠标操作激活。Temporarily prevents up to four captured sources from activating on click.
- `SetWindowPos`、`SetForegroundWindow`、WinEvent：当来源争夺前台时恢复宿主顺序。Restores host Z-order and foreground ownership when a source attempts to activate.
- `SetWindowPos(HWND_TOPMOST/HWND_NOTOPMOST)`：仅在透视会话内建立宿主视觉屏障，结束时恢复宿主原始置顶状态；不会保存为系统设置。Temporary topmost barrier during an active session, restored on release.
- `%LOCALAPPDATA%\PierceView\settings.json` 与 `active-session.json`：仅保存本地偏好设置与会话崩溃自愈账本（正常结束立即删除）。Stores local preferences and a transient crash-recovery ledger (deleted on clean restore).
- `SHQueryUserNotificationState` + 只读进程名称快照（`GameSafetyGuard`）：每 3 秒检查是否进入 D3D 全屏游戏或活动反作弊环境，仅读取公开系统状态与进程名，绝不打开目标进程句柄、绝不读内存，用于自动安全退出或暂停避让。Polls public fullscreen state and process names only (never opens target handles or reads memory) to step aside automatically during games/anti-cheat sessions.
- 只读 HTTPS `GET`（仅限 `UpdateChecker.cs` → 官方 GitHub Releases API）：检查是否有新版本，可关闭。Read-only HTTPS `GET` strictly limited to the official GitHub Releases API in `UpdateChecker.cs` (optional).

应用清单固定为 `asInvoker`、`uiAccess=false`，不会自动请求管理员权限。The manifest stays `asInvoker` with `uiAccess=false` and never requests elevation.

## 明确不存在的能力 / Explicitly absent capabilities

- 进程注入、内存扫描、DLL 加载、远程线程。Process injection, memory scanning, DLL loading, remote threads.
- 合成键盘或鼠标输入。Synthetic keyboard or mouse input.
- `WH_MOUSE_LL` / `WH_KEYBOARD_LL` 全局低级钩子。Global low-level keyboard or mouse hooks.
- 遥测上传、用户行为追踪、静默自动下载/安装远程更新。Telemetry uploads, tracking, or silent remote binary download/execution.
- 注册表 Run 项、计划任务、服务或其他自启动持久化。Registry Run keys, scheduled tasks, services, or autostart persistence.
- 绕过 DRM、反作弊、UAC 或安全桌面。Bypassing DRM, anti-cheat, UAC, or secure desktops.

## 游戏与反作弊 / Games and anti-cheat

寸镜 2.3 不使用低级鼠标钩子；深层选择依赖真实鼠标状态、Win32 命中测试与受限 Z-order 调整。窗口覆盖、WGC/DWM 捕获和 Z-order 操作仍可能与某些游戏或反作弊策略冲突。无法通过普通功能测试证明“绝不触发封禁”，也不应使用真实游戏账号做破坏性验证。

PierceView 2.3 does not install low-level mouse hooks. Deep-window selection uses real button state, Win32 hit-testing, and constrained Z-order changes. Window overlays, WGC/DWM capture, and Z-order operations may still conflict with some game or anti-cheat policies; ordinary testing cannot prove zero ban risk.

安全使用规则：在启动任何游戏、游戏启动器或反作弊服务前完全退出寸镜。此规则同时适用于网游和带反作弊的单机游戏。

Safety rule: fully exit PierceView from the tray before starting any game, launcher, or anti-cheat service (including single-player titles with anti-cheat).

## 恢复边界 / Recovery boundaries

松开触发键、暂停、保存新设置（尺寸、羽化、快捷键、触发方式或语言）、托盘退出、系统关机/注销及托管未处理异常均共享恢复路径，恢复宿主 region、置顶状态与来源扩展样式。若进程在透视期间被任务管理器强制结束，下次启动寸镜时会自动读取 `active-session.json` 并校验 PID，自动恢复残留窗口状态；但仍建议不要在透视开启时强制结束进程。

Releasing the trigger key, pausing, updating settings, exiting from the tray, Windows session shutdown, and unhandled managed exceptions all run the recovery path to restore host regions, topmost state, and source styles. If the process is force-killed from Task Manager during an active portal, the next launch reads `active-session.json`, validates PIDs, and restores orphaned window states automatically.

## 发布安全门槛 / Release security gates

- 每个发布包运行静态能力审计（含端点白名单校验与递归源码扫描）。Every release runs the recursive static capability and endpoint-allowlist audit.
- 对最终发布 EXE 记录 SHA256。Every release records the final EXE SHA256 checksum.
- 正式公开发布前建议完成 Authenticode 签名和 Defender 扫描。Authenticode signing and Defender scanning are recommended before public distribution.
- 任何安全软件或反作弊误报都应先停止分发、保留样本和版本哈希，再与厂商核实；不得指导用户绕过检测。On any AV/anti-cheat false positive, halt distribution, retain hashes/samples, and verify with the vendor rather than attempting bypasses.
