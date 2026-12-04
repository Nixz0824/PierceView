using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowPortal;

internal sealed class NonActivatingWindowGuard : IDisposable
{
    private const uint RefreshStyleFlags =
        NativeMethods.SwpNoSize |
        NativeMethods.SwpNoMove |
        NativeMethods.SwpNoZOrder |
        NativeMethods.SwpNoActivate |
        NativeMethods.SwpFrameChanged;

    private readonly record struct GuardedWindowState(
        uint ProcessId,
        nint OriginalExtendedStyle,
        bool ChangedStyle);

    private readonly Dictionary<nint, GuardedWindowState> _windows = new();

    internal int Count => _windows.Count;

    internal bool Contains(nint window) => _windows.ContainsKey(window);

    internal SessionRecoveryLedger.GuardedSourceEntry[] SnapshotGuardedEntries() =>
        _windows
            .Where(pair => pair.Value.ChangedStyle)
            .Select(pair => new SessionRecoveryLedger.GuardedSourceEntry(
                pair.Key.ToInt64(),
                pair.Value.ProcessId,
                pair.Value.OriginalExtendedStyle.ToInt64()))
            .ToArray();

    internal bool TryEnable(nint window, out string? error)
    {
        Restore();
        return TryAdd(window, out error);
    }

    internal bool TryAdd(nint window, out string? error)
    {
        if (window == nint.Zero || !NativeMethods.IsWindow(window))
        {
            error = "后台窗口已经不可用，无法启用非激活交互。";
            return false;
        }

        if (_windows.ContainsKey(window))
        {
            error = null;
            return true;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            error = "无法识别后台窗口的进程。";
            return false;
        }

        Marshal.SetLastPInvokeError(0);
        var originalStyle = NativeMethods.GetWindowLongPtr(window, NativeMethods.GwlExStyle);
        var readError = Marshal.GetLastPInvokeError();
        if (originalStyle == nint.Zero && readError != 0)
        {
            error = Win32Error("无法读取后台窗口的扩展样式", readError);
            return false;
        }

        var needsChange = (originalStyle.ToInt64() & NativeMethods.WsExNoActivate) == 0;
        if (needsChange)
        {
            var updatedStyle = new nint(
                originalStyle.ToInt64() | NativeMethods.WsExNoActivate);
            Marshal.SetLastPInvokeError(0);
            var previousStyle = NativeMethods.SetWindowLongPtr(
                window,
                NativeMethods.GwlExStyle,
                updatedStyle);
            var writeError = Marshal.GetLastPInvokeError();
            if (previousStyle == nint.Zero && writeError != 0)
            {
                error = Win32Error("无法阻止后台窗口在点击时置前", writeError);
                return false;
            }

            if (!RefreshWindowStyle(window))
            {
                var refreshError = Marshal.GetLastPInvokeError();
                _ = NativeMethods.SetWindowLongPtr(
                    window,
                    NativeMethods.GwlExStyle,
                    originalStyle);
                _ = RefreshWindowStyle(window);
                error = Win32Error("无法刷新后台窗口的非激活样式", refreshError);
                return false;
            }
        }

        _windows.Add(
            window,
            new GuardedWindowState(processId, originalStyle, needsChange));
        error = null;
        return true;
    }

    internal bool TryRemove(nint window)
    {
        if (!_windows.Remove(window, out var guardedWindowState))
        {
            return false;
        }

        RestoreWindow(window, guardedWindowState);
        return true;
    }

    internal void Restore()
    {
        var entries = _windows.ToArray();
        _windows.Clear();
        foreach (var entry in entries)
        {
            RestoreWindow(entry.Key, entry.Value);
        }
    }

    public void Dispose()
    {
        Restore();
        GC.SuppressFinalize(this);
    }

    private static bool IsSameWindow(nint window, uint expectedProcessId)
    {
        if (!NativeMethods.IsWindow(window))
        {
            return false;
        }

        _ = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        return processId == expectedProcessId;
    }

    private static void RestoreWindow(
        nint window,
        GuardedWindowState guardedWindowState)
    {
        if (!guardedWindowState.ChangedStyle ||
            !IsSameWindow(window, guardedWindowState.ProcessId))
        {
            return;
        }

        _ = NativeMethods.SetWindowLongPtr(
            window,
            NativeMethods.GwlExStyle,
            guardedWindowState.OriginalExtendedStyle);
        _ = RefreshWindowStyle(window);
    }

    private static bool RefreshWindowStyle(nint window) =>
        NativeMethods.SetWindowPos(
            window,
            nint.Zero,
            0,
            0,
            0,
            0,
            RefreshStyleFlags);

    private static string Win32Error(string message, int error) =>
        error == 0
            ? message
            : $"{message}：{new Win32Exception(error).Message}（{error}）";
}
