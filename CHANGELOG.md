# Changelog

本项目采用 [Semantic Versioning](https://semver.org/)。用户可见变更记录如下。

This project follows [Semantic Versioning](https://semver.org/). User-facing changes are listed below.

## [Unreleased]

## [2.4.0] - 2026-12-04

### Added
- 新增设置界面顶部与首次欢迎卡片的「中 / EN」实时双语切换开关，与通用设置联动并即时刷新全部界面文本与预览标签。
- 新增「游戏与反作弊智能避让（`GameSafetyGuard`）」：非侵入式监测 Windows D3D 全屏状态（`SHQueryUserNotificationState`）与公开进程名（零句柄打开、零内存读取），区分常驻反作弊服务（温和提醒）与活动游戏/按需反作弊（默认自动恢复窗口并安全退出，可选自动暂停或仅提醒），并在按下触发键瞬间拦截游戏窗口挖孔。
- 全新重设计极简现代无边框设置界面（一体式可拖拽顶栏、左侧导航 + 右侧圆角卡片、自绘圆角步进器/暖金滑块/暗亮双色下拉选择器/滑动开关 + 多层桌面实时预览画布 + 炭墨/纸白深浅双主题），并新增首次启动欢迎引导卡（`WelcomeOnboardingForm`）、托盘「立即恢复所有窗口」按钮、「打开开机启动文件夹」入口与一键发行打包脚本 `scripts/build-release.ps1`（生成压缩单文件 EXE + 便携 ZIP + `SHA256SUMS.txt`）。
- 新增「更新与反馈」板块：支持手动及可选启动时检查更新（严格只读访问官方 GitHub Releases API、零遥测、不静默下载执行）、新版本弹窗提醒与忽略版本、一键预填脱敏环境诊断信息的问题反馈与复制诊断功能。
- 新增自定义触发快捷键（支持键盘功能键、鼠标侧键 X1/X2 及按键捕获）、按住/单击开关双触发模式，以及透视会话内 `Ctrl + (+ / -)` 实时调尺寸。
- 新增托盘实时渲染后端状态显示、二次启动直接唤出设置窗口。
- 新增会话崩溃恢复账本（`SessionRecoveryLedger`）与托盘模式紧急恢复钩子（`ProcessExit`、`UnhandledException`、`SessionEnding`），意外强杀后下次启动可自动恢复残留窗口状态。
- 新增自动 Release 构建工作流（`.github/workflows/release.yml`）、多尺寸原生程序图标（`pierceview.ico`）与单文件压缩打包（发布 EXE 体积从 180.2 MB 降至 74.8 MB）。

### Changed
- **GPU 渲染管线全面提速降显存**：SwapChain 改为紧凑的透视框尺寸（`FrameWidth × FrameHeight`）并通过 DirectComposition Visual Offset 定位（显存与填充率降低 95%+，支持多屏热插拔）；HLSL 改为框外剔除 + 由浅入深 Early-Out + `smoothstep` 平滑羽化；Win11 上自动关闭 WGC 黄色捕获边框，并支持会话中后台窗口缩放 `Recreate`。
- **热更新与省电**：保存设置直接原地热更新 GPU/Region 参数，不再销毁重建 D3D11/DirectComposition；`DwmPortalOverlay` 改为按需懒加载并使用 `UpdateLayeredWindowIndirect` 脏矩形提交；空闲超过 5 秒后自动降频轮询省电。
- **官网介绍页全面升级**：互动舞台升级为多窗口（`-1`~`-3`）遮挡重建与点击深层提升演示；修复 `≤900px` 移动端丢失标题与下载按钮及触屏手势 Bug；压缩 Logo（722 KB → 3.3 KB）并补全 OG 封面卡片、SEO、首次访问统计修复与无障碍支持。

### Fixed
- 修复 GPU 设备丢失（`DXGI_ERROR_DEVICE_REMOVED/RESET/HUNG`）被吞掉导致永久冻帧的问题，改为立即回退 CPU 并在后续会话自动重建 GPU 自愈。
- 修复 `GpuPortalOverlay` 构造失败资源泄漏、`DwmPortalOverlay` 遗漏 `_foregroundGuard.Dispose()`、左手鼠标主键识别、`GetAsyncKeyState` 历史低位误判、Shell 窗口被误选为后台来源、`ForegroundZOrderGuard` 2ms 复查睡眠精度及无响应窗口 `AttachThreadInput` 阻塞风险。
- 修复 `dynamic-source-reconciliation-probe.ps1` 在 1080p 屏幕硬编码宽度 `2000` 失败、探针复跑残留旧日志及 `finally` 未强杀孤儿进程的问题；增强 `security-static-audit.ps1` 为递归扫描与端点白名单审计。

## [2.3.0] - 2026-08-14

### GPU Edition / GPU 版本

- 将用户验证通过的 `2.3.0-multilayer-alpha.9` 收口为正式 GPU 版本；沿用 2.2.0 的 WGC/D3D11/DirectComposition 固定显示层和 2.1.0 CPU 自动回退，不改变轻量托盘工具定位。
- Promote the user-validated `2.3.0-multilayer-alpha.9` to the stable GPU Edition. It retains the 2.2.0 WGC/D3D11/DirectComposition fixed display surface, the 2.1.0 automatic CPU fallback, and the lightweight tray-utility form.

### Added

- 按真实屏幕边界和 Z-order 同时重建宿主后方最多 `-1` 至 `-4` 四层窗口；浅层覆盖处显示浅层，未覆盖处继续显示更深层，超过 `-4` 不识别。
- Reconstruct at most layers `-1` through `-4` behind the host from real screen bounds and Z-order. Shallower windows win where they cover, uncovered pixels reveal deeper layers, and anything beyond `-4` is ignored.
- 点击透视框内可见的深层窗口时，只把它提升为宿主正后方的新 `-1`；宿主保持前台，其他后台来源保持相对顺序。
- Clicking a visible deeper window promotes it only to the new `-1` slot behind the host. The host remains foreground and other background sources preserve their relative order.
- F8 会话中关闭或最小化来源后自动从更深候选补位，仍严格限制最多四层；仍有效的 WGC 会话和纹理继续复用。
- Backfill automatically from deeper candidates when a source closes or minimizes during F8, while retaining the strict four-layer limit and reusing valid WGC sessions and textures.

### Changed

- 2.3 多层 GPU 路径固定使用圆角羽化矩形。点击、滚轮和拖放与视觉新 `-1` 的真实 Windows 输入层级同步，不只改变画面顺序。
- The 2.3 multi-window GPU path uses a rounded feathered rectangle. Click, wheel, and drag input stays synchronized with the physical Windows order of the visual new `-1`, not merely its displayed order.
- 深层交换优先等待被提升来源产生新帧，最长保留旧完整合成 8 ms；单路抓帧异常或一次补位竞态改为保帧重试，不立即拆毁显示层。
- Deep-window switching prefers a fresh frame from the promoted source and holds the previous complete composition for at most 8 ms. A single capture error or one reconciliation race now keeps the last frame and retries instead of tearing down the display.

### Fixed

- 以临时置顶屏障、宿主拥有显示层、来源非激活样式和 2 ms 前台复查阻止后台来源因原生点击短暂覆盖宿主。
- Prevent background sources from briefly covering the host after native input through a temporary topmost barrier, host-owned display surface, non-activating source styles, and 2 ms foreground rechecks.
- 将普通顶层来源按不透明窗口边界合成，同时增加 DirectComposition 内容裁剪和显示层 Z-order 心跳，减少宿主画面经异常 alpha 或显示层失序闪入透视框。
- Composite ordinary top-level sources as opaque within real bounds, add DirectComposition content clipping, and guard display-surface Z-order to prevent host content from flashing through transient alpha or display-order errors.
- 修复文件资源管理器作为来源时持续闪屏：守卫按捕获 HWND 及其子窗口/拥有窗口家族匹配，不再把同属 `explorer.exe` 的任务栏、桌面或 Shell 辅助窗口当作来源。
- Fix persistent flashing with File Explorer by matching the captured HWND family instead of treating the taskbar, desktop, or other Shell windows sharing `explorer.exe` as the source.

### Compatibility

- 抖音桌面版等把实际内容放在不可独立捕获的 D3D 子表面、而顶层 WGC 只返回透明帧的应用，当前可能只有点击、没有视觉；寸镜不绕过该捕获边界。
- Apps such as Douyin Desktop that place real content in an independently non-capturable D3D child surface while top-level WGC returns transparency may accept input without a visual. PierceView does not bypass that capture boundary.

### Verified

- 用户在 2560×1440、260Hz 桌面上完成 alpha.9 实际使用验收；正式构建 0 警告/0 错误，自检 `33/33`，GPU 能力、最终 EXE GPU 闭环与 CPU 视觉冒烟通过，Microsoft Defender 为 0 检出。
- The user accepted alpha.9 in real use on a 2560×1440, 260Hz desktop. The final build has zero warnings/errors, self-tests pass `33/33`, GPU capability, final-EXE GPU closed-loop, and CPU visual smoke checks pass, and Microsoft Defender reports zero detections.

### 2.3.0-multilayer-alpha.9 (local experimental build)

- 修复文件资源管理器作为后台来源时持续闪屏：前台与层级守卫不再把同属 `explorer.exe` 的任务栏、桌面和 Shell 辅助窗口误认为当前捕获来源，只处理本次来源 HWND、其子窗口和拥有窗口家族。
- Fix persistent flashing when File Explorer is a background source. Foreground and Z-order protection no longer mistakes the taskbar, desktop, or other Shell windows sharing `explorer.exe` for the captured folder window; only the captured HWND and its child/owned window family are handled.
- 保留 alpha.8 的来源 alpha 不透明化、DirectComposition 裁剪、动态来源去抖和显示层级守卫。
- Retain alpha.8 source-alpha normalization, DirectComposition clipping, dynamic-source debounce, and display Z-order protection.

### 2.3.0-multilayer-alpha.8 (local experimental build)

- 修复透视区域仍会短暂闪现宿主应用内容：GPU 合成不再把普通顶层窗口的 WGC alpha 当作真实穿透层级。来源窗口真实边界内强制按不透明遮挡处理，并在恢复不透明度前还原预乘颜色，避免瞬时 alpha 异常让已挖孔的宿主画面泄漏进透视区。
- Fix host-application content still flashing inside the portal. GPU composition no longer treats WGC alpha from ordinary top-level windows as real see-through depth. Pixels inside each source window's real bounds are composed as opaque after un-premultiplying color, preventing transient alpha anomalies from leaking the already-cut host through the portal.
- 在 HLSL 形状蒙版之外增加 DirectComposition 内容裁剪，只让实际透视框范围参与桌面合成；全屏透明显示 HWND 的框外像素不再单独依赖 layered-window alpha 状态。
- Add a DirectComposition content clip in addition to the HLSL shape mask, restricting desktop composition to the portal frame instead of relying solely on layered-window alpha for pixels across the full-screen display HWND.
- 动态来源协调对单次可见性/根窗口状态抖动增加连续三次确认，窗口真正销毁或最小化仍立即处理，避免 75 ms 检查把暂态状态误判为关闭并重建捕获。
- Require three consecutive invalid probes for transient visibility/root-window changes while still handling actual destruction or minimization immediately, preventing the 75 ms reconciler from rebuilding capture after one unstable state sample.
- 为唯一的 DirectComposition 显示 HWND 增加无激活层级守卫：正常刷新、首次显示及 16 ms 心跳都会核对它是否仍位于宿主窗口上方，仅在失序时插回宿主正上方，避免显示层仍存在却被宿主短暂盖住。
- Add a non-activating Z-order guard for the single DirectComposition display HWND. Normal updates, first show, and a 16 ms heartbeat verify that it remains above the protected host and reinsert only a misplaced display immediately above that host, preventing the host from briefly covering an otherwise live portal.

### 2.3.0-multilayer-alpha.7 (local experimental build)

- 修复多层透视会话偶尔短暂消失并露出宿主应用画面：单个 WGC 来源的瞬时抓帧异常不再标记为整套 GPU 会话永久失败，而是继续显示上一张完整有效合成帧并等待后续帧恢复。
- Fix the multilayer portal occasionally disappearing and exposing the host application. A transient frame failure from one WGC source no longer permanently fails the entire GPU session; the last complete composition stays visible while a later source frame recovers.
- 动态补位创建或窗口守卫同步若遇到短暂竞态，回滚尚未提交的新来源并在下一轮重试，不再触发 GPU 隐藏、CPU 切换或宿主破洞恢复；已成功显示的 DirectComposition 表面始终保留。
- If capture creation or window-guard synchronization hits a transient reconciliation race, roll back only the uncommitted replacement and retry later instead of hiding GPU output, switching to CPU, or restoring the host aperture. The already-presented DirectComposition surface remains visible.
- 将动态来源关闭补位探针扩展为默认 30 秒连续取样，并记录保帧重试、隔离帧异常、隔离更新异常、异常过渡画面和显示窗口数量，覆盖短时测试不易捕捉的偶发闪现。
- Extend the dynamic close-and-backfill probe to 30 seconds of continuous sampling by default, recording fail-soft retries, isolated frame/update errors, invalid transition images, and visible display-window count to catch intermittent flashes missed by short tests.

### 2.3.0-multilayer-alpha.6 (local experimental build)

- F8 会话不再把启动时识别到的后台应用固定为一次性快照：每 75 ms 检查当前来源是否仍然有效，关闭或最小化任意已捕获窗口后，从更深层候选中自动补齐，仍严格限制为最多 `-1` 至 `-4`。
- Stop treating the background applications detected at F8 startup as a one-time snapshot. Every 75 ms, validate the current sources and automatically backfill from deeper candidates after a captured window closes or minimizes, while retaining the strict `-1` through `-4` limit.
- 仍有效的 WGC 会话和 D3D11 常驻纹理原样复用，只为新补位窗口创建捕获；新来源首帧到达前继续保留上一张完整合成画面，DirectComposition 显示 HWND 不重建、不移动。
- Reuse every still-valid WGC session and persistent D3D11 texture, creating capture only for a replacement window. Keep the last complete composition until the replacement's first frame arrives, without rebuilding or moving the DirectComposition display HWND.
- 补位扫描会先排除仍在复用的来源，再继续向后查找空缺，避免四层候选上限被现有窗口重复占满；这只扩大候选查找，不改变最多捕获四层的产品限制。
- Exclude reused sources while scanning farther back for vacancies so the four-candidate cap cannot be consumed by windows already captured. This only extends candidate discovery and does not change the product's four-capture limit.
- 动态来源名单与 `WS_EX_NOACTIVATE`、前台层级守卫及真实输入 `-1` 同步更新；移除来源立即恢复原样式，新来源会话结束时也完整恢复。协调器只处理失效来源，不会覆盖用户通过深层点击形成的有效后台顺序。
- Synchronize dynamic source membership with `WS_EX_NOACTIVATE`, foreground/Z-order protection, and the real input `-1`. Removed sources immediately restore their style and replacements restore on session exit. Reconciliation acts only on invalid sources, preserving a valid order created by deep-window promotion.
- 关闭捕获来源导致 Windows 尝试把焦点回退给其他应用时，在来源补位和真实 `-1` 同步完成后恢复当前 F8 宿主前台，不让第三方窗口意外跳出。
- If closing a captured source makes Windows fall back to another application, restore the active F8 host after source backfill and physical `-1` synchronization so an unrelated window cannot unexpectedly take foreground.
- 新增五层关闭补位自动化探针：验证原 `-5` 自动成为新 `-4`、过渡期间无异常合成帧、显示层始终只有一个、最终来源仍为四个、宿主前台不变化，以及新增来源样式可恢复。
- Add a five-window close-and-backfill probe covering promotion of the old `-5` to the new `-4`, zero invalid transition composites, one fixed display surface, four final sources, unchanged foreground ownership, and restorable styles for the replacement.

### 2.3.0-multilayer-alpha.5 (local experimental build)

- 修复深层窗口在视觉上成为新 `-1` 后，点击、滚轮和拖放仍可能落到旧 `-1`：守卫现在持续核对所有已捕获来源的真实 Windows Z-order，并在后台应用自行重排后把所选来源无激活地恢复为真实 `-1`；GPU 合成顺序只有在物理提升成功后才同步。
- Fix click, wheel, and drag still reaching the old `-1` after a deep window visually becomes the new `-1`. The guard now continuously verifies the real Windows Z-order of all captured sources and restores the selected source to the physical `-1` slot without activation after an app reorders itself; GPU composition changes only after physical promotion succeeds.
- 深层交换时短暂保留上一张完整合成帧，优先等待被提升来源产生交换后的新 WGC 帧再一次性显示新顺序，并设置 8 ms 最长等待避免静态窗口停住；窗口捕获会话、固定 DirectComposition 显示层和原生输入安全边界保持不变。
- Briefly hold the last complete composition during a deep-layer exchange, preferably exposing the new order only after the promoted source publishes a fresh WGC frame, with an 8 ms maximum hold so static windows cannot stall. The capture sessions, fixed DirectComposition surface, and native-input safety boundary remain unchanged.
- 专用层级探针新增重叠区第二次点击、滚轮、真实 `WindowFromPoint` 命中、物理 `-1` 与 GPU 来源同步断言，不再只凭提升计数判断成功。
- Extend the constrained Z-order probe with a second overlap click, wheel input, real `WindowFromPoint` hit, physical `-1`, and GPU-source synchronization assertions instead of treating a promotion counter as proof.

### 2.3.0-multilayer-alpha.4 (local experimental build)

- 将后台整窗闪现修复从“事件到达后恢复”升级为预防式窗口带隔离：F8 会话期间临时把宿主放入 Windows 置顶窗口带，普通后台来源即使短暂激活也无法在桌面合成器中覆盖宿主。
- Upgrade whole-window flash protection from post-event recovery to preventive window-band isolation. During an F8 session, temporarily place the host in Windows' topmost band so an ordinary background source cannot cover it even if it briefly activates.
- 透视显示层临时绑定为宿主的拥有窗口，继续保持在宿主上方且完全鼠标穿透；松开 F8、暂停、失败回退或退出时恢复显示层拥有关系与宿主原始置顶状态，原本已置顶的宿主不会被取消置顶。
- Temporarily bind the transparent portal surface as an owned window of the host so it stays above the host while remaining input-transparent. Release, pause, fallback, and exit restore both ownership and the host's original topmost state; an already-topmost host remains topmost.

### 2.3.0-multilayer-alpha.3 (local experimental build)

- 修复点击后台应用或其内容时，来源应用整体界面可能在桌面最前方闪现一两帧：同时监听 WinEvent 前台切换与窗口重排，事件到达后立即把来源窗口钳制回宿主后方，不再固定等待 8 ms 后才首次恢复。
- Fix a one-to-two-frame whole-window foreground flash after clicking a background app or its content. Watch both WinEvent foreground changes and window reordering, then immediately clamp the source behind the host instead of waiting a fixed 8 ms before the first recovery.
- 保留异步恢复兜底，并把后续复查改为 2 ms 间隔的短时窗口，以覆盖应用在一次原生点击中连续发起的激活/置前动作；不改四层 WGC 合成、固定 DirectComposition 显示层或原生输入路径。
- Keep asynchronous recovery as a fallback with a short 2 ms follow-up window for repeated activation attempts during one native click. The four-source WGC compositor, fixed DirectComposition surface, and native input path remain unchanged.

### 2.3.0-multilayer-alpha.2 (local experimental build)

- 新增可见深层窗口的受限 Z-order 提升：真实左键按下时识别 Windows 实际命中的已捕获窗口，只把它移动为宿主正后方的新 `-1`，绝不越过宿主到桌面最前面；其他后台来源保持相对顺序后移。
- Add constrained Z-order promotion for visible deep windows. On a real left-button press, resolve the captured window actually hit by Windows and move it only to the new `-1` slot directly behind the host—never above the host—while preserving the relative order of the other background sources.
- GPU 合成来源同步采用相同顺序，提升后无需重建 WGC 会话或移动 DirectComposition 显示 HWND；真实点击、滚轮和拖放继续由 Windows 原生分发。
- Reorder the GPU compositor sources in the same way without rebuilding WGC sessions or moving the DirectComposition display HWND. Windows continues to dispatch native click, wheel, and drag input.
- 四层来源在整个 F8 会话期间都获得可恢复的 `WS_EX_NOACTIVATE` 保护；松开 F8、暂停或退出时恢复每个窗口的原始样式。
- Apply restorable `WS_EX_NOACTIVATE` protection to all four captured sources for the full F8 session, restoring every original style on release, pause, or exit.

### 2.3.0-multilayer-alpha.1 (local experimental build)

- 基于 2.2.0 稳定 GPU 管线新增矩形多窗口遮挡重建：按真实屏幕位置和 Z-order 同时组合宿主后方 `-1` 至 `-4`，超过 `-4` 不识别；最终仍只使用一张固定 DirectComposition 显示层并且每轮只提交一次。
- Add rounded-rectangle multi-window occlusion reconstruction on the stable 2.2.0 GPU pipeline. It composites the real screen positions and Z-order of layers `-1` through `-4`, ignores anything deeper than `-4`, and retains one fixed DirectComposition display surface with one present per update.
- 每个来源使用独立 WGC 会话与常驻 D3D11 纹理，最外层统一应用圆角与羽化；任何多层 GPU 启动或运行失败均安全回退到 2.1.0 单层 CPU 管线。
- Give each source its own WGC session and persistent D3D11 texture, then apply one outer rounded/feathered mask. Any multi-source GPU startup or runtime failure safely falls back to the 2.1.0 single-layer CPU renderer.
- 本 alpha 只验证多层视觉与性能，深层点击重排尚未加入；真实输入仍由 Windows 当前命中的最前一层接收。
- This alpha validates multi-layer visuals and performance only. Deep-layer click reordering is not included; native input still goes to the frontmost window hit by Windows.
- 自动四层测试确认四种来源同时可见、固定显示层位置数为 1、无无效合成帧，100 次固定刷新平均 `0.22ms`、最慢 `0.77ms`（本机 2560×1440 @ 260Hz）。
- Automated four-layer testing confirms all four sources are simultaneously visible, one fixed display position, no invalid composite frames, and 100 stationary updates averaging `0.22ms` with a `0.77ms` maximum (local 2560×1440 @ 260Hz system).

## [2.2.0] - 2026-08-13

### GPU Edition / GPU 版本

- 将用户验证通过的 `2.2.0-gpu-alpha.2` 晋升为首个正式 GPU 版本；保持轻量、免安装的 Windows 托盘工具形态，并完整保留 2.1.0 CPU 稳定管线作为自动回退。
- Promote the user-validated `2.2.0-gpu-alpha.2` to the first stable GPU Edition. It remains a lightweight, portable Windows tray utility and retains the complete 2.1.0 CPU pipeline as an automatic fallback.

### Added

- 新增 `Windows.Graphics.Capture → D3D11 常驻纹理 → HLSL 形状/羽化 → DirectComposition` GPU 管线；鼠标移动直接重裁最新显存纹理，不等待新的窗口抓帧。
- Add a `Windows.Graphics.Capture → persistent D3D11 texture → HLSL shape/feathering → DirectComposition` pipeline. Pointer motion recrops the latest GPU texture without waiting for another window capture.
- 新增 GPU 能力探针、动态来源冒烟和打包态就绪握手，覆盖首帧提交、来源 HWND、透明命中与 `WS_EX_NOACTIVATE`。
- Add GPU capability probing, dynamic-source smoke coverage, and packaged-build readiness checks for first-frame presentation, source HWND, transparent hit-testing, and `WS_EX_NOACTIVATE`.

### Fixed

- GPU 顶层显示窗在一次 F8 会话内固定覆盖 Windows 虚拟屏幕，只在首帧定位一次；鼠标移动只更新透视大小的 viewport、采样坐标和形状中心，移除旧路径透视窗闪现与整体偏移来源。
- Pin the GPU top-level surface across the Windows virtual screen for the entire F8 session and place it only on the first frame. Pointer motion updates only the portal-sized viewport, sample coordinates, and shape center, removing stale-path flashes and whole-surface drift.
- GPU 覆盖窗保持系统级输入穿透，独立前台守卫继续保护当前宿主与 Z-order；真实点击、滚轮和原生拖放入口保持可用，滚轮不会同时控制前台页面。
- Keep system-level input pass-through on the GPU surface and preserve the current host and Z-order with an independent foreground guard. Native click, wheel, and drag entry remains available without scrolling the foreground at the same time.

### Verified

- 2560×1440 @ 260Hz、RTX 5070 正式 EXE 动态测试：4 秒 WGC 新帧 `212`、GPU 提交 `855`、显示层定位 `1` 次，P95 `0.13ms`、P99 `0.24ms`。
- Formal-EXE dynamic test on a 2560×1440 @ 260Hz RTX 5070 system: `212` new WGC frames, `855` GPU presents, one display placement, P95 `0.13ms`, and P99 `0.24ms` over four seconds.
- 自检 `23/23`；最终 EXE 连续 3 轮通过后台点击、后台独占滚轮、前台保持、Z-order、非激活样式与恢复；托盘生命周期通过，Microsoft Defender 为 0 检出。
- Self-tests `23/23`; the final EXE passes three consecutive runs of background click, background-only wheel, foreground preservation, Z-order, non-activating style, and restoration. Tray lifecycle passes and Microsoft Defender reports zero detections.

## [2.2.0-gpu-alpha.2] - 2026-08-13

- `2.2.0-gpu-alpha.2` 为独立交互回归增加本轮宿主绑定与可靠就绪握手：确认 GPU 首帧已提交、实际来源 HWND 正确、`WS_EX_NOACTIVATE` 已应用且点击位置命中预期目标后才发送真实鼠标输入，避免单文件启动期间读取旧日志或桌面前台未稳定造成误报。
- In `2.2.0-gpu-alpha.2`, bind each independent interaction regression to its current host and wait for a reliable readiness handshake: the first GPU frame must be presented, the captured source HWND must match, `WS_EX_NOACTIVATE` must be active, and the click point must hit the expected target before native mouse input is sent. This prevents stale logs and an unsettled desktop during single-file startup from being reported as product failures.

## [2.2.0-gpu-alpha.1] - 2026-08-12

- `2.2.0-gpu-alpha.1` 从公开的 2.1.0 CPU 终版重新建立 GPU 开发线，保留固定 CPU 显示层、单轮单次提交、32 像素交互孔与 16 像素锚定阈值作为回退基线。
- Rebase `2.2.0-gpu-alpha.1` on the public 2.1.0 CPU final build, preserving its fixed CPU display surface, one presentation per update, 32 px input aperture, and 16 px anchoring threshold as the fallback baseline.
- GPU 的 WGC → D3D11 → HLSL → DirectComposition 路径改为一次 F8 会话只定位一次虚拟屏幕顶层 HWND；鼠标移动只更新 portal-sized viewport 和着色器坐标，移除 192 像素小画布的跨界移动与旧位置闪现来源。
- Keep the GPU WGC → D3D11 → HLSL → DirectComposition path on one virtual-screen top-level HWND placement per F8 session. Pointer motion updates only the portal-sized viewport and shader coordinates, removing 192 px small-canvas relocations and their stale-position flash source.
- GPU 覆盖窗保持 `WS_EX_LAYERED | WS_EX_TRANSPARENT`、`HTTRANSPARENT` 与 `MA_NOACTIVATE`；独立前台守卫心跳不再依赖鼠标移动或下一次渲染。
- Retain `WS_EX_LAYERED | WS_EX_TRANSPARENT`, `HTTRANSPARENT`, and `MA_NOACTIVATE` on the GPU overlay, with an independent foreground-guard heartbeat that does not depend on pointer motion or another render tick.
- 260Hz 实机动态来源测试：4 秒 WGC 新帧 `211`、GPU 提交 `860`、顶层显示定位 `1` 次，P95 `0.13ms`、P99 `0.22ms`、最慢 `3.50ms`；后台点击、滚轮独占、前台与 Z-order 保护连续 3 轮通过。
- On the 260Hz test system with a dynamic source: 4 seconds produce `211` new WGC frames, `860` GPU presents, and one top-level display placement; P95 is `0.13ms`, P99 `0.22ms`, and maximum `3.50ms`. Background click, wheel exclusivity, foreground preservation, and Z-order protection pass three consecutive runs.

## [2.1.0] - 2026-08-11

### CPU Edition / CPU 版本

- 将用户验证通过的 `2.1.0-cpu-alpha.4` 固化为正式 CPU 版本；不要求独立显卡，保持轻量、免安装的 Windows 托盘工具形态。
- Promote the user-validated `2.1.0-cpu-alpha.4` build to the final CPU Edition. It requires no discrete GPU and remains a lightweight, portable Windows tray utility.

### Added

- 新增可调羽化的圆形和自动圆角矩形透视；羽化设为 0 时可使用硬边外观，静止鼠标时后台动态内容也会持续刷新。
- Add adjustable feathering for circles and automatically rounded rectangles, with a hard-edge option at zero feathering and continuous background refresh while the pointer is still.

### Fixed

- F8 会话期间固定用户可见分层显示窗，只重映射屏外 DWM 捕获来源，修复移动路径上的透视窗闪现、内部旧帧与整体抖动。
- Pin the user-visible layered surface for the full F8 session and remap only the off-screen DWM capture source, fixing portal flashes along the movement path, stale internal frames, and whole-surface jitter.
- 每轮只提交一张最终画面，并以约 120Hz 为 CPU 抓取目标，提升高刷新率屏幕上的移动稳定性。
- Present one final frame per update and target roughly 120Hz CPU capture for steadier motion on high-refresh displays.
- 使用 32 像素物理交互孔与 16 像素锚定阈值，使后台点击、滚轮和拖放保持可用，同时避免滚轮同时控制前台页面。
- Use a 32 px physical input aperture with a 16 px anchoring threshold, preserving background click, wheel, and drag behavior while preventing the foreground page from scrolling at the same time.
- 维持宿主窗口前台与原有 Z-order，并在 F8 会话结束后恢复临时窗口样式。
- Preserve the host foreground and existing Z-order, then restore temporary window styles when the F8 session ends.

### Verified

- 自检 `19/19`；真实鼠标/Hover 坐标异常 `0/384`；独立窗口回归确认后台滚轮 `Wheel=120`、前台滚轮 `Wheel=0`，后台点击、前台保持、Z-order 与样式恢复均通过。
- Self-tests `19/19`; real-pointer/hover alignment `0/384` mismatches; independent-window regression confirms background `Wheel=120`, foreground `Wheel=0`, with background click delivery, foreground preservation, Z-order, and style restoration all passing.
- Microsoft Defender 扫描为 0 检出；当前发布包未做 Authenticode 代码签名。
- Microsoft Defender reports zero detections; the release remains unsigned with Authenticode.

### Next / 下一版

- 下一版将转向 GPU 加速路径，带来更高效、更顺滑的透视体验。
- The next release will move to a GPU-accelerated path for a faster, smoother portal experience.

## [2.1.0-cpu-alpha.4] - 2026-08-11

### Fixed

- CPU 用户可见分层窗改为在一次 F8 会话内固定覆盖 Windows 虚拟屏幕；96 像素安全边界跨界时只重设屏外 DWM 捕获映射，不再移动顶层显示 HWND，从实现路径上移除旧位置窗口残影来源。
- Keep the user-visible CPU layered surface fixed across the Windows virtual screen for the full F8 session. Crossing the 96 px capture margin now remaps only the off-screen DWM source and never moves the top-level display HWND, removing the native stale-window trail source from the presentation path.
- 物理交互孔恢复为 32 像素并采用 16 像素锚定阈值；滚轮期间的微小鼠标位移保持在同一个原生命中孔内，避免前后台页面交替收到滚轮，同时减少宿主 Region 改写次数。
- Restore a 32 px physical input aperture with a 16 px anchoring threshold. Small wheel-time pointer motion remains inside one native hit-test hole, avoiding alternating foreground/background wheel routing while reducing host Region rewrites.

### Tests

- 新增独立进程滚轮独占回归：后台窗口 `Wheel=120`、前台窗口 `Wheel=0`，并与真实点击、前台保持、Z-order、`WS_EX_NOACTIVATE` 及样式恢复一起验证。
- Add an independent-process wheel exclusivity regression: background `Wheel=120`, foreground `Wheel=0`, alongside native click delivery, foreground preservation, Z-order, `WS_EX_NOACTIVATE`, and style restoration.
- 视觉冒烟验证 DWM 来源可重定位 9 次而顶层显示窗只定位 1 次；真实鼠标/Hover 坐标异常 `0/384`，四种形状无黑帧或形状异常，最慢更新约 `10.03ms`。
- Visual smoke verifies nine DWM source remaps with only one top-level display placement; real-pointer/hover alignment reports `0/384` mismatches, all four shapes have no black or invalid frames, and the slowest update is approximately `10.03ms`.

## [2.1.0-cpu-alpha.3] - 2026-08-11

### Fixed

- 修复 CPU late-latch 视觉坐标与物理交互孔仍可能相差一个抓帧周期的问题：视觉层先完成提交，再把实际提交的最终坐标同步给交互孔，避免旧孔在当前位置附近短暂露出。
- Fix the CPU late-latch visual center and physical input aperture drifting by one capture interval. The visual layer now commits first and hands its actual final center to the aperture, preventing the old hole from briefly appearing near the current position.
- 每次运行循环只提交一张分层画面；需要新抓帧时不再先提交缓存旧帧再提交新帧，减少高刷新率屏幕上透视窗内部一两帧陈旧画面的闪现。
- Submit only one layered frame per runtime tick. When a fresh capture is due, do not present a cached stale frame immediately before the new one, reducing one- or two-frame stale flashes inside the portal on high-refresh displays.

### Performance

- CPU 内容抓取目标从约 60Hz 提高到约 120Hz；4ms 形状跟随节奏不变。物理交互孔半径从 32 像素缩至 4 像素，鼠标中心仍保留原生点击、滚动与拖放命中，同时显著缩小独立物理孔可能产生的可见面积。
- Raise the CPU content-capture target from roughly 60Hz to roughly 120Hz while retaining the 4ms shape-follow cadence. Reduce the physical input-aperture radius from 32 px to 4 px so native click, scroll, and drag hit-testing remains at the pointer center while the independently visible physical area becomes much smaller.

### Tests

- 视觉冒烟新增“最终提交坐标等于 late-latch 鼠标坐标”及“单次更新只发生一次 `UpdateLayeredWindow` 提交”断言，并把旧位置恢复采样改到物理孔圆心。
- Add visual-smoke assertions that the committed center equals the late-latched pointer and that one update performs exactly one `UpdateLayeredWindow` presentation; move stale-position sampling to the physical aperture center.

## [2.1.0-cpu-alpha.2] - 2026-08-11

### Fixed

- 修复 CPU 稳定画布版本移动时仍可能在旧路径闪现小型透视区域：物理交互孔每次移动后改为请求 Windows 立即重绘重新覆盖的位置，不改动已经稳定的 CPU 抓帧、缓存跟随和 alpha 合成路径。
- Fix the small portal remnant that could still flash along the old movement path in the CPU stable-canvas build. Each physical input-aperture move now requests an immediate repaint of the re-covered area without changing the stabilized CPU capture, cached-follow, or alpha-composition path.

### Tests

- 视觉冒烟的交互孔辅助逻辑改为直接复用生产 region 更新路径，并让稳定画布旧位置测试同时移动视觉 alpha 与物理交互孔，避免测试使用重绘而正式代码未使用的漏检。
- Make the visual-smoke aperture helper reuse the production region-update path, and move both the visual alpha and physical input aperture in the stable-canvas stale-position test, preventing a test/production redraw mismatch from escaping again.

## [2.1.0-cpu-alpha.1] - 2026-08-11

### Fixed

- CPU 透视改用比形状四周各大 96 像素的稳定分层画布：安全范围内只移动画布内部的 alpha 形状，不再逐像素移动原生显示 HWND；跨界时才同步更新 DWM 来源与显示位置，减少移动时的整体抖动、重影和旧路径残留。
- Move the CPU portal to a stable layered canvas with a 96 px margin around the shape. Motion inside the margin moves only the alpha shape inside the canvas rather than the native display HWND; DWM source and display position update together only after crossing the margin, reducing whole-frame jitter, ghosting, and stale-path remnants.
- DWM 来源跨越安全边界时执行一次同步，避免新画布坐标配上旧缩略图内容；边界内不执行全局 DWM flush。
- Synchronize DWM once when the source crosses the safe-canvas boundary so new canvas coordinates cannot be paired with old thumbnail content; no global DWM flush occurs for motion inside the margin.

### Performance

- 鼠标位置变化先复用最近的原始抓帧即时提交，后台内容抓取维持约 60Hz；F8 会话使用约 4ms 的高精度等待节奏，使形状跟随不再完全受 `PrintWindow` 延迟限制。
- Reuse the latest raw frame for immediate pointer-position submissions while refreshing background content at roughly 60Hz. A roughly 4ms high-resolution wait cadence keeps shape tracking from being fully gated by `PrintWindow` latency.
- alpha 合成直接写入会话复用的 DIB，移除最终尺寸位图克隆与一次额外像素复制。
- Write alpha composition directly into the session-reused DIB, removing the final-sized bitmap clone and one extra pixel copy.

### Tests

- 视觉冒烟新增稳定画布重定位、缓存即时提交和旧位置清除断言；真实鼠标/Hover 坐标采样为 `0/384` 异常，四种形状无黑帧或形状异常，最终换帧平均约 `5.17–5.28ms`、最慢 `9.12ms`。
- Visual smoke now asserts stable-canvas relocation, immediate cached presentation, and stale-position cleanup. Real-pointer/hover alignment reports `0/384` mismatches; all four shapes have no black or invalid frames, with final average updates around `5.17–5.28ms` and a `9.12ms` maximum.
## [2.1.0-alpha.8] - 2026-08-11

### Fixed

- 修复 alpha.7 仍无法真实点击、滚动或拖放的问题：仅返回 `HTTRANSPARENT` 不能可靠穿过其他线程/进程的顶层窗口；GPU 覆盖窗现在组合 `WS_EX_LAYERED` 与 `WS_EX_TRANSPARENT`，使 Windows 系统命中查找直接跳过该窗，同时继续保持不激活。
- Fix alpha.7 still blocking real click, scroll, and drag input. Returning `HTTRANSPARENT` alone cannot reliably cross another top-level window's thread/process boundary; the GPU overlay now combines `WS_EX_LAYERED` and `WS_EX_TRANSPARENT` so Windows system hit-testing skips it while activation remains disabled.
- 修复跨越 192 像素安全边界时旧路径闪现完整透视窗：可见画布会先隐藏并移动，交换链使用 `FlipDiscard` 且每帧清透明，再在新位置显示已提交帧。
- Fix a full portal flashing on the old path when crossing the 192 px safety boundary. A visible canvas is hidden before relocation, the swap chain uses `FlipDiscard` and clears transparent every frame, and only the newly presented frame is shown at the destination.
- 宿主的小型交互孔移动后启用重绘，避免旧孔刚被覆盖的像素被 DWM 短暂保留。
- Redraw the host after moving its small input aperture so DWM does not briefly preserve pixels exposed by the previous aperture.

### Tests

- GPU 冒烟新增真实 `WindowFromPoint` 系统命中跳过检查，并强制执行 3 次跨安全边界重定位；2560×1440 @ 260Hz 实机 P95 0.14ms、P99 0.20ms。
- The GPU smoke now verifies real system-level `WindowFromPoint` skipping and forces three safety-boundary relocations; on the 2560×1440 @ 260Hz test system it reports P95 0.14ms and P99 0.20ms.
- CPU 回退视觉冒烟继续通过：移动/Hover 坐标异常 0/384，四种形状无异常帧或疑似过黑帧。
- The CPU fallback visual smoke still passes with 0/384 motion/hover alignment mismatches and no malformed or suspected-black frames across all four shape modes.

## [2.1.0-alpha.7] - 2026-08-11

### Fixed

- 修复 GPU 覆盖窗拦截鼠标输入：窗口对 `WM_NCHITTEST` 返回 `HTTRANSPARENT`，并以 `MA_NOACTIVATE` 拒绝激活，使宿主的小型交互孔重新获得真实点击、滚动和拖放入口。
- Fix the GPU overlay intercepting pointer input by returning `HTTRANSPARENT` for `WM_NCHITTEST` and refusing activation with `MA_NOACTIVATE`, restoring real click, scroll, and drag entry through the host's small input aperture.
- 修复移动鼠标时透视内容轻微整体偏移：GPU 交换链改为带 192 像素安全余量的稳定画布，安全范围内只在同一次 shader/Present 提交中移动透视中心和采样坐标，不再逐像素移动原生 HWND。
- Fix slight whole-image drift during pointer motion by using a stable GPU swap-chain canvas with a 192 px safety margin. Within that range, the portal center and sampling coordinates move in the same shader/Present submission without pixel-by-pixel native HWND moves.

### Tests

- 自检新增 GPU 稳定画布边界测试；GPU 透视冒烟新增 `HTTRANSPARENT`/`MA_NOACTIVATE` 输入探针和画布重定位计数断言。
- Add a GPU stable-canvas boundary self-test plus `HTTRANSPARENT`/`MA_NOACTIVATE` input probes and a canvas-relocation assertion to the GPU portal smoke test.
- 2560×1440 @ 260Hz、RTX 5070 实机：4 秒调度 1622 次、GPU 提交 717 帧、画布仅首帧重定位 1 次；更新耗时 P95 0.13ms、P99 0.20ms。
- On a 2560×1440 @ 260Hz RTX 5070 system, the 4-second run schedules 1,622 updates, presents 717 GPU frames, and relocates the canvas only once on the first frame; update latency is P95 0.13ms and P99 0.20ms.

## [2.1.0-alpha.6] - 2026-08-11

### Added

- 新增实验性 GPU 单层管线：按 HWND 使用 Windows.Graphics.Capture，将最新完整来源帧常驻在 D3D11 纹理中，再由 HLSL 完成鼠标位置裁剪、圆形/圆角矩形与羽化，通过 DirectComposition 交换链提交。
- Add an experimental single-layer GPU pipeline: capture an HWND with Windows.Graphics.Capture, keep the latest complete source frame in a persistent D3D11 texture, apply pointer cropping plus circle/rounded-rectangle feathering in HLSL, and present through a DirectComposition swap chain.
- 新增 `--gpu-probe`、`--gpu-smoke-hwnd` 与 `--gpu-portal-smoke-hwnd` 诊断入口，分别验证 GPU/WGC 前置条件、最小帧闭环和常驻纹理移动裁剪。
- Add `--gpu-probe`, `--gpu-smoke-hwnd`, and `--gpu-portal-smoke-hwnd` diagnostics for GPU/WGC prerequisites, the minimum frame loop, and persistent-texture motion cropping.

### Changed

- 生产运行时优先 GPU；初始化不可用或会话中捕获失败时，自动回退到 alpha.5 的 DWM thumbnail → PrintWindow/BitBlt → CPU alpha → UpdateLayeredWindow 管线。
- Prefer the GPU renderer at runtime and automatically fall back to alpha.5's DWM thumbnail → PrintWindow/BitBlt → CPU alpha → UpdateLayeredWindow pipeline when initialization or a capture session fails.
- GPU 活动期使用 Windows 高精度可等待定时器，避免 `Thread.Sleep(2)` 被约 15.6ms 普通定时粒度限制在约 60–64Hz。
- Use a Windows high-resolution waitable timer while the GPU backend is active so `Thread.Sleep(2)` is not quantized to the ordinary ~15.6 ms timer interval and capped near 60–64 Hz.

### Tests

- 2560×1440 @ 260Hz、RTX 5070 实机：GPU 透视冒烟 4 秒调度 1549 次，静态 WGC 帧 1 张可独立生成 714 次不同位置提交；更新耗时 P95 0.81ms、P99 1.14ms、最慢 3.40ms，低于 260Hz 的 3.85ms 单刷新周期。
- On a 2560×1440 @ 260Hz RTX 5070 system, the 4-second GPU portal smoke schedules 1,549 updates and turns one static WGC source frame into 714 distinct-position presents; update latency is P95 0.81ms, P99 1.14ms, and 3.40ms maximum, below the 3.85ms refresh interval at 260Hz.
- 原 DWM/CPU `--visual-smoke --radius 120` 继续通过：圆形/矩形形状异常和疑似过黑均为 0，移动与 Hover 坐标异常采样为 0/384。
- The original DWM/CPU `--visual-smoke --radius 120` still passes with zero circle/rectangle shape or suspected-black failures and 0/384 motion/hover alignment mismatches.
## [2.1.0-alpha.5] - 2026-08-11

### Fixed

- 修复移动透视时偶发“停一帧再跳动”的重影：`PrintWindow` 抓取完成后重新读取最新鼠标位置，并在已捕获的 64 像素安全边界内重新裁剪后再提交，避免使用抓帧前的旧坐标。
- Fix intermittent hold-then-jump ghosting during portal motion by reading the latest pointer position after `PrintWindow`, then recropping inside the captured 64 px safety margin before presentation instead of using the pre-capture position.
- 显示层只在首帧执行一次顶层/可见性 `SetWindowPos`，后续位置由同一次 `UpdateLayeredWindow` 整帧提交，减少重复窗口位置事务。
- Perform the topmost/visibility `SetWindowPos` transaction only on the first frame; subsequent positions are submitted atomically with the frame through `UpdateLayeredWindow`.
- 修复覆盖层释放时过早设置 disposed 状态、导致消息线程未能正常关闭的问题，避免暂停、改设置或测试后残留后台线程。
- Fix overlay disposal setting its disposed state too early to close the message loop, preventing background overlay threads from lingering after pause, settings changes, or tests.

### Performance

- 在一次 F8 会话内复用屏幕 DC、内存 DC、DIB section 与 alpha 像素缓冲，并使用原生内存复制替代逐行临时数组，移除主要的逐帧 GDI 分配。
- Reuse the screen DC, memory DC, DIB section, and alpha pixel buffer for the F8 session, and replace temporary row arrays with native memory copies to remove major per-frame GDI allocations.

### Tests

- 视觉冒烟新增提交前鼠标位置延迟锁定与换帧预算统计。最终回归中圆形平均 8.30–10.06ms、矩形平均 12.34–12.59ms；192 帧中 191 帧不超过 16.67ms，唯一超出帧为 16.69ms。延迟锁定边缘采样 0/5 异常，形状异常与过黑帧均为 0。
- Visual smoke now covers pre-present pointer late-latching and frame-budget metrics. In the final run, circles average 8.30–10.06ms and rectangles 12.34–12.59ms; 191 of 192 frames stay within 16.67ms, with the single outlier at 16.69ms. Late-latch edge samples report 0/5 mismatches with no shape or black-frame failures.

## [2.1.0-alpha.4] - 2026-08-11

### Fixed

- 屏外单张 DWM 缩略图增加 64 像素安全边界；边界内移动只改变 CPU 裁剪坐标，不再逐像素调用 `DwmUpdateThumbnailProperties`，使内容坐标与 `UpdateLayeredWindow` 覆盖层位置保持同帧，降低移动时的重影与抖动。
- Add a 64 px safety margin to the single off-screen DWM thumbnail. Motion inside the margin changes only the CPU crop instead of calling `DwmUpdateThumbnailProperties` per pixel, keeping content coordinates and the `UpdateLayeredWindow` overlay position in the same frame to reduce motion ghosting and jitter.
- 捕获缓冲位图在 F8 会话内复用，仅复制最终圆形/矩形尺寸的区域进入 alpha 合成，避免每帧重复分配大尺寸捕获缓冲。
- Reuse the capture buffer for the F8 session and copy only the final circle/rectangle area into alpha composition, avoiding a new oversized capture allocation on every frame.

### Tests

- 高对比 128 像素往返测试为 0/64 错位帧且只重定位 1 次 DWM 来源；真实鼠标、后台 Hover 重绘与 240 像素往返测试为 0/384 错位采样、9 次来源重定位。
- The high-contrast 128 px sweep reports 0/64 misaligned frames with one DWM source reposition; the real-pointer, background-hover, 240 px sweep reports 0/384 misaligned samples with nine source repositions.

## [2.1.0-alpha.3] - 2026-08-11

### Added

- 圆形新增与矩形共用的 0–80 像素边缘羽化。圆形半径继续表示完全清晰的内圆，羽化带只向外扩展；默认 `180 + 24` 像素视觉外半径不会缩小原清晰范围。
- Circles now share the 0–80 px edge-feather setting with rectangles. The circle radius remains the fully clear inner area and feathering expands only outward; the default visual outer radius is `180 + 24` px without shrinking the original clear view.

### Fixed

- 将宿主窗口的物理穿透 Region 缩为鼠标中心附近的 32 像素交互孔，完整圆形/矩形继续由分层视觉窗绘制；降低两个系统窗口分步移动时旧位置短暂露出、形成双形状或轻微抖动的概率。
- Reduce the host's physical pass-through Region to a 32 px input aperture around the pointer while the layered visual still draws the full circle/rectangle. This minimizes stale full-size shapes and slight jitter when the two native windows move in separate transactions.
- 每帧先移动交互孔，再提交视觉帧，使真实点击、滚动和拖放命中更贴近当前鼠标位置。
- Move the input aperture before presenting each visual frame so real click, scroll, and drag hit-testing stays closer to the current pointer position.

### Tests

- 视觉冒烟新增真实系统鼠标移动、后台文字/按钮/图像 Hover 重绘与六点内容坐标对齐；继续覆盖静止刷新、四种形状、羽化 alpha、黑帧和形状异常。
- Visual smoke now moves the real system pointer, repaints background text/button/image hover states, and checks six-point content alignment while retaining stationary-refresh, four-shape, feather-alpha, black-frame, and shape-regression coverage.

## [2.1.0-alpha.2] - 2026-08-11

### Fixed

- 修复按住 F8 且鼠标静止时透视画面停在旧帧：现在按轮询节奏持续抓取并提交来源画面，只有未变化的 DWM 裁剪参数会跳过重复设置。
- Fix the portal freezing on an old frame while F8 is held and the pointer stays still. Source frames are now continuously captured and presented; only unchanged DWM crop properties skip redundant updates.
- 前台/Z-order 恢复改为独立异步工作，不再在 DWM 覆盖层消息线程中同步执行，降低后台点击时的画面停顿。
- Foreground/Z-order recovery now runs as independent asynchronous work instead of blocking the DWM overlay message thread, reducing click-time stalls.
- 矩形使用真正的圆角 alpha 蒙版与匹配的圆角物理缺口；硬边模式保留圆角，羽化沿圆角轮廓平滑向内过渡。
- Rectangles now use a true rounded alpha mask and matching rounded physical hole. Hard-edge mode keeps rounded corners; feathering follows the rounded contour inward.

### Performance

- 圆形/圆角矩形 alpha 蒙版在启用时预计算一次，避免每帧重复计算形状距离。
- Circle and rounded-rectangle alpha masks are precomputed once on activation instead of recalculating shape distances every frame.

## [2.1.0-alpha.1] - 2026-08-11

### Added

- 矩形模式新增 0–80 像素边缘羽化，默认 24 像素；0 保留 2.0 的硬边效果，较小矩形会自动限制最大值。
- Rectangle mode adds 0–80 px edge feathering, defaulting to 24 px. Set it to 0 for the 2.0 hard edge; smaller rectangles limit the maximum automatically.

### Changed

- 羽化带从当前层像素线性过渡到后台画面；物理穿透区域只使用完全不透明的内矩形，鼠标中心始终位于完整穿透区。
- The feather band linearly transitions from foreground pixels to the background image. The physical hit-through hole uses only the fully opaque inner rectangle, keeping the pointer center in the fully open area.

### Tests

- 视觉冒烟同时覆盖圆形、硬边矩形与羽化矩形，并校验外沿透明、过渡带预乘 alpha、内沿不透明及连续移动黑帧。
- Visual smoke now covers circle, hard rectangle, and feathered rectangle, checking transparent outer edge, premultiplied-alpha transition, opaque inner edge, and moving black frames.

## [2.0.0-alpha.1] - 2026-08-11

### Added

- 新增可选的单层硬边矩形透视，默认尺寸为 420×280，可在设置中调整宽高。
- Add an optional single-layer hard-edged rectangular portal, defaulting to 420×280 with configurable width and height.
- 设置新增透视形状选择；新安装默认矩形，已有 1.x 配置继续使用圆形兼容模式。
- Add portal-shape selection. New installs default to rectangle; existing 1.x settings remain on the compatible circle mode.

### Compatibility

- 圆形模式完整保留 1.0.6 的单张 DWM 捕获、预乘 alpha 与整帧 `UpdateLayeredWindow` 合成路径。
- Circle mode preserves the 1.0.6 single-DWM-capture, premultiplied-alpha, full-frame `UpdateLayeredWindow` pipeline.

## [1.0.6] - 2026-08-10

### Changed

- 就绪提示改为**每次启用**都弹出托盘气泡（程序启动启用、以及托盘「启动透视」从暂停恢复时），不再仅首次运行一次。
- Ready tip balloon now shows on **every enable** (app launch and tray “Start portal” after pause), not only the first run.

## [1.0.5] - 2026-08-10

### Fixed

- 重做透视合成：屏外单张 DWM 缩略图捕获 → **圆形预乘 alpha 蒙版** → `UpdateLayeredWindow` 整帧提交。避免「全幅+Region 变方/闪圆」与「条带重影」「双缓冲换帧闪烁」。
- Rebuild portal compositing: off-screen single DWM thumbnail capture → **circular premultiplied alpha mask** → one `UpdateLayeredWindow` present. Avoids square/region flash, band ghosting, and dual-buffer flicker.
- 新增 `--visual-smoke` 自动视觉冒烟（自建红/绿窗采样圆角），减少纯手测回归。
- Add `--visual-smoke` automated visual smoke (red/green fixture pixel checks).

## [1.0.4] - 2026-08-10

### Fixed

- 明显减轻移动时圆内「重影/拖影」：去掉多条带非原子更新，改为**每缓冲单张全幅 DWM 缩略图**；移动时在隐藏缓冲上整帧准备后**原子换显**，避免「改源再移窗」错帧；换帧后强制隐藏并停放旧窗；每帧强制 `Form.Region` 保持圆形。
- Greatly reduce in-portal ghosting while moving: one full DWM thumbnail per buffer (no multi-band tear), prepare the hidden buffer then atomically present, force-hide/park the previous frame, and re-apply circular `Form.Region` each update.

## [1.0.3] - 2026-08-10

### Fixed

- 修复 1.0.2 透视变成「方框+圆」叠影、随后只剩矩形的问题：取消双窗换帧（避免两窗叠显），恢复**条带缩略图保证圆内容**，并用每帧强制的 `Form.Region` 椭圆裁掉条带外黑底；移动路径去掉 `DwmFlush` 以减轻浏览器标题栏/地址栏抖动。
- Fix 1.0.2 portal becoming a rectangle/circle stack then a plain rectangle: drop dual-window swap, restore **band thumbnails for circular content**, re-apply `Form.Region` every update to clip black outside the circle; skip move-path `DwmFlush` to reduce chrome/title-bar jitter.

## [1.0.2] - 2026-08-10

### Fixed

- 减轻按住 F8 **移动时圆内画面重影/抖动**：改用**单张全幅 DWM 缩略图**（圆由 `SetWindowRgn` 裁剪，不再用多条带非原子更新），并恢复**双缓冲准备后原子换帧**，避免“改源再移窗”的错帧拖影；仍不使用 `TransparencyKey`。
- Reduce **in-portal ghosting/jitter while moving** under F8: one full-frame DWM thumbnail (circle via `SetWindowRgn`, no multi-band partial updates) and dual-buffer prepare-then-atomic swap so position and content stay aligned; still no `TransparencyKey`.

## [1.0.1] - 2026-08-10

### Fixed

- 降低按住 F8 移动透视圆时的画面频闪：移动路径改为单缓冲原位更新（不再每帧显隐换帧），并用圆形 `SetWindowRgn` 替代 `TransparencyKey` 色键。
- Reduce portal flicker while moving under F8: in-place single-buffer updates (no per-frame show/hide swap) and circular `SetWindowRgn` instead of `TransparencyKey`.

## [1.0.0] - 2026-08-10

首个公开版本。单层圆形透视托盘工具，可直接下载使用。

First public release. A single-layer circular portal tray utility ready to download and use.

### Packaging

- 正式发布包命名为 `PierceView-v1.0.0-win-x64.zip`（不再使用 `rc` 后缀）。
- Official package name is `PierceView-v1.0.0-win-x64.zip` (no `rc` suffix).
- 新增互动介绍页 `landing/`（按住 F8 演示透视与图片拖放）。
- Added interactive product site under `landing/`.

### Documentation

- 公开仓库整理为用户向首页；采用 PolyForm Noncommercial 1.0.0；品牌收敛为最终 Logo。
- Public-facing README cleanup; PolyForm Noncommercial 1.0.0; final logo only.

### Features

- 纯系统托盘小工具：普通启动无主窗口；托盘提供启动/暂停、设置、帮助、退出。
- Tray-only UX: no main window on normal launch; Start/Pause, Settings, Help, and Exit in the tray.
- 按住 `F8` 开启圆形透视：查看、滚动或点击紧贴当前窗口后的一层普通窗口；松开即恢复。
- Hold `F8` for a circular portal: view, scroll, or click the ordinary window directly behind the host; release to restore.
- 设置仅含透视圆半径与简体中文/English；配置保存在 `%LOCALAPPDATA%\PierceView\settings.json`。
- Settings cover only portal radius and Simplified Chinese / English; stored under `%LOCALAPPDATA%\PierceView\settings.json`.
- 兼容应用之间支持 Windows 原生拖放工作流（两端格式与权限均支持时）。
- Native Windows drag-and-drop workflows when both apps and privilege levels allow it.

### Safety & scope

- 普通用户权限运行；不注入进程、不读写其他进程内存、不模拟输入、不联网、不上传遥测、不安装驱动或全局低级键鼠钩子、不设置自启动。
- Runs at standard user rights; no injection, foreign process memory access, synthesized input, network, telemetry, drivers, global low-level hooks, or startup registration.
- 启动游戏、游戏启动器或反作弊服务前，请从托盘完全退出寸镜。
- Fully exit PierceView before starting games, launchers, or anti-cheat services.

### Known limitations

- 圆形边缘可能有轻微阶梯；个别 GPU/驱动或来源窗口可能出现短暂黑帧。
- Mild circular-edge stair-stepping; occasional black frames on some GPU/driver or source windows.
- 无重定向、受保护或特殊 GPU 表面可能只有点击、没有画面。
- Some no-redirection, protected, or special GPU surfaces may accept clicks without a visual.
- 发布包尚未 Authenticode 签名；Windows 可能提示“未知发布者”。
- Builds are not Authenticode-signed; Windows may show “Unknown publisher.”

## Earlier pre-release history

以下为整理公开仓库前的预发布演进摘要，仅供参考；不构成对 1.0.0 的额外功能承诺。

Brief pre-release history before the public-repo cleanup. For reference only; it does not add feature promises beyond 1.0.0.

### 0.7.x

- 修复颜色键与场景切换相关的闪烁、黑帧与双圆问题；增强视觉探针与发布物扫描记录。
- Fixed TransparencyKey-related flicker/black frames/double-circle issues; strengthened visual probes and release scanning notes.

### 0.5.x – 0.6.x

- DWM 条带圆预览、前台恢复守卫，以及后续预览交互实验。
- DWM strip circular preview, foreground restore guards, and later interaction experiments.
