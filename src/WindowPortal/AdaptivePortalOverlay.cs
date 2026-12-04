namespace WindowPortal;

/// <summary>
/// Prefers the WGC/D3D11 renderer and lazily initializes the proven DWM/CPU
/// renderer only when fallback is needed. Automatically recreates GPU resources
/// after a DXGI device reset on subsequent sessions.
/// </summary>
internal sealed class AdaptivePortalOverlay : IDisposable
{
    private PortalGeometry geometry;
    private DwmPortalOverlay? cpuOverlay;
    private GpuPortalOverlay? gpuOverlay;
    private ActiveBackend activeBackend;
    private nint activeSourceWindow;
    private nint protectedWindow;
    private bool cpuFallbackEverTriggered;

    internal AdaptivePortalOverlay(PortalGeometry geometry)
    {
        this.geometry = geometry;
        gpuOverlay = TryCreateGpuOverlay(geometry);
    }

    internal bool IsVisible => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.IsVisible == true,
        ActiveBackend.Cpu => cpuOverlay?.IsVisible == true,
        _ => false,
    };

    internal bool IsGpuActive =>
        activeBackend == ActiveBackend.Gpu && gpuOverlay?.IsVisible == true;

    internal bool IsGpuAvailable => gpuOverlay is { IsDeviceLost: false };

    internal bool HasFallenBackToCpu =>
        activeBackend == ActiveBackend.Cpu || (!IsGpuAvailable && cpuFallbackEverTriggered);

    internal string ActiveBackendName => activeBackend switch
    {
        ActiveBackend.Gpu => "GPU/WGC",
        ActiveBackend.Cpu => "CPU/DWM",
        _ => "None",
    };

    internal int ForegroundRecoveryCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.ForegroundRecoveryCount ?? 0,
        ActiveBackend.Cpu => cpuOverlay?.ForegroundRecoveryCount ?? 0,
        _ => 0,
    };

    internal int ImmediateForegroundClampCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.ImmediateForegroundClampCount ?? 0,
        ActiveBackend.Cpu => cpuOverlay?.ImmediateForegroundClampCount ?? 0,
        _ => 0,
    };

    internal int VisualPlacementCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.DisplayPlacementCount ?? 0,
        ActiveBackend.Cpu => cpuOverlay?.DisplayRelocationCount ?? 0,
        _ => 0,
    };

    internal int DisplayZOrderRecoveryCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.DisplayZOrderRecoveryCount ?? 0,
        _ => 0,
    };

    internal bool IsDisplayAboveProtected => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.IsDisplayAboveProtected == true,
        ActiveBackend.Cpu => cpuOverlay?.IsVisible == true,
        _ => false,
    };

    internal int SourceReconciliationCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceReconciliationCount ?? 0,
        _ => 0,
    };

    internal int SourceReplacementCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceReplacementCount ?? 0,
        _ => 0,
    };

    internal int RecoverableCaptureFailureCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.RecoverableCaptureFailureCount ?? 0,
        _ => 0,
    };

    internal int RecoverableUpdateFailureCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.RecoverableUpdateFailureCount ?? 0,
        _ => 0,
    };

    internal int SourceReconciliationRetryCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceReconciliationRetryCount ?? 0,
        _ => 0,
    };

    internal IReadOnlyList<nint> SourceWindows => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceWindows ?? Array.Empty<nint>(),
        ActiveBackend.Cpu when activeSourceWindow != nint.Zero =>
            new[] { activeSourceWindow },
        _ => Array.Empty<nint>(),
    };

    internal int BackgroundPromotionCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.BackgroundPromotionCount ?? 0,
        ActiveBackend.Cpu => cpuOverlay?.BackgroundPromotionCount ?? 0,
        _ => 0,
    };

    internal nint PhysicallySelectedSourceWindow => activeBackend switch
    {
        ActiveBackend.Gpu =>
            gpuOverlay?.PhysicallySelectedSourceWindow ?? nint.Zero,
        ActiveBackend.Cpu => cpuOverlay?.SourceWindow ?? nint.Zero,
        _ => nint.Zero,
    };

    internal int PhysicalOrderRecoveryCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.PhysicalOrderRecoveryCount ?? 0,
        _ => 0,
    };

    internal bool IsPhysicalSourceOrderSynchronized => activeBackend switch
    {
        ActiveBackend.Gpu =>
            gpuOverlay?.IsPhysicalSourceOrderSynchronized == true,
        ActiveBackend.Cpu => cpuOverlay?.IsVisible == true,
        _ => false,
    };

    internal bool HasPresentedFrame => activeBackend switch
    {
        ActiveBackend.Gpu => (gpuOverlay?.PresentedFrames ?? 0) > 0,
        ActiveBackend.Cpu => cpuOverlay?.IsVisible == true,
        _ => false,
    };

    internal bool IsSourceNoActivateApplied
    {
        get
        {
            var sourceWindow = SourceWindow;
            if (sourceWindow == nint.Zero || !NativeMethods.IsWindow(sourceWindow))
            {
                return false;
            }

            var extendedStyle = NativeMethods.GetWindowLongPtr(
                sourceWindow,
                NativeMethods.GwlExStyle);
            return (extendedStyle.ToInt64() & NativeMethods.WsExNoActivate) != 0;
        }
    }

    internal nint SourceWindow => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceWindow ?? nint.Zero,
        ActiveBackend.Cpu => cpuOverlay?.SourceWindow ?? nint.Zero,
        _ => nint.Zero,
    };

    internal int SourceCount => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.SourceCount ?? 0,
        ActiveBackend.Cpu => cpuOverlay?.IsVisible == true ? 1 : 0,
        _ => 0,
    };

    internal NativeMethods.Point? LastPresentedCenter => activeBackend switch
    {
        ActiveBackend.Gpu => gpuOverlay?.LastPresentedCenter,
        ActiveBackend.Cpu => cpuOverlay?.LastPresentedCenter,
        _ => null,
    };

    internal void UpdateGeometry(PortalGeometry nextGeometry)
    {
        if (geometry == nextGeometry)
        {
            return;
        }

        geometry = nextGeometry;
        if (gpuOverlay is not null)
        {
            try
            {
                gpuOverlay.UpdateGeometry(nextGeometry);
            }
            catch
            {
                gpuOverlay.Dispose();
                gpuOverlay = TryCreateGpuOverlay(nextGeometry);
            }
        }

        if (cpuOverlay is not null)
        {
            cpuOverlay.Dispose();
            cpuOverlay = null;
        }
    }

    internal bool TryShow(
        nint sourceWindow,
        nint protectedWindow,
        NativeMethods.Point screenCenter,
        out string? error) =>
        TryShow(
            [new MultilayerWindowSource(sourceWindow, default)],
            protectedWindow,
            screenCenter,
            out error);

    internal bool TryShow(
        IReadOnlyList<MultilayerWindowSource> sources,
        nint protectedWindow,
        NativeMethods.Point screenCenter,
        out string? error)
    {
        Hide();
        if (sources.Count == 0)
        {
            error = "没有识别到宿主窗口后方与矩形透视区域相交的窗口。";
            return false;
        }

        // Self-heal GPU backend on a fresh session after a DXGI device reset.
        if (gpuOverlay is { IsDeviceLost: true })
        {
            gpuOverlay.Dispose();
            gpuOverlay = TryCreateGpuOverlay(geometry);
        }

        activeSourceWindow = sources[0].Handle;
        this.protectedWindow = protectedWindow;
        string? gpuError = null;
        if (gpuOverlay is not null &&
            gpuOverlay.TryShow(
                sources,
                protectedWindow,
                screenCenter,
                out gpuError))
        {
            activeBackend = ActiveBackend.Gpu;
            error = null;
            return true;
        }

        if (gpuOverlay is { IsDeviceLost: true })
        {
            gpuOverlay.Dispose();
            gpuOverlay = null;
        }

        string? cpuError = null;
        if (TryGetCpuOverlay(out var cpu, out cpuError) &&
            cpu.TryShow(
                activeSourceWindow,
                protectedWindow,
                screenCenter,
                out cpuError))
        {
            cpuFallbackEverTriggered = true;
            activeBackend = ActiveBackend.Cpu;
            error = null;
            return true;
        }

        error = gpuError is null
            ? cpuError
            : $"GPU 路径：{gpuError} CPU 回退：{cpuError}";
        activeSourceWindow = nint.Zero;
        this.protectedWindow = nint.Zero;
        return false;
    }

    internal bool TryUpdate(
        NativeMethods.Point screenCenter,
        out string? error)
    {
        switch (activeBackend)
        {
            case ActiveBackend.Gpu when gpuOverlay is not null:
                if (gpuOverlay.TryUpdate(screenCenter, out error))
                {
                    activeSourceWindow = gpuOverlay.SourceWindow;
                    return true;
                }

                var gpuError = error;
                gpuOverlay.Hide();
                if (gpuOverlay.IsDeviceLost)
                {
                    gpuOverlay.Dispose();
                    gpuOverlay = null;
                }

                activeBackend = ActiveBackend.None;
                string? cpuError = null;
                if (activeSourceWindow != nint.Zero &&
                    protectedWindow != nint.Zero &&
                    TryGetCpuOverlay(out var cpu, out cpuError) &&
                    cpu.TryShow(
                        activeSourceWindow,
                        protectedWindow,
                        screenCenter,
                        out cpuError))
                {
                    cpuFallbackEverTriggered = true;
                    activeBackend = ActiveBackend.Cpu;
                    error = null;
                    return true;
                }

                error = $"GPU 路径：{gpuError} CPU 回退：{cpuError}";
                return false;
            case ActiveBackend.Cpu when cpuOverlay is not null:
                return cpuOverlay.TryUpdate(screenCenter, out error);
            default:
                error = "透视视觉源尚未启动。";
                return false;
        }
    }

    internal bool TryPromoteSource(nint sourceWindow, out string? error)
    {
        if (activeBackend == ActiveBackend.Gpu && gpuOverlay is not null)
        {
            if (!gpuOverlay.TryPromoteSource(sourceWindow, out error))
            {
                return false;
            }

            activeSourceWindow = sourceWindow;
            return true;
        }

        if (activeBackend == ActiveBackend.Cpu && sourceWindow == activeSourceWindow)
        {
            error = null;
            return true;
        }

        error = "深层窗口提升仅在多层 GPU 会话中可用。";
        return false;
    }

    internal bool ContainsSourceWindow(nint sourceWindow) =>
        activeBackend switch
        {
            ActiveBackend.Gpu =>
                gpuOverlay?.ContainsSourceWindow(sourceWindow) == true,
            ActiveBackend.Cpu => sourceWindow == activeSourceWindow,
            _ => false,
        };

    internal void Hide()
    {
        gpuOverlay?.Hide();
        cpuOverlay?.Hide();
        activeBackend = ActiveBackend.None;
        activeSourceWindow = nint.Zero;
        protectedWindow = nint.Zero;
    }

    public void Dispose()
    {
        Hide();
        gpuOverlay?.Dispose();
        gpuOverlay = null;
        cpuOverlay?.Dispose();
        cpuOverlay = null;
    }

    private bool TryGetCpuOverlay(out DwmPortalOverlay overlay, out string? error)
    {
        if (cpuOverlay is not null)
        {
            overlay = cpuOverlay;
            error = null;
            return true;
        }

        try
        {
            cpuOverlay = new DwmPortalOverlay(
                geometry,
                enableForegroundGuard: true,
                lateLatchToCursor: true);
            overlay = cpuOverlay;
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            overlay = null!;
            error = exception.Message;
            return false;
        }
    }

    private static GpuPortalOverlay? TryCreateGpuOverlay(PortalGeometry geometry)
    {
        try
        {
            return new GpuPortalOverlay(geometry);
        }
        catch
        {
            return null;
        }
    }

    private enum ActiveBackend
    {
        None,
        Gpu,
        Cpu,
    }
}
