using System.Diagnostics;
using Microsoft.Win32;

namespace WindowPortal;

internal sealed class PortalRuntime : IDisposable
{
    private const int IdleThresholdMilliseconds = 5_000;
    private const int IdlePollMilliseconds = 60;
    private const int QuickResizeStepPixels = 20;

    private readonly object _sync = new();
    private Thread? _thread;
    private volatile bool _stopRequested;
    private bool _disposed;

    private PortalGeometry _desiredGeometry = PortalGeometry.Rectangle(
        UserSettings.DefaultRectangleWidth,
        UserSettings.DefaultRectangleHeight,
        UserSettings.DefaultFeatherWidth);
    private int _desiredHotkeyVirtualKey = NativeMethods.VkF8;
    private string _desiredActivationMode = UserSettings.HoldActivationMode;
    private int _configurationVersion;
    private volatile int _backendState; // 0 = GPU ready, 1 = GPU active, 2 = CPU fallback

    private WindowRegionController? _activeControllerForEmergency;
    private AdaptivePortalOverlay? _activeOverlayForEmergency;
    private bool _emergencyHandlersRegistered;

    internal event Action<string>? ErrorOccurred;

    internal event Action<PortalGeometry>? GeometryResized;

    internal bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _thread is { IsAlive: true };
            }
        }
    }

    internal int BackendState => _backendState;

    internal void Start(
        PortalGeometry geometry,
        int pollMilliseconds,
        int hotkeyVirtualKey = NativeMethods.VkF8,
        string activationMode = UserSettings.HoldActivationMode)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_sync)
        {
            _desiredGeometry = NormalizeMultilayerGeometry(geometry);
            _desiredHotkeyVirtualKey = HotkeyCatalog.IsSupportedVirtualKey(hotkeyVirtualKey)
                ? hotkeyVirtualKey
                : NativeMethods.VkF8;
            _desiredActivationMode = string.Equals(
                activationMode,
                UserSettings.ToggleActivationMode,
                StringComparison.OrdinalIgnoreCase)
                ? UserSettings.ToggleActivationMode
                : UserSettings.HoldActivationMode;
            Interlocked.Increment(ref _configurationVersion);

            if (_thread is { IsAlive: true })
            {
                return;
            }

            RegisterEmergencyHandlersLocked();
            _stopRequested = false;
            _thread = new Thread(() => Run(pollMilliseconds))
            {
                IsBackground = true,
                Name = "PierceView multilayer runtime"
            };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }
    }

    internal void UpdateConfiguration(
        PortalGeometry geometry,
        int hotkeyVirtualKey,
        string activationMode)
    {
        lock (_sync)
        {
            _desiredGeometry = NormalizeMultilayerGeometry(geometry);
            _desiredHotkeyVirtualKey = HotkeyCatalog.IsSupportedVirtualKey(hotkeyVirtualKey)
                ? hotkeyVirtualKey
                : NativeMethods.VkF8;
            _desiredActivationMode = string.Equals(
                activationMode,
                UserSettings.ToggleActivationMode,
                StringComparison.OrdinalIgnoreCase)
                ? UserSettings.ToggleActivationMode
                : UserSettings.HoldActivationMode;
            Interlocked.Increment(ref _configurationVersion);
        }
    }

    internal bool Restart(
        PortalGeometry geometry,
        int pollMilliseconds,
        int hotkeyVirtualKey = NativeMethods.VkF8,
        string activationMode = UserSettings.HoldActivationMode)
    {
        if (!Stop())
        {
            return false;
        }

        Start(geometry, pollMilliseconds, hotkeyVirtualKey, activationMode);
        return true;
    }

    internal bool Stop(int timeoutMilliseconds = 3000)
    {
        Thread? thread;
        lock (_sync)
        {
            _stopRequested = true;
            thread = _thread;
        }

        if (thread is null || !thread.IsAlive || thread == Thread.CurrentThread)
        {
            return true;
        }

        return thread.Join(timeoutMilliseconds);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _ = Stop();
        UnregisterEmergencyHandlers();
        GC.SuppressFinalize(this);
    }

    private void Run(int pollMilliseconds)
    {
        PortalGeometry geometry;
        int hotkeyVk;
        bool toggleMode;
        int appliedConfigVersion;
        lock (_sync)
        {
            geometry = _desiredGeometry;
            hotkeyVk = _desiredHotkeyVirtualKey;
            toggleMode = _desiredActivationMode == UserSettings.ToggleActivationMode;
            appliedConfigVersion = Volatile.Read(ref _configurationVersion);
        }

        using var controller = new WindowRegionController(geometry);
        using var visualOverlay = new AdaptivePortalOverlay(geometry);
        using var highResolutionWaiter = new HighResolutionWaiter();
        _activeControllerForEmergency = controller;
        _activeOverlayForEmergency = visualOverlay;
        UpdateBackendState(visualOverlay);

        var wasTriggerDown = false;
        var toggleLatched = false;
        var wasPortalActive = false;
        var wasPrimaryButtonHeld = false;
        var wasResizeUpHeld = false;
        var wasResizeDownHeld = false;
        var visualWarningShown = false;

        try
        {
            while (!_stopRequested)
            {
                var loopStartedAt = Stopwatch.GetTimestamp();
                var currentConfigVersion = Volatile.Read(ref _configurationVersion);
                if (currentConfigVersion != appliedConfigVersion)
                {
                    PortalGeometry nextGeometry;
                    int nextHotkeyVk;
                    bool nextToggleMode;
                    lock (_sync)
                    {
                        nextGeometry = _desiredGeometry;
                        nextHotkeyVk = _desiredHotkeyVirtualKey;
                        nextToggleMode = _desiredActivationMode == UserSettings.ToggleActivationMode;
                        appliedConfigVersion = currentConfigVersion;
                    }

                    if (nextGeometry != geometry)
                    {
                        geometry = nextGeometry;
                        controller.UpdateGeometry(geometry);
                        visualOverlay.UpdateGeometry(geometry);
                    }

                    if (nextHotkeyVk != hotkeyVk || nextToggleMode != toggleMode)
                    {
                        hotkeyVk = nextHotkeyVk;
                        toggleMode = nextToggleMode;
                        toggleLatched = false;
                        wasTriggerDown = NativeMethods.IsKeyDown(hotkeyVk);
                    }
                }

                var triggerDown = NativeMethods.IsKeyDown(hotkeyVk);
                var triggerPressedEdge = triggerDown && !wasTriggerDown;
                if (toggleMode && triggerPressedEdge)
                {
                    toggleLatched = !toggleLatched;
                }

                var activationRequested = toggleMode ? toggleLatched : triggerDown;

                // Support left-handed mouse button swapping and use strict edge
                // detection instead of the unreliable GetAsyncKeyState 0x0001 bit.
                var primaryButtonVk = NativeMethods.GetPrimaryMouseButtonVirtualKey();
                var primaryButtonHeld = NativeMethods.IsKeyDown(primaryButtonVk);
                var primaryButtonPressed = primaryButtonHeld && !wasPrimaryButtonHeld;

                if (activationRequested && !wasPortalActive)
                {
                    visualWarningShown = false;
                    if (!controller.TryBeginAtCursor(out var message))
                    {
                        toggleLatched = false;
                        ErrorOccurred?.Invoke(message);
                    }
                }

                if (activationRequested && controller.IsActive)
                {
                    if (HandleLiveResizeHotkeys(
                            ref geometry,
                            controller,
                            visualOverlay,
                            ref wasResizeUpHeld,
                            ref wasResizeDownHeld))
                    {
                        GeometryResized?.Invoke(geometry);
                    }

                    if (!NativeMethods.GetCursorPos(out var cursor))
                    {
                        if (!visualWarningShown)
                        {
                            ErrorOccurred?.Invoke("无法读取鼠标位置。");
                            visualWarningShown = true;
                        }
                    }
                    else if (visualOverlay.IsVisible)
                    {
                        if (!visualOverlay.TryUpdate(cursor, out var visualError))
                        {
                            visualOverlay.Hide();
                            controller.Restore();
                            toggleLatched = false;
                            if (!visualWarningShown)
                            {
                                ErrorOccurred?.Invoke(visualError ?? "视觉来源暂不可用。");
                                visualWarningShown = true;
                            }
                        }
                        else
                        {
                            var committedCenter = visualOverlay.LastPresentedCenter ?? cursor;
                            if (!controller.Update(committedCenter, out var regionError))
                            {
                                visualOverlay.Hide();
                                toggleLatched = false;
                                ErrorOccurred?.Invoke(regionError ?? "无法移动透视区域。");
                            }
                            else if (primaryButtonPressed)
                            {
                                TryPromoteWindowAtPoint(visualOverlay, cursor);
                            }
                        }
                    }
                    else if (!controller.Update(cursor, out var regionError))
                    {
                        visualOverlay.Hide();
                        toggleLatched = false;
                        ErrorOccurred?.Invoke(regionError ?? "无法创建透视区域。");
                    }
                    else if (!TryUpdateVisualPortal(
                                 controller,
                                 visualOverlay,
                                 geometry,
                                 cursor,
                                 out var visualError))
                    {
                        visualOverlay.Hide();
                        controller.Restore();
                        toggleLatched = false;
                        if (!visualWarningShown)
                        {
                            ErrorOccurred?.Invoke(visualError ?? "视觉来源暂不可用。");
                            visualWarningShown = true;
                        }
                    }
                    else
                    {
                        var committedCenter = visualOverlay.LastPresentedCenter ?? cursor;
                        if (!controller.Update(committedCenter, out var syncRegionError))
                        {
                            visualOverlay.Hide();
                            toggleLatched = false;
                            ErrorOccurred?.Invoke(syncRegionError ?? "无法同步透视交互区域。");
                        }
                    }

                    UpdateBackendState(visualOverlay);
                }

                if (!activationRequested && wasPortalActive && controller.IsActive)
                {
                    visualOverlay.Hide();
                    controller.Restore();
                    UpdateBackendState(visualOverlay);
                }

                wasTriggerDown = triggerDown;
                wasPortalActive = activationRequested && controller.IsActive;
                wasPrimaryButtonHeld = primaryButtonHeld;

                int targetLoopMilliseconds;
                if (wasPortalActive)
                {
                    targetLoopMilliseconds = Math.Min(
                        pollMilliseconds,
                        visualOverlay.IsGpuActive ? 2 : 4);
                }
                else
                {
                    // Throttle polling when the user has been idle to preserve
                    // laptop battery without installing any global keyboard hook.
                    var idleMilliseconds = NativeMethods.GetIdleMilliseconds();
                    targetLoopMilliseconds = idleMilliseconds >= IdleThresholdMilliseconds
                        ? Math.Max(pollMilliseconds, IdlePollMilliseconds)
                        : pollMilliseconds;
                }

                var remainingMilliseconds =
                    targetLoopMilliseconds -
                    Stopwatch.GetElapsedTime(loopStartedAt).TotalMilliseconds;
                if (remainingMilliseconds >= 1)
                {
                    if (wasPortalActive)
                    {
                        highResolutionWaiter.Wait(remainingMilliseconds);
                    }
                    else
                    {
                        Thread.Sleep((int)Math.Floor(remainingMilliseconds));
                    }
                }
                else
                {
                    Thread.Yield();
                }
            }
        }
        catch (Exception exception)
        {
            ErrorOccurred?.Invoke(exception.Message);
        }
        finally
        {
            _activeOverlayForEmergency = null;
            _activeControllerForEmergency = null;
            visualOverlay.Hide();
            controller.Restore();
        }
    }

    private void UpdateBackendState(AdaptivePortalOverlay overlay)
    {
        if (overlay.IsGpuActive)
        {
            _backendState = 1;
        }
        else if (overlay.HasFallenBackToCpu || !overlay.IsGpuAvailable)
        {
            _backendState = 2;
        }
        else
        {
            _backendState = 0;
        }
    }

    private static bool HandleLiveResizeHotkeys(
        ref PortalGeometry geometry,
        WindowRegionController controller,
        AdaptivePortalOverlay visualOverlay,
        ref bool wasResizeUpHeld,
        ref bool wasResizeDownHeld)
    {
        var ctrlDown = NativeMethods.IsKeyDown(NativeMethods.VkControl);
        var upDown = ctrlDown &&
                     (NativeMethods.IsKeyDown(NativeMethods.VkOemPlus) ||
                      NativeMethods.IsKeyDown(NativeMethods.VkAdd));
        var downDown = ctrlDown &&
                       (NativeMethods.IsKeyDown(NativeMethods.VkOemMinus) ||
                        NativeMethods.IsKeyDown(NativeMethods.VkSubtract));
        var upEdge = upDown && !wasResizeUpHeld;
        var downEdge = downDown && !wasResizeDownHeld;
        wasResizeUpHeld = upDown;
        wasResizeDownHeld = downDown;

        if (!upEdge && !downEdge)
        {
            return false;
        }

        var delta = upEdge ? QuickResizeStepPixels : -QuickResizeStepPixels;
        var nextWidth = Math.Clamp(
            geometry.FrameWidth + delta,
            UserSettings.MinimumRectangleWidth,
            UserSettings.MaximumRectangleWidth);
        var nextHeight = Math.Clamp(
            geometry.FrameHeight + delta,
            UserSettings.MinimumRectangleHeight,
            UserSettings.MaximumRectangleHeight);
        if (nextWidth == geometry.FrameWidth && nextHeight == geometry.FrameHeight)
        {
            return false;
        }

        var maxFeather = Math.Min(
            UserSettings.MaximumFeatherWidth,
            Math.Min((nextWidth - 1) / 2, (nextHeight - 1) / 2));
        var nextFeather = Math.Clamp(geometry.FeatherWidth, 0, maxFeather);
        geometry = PortalGeometry.Rectangle(nextWidth, nextHeight, nextFeather);
        controller.UpdateGeometry(geometry);
        visualOverlay.UpdateGeometry(geometry);
        return true;
    }

    private static PortalGeometry NormalizeMultilayerGeometry(PortalGeometry geometry)
    {
        if (geometry.Shape == PortalShape.Rectangle)
        {
            return geometry;
        }

        var feather = Math.Clamp(
            geometry.FeatherWidth,
            UserSettings.MinimumFeatherWidth,
            UserSettings.MaximumFeatherWidth);
        return PortalGeometry.Rectangle(
            UserSettings.DefaultRectangleWidth,
            UserSettings.DefaultRectangleHeight,
            feather);
    }

    private void RegisterEmergencyHandlersLocked()
    {
        if (_emergencyHandlersRegistered)
        {
            return;
        }

        _emergencyHandlersRegistered = true;
        AppDomain.CurrentDomain.ProcessExit += OnEmergencyProcessExit;
        AppDomain.CurrentDomain.UnhandledException += OnEmergencyUnhandledException;
        SystemEvents.SessionEnding += OnEmergencySessionEnding;
    }

    private void UnregisterEmergencyHandlers()
    {
        lock (_sync)
        {
            if (!_emergencyHandlersRegistered)
            {
                return;
            }

            _emergencyHandlersRegistered = false;
            AppDomain.CurrentDomain.ProcessExit -= OnEmergencyProcessExit;
            AppDomain.CurrentDomain.UnhandledException -= OnEmergencyUnhandledException;
            SystemEvents.SessionEnding -= OnEmergencySessionEnding;
        }
    }

    private void OnEmergencyProcessExit(object? sender, EventArgs eventArgs) =>
        PerformEmergencyRestore();

    private void OnEmergencyUnhandledException(
        object sender,
        UnhandledExceptionEventArgs eventArgs) =>
        PerformEmergencyRestore();

    private void OnEmergencySessionEnding(
        object sender,
        SessionEndingEventArgs eventArgs) =>
        PerformEmergencyRestore();

    private void PerformEmergencyRestore()
    {
        try
        {
            _stopRequested = true;
            _activeOverlayForEmergency?.Hide();
            _activeControllerForEmergency?.Restore();
        }
        catch
        {
            // Best-effort emergency restore during crash or shutdown.
        }
    }

    private static bool TryUpdateVisualPortal(
        WindowRegionController controller,
        AdaptivePortalOverlay visualOverlay,
        PortalGeometry geometry,
        NativeMethods.Point screenPoint,
        out string? error)
    {
        if (visualOverlay.IsVisible)
        {
            return visualOverlay.TryUpdate(screenPoint, out error);
        }

        var sources = MultilayerWindowResolver.Resolve(
            controller.ActiveWindow,
            geometry.CreateFrameBounds(screenPoint));
        if (sources.Count == 0)
        {
            error = "没有识别到宿主窗口后方与矩形透视区域相交的前四层窗口。";
            return false;
        }

        return visualOverlay.TryShow(
            sources,
            controller.ActiveWindow,
            screenPoint,
            out error);
    }

    private static void TryPromoteWindowAtPoint(
        AdaptivePortalOverlay visualOverlay,
        NativeMethods.Point screenPoint)
    {
        var hitWindow = NativeMethods.WindowFromPoint(screenPoint);
        var hitRoot = hitWindow == nint.Zero
            ? nint.Zero
            : NativeMethods.GetAncestor(hitWindow, NativeMethods.GaRoot);
        if (hitRoot == nint.Zero || !visualOverlay.ContainsSourceWindow(hitRoot))
        {
            return;
        }

        _ = visualOverlay.TryPromoteSource(hitRoot, out _);
    }
}
