using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowPortal;

/// <summary>
/// Keeps all captured sources non-activating and behind the protected host.
/// A selected captured source may be promoted only to the slot directly behind
/// the host; it can never cross the host into the desktop foreground.
/// </summary>
internal sealed class ForegroundZOrderGuard : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint EventObjectReorder = 0x8004;
    private const uint WineventOutOfContext = 0x0000;
    private const uint WineventSkipOwnProcess = 0x0002;
    private const int RecoveryFollowUpPasses = 8;
    private const int RecoveryFollowUpMilliseconds = 2;
    private const int MaximumZOrderTraversalSteps = 16_384;

    private readonly NativeMethods.WinEventCallback _eventCallback;
    private readonly NonActivatingWindowGuard _interactionGuard = new();
    private readonly object _recoveryGate = new();
    private readonly ManualResetEventSlim _recoveryIdle = new(initialState: true);
    private nint _eventHook;
    private nint _reorderEventHook;
    private nint _protectedWindow;
    private bool _protectedWindowWasTopmost;
    private bool _protectedTopmostApplied;
    private nint _sourceWindow;
    private nint[] _sourceWindows = [];
    private bool _restoringForeground;
    private nint _pendingForegroundWindow;
    private int _recoveryQueued;
    private int _forceProtectedForegroundDuringRecovery;

    internal ForegroundZOrderGuard()
    {
        _eventCallback = OnWinEvent;
    }

    internal int RecoveryCount { get; private set; }

    internal int ImmediateClampCount { get; private set; }

    internal int PromotionCount { get; private set; }

    internal int PhysicalOrderRecoveryCount { get; private set; }

    internal nint SelectedSourceWindow => _sourceWindow;

    internal bool IsSelectedSourceFrontmost
    {
        get
        {
            lock (_recoveryGate)
            {
                return IsSelectedSourceFrontmostCore();
            }
        }
    }

    internal bool TryEnable(
        nint sourceWindow,
        nint protectedWindow,
        NativeMethods.Point portalCenter,
        int portalRadius,
        out string? error)
    {
        return TryEnable(
            [sourceWindow],
            protectedWindow,
            portalCenter,
            portalRadius,
            out error);
    }

    internal bool TryEnable(
        IReadOnlyList<nint> sourceWindows,
        nint protectedWindow,
        NativeMethods.Point portalCenter,
        int portalRadius,
        out string? error)
    {
        _ = portalCenter;
        _ = portalRadius;
        Restore();
        RecoveryCount = 0;
        ImmediateClampCount = 0;
        PromotionCount = 0;
        PhysicalOrderRecoveryCount = 0;

        var distinctSources = sourceWindows
            .Where(window => window != nint.Zero)
            .Distinct()
            .ToArray();
        if (distinctSources.Length == 0 ||
            distinctSources.Any(window => !NativeMethods.IsWindow(window)) ||
            !NativeMethods.IsWindow(protectedWindow))
        {
            error = "无法建立多层窗口守卫：来源窗口或宿主窗口不可用。";
            return false;
        }

        foreach (var source in distinctSources)
        {
            if (!_interactionGuard.TryAdd(source, out error))
            {
                Restore();
                return false;
            }

        }

        _protectedWindow = protectedWindow;
        _protectedWindowWasTopmost = IsTopmost(protectedWindow);
        _sourceWindows = distinctSources;
        _sourceWindow = distinctSources[0];
        _eventHook = NativeMethods.SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            nint.Zero,
            _eventCallback,
            0,
            0,
            WineventOutOfContext | WineventSkipOwnProcess);
        if (_eventHook == nint.Zero)
        {
            var hookError = Marshal.GetLastPInvokeError();
            error = Win32Error("无法监听前台窗口变化", hookError);
            Restore();
            return false;
        }

        _reorderEventHook = NativeMethods.SetWinEventHook(
            EventObjectReorder,
            EventObjectReorder,
            nint.Zero,
            _eventCallback,
            0,
            0,
            WineventOutOfContext | WineventSkipOwnProcess);
        if (_reorderEventHook == nint.Zero)
        {
            var hookError = Marshal.GetLastPInvokeError();
            error = Win32Error("无法监听后台窗口层级变化", hookError);
            Restore();
            return false;
        }

        if (!_protectedWindowWasTopmost)
        {
            if (!NativeMethods.SetWindowPos(
                    protectedWindow,
                    NativeMethods.HwndTopMost,
                    0,
                    0,
                    0,
                    0,
                    NativeMethods.SwpNoMove |
                    NativeMethods.SwpNoSize |
                    NativeMethods.SwpNoActivate |
                    NativeMethods.SwpNoOwnerZOrder))
            {
                var topmostError = Marshal.GetLastPInvokeError();
                error = Win32Error(
                    "无法为本次 F8 会话建立宿主置顶屏障",
                    topmostError);
                Restore();
                return false;
            }

            _protectedTopmostApplied = true;
        }

        PublishRecoveryLedgerLocked();

        error = null;
        return true;
    }

    internal bool TryPromoteSource(nint sourceWindow, out string? error)
    {
        var root = NativeMethods.GetAncestor(sourceWindow, NativeMethods.GaRoot);
        if (root == nint.Zero)
        {
            root = sourceWindow;
        }

        lock (_recoveryGate)
        {
            if (_eventHook == nint.Zero || !NativeMethods.IsWindow(_protectedWindow))
            {
                error = "多层窗口守卫尚未启用。";
                return false;
            }

            if (!_sourceWindows.Contains(root) || !NativeMethods.IsWindow(root))
            {
                error = "鼠标命中的窗口不属于本次 F8 会话锁定的前四层来源。";
                return false;
            }

            var sourceChanged = _sourceWindow != root;
            _sourceWindow = root;
            if (!IsSelectedSourceFrontmostCore())
            {
                if (!NativeMethods.SetWindowPos(
                        root,
                        GetSourceInsertAfter(root),
                        0,
                        0,
                        0,
                        0,
                        NativeMethods.SwpNoMove |
                        NativeMethods.SwpNoSize |
                        NativeMethods.SwpNoActivate |
                        NativeMethods.SwpNoOwnerZOrder))
                {
                    error = Win32Error(
                        "无法把选中的深层窗口移动到宿主后方",
                        Marshal.GetLastPInvokeError());
                    return false;
                }

                if (!IsSelectedSourceFrontmostCore())
                {
                    error =
                        "Windows 已接受层级调整请求，但选中的窗口仍未成为真实 -1。";
                    return false;
                }
            }

            if (sourceChanged)
            {
                PromotionCount++;
            }
        }

        // The native mouse-down may be followed by several activation attempts
        // from the target application. Start an immediate + short follow-up
        // watch even when the selected source was already the current -1.
        TryClampImmediately(root);
        QueueProtectedPositionRecovery(root);
        error = null;
        return true;
    }

    internal bool TryUpdateSources(
        IReadOnlyList<nint> sourceWindows,
        out string? error)
    {
        var distinctSources = sourceWindows
            .Where(window => window != nint.Zero)
            .Distinct()
            .ToArray();
        if (distinctSources.Length == 0 ||
            distinctSources.Any(window => !NativeMethods.IsWindow(window)))
        {
            error = "无法更新多层窗口守卫：新的来源窗口集合不可用。";
            return false;
        }

        lock (_recoveryGate)
        {
            if (_eventHook == nint.Zero ||
                !NativeMethods.IsWindow(_protectedWindow))
            {
                error = "多层窗口守卫尚未启用。";
                return false;
            }

            var previousSources = _sourceWindows;
            var addedSources = new List<nint>();
            foreach (var source in distinctSources)
            {
                if (!_interactionGuard.Contains(source))
                {
                    if (!_interactionGuard.TryAdd(source, out error))
                    {
                        foreach (var addedSource in addedSources)
                        {
                            _interactionGuard.TryRemove(addedSource);
                        }

                        return false;
                    }

                    addedSources.Add(source);
                }

            }

            foreach (var previousSource in previousSources)
            {
                if (!distinctSources.Contains(previousSource))
                {
                    _interactionGuard.TryRemove(previousSource);
                }
            }

            _sourceWindows = distinctSources;
            // Reconciliation follows the current physical Z-order. This also
            // selects the new real -1 when the previously selected window was
            // closed, without leaving input aimed at an older list entry.
            _sourceWindow = _sourceWindows[0];

            if (!IsSelectedSourceFrontmostCore())
            {
                MoveBehindProtectedWindow(_sourceWindow);
            }

            PublishRecoveryLedgerLocked();
        }

        error = null;
        return true;
    }

    internal void RestoreProtectedForegroundAfterSourceRemoval()
    {
        // Window destruction can publish its automatic foreground fallback a
        // few milliseconds after source reconciliation. Recover immediately,
        // then keep the existing short follow-up worker watching that burst.
        TryRestoreProtectedForegroundAfterSourceRemoval();
        Volatile.Write(ref _forceProtectedForegroundDuringRecovery, 1);
        QueueProtectedPositionRecovery(_sourceWindow);
    }

    private void TryRestoreProtectedForegroundAfterSourceRemoval()
    {
        lock (_recoveryGate)
        {
            if (_eventHook == nint.Zero ||
                !NativeMethods.IsWindow(_protectedWindow) ||
                NativeMethods.GetForegroundWindow() == _protectedWindow)
            {
                return;
            }

            ForceProtectedWindowForeground();
            MoveBehindProtectedWindow(_sourceWindow);
            RecoveryCount++;
        }
    }

    internal void UpdatePortalGeometry(NativeMethods.Point center, int radius)
    {
        _ = center;
        _ = radius;
    }

    internal void EnsurePreserved()
    {
        if (_eventHook == nint.Zero || _restoringForeground)
        {
            return;
        }

        var foreground = NativeMethods.GetForegroundWindow();
        if (BelongsToSourceApplication(foreground) ||
            IsSourceApplicationAboveHost() ||
            !IsSelectedSourceFrontmost)
        {
            TryClampImmediately(foreground);
            QueueProtectedPositionRecovery(foreground);
        }
    }

    internal void Restore()
    {
        var eventHook = _eventHook;
        _eventHook = nint.Zero;
        if (eventHook != nint.Zero)
        {
            _ = NativeMethods.UnhookWinEvent(eventHook);
        }

        var reorderEventHook = _reorderEventHook;
        _reorderEventHook = nint.Zero;
        if (reorderEventHook != nint.Zero)
        {
            _ = NativeMethods.UnhookWinEvent(reorderEventHook);
        }

        _ = _recoveryIdle.Wait(500);
        lock (_recoveryGate)
        {
            _interactionGuard.Restore();
            RestoreProtectedTopmost();
            _protectedWindow = nint.Zero;
            _protectedWindowWasTopmost = false;
            _protectedTopmostApplied = false;
            _sourceWindow = nint.Zero;
            _sourceWindows = [];
            _pendingForegroundWindow = nint.Zero;
            _forceProtectedForegroundDuringRecovery = 0;
            _restoringForeground = false;
            SessionRecoveryLedger.ClearActiveSession();
        }
    }

    public void Dispose()
    {
        Restore();
        _interactionGuard.Dispose();
        if (_recoveryIdle.Wait(2000))
        {
            _recoveryIdle.Dispose();
        }
        GC.SuppressFinalize(this);
    }

    private void OnWinEvent(
        nint hook,
        uint eventType,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        _ = eventType;
        _ = objectId;
        _ = childId;
        _ = eventThread;
        _ = eventTime;
        try
        {
            if ((hook == _eventHook || hook == _reorderEventHook) &&
                BelongsToSourceApplication(window))
            {
                // WINEVENT_OUTOFCONTEXT is already delivered asynchronously.
                // Recover on this callback turn whenever the gate is free so a
                // 260 Hz compositor does not get an 8 ms window to show the
                // source above the protected host. The worker below remains as
                // a non-blocking fallback for repeated activation attempts.
                TryClampImmediately(window);
                QueueProtectedPositionRecovery(window);
            }
        }
        catch
        {
            // WinEvent callbacks must never escape into user32.
        }
    }

    private void QueueProtectedPositionRecovery(nint foregroundBackgroundWindow)
    {
        if (_eventHook == nint.Zero)
        {
            return;
        }

        _ = Interlocked.Exchange(ref _pendingForegroundWindow, foregroundBackgroundWindow);
        if (Interlocked.CompareExchange(ref _recoveryQueued, 1, 0) != 0)
        {
            return;
        }

        _recoveryIdle.Reset();
        if (!ThreadPool.QueueUserWorkItem(_ => RunQueuedRecovery()))
        {
            Volatile.Write(ref _recoveryQueued, 0);
            _recoveryIdle.Set();
        }
    }

    private void RunQueuedRecovery()
    {
        try
        {
            using var waiter = new HighResolutionWaiter();
            // Pass zero runs without a forced sleep. Follow-up passes then watch
            // the short activation burst at sub-frame intervals. This preserves
            // the old eventual recovery guarantee without guaranteeing one or
            // two visible frames of foreground exposure on high-refresh panels.
            for (var pass = 0; pass < RecoveryFollowUpPasses; pass++)
            {
                if (pass > 0)
                {
                    waiter.Wait(RecoveryFollowUpMilliseconds);
                }

                lock (_recoveryGate)
                {
                    if (_eventHook == nint.Zero)
                    {
                        return;
                    }

                    var requestedWindow = Interlocked.Exchange(
                        ref _pendingForegroundWindow,
                        nint.Zero);
                    var foreground = NativeMethods.GetForegroundWindow();
                    if (Volatile.Read(
                            ref _forceProtectedForegroundDuringRecovery) != 0 &&
                        foreground != _protectedWindow)
                    {
                        ForceProtectedWindowForeground();
                        MoveBehindProtectedWindow(_sourceWindow);
                        RecoveryCount++;
                        continue;
                    }

                    var foregroundIsSource = BelongsToSourceApplication(foreground);
                    var sourceIsAboveHost = IsSourceApplicationAboveHost();
                    var selectedOrderLost = !IsSelectedSourceFrontmostCore();
                    if (!foregroundIsSource &&
                        !sourceIsAboveHost &&
                        !selectedOrderLost)
                    {
                        continue;
                    }

                    // A source can reorder another captured source without ever
                    // crossing the temporary topmost host barrier. Repair that
                    // physical background order without stealing focus or
                    // running the heavier foreground recovery path.
                    if (selectedOrderLost &&
                        !foregroundIsSource &&
                        !sourceIsAboveHost)
                    {
                        MoveBehindProtectedWindow(_sourceWindow);
                        if (IsSelectedSourceFrontmostCore())
                        {
                            PhysicalOrderRecoveryCount++;
                        }
                        continue;
                    }

                    var recoveryWindow = BelongsToSourceApplication(requestedWindow)
                        ? requestedWindow
                        : foregroundIsSource
                            ? foreground
                            : _sourceWindow;
                    RestoreProtectedPosition(recoveryWindow);
                }
            }
        }
        finally
        {
            Volatile.Write(ref _recoveryQueued, 0);
            Volatile.Write(ref _forceProtectedForegroundDuringRecovery, 0);
            var pendingWindow = Volatile.Read(ref _pendingForegroundWindow);
            if (_eventHook != nint.Zero && pendingWindow != nint.Zero)
            {
                QueueProtectedPositionRecovery(pendingWindow);
            }
            else
            {
                _recoveryIdle.Set();
            }
        }
    }

    private void TryClampImmediately(nint preferredWindow)
    {
        if (_eventHook == nint.Zero || _restoringForeground ||
            !Monitor.TryEnter(_recoveryGate))
        {
            return;
        }

        try
        {
            if (_eventHook == nint.Zero || _restoringForeground)
            {
                return;
            }

            var foregroundIsSource = BelongsToSourceApplication(
                NativeMethods.GetForegroundWindow());
            var sourceIsAboveHost = IsSourceApplicationAboveHost();
            var selectedOrderLost = !IsSelectedSourceFrontmostCore();
            if (!foregroundIsSource &&
                !sourceIsAboveHost &&
                !selectedOrderLost)
            {
                return;
            }

            var clampWindow = BelongsToSourceApplication(preferredWindow)
                ? preferredWindow
                : _sourceWindow;
            var rootOwner = NativeMethods.GetAncestor(
                clampWindow,
                NativeMethods.GaRootOwner);
            if (rootOwner != nint.Zero && rootOwner != _protectedWindow)
            {
                MoveBehindProtectedWindow(rootOwner);
            }

            MoveBehindProtectedWindow(_sourceWindow);
            ImmediateClampCount++;
        }
        finally
        {
            Monitor.Exit(_recoveryGate);
        }
    }

    private void RestoreProtectedPosition(nint foregroundBackgroundWindow)
    {
        if (_restoringForeground || !NativeMethods.IsWindow(_protectedWindow))
        {
            return;
        }

        _restoringForeground = true;
        RecoveryCount++;
        try
        {
            var rootOwner = NativeMethods.GetAncestor(
                foregroundBackgroundWindow,
                NativeMethods.GaRootOwner);
            if (rootOwner != nint.Zero && rootOwner != _protectedWindow)
            {
                MoveBehindProtectedWindow(rootOwner);
            }

            MoveBehindProtectedWindow(_sourceWindow);
            ForceProtectedWindowForeground();
            MoveBehindProtectedWindow(_sourceWindow);
        }
        finally
        {
            _restoringForeground = false;
        }
    }

    private void MoveBehindProtectedWindow(nint window)
    {
        if (window == nint.Zero || window == _protectedWindow || !NativeMethods.IsWindow(window))
        {
            return;
        }

        _ = NativeMethods.SetWindowPos(
            window,
            GetSourceInsertAfter(window),
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove |
            NativeMethods.SwpNoSize |
            NativeMethods.SwpNoActivate |
            NativeMethods.SwpNoOwnerZOrder);
    }

    private void ForceProtectedWindowForeground()
    {
        var currentThread = NativeMethods.GetCurrentThreadId();
        var foreground = NativeMethods.GetForegroundWindow();
        if (NativeMethods.IsHungAppWindow(_protectedWindow) ||
            (foreground != nint.Zero && NativeMethods.IsHungAppWindow(foreground)))
        {
            _ = NativeMethods.SetForegroundWindow(_protectedWindow);
            return;
        }

        var foregroundThread = foreground == nint.Zero
            ? 0
            : NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var protectedThread = NativeMethods.GetWindowThreadProcessId(_protectedWindow, out _);
        var attachedToForeground = false;
        var attachedToProtected = false;

        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attachedToForeground = NativeMethods.AttachThreadInput(
                    currentThread,
                    foregroundThread,
                    attach: true);
            }

            if (protectedThread != 0 &&
                protectedThread != currentThread &&
                protectedThread != foregroundThread)
            {
                attachedToProtected = NativeMethods.AttachThreadInput(
                    currentThread,
                    protectedThread,
                    attach: true);
            }

            _ = NativeMethods.BringWindowToTop(_protectedWindow);
            _ = NativeMethods.SetForegroundWindow(_protectedWindow);
        }
        finally
        {
            if (attachedToProtected)
            {
                _ = NativeMethods.AttachThreadInput(
                    currentThread,
                    protectedThread,
                    attach: false);
            }

            if (attachedToForeground)
            {
                _ = NativeMethods.AttachThreadInput(
                    currentThread,
                    foregroundThread,
                    attach: false);
            }
        }
    }

    private bool IsSourceApplicationAboveHost()
    {
        var inspected = 0;
        for (var window = NativeMethods.GetWindow(
                 _protectedWindow,
                 NativeMethods.GwHwndPrevious);
             window != nint.Zero && inspected < MaximumZOrderTraversalSteps;
             window = NativeMethods.GetWindow(window, NativeMethods.GwHwndPrevious), inspected++)
        {
            if (NativeMethods.IsWindowVisible(window) && BelongsToSourceApplication(window))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsSelectedSourceFrontmostCore()
    {
        if (_sourceWindow == nint.Zero ||
            !NativeMethods.IsWindow(_sourceWindow))
        {
            return false;
        }

        // GW_HWNDPREV walks towards the front of the global Z-order. The host
        // and the transparent display surface may be above the source in the
        // topmost band; only another captured source above the selected one is
        // a visual/input ordering mismatch.
        var inspected = 0;
        for (var window = NativeMethods.GetWindow(
                 _sourceWindow,
                 NativeMethods.GwHwndPrevious);
             window != nint.Zero && inspected < MaximumZOrderTraversalSteps;
             window = NativeMethods.GetWindow(window, NativeMethods.GwHwndPrevious), inspected++)
        {
            if (_sourceWindows.Contains(window))
            {
                return false;
            }
        }

        return true;
    }

    private bool BelongsToSourceApplication(nint window)
    {
        if (window == nint.Zero ||
            window == _protectedWindow ||
            !NativeMethods.IsWindow(window))
        {
            return false;
        }

        var root = NativeMethods.GetAncestor(window, NativeMethods.GaRoot);
        var rootOwner = NativeMethods.GetAncestor(
            window,
            NativeMethods.GaRootOwner);
        return BelongsToCapturedWindowFamily(
            window,
            root,
            rootOwner,
            _sourceWindows,
            _protectedWindow);
    }

    internal static bool BelongsToCapturedWindowFamily(
        nint candidate,
        nint root,
        nint rootOwner,
        IReadOnlyList<nint> sourceWindows,
        nint protectedWindow) =>
        candidate != nint.Zero &&
        candidate != protectedWindow &&
        (sourceWindows.Contains(candidate) ||
         sourceWindows.Contains(root) ||
         sourceWindows.Contains(rootOwner));

    private void RestoreProtectedTopmost()
    {
        if (!_protectedTopmostApplied ||
            _protectedWindowWasTopmost ||
            !NativeMethods.IsWindow(_protectedWindow))
        {
            return;
        }

        _ = NativeMethods.SetWindowPos(
            _protectedWindow,
            NativeMethods.HwndNoTopMost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove |
            NativeMethods.SwpNoSize |
            NativeMethods.SwpNoActivate |
            NativeMethods.SwpNoOwnerZOrder);
    }

    private nint GetSourceInsertAfter(nint sourceWindow) =>
        ChooseSourceInsertAfter(
            _protectedWindow,
            _protectedWindowWasTopmost || _protectedTopmostApplied,
            IsTopmost(sourceWindow));

    internal static nint ChooseSourceInsertAfter(
        nint protectedWindow,
        bool protectedIsTopmost,
        bool sourceIsTopmost) =>
        protectedIsTopmost && !sourceIsTopmost
            ? NativeMethods.HwndTop
            : protectedWindow;

    private static bool IsTopmost(nint window)
    {
        Marshal.SetLastPInvokeError(0);
        var extendedStyle = NativeMethods.GetWindowLongPtr(
            window,
            NativeMethods.GwlExStyle);
        return (extendedStyle.ToInt64() & NativeMethods.WsExTopmost) != 0;
    }

    private void PublishRecoveryLedgerLocked()
    {
        if (_protectedWindow == nint.Zero)
        {
            return;
        }

        _ = NativeMethods.GetWindowThreadProcessId(_protectedWindow, out var hostProcessId);
        SessionRecoveryLedger.WriteActiveSession(
            new SessionRecoveryLedger.ActiveSessionRecord(
                Environment.ProcessId,
                _protectedWindow.ToInt64(),
                hostProcessId,
                _protectedTopmostApplied,
                HostRegionApplied: true,
                _interactionGuard.SnapshotGuardedEntries()));
    }

    private static string Win32Error(string message, int error) =>
        error == 0
            ? message
            : $"{message}：{new Win32Exception(error).Message}（{error}）";
}
