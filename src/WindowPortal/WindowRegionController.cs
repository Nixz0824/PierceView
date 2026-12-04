using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowPortal;

internal sealed class WindowRegionController : IDisposable
{
    private sealed class RegionWindowState(
        nint window,
        nint originalRegion,
        bool hadOriginalRegion)
    {
        internal nint Window { get; } = window;

        internal nint OriginalRegion { get; set; } = originalRegion;

        internal bool HadOriginalRegion { get; } = hadOriginalRegion;

        internal NativeMethods.Rect? LastWindowRect { get; set; }
    }

    private static readonly HashSet<string> ProtectedShellWindowClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
        };

    private PortalGeometry _geometry;
    private readonly List<RegionWindowState> _windows = [];
    private nint _rootWindow;
    private NativeMethods.Point? _lastCursor;

    internal bool IsActive => _rootWindow != nint.Zero;

    internal nint ActiveWindow => _rootWindow;

    internal int ActiveLayerCount => _windows.Count;

    internal string ActiveDescription =>
        !IsActive
            ? "（无）"
            : $"{NativeMethods.GetWindowTitle(_rootWindow)} [{NativeMethods.GetWindowClassName(_rootWindow)}] HWND=0x{_rootWindow:X}，裁剪层数={ActiveLayerCount}";

    internal WindowRegionController(int radius)
        : this(PortalGeometry.Circle(radius))
    {
    }

    internal WindowRegionController(PortalGeometry geometry)
    {
        _geometry = geometry;
    }

    internal void UpdateGeometry(PortalGeometry geometry)
    {
        _geometry = geometry;
        _lastCursor = null;
    }

    internal bool TryBeginAtCursor(out string message)
    {
        if (!NativeMethods.GetCursorPos(out var point))
        {
            message = LastWin32Error("无法读取鼠标位置");
            return false;
        }

        var hitWindow = NativeMethods.WindowFromPoint(point);
        var rootWindow = hitWindow == nint.Zero
            ? nint.Zero
            : NativeMethods.GetAncestor(hitWindow, NativeMethods.GaRoot);
        if (rootWindow == nint.Zero)
        {
            message = "鼠标下没有可操作的顶层窗口。";
            return false;
        }

        return TryBegin(rootWindow, out message);
    }

    internal bool TryBegin(nint window, out string message)
    {
        Restore();
        if (!ValidateRootWindow(window, out message))
        {
            return false;
        }

        if (!TryCaptureWindowState(window, out var state, out message))
        {
            return false;
        }

        _rootWindow = window;
        _windows.Add(state);
        _lastCursor = null;
        var classes = string.Join(
            ", ",
            _windows.Select(item => NativeMethods.GetWindowClassName(item.Window)).Distinct());
        message = $"已锁定：{ActiveDescription}（{classes}）";
        return true;
    }

    internal bool UpdateAtCursor(out string? error)
    {
        if (!NativeMethods.GetCursorPos(out var point))
        {
            error = LastWin32Error("无法读取鼠标位置");
            return false;
        }

        return Update(point, out error);
    }

    internal bool Update(NativeMethods.Point screenPoint, out string? error)
    {
        error = null;
        if (!IsActive)
        {
            error = "当前没有锁定窗口。";
            return false;
        }

        if (!NativeMethods.IsWindow(_rootWindow))
        {
            error = "目标窗口已经关闭。";
            ResetState(deleteOriginalRegions: true);
            return false;
        }

        var rects = new Dictionary<nint, NativeMethods.Rect>(_windows.Count);
        var shouldReapply = _lastCursor is null ||
                            ShouldReanchorAperture(
                                _lastCursor.Value,
                                screenPoint,
                                _geometry.InteractionReanchorDistance);
        foreach (var window in _windows)
        {
            if (!NativeMethods.IsWindow(window.Window) ||
                !NativeMethods.GetWindowRect(window.Window, out var rect) ||
                rect.Width <= 1 ||
                rect.Height <= 1)
            {
                error = "当前宿主窗口在透视期间被重建或不可用，已执行安全恢复。";
                Restore();
                return false;
            }

            rects[window.Window] = rect;
            shouldReapply |= window.LastWindowRect != rect;
        }

        if (!shouldReapply)
        {
            return true;
        }

        foreach (var state in _windows.OrderBy(item => item.Window == _rootWindow ? 1 : 0))
        {
            var windowRect = rects[state.Window];
            if (!ApplyHole(state.Window, windowRect, screenPoint, out error))
            {
                Restore();
                return false;
            }

            state.LastWindowRect = windowRect;
        }

        _lastCursor = screenPoint;
        return true;
    }

    internal RegionInspection InspectCurrentHole(NativeMethods.Point screenPoint)
    {
        if (!IsActive || !NativeMethods.GetWindowRect(_rootWindow, out var rect))
        {
            return new RegionInspection(0, CenterExcluded: false, "目标窗口不可用。");
        }

        var region = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (region == nint.Zero)
        {
            return new RegionInspection(
                0,
                CenterExcluded: false,
                LastWin32Error("无法创建检查区域"));
        }

        try
        {
            var regionType = NativeMethods.GetWindowRgn(_rootWindow, region);
            if (regionType == NativeMethods.ErrorRegion)
            {
                return new RegionInspection(
                    regionType,
                    CenterExcluded: false,
                    "目标窗口没有可读取的显式区域。");
            }

            var localPoint = ToWindowCoordinates(rect, screenPoint);
            var excluded = !NativeMethods.PtInRegion(region, localPoint.X, localPoint.Y);
            var detail = excluded
                ? $"透视中心已从目标窗口区域中排除；同步裁剪层数={ActiveLayerCount}。"
                : "透视中心仍在目标窗口区域内。";
            return new RegionInspection(regionType, excluded, detail);
        }
        finally
        {
            _ = NativeMethods.DeleteObject(region);
        }
    }

    internal static int ReadWindowRegionType(nint window)
    {
        var region = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (region == nint.Zero)
        {
            return NativeMethods.ErrorRegion;
        }

        try
        {
            return NativeMethods.GetWindowRgn(window, region);
        }
        finally
        {
            _ = NativeMethods.DeleteObject(region);
        }
    }

    internal void Restore()
    {
        if (!IsActive)
        {
            return;
        }

        var rootWindow = _rootWindow;
        var states = _windows.ToArray();
        _rootWindow = nint.Zero;
        _windows.Clear();
        _lastCursor = null;
        foreach (var state in states.OrderBy(item => item.Window == rootWindow ? 1 : 0))
        {
            RestoreWindowState(state);
        }
    }

    public void Dispose()
    {
        Restore();
        GC.SuppressFinalize(this);
    }

    internal static NativeMethods.Point ToWindowCoordinates(
        NativeMethods.Rect windowRect,
        NativeMethods.Point screenPoint) =>
        new(screenPoint.X - windowRect.Left, screenPoint.Y - windowRect.Top);

    internal static NativeMethods.Rect CreateHoleBounds(
        NativeMethods.Point center,
        int radius) =>
        new(
            center.X - radius,
            center.Y - radius,
            center.X + radius + 1,
            center.Y + radius + 1);

    private bool ValidateRootWindow(nint window, out string message)
    {
        if (!NativeMethods.IsWindow(window) || !NativeMethods.IsWindowVisible(window))
        {
            message = $"窗口 0x{window:X} 不存在或不可见。";
            return false;
        }

        var windowClassName = NativeMethods.GetWindowClassName(window);
        if (window == NativeMethods.GetDesktopWindow() ||
            window == NativeMethods.GetShellWindow() ||
            ProtectedShellWindowClasses.Contains(windowClassName))
        {
            message = $"为保护桌面和任务栏，寸镜不会操作系统 Shell 窗口 [{windowClassName}]。";
            return false;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == Environment.ProcessId)
        {
            message = "为避免锁住控制窗口，寸镜不会操作自身窗口。";
            return false;
        }

        var gameThreat = GameSafetyGuard.EvaluateWindow(window);
        if (gameThreat.RequiresActiveAvoidance)
        {
            message = $"检测到游戏或全屏独占环境（{gameThreat.SourceName}），寸镜已自动避让且不修改该窗口。";
            return false;
        }

        if (!NativeMethods.GetWindowRect(window, out var rect) ||
            rect.Width <= 1 ||
            rect.Height <= 1)
        {
            message = LastWin32Error("无法读取目标窗口尺寸");
            return false;
        }

        message = string.Empty;
        return true;
    }

    private static bool TryCaptureWindowState(
        nint window,
        out RegionWindowState state,
        out string message)
    {
        var originalRegion = NativeMethods.CreateRectRgn(0, 0, 0, 0);
        if (originalRegion == nint.Zero)
        {
            state = null!;
            message = LastWin32Error("无法创建用于保存原始窗口区域的对象");
            return false;
        }

        var regionType = NativeMethods.GetWindowRgn(window, originalRegion);
        if (regionType == NativeMethods.ErrorRegion)
        {
            _ = NativeMethods.DeleteObject(originalRegion);
            originalRegion = nint.Zero;
        }

        state = new RegionWindowState(
            window,
            originalRegion,
            regionType != NativeMethods.ErrorRegion);
        message = string.Empty;
        return true;
    }

    private bool ApplyHole(
        nint window,
        NativeMethods.Rect windowRect,
        NativeMethods.Point screenPoint,
        out string? error) =>
        ApplyHoleCore(window, windowRect, screenPoint, _geometry, out error);

    internal static bool ShouldReanchorAperture(
        NativeMethods.Point anchor,
        NativeMethods.Point pointer,
        int distance)
    {
        var dx = (long)pointer.X - anchor.X;
        var dy = (long)pointer.Y - anchor.Y;
        return (dx * dx) + (dy * dy) >= (long)distance * distance;
    }

    // Visual smoke uses the same region-update path as production so a test-only
    // redraw flag cannot silently diverge from the behavior users actually run.
    internal static bool TryApplyHoleForVisualTest(
        nint window,
        NativeMethods.Rect windowRect,
        NativeMethods.Point screenPoint,
        PortalGeometry geometry,
        out string? error) =>
        ApplyHoleCore(window, windowRect, screenPoint, geometry, out error);

    private static bool ApplyHoleCore(
        nint window,
        NativeMethods.Rect windowRect,
        NativeMethods.Point screenPoint,
        PortalGeometry geometry,
        out string? error)
    {
        var center = ToWindowCoordinates(windowRect, screenPoint);
        // 视觉形状由独立的分层窗完整绘制。窗口 Region 只保留鼠标中心附近的
        // 小型交互孔，避免两个系统窗口换位不同步时短暂露出第二个圆/矩形。
        var holeBounds = CreateHoleBounds(center, geometry.EffectiveInteractionRadius);
        var fullRegion = NativeMethods.CreateRectRgn(0, 0, windowRect.Width, windowRect.Height);
        var holeRegion = NativeMethods.CreateEllipticRgn(
            holeBounds.Left,
            holeBounds.Top,
            holeBounds.Right,
            holeBounds.Bottom);
        if (fullRegion == nint.Zero || holeRegion == nint.Zero)
        {
            DeleteIfOwned(fullRegion);
            DeleteIfOwned(holeRegion);
            error = LastWin32Error("无法创建透视窗口区域");
            return false;
        }

        var combineResult = NativeMethods.CombineRgn(
            fullRegion,
            fullRegion,
            holeRegion,
            NativeMethods.RgnDiff);
        _ = NativeMethods.DeleteObject(holeRegion);
        if (combineResult == NativeMethods.ErrorRegion)
        {
            _ = NativeMethods.DeleteObject(fullRegion);
            error = LastWin32Error("无法从窗口区域中减去透视区域");
            return false;
        }

        // 交互孔移动后必须让 Windows 立即重绘重新覆盖的旧位置。若关闭重绘，
        // DWM 可能短暂保留旧孔露出的像素，看起来就像透视窗在移动路径上闪现。
        if (NativeMethods.SetWindowRgn(window, fullRegion, redraw: true) == 0)
        {
            _ = NativeMethods.DeleteObject(fullRegion);
            error = LastWin32Error(
                $"Windows 拒绝修改渲染窗口 0x{window:X}；如果目标程序以管理员身份运行，请用相同权限启动本工具");
            return false;
        }

        error = null;
        return true;
    }

    private static void RestoreWindowState(RegionWindowState state)
    {
        var originalRegion = state.OriginalRegion;
        state.OriginalRegion = nint.Zero;
        if (!NativeMethods.IsWindow(state.Window))
        {
            DeleteIfOwned(originalRegion);
            return;
        }

        if (state.HadOriginalRegion)
        {
            if (NativeMethods.SetWindowRgn(state.Window, originalRegion, redraw: true) == 0)
            {
                DeleteIfOwned(originalRegion);
            }
        }
        else
        {
            _ = NativeMethods.SetWindowRgn(state.Window, nint.Zero, redraw: true);
        }
    }

    private void ResetState(bool deleteOriginalRegions)
    {
        if (deleteOriginalRegions)
        {
            foreach (var window in _windows)
            {
                DeleteIfOwned(window.OriginalRegion);
                window.OriginalRegion = nint.Zero;
            }
        }

        _rootWindow = nint.Zero;
        _windows.Clear();
        _lastCursor = null;
    }

    private static void DeleteIfOwned(nint region)
    {
        if (region != nint.Zero)
        {
            _ = NativeMethods.DeleteObject(region);
        }
    }

    private static string LastWin32Error(string message)
    {
        var lastWin32Error = Marshal.GetLastWin32Error();
        return lastWin32Error != 0
            ? $"{message}：{new Win32Exception(lastWin32Error).Message}（{lastWin32Error}）"
            : message;
    }
}
