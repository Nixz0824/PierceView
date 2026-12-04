using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using Windows.Foundation.Metadata;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace WindowPortal;

/// <summary>
/// GPU portal compositor with one to four HWND WGC sources:
/// WGC -> persistent D3D11 textures -> front-to-back early-out occlusion &amp;
/// smoothstep feather pixel shader -> compact portal-sized DirectComposition
/// swap chain positioned via visual offset (zero HWND relocation).
/// </summary>
internal sealed class GpuPortalOverlay : IDisposable
{
    private const int MaximumCanvasDimension = 16_384;
    private const int OrderSwitchMaximumHoldMilliseconds = 8;
    private const int SourceReconciliationMilliseconds = 75;
    private const int TransientInvalidSourceProbeThreshold = 3;
    private const int DxgiErrorDeviceRemoved = unchecked((int)0x887A0005);
    private const int DxgiErrorDeviceHung = unchecked((int)0x887A0006);
    private const int DxgiErrorDeviceReset = unchecked((int)0x887A0007);

    private const string ShaderSource = """
        cbuffer PortalParameters : register(b0)
        {
            float4 SourceData; // offset x/y relative to portal top-left, texture width/height
            float4 OutputData; // surface width/height, shape (0 circle), feather
            float4 ShapeData;  // corner radius, circle radius, source count, unused
            float4 PortalData; // portal width/height, local center x/y
            float4 SourceData1;
            float4 SourceData2;
            float4 SourceData3;
        };

        Texture2D<float4> SourceTexture0 : register(t0);
        Texture2D<float4> SourceTexture1 : register(t1);
        Texture2D<float4> SourceTexture2 : register(t2);
        Texture2D<float4> SourceTexture3 : register(t3);
        SamplerState PointSampler : register(s0);

        float4 VSMain(uint vertexId : SV_VertexID) : SV_POSITION
        {
            float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
            return float4(corner.x * 2.0 - 1.0, 1.0 - corner.y * 2.0, 0.0, 1.0);
        }

        float RoundedRectangleDistance(
            float2 pixel,
            float2 center,
            float2 portalSize,
            float radius)
        {
            float2 halfExtent = (portalSize - 1.0) * 0.5;
            float2 straightHalfExtent = max(halfExtent - radius, 0.0);
            float2 q = abs(pixel - center) - straightHalfExtent;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
        }

        float4 SampleOpaqueLayer(Texture2D<float4> tex, float4 data, float2 pixel, out bool hit)
        {
            float2 sourcePixel = data.xy + pixel;
            if (sourcePixel.x >= 0.0 && sourcePixel.y >= 0.0 &&
                sourcePixel.x < data.z && sourcePixel.y < data.w)
            {
                float2 uv = (sourcePixel + 0.5) / data.zw;
                float4 sampled = tex.SampleLevel(PointSampler, uv, 0.0);
                sampled.rgb = sampled.a > 0.001 ? sampled.rgb / sampled.a : 0.0;
                sampled.a = 1.0;
                hit = true;
                return sampled;
            }

            hit = false;
            return 0.0;
        }

        float4 PSMain(float4 position : SV_POSITION) : SV_TARGET
        {
            float2 pixel = position.xy - 0.5;
            float signedDistance;
            if (OutputData.z < 0.5)
            {
                signedDistance = length(pixel - PortalData.zw) - ShapeData.y;
            }
            else
            {
                signedDistance = RoundedRectangleDistance(
                    pixel,
                    PortalData.zw,
                    PortalData.xy,
                    ShapeData.x);
            }

            if (signedDistance > 0.0)
            {
                return 0.0;
            }

            // Front-to-back early-out: shallower windows occlude deeper layers,
            // saving up to 75% texture sampling bandwidth on opaque overlaps.
            float4 color = 0.0;
            bool hit = false;
            if (ShapeData.z >= 1.0)
            {
                color = SampleOpaqueLayer(SourceTexture0, SourceData, pixel, hit);
            }
            if (!hit && ShapeData.z >= 2.0)
            {
                color = SampleOpaqueLayer(SourceTexture1, SourceData1, pixel, hit);
            }
            if (!hit && ShapeData.z >= 3.0)
            {
                color = SampleOpaqueLayer(SourceTexture2, SourceData2, pixel, hit);
            }
            if (!hit && ShapeData.z >= 4.0)
            {
                color = SampleOpaqueLayer(SourceTexture3, SourceData3, pixel, hit);
            }

            if (!hit)
            {
                return 0.0;
            }

            float alpha = OutputData.w <= 0.0
                ? 1.0
                : smoothstep(0.0, 1.0, saturate(-signedDistance / OutputData.w));
            color.rgb *= alpha;
            color.a *= alpha;
            return color;
        }
        """;

    private static readonly Guid Direct3DDxgiInterfaceAccessId =
        new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");

    private static readonly bool SupportsBorderRequiredControl =
        ApiInformation.IsPropertyPresent(
            "Windows.Graphics.Capture.GraphicsCaptureSession",
            "IsBorderRequired");

    private readonly object gpuLock = new();
    private PortalGeometry geometry;
    private NativeMethods.Rect canvasBounds;
    private int swapChainWidth;
    private int swapChainHeight;
    private readonly GpuDeviceResources resources;
    private readonly PortalGpuForm form;
    private readonly nint displayWindow;
    private readonly IDXGISwapChain1 swapChain;
    private ID3D11Texture2D backBuffer;
    private ID3D11RenderTargetView renderTarget;
    private readonly ID3D11VertexShader vertexShader;
    private readonly ID3D11PixelShader pixelShader;
    private readonly ID3D11SamplerState sampler;
    private readonly ID3D11Buffer parameterBuffer;
    private readonly IDCompositionTarget compositionTarget;
    private readonly IDCompositionVisual compositionVisual;
    private readonly IDCompositionRectangleClip compositionClip;
    private readonly ForegroundZOrderGuard foregroundGuard = new();
    private readonly WindowOwnerGuard ownerGuard = new();
    private readonly System.Threading.Timer foregroundHeartbeat;

    private readonly List<CaptureSource> captureSources = [];
    private readonly Dictionary<Direct3D11CaptureFramePool, CaptureSource>
        captureSourceByPool = [];
    private readonly NativeMethods.Rect[] reusableSourceBounds =
        new NativeMethods.Rect[MultilayerWindowResolver.MaximumLayerCount];
    private readonly NativeMethods.Rect[] lastPresentedSourceBounds =
        new NativeMethods.Rect[MultilayerWindowResolver.MaximumLayerCount];
    private readonly Vector4[] reusableSourceData =
        new Vector4[MultilayerWindowResolver.MaximumLayerCount];
    private int lastPresentedSourceCount;
    private NativeMethods.Point? lastPresentedCenter;
    private long latestCaptureSerial;
    private long presentedCaptureSerial;
    private long presentedFrames;
    private long compositionOrderSerial;
    private long presentedCompositionOrderSerial;
    private long pendingOrderCaptureSerial;
    private nint pendingOrderSourceWindow;
    private long pendingOrderSourceFrameSerial;
    private long pendingOrderDeadlineTimestamp;
    private long nextSourceReconciliationTimestamp;
    private int displayPlacementCount;
    private int sourceReconciliationCount;
    private int sourceReplacementCount;
    private nint protectedWindow;
    private volatile bool active;
    private volatile bool windowShown;
    private volatile bool displayBoundsDirty;
    private volatile bool deviceLost;
    private bool disposed;
    private int displayZOrderRecoveryCount;
    private int recoverableCaptureFailureCount;
    private int recoverableUpdateFailureCount;
    private int sourceReconciliationRetryCount;

    internal GpuPortalOverlay(PortalGeometry geometry)
    {
        this.geometry = geometry;
        canvasBounds = CreateVirtualCanvasBounds(SystemInformation.VirtualScreen);
        swapChainWidth = Math.Clamp(geometry.FrameWidth, 1, MaximumCanvasDimension);
        swapChainHeight = Math.Clamp(geometry.FrameHeight, 1, MaximumCanvasDimension);

        _ = Application.OleRequired();
        if (!GraphicsCaptureSession.IsSupported())
        {
            throw new PlatformNotSupportedException(
                "Windows.Graphics.Capture 在当前系统不可用。");
        }

        GpuDeviceResources? createdResources = null;
        System.Threading.Timer? createdHeartbeat = null;
        PortalGpuForm? createdForm = null;
        IDXGISwapChain1? createdSwapChain = null;
        ID3D11Texture2D? createdBackBuffer = null;
        ID3D11RenderTargetView? createdRenderTarget = null;
        ID3D11VertexShader? createdVertexShader = null;
        ID3D11PixelShader? createdPixelShader = null;
        ID3D11SamplerState? createdSampler = null;
        ID3D11Buffer? createdParameterBuffer = null;
        IDCompositionTarget? createdCompositionTarget = null;
        IDCompositionVisual? createdCompositionVisual = null;
        IDCompositionRectangleClip? createdCompositionClip = null;

        try
        {
            createdResources = GpuDeviceResources.Create();
            createdHeartbeat = new System.Threading.Timer(
                _ =>
                {
                    try
                    {
                        if (active)
                        {
                            foregroundGuard.EnsurePreserved();
                            EnsureDisplayAboveProtected();
                        }
                    }
                    catch
                    {
                        // Foreground recovery must never terminate the timer thread.
                    }
                },
                null,
                Timeout.Infinite,
                Timeout.Infinite);
            createdForm = new PortalGpuForm(canvasBounds.Width, canvasBounds.Height);
            var handle = createdForm.Handle;

            using var adapter = createdResources.DxgiDevice.GetAdapter();
            using var factory = adapter.GetParent<IDXGIFactory2>();
            var swapChainDescription = new SwapChainDescription1
            {
                Width = checked((uint)swapChainWidth),
                Height = checked((uint)swapChainHeight),
                Format = Format.B8G8R8A8_UNorm,
                Stereo = false,
                SampleDescription = new SampleDescription(1, 0),
                BufferUsage = Usage.RenderTargetOutput,
                BufferCount = 2,
                Scaling = Scaling.Stretch,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Premultiplied,
                Flags = SwapChainFlags.None,
            };
            createdSwapChain = factory.CreateSwapChainForComposition(
                createdResources.Device,
                swapChainDescription,
                null!);

            createdBackBuffer = createdSwapChain.GetBuffer<ID3D11Texture2D>(0);
            createdRenderTarget = createdResources.Device.CreateRenderTargetView(
                createdBackBuffer,
                null);
            var vertexBytecode = GpuShaderCompiler.Compile(
                ShaderSource,
                "VSMain",
                "vs_5_0");
            var pixelBytecode = GpuShaderCompiler.Compile(
                ShaderSource,
                "PSMain",
                "ps_5_0");
            createdVertexShader = createdResources.Device.CreateVertexShader(
                vertexBytecode,
                null!);
            createdPixelShader = createdResources.Device.CreatePixelShader(
                pixelBytecode,
                null!);
            createdSampler = createdResources.Device.CreateSamplerState(
                SamplerDescription.PointClamp);
            var bufferDescription = new BufferDescription(
                checked((uint)Marshal.SizeOf<PortalShaderParameters>()),
                BindFlags.ConstantBuffer,
                ResourceUsage.Default,
                CpuAccessFlags.None,
                ResourceOptionFlags.None,
                0);
            createdParameterBuffer = createdResources.Device.CreateBuffer(
                in bufferDescription,
                nint.Zero);

            createdResources.CompositionDevice.CreateTargetForHwnd(
                    handle,
                    true,
                    out createdCompositionTarget)
                .CheckError();
            createdCompositionVisual = createdResources.CompositionDevice.CreateVisual();
            createdCompositionVisual.SetContent(createdSwapChain).CheckError();
            createdCompositionClip = createdResources.CompositionDevice.CreateRectangleClip();
            createdCompositionClip.SetLeft(0f).CheckError();
            createdCompositionClip.SetTop(0f).CheckError();
            createdCompositionClip.SetRight(swapChainWidth).CheckError();
            createdCompositionClip.SetBottom(swapChainHeight).CheckError();
            createdCompositionVisual.SetClip(createdCompositionClip).CheckError();
            createdCompositionTarget.SetRoot(createdCompositionVisual).CheckError();
            createdResources.CompositionDevice.Commit().CheckError();

            resources = createdResources;
            foregroundHeartbeat = createdHeartbeat;
            form = createdForm;
            displayWindow = handle;
            swapChain = createdSwapChain;
            backBuffer = createdBackBuffer;
            renderTarget = createdRenderTarget;
            vertexShader = createdVertexShader;
            pixelShader = createdPixelShader;
            sampler = createdSampler;
            parameterBuffer = createdParameterBuffer;
            compositionTarget = createdCompositionTarget;
            compositionVisual = createdCompositionVisual;
            compositionClip = createdCompositionClip;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }
        catch
        {
            createdCompositionClip?.Dispose();
            createdCompositionVisual?.Dispose();
            createdCompositionTarget?.Dispose();
            createdParameterBuffer?.Dispose();
            createdSampler?.Dispose();
            createdPixelShader?.Dispose();
            createdVertexShader?.Dispose();
            createdRenderTarget?.Dispose();
            createdBackBuffer?.Dispose();
            createdSwapChain?.Dispose();
            createdForm?.Dispose();
            createdHeartbeat?.Dispose();
            createdResources?.Dispose();
            foregroundGuard.Dispose();
            ownerGuard.Dispose();
            throw;
        }
    }

    internal bool IsVisible => active;

    internal bool IsDeviceLost => deviceLost;

    internal nint SourceWindow { get; private set; }

    internal int SourceCount
    {
        get
        {
            lock (gpuLock)
            {
                return captureSources.Count;
            }
        }
    }

    internal int ForegroundRecoveryCount => foregroundGuard.RecoveryCount;

    internal int ImmediateForegroundClampCount =>
        foregroundGuard.ImmediateClampCount;

    internal int BackgroundPromotionCount => foregroundGuard.PromotionCount;

    internal int PhysicalOrderRecoveryCount =>
        foregroundGuard.PhysicalOrderRecoveryCount;

    internal nint PhysicallySelectedSourceWindow =>
        foregroundGuard.SelectedSourceWindow;

    internal bool IsPhysicalSourceOrderSynchronized =>
        foregroundGuard.IsSelectedSourceFrontmost;

    internal static bool IsDeviceLostException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current.HResult is DxgiErrorDeviceRemoved or
                DxgiErrorDeviceHung or
                DxgiErrorDeviceReset)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool ShouldHoldCompositionOrderSwitch(
        long presentedOrderSerial,
        long currentOrderSerial,
        long captureSerial,
        long orderStartCaptureSerial,
        long currentPromotedSourceFrameSerial,
        long orderStartPromotedSourceFrameSerial,
        bool holdDeadlineExpired) =>
        presentedOrderSerial != currentOrderSerial &&
        !holdDeadlineExpired &&
        (captureSerial <= orderStartCaptureSerial ||
         currentPromotedSourceFrameSerial <=
         orderStartPromotedSourceFrameSerial);

    internal static bool ShouldReconcileInvalidSource(
        bool windowExists,
        bool minimized,
        int consecutiveInvalidProbeCount) =>
        !windowExists ||
        minimized ||
        consecutiveInvalidProbeCount >= TransientInvalidSourceProbeThreshold;

    internal long CapturedFrames => Interlocked.Read(ref latestCaptureSerial);

    internal long PresentedFrames => Interlocked.Read(ref presentedFrames);

    internal NativeMethods.Point? LastPresentedCenter => lastPresentedCenter;

    internal int DisplayPlacementCount => Volatile.Read(ref displayPlacementCount);

    internal int DisplayZOrderRecoveryCount =>
        Volatile.Read(ref displayZOrderRecoveryCount);

    internal bool IsDisplayAboveProtected =>
        !active ||
        !windowShown ||
        IsWindowAbove(displayWindow, protectedWindow);

    internal int SourceReconciliationCount =>
        Volatile.Read(ref sourceReconciliationCount);

    internal int SourceReplacementCount =>
        Volatile.Read(ref sourceReplacementCount);

    internal int RecoverableCaptureFailureCount =>
        Volatile.Read(ref recoverableCaptureFailureCount);

    internal int RecoverableUpdateFailureCount =>
        Volatile.Read(ref recoverableUpdateFailureCount);

    internal int SourceReconciliationRetryCount =>
        Volatile.Read(ref sourceReconciliationRetryCount);

    internal IReadOnlyList<nint> SourceWindows
    {
        get
        {
            lock (gpuLock)
            {
                return captureSources.Select(source => source.Window).ToArray();
            }
        }
    }

    internal NativeMethods.Rect DisplayBounds => canvasBounds;

    internal bool HasInputPassThrough => form.HasInputPassThrough;

    internal void UpdateGeometry(PortalGeometry nextGeometry)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        lock (gpuLock)
        {
            var nextWidth = Math.Clamp(nextGeometry.FrameWidth, 1, MaximumCanvasDimension);
            var nextHeight = Math.Clamp(nextGeometry.FrameHeight, 1, MaximumCanvasDimension);
            geometry = nextGeometry;
            if (nextWidth != swapChainWidth || nextHeight != swapChainHeight)
            {
                resources.Context.UnsetRenderTargets();
                renderTarget.Dispose();
                backBuffer.Dispose();
                swapChain.ResizeBuffers(
                    2,
                    checked((uint)nextWidth),
                    checked((uint)nextHeight),
                    Format.B8G8R8A8_UNorm,
                    SwapChainFlags.None).CheckError();
                backBuffer = swapChain.GetBuffer<ID3D11Texture2D>(0);
                renderTarget = resources.Device.CreateRenderTargetView(backBuffer, null);
                swapChainWidth = nextWidth;
                swapChainHeight = nextHeight;
                compositionClip.SetRight(swapChainWidth).CheckError();
                compositionClip.SetBottom(swapChainHeight).CheckError();
            }

            lastPresentedCenter = null;
        }
    }

    internal bool IsSkippedBySystemHitTestAt(
        NativeMethods.Point screenPoint)
    {
        if (!windowShown)
        {
            return false;
        }

        var hitWindow = NativeMethods.WindowFromPoint(screenPoint);
        var hitRoot = hitWindow == nint.Zero
            ? nint.Zero
            : NativeMethods.GetAncestor(hitWindow, NativeMethods.GaRoot);
        return hitWindow != form.Handle && hitRoot != form.Handle;
    }

    internal bool TryShow(
        nint sourceWindow,
        nint protectedWindow,
        NativeMethods.Point screenCenter,
        out string? error)
    {
        if (!MultilayerWindowResolver.TryGetWindowBounds(
                sourceWindow,
                out var sourceBounds))
        {
            sourceBounds = default;
        }

        return TryShow(
            [new MultilayerWindowSource(sourceWindow, sourceBounds)],
            protectedWindow,
            screenCenter,
            out error);
    }

    internal bool TryShow(
        IReadOnlyList<MultilayerWindowSource> sources,
        nint protectedWindow,
        NativeMethods.Point screenCenter,
        out string? error)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (deviceLost || resources.Device.DeviceRemovedReason.Failure)
        {
            deviceLost = true;
            error = "GPU 设备已重置或丢失，正在重新初始化。";
            return false;
        }

        Hide();
        RefreshCanvasBoundsIfNeeded();

        if (sources.Count == 0 ||
            sources.Count > MultilayerWindowResolver.MaximumLayerCount ||
            sources.Any(source =>
                source.Handle == nint.Zero ||
                !NativeMethods.IsWindow(source.Handle)) ||
            sources.Select(source => source.Handle).Distinct().Count() != sources.Count)
        {
            error = "透视区域下方没有 1 到 4 个有效且不重复的 GPU 捕获窗口。";
            return false;
        }

        if (!ownerGuard.TryEnable(form.Handle, protectedWindow, out error))
        {
            return false;
        }

        if (!foregroundGuard.TryEnable(
                sources.Select(source => source.Handle).ToArray(),
                protectedWindow,
                screenCenter,
                geometry.GuardRadius,
                out error))
        {
            ownerGuard.Restore();
            return false;
        }

        try
        {
            foreach (var source in sources)
            {
                var captureSource = CaptureSource.Create(
                    source.Handle,
                    resources.CaptureDevice);
                captureSource.FramePool.FrameArrived += OnFrameArrived;
                captureSources.Add(captureSource);
                captureSourceByPool.Add(captureSource.FramePool, captureSource);
            }

            SourceWindow = sources[0].Handle;
            this.protectedWindow = protectedWindow;
            active = true;
            lastPresentedCenter = null;
            lastPresentedSourceCount = 0;
            latestCaptureSerial = 0;
            presentedCaptureSerial = 0;
            presentedFrames = 0;
            compositionOrderSerial = 0;
            presentedCompositionOrderSerial = 0;
            pendingOrderCaptureSerial = 0;
            pendingOrderSourceWindow = nint.Zero;
            pendingOrderSourceFrameSerial = 0;
            pendingOrderDeadlineTimestamp = 0;
            displayPlacementCount = 0;
            displayZOrderRecoveryCount = 0;
            sourceReconciliationCount = 0;
            sourceReplacementCount = 0;
            recoverableCaptureFailureCount = 0;
            recoverableUpdateFailureCount = 0;
            sourceReconciliationRetryCount = 0;
            nextSourceReconciliationTimestamp = Stopwatch.GetTimestamp() +
                (long)(Stopwatch.Frequency *
                       (SourceReconciliationMilliseconds / 1000d));
            foreach (var source in captureSources)
            {
                source.Session.StartCapture();
            }

            _ = foregroundHeartbeat.Change(16, 16);
            error = null;
            return true;
        }
        catch (Exception exception)
        {
            if (IsDeviceLostException(exception))
            {
                deviceLost = true;
            }

            Hide();
            error = $"GPU 视觉捕获启动失败：{exception.Message}";
            return false;
        }
    }

    internal bool TryUpdate(
        NativeMethods.Point screenCenter,
        out string? error)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        try
        {
            return TryUpdateCore(screenCenter, out error);
        }
        catch (Exception exception)
        {
            if (IsDeviceLostException(exception) ||
                resources.Device.DeviceRemovedReason.Failure)
            {
                deviceLost = true;
                error = $"GPU 设备已重置（0x{exception.HResult:X8}），已触发回退。";
                return false;
            }

            if (active && windowShown && lastPresentedCenter is not null)
            {
                Interlocked.Increment(ref recoverableUpdateFailureCount);
                error = null;
                return true;
            }

            error = $"GPU 透视更新失败：{exception.Message}";
            return false;
        }
    }

    private bool TryUpdateCore(
        NativeMethods.Point screenCenter,
        out string? error)
    {
        Application.DoEvents();
        if (!active || SourceWindow == nint.Zero)
        {
            error = "GPU 透视视觉源尚未启动。";
            return false;
        }

        if (!TryReconcileSources(screenCenter, out error))
        {
            return false;
        }

        foregroundGuard.UpdatePortalGeometry(screenCenter, geometry.GuardRadius);
        foregroundGuard.EnsurePreserved();
        EnsureDisplayAboveProtected();
        lock (gpuLock)
        {
            var count = captureSources.Count;
            if (count == 0)
            {
                error = "GPU 多层来源已停止。";
                return false;
            }

            for (var index = 0; index < count; index++)
            {
                var source = captureSources[index];
                if (source.Texture is null || source.TextureView is null)
                {
                    error = null;
                    return true;
                }

                if (!MultilayerWindowResolver.TryGetWindowBounds(
                        source.Window,
                        out reusableSourceBounds[index]))
                {
                    error = null;
                    return true;
                }
            }

            var captureSerial = Interlocked.Read(ref latestCaptureSerial);
            var orderSerial = compositionOrderSerial;
            var currentPromotedSourceFrameSerial = pendingOrderSourceFrameSerial + 1;
            if (pendingOrderSourceWindow != nint.Zero)
            {
                for (var index = 0; index < count; index++)
                {
                    if (captureSources[index].Window == pendingOrderSourceWindow)
                    {
                        currentPromotedSourceFrameSerial = captureSources[index].FrameSerial;
                        break;
                    }
                }
            }

            if (ShouldHoldCompositionOrderSwitch(
                    presentedCompositionOrderSerial,
                    orderSerial,
                    captureSerial,
                    pendingOrderCaptureSerial,
                    currentPromotedSourceFrameSerial,
                    pendingOrderSourceFrameSerial,
                    holdDeadlineExpired:
                        pendingOrderDeadlineTimestamp != 0 &&
                        Stopwatch.GetTimestamp() >= pendingOrderDeadlineTimestamp))
            {
                error = null;
                return true;
            }

            if (lastPresentedCenter == screenCenter &&
                presentedCaptureSerial == captureSerial &&
                presentedCompositionOrderSerial == orderSerial &&
                SourceBoundsEqual(count))
            {
                error = null;
                return true;
            }

            var portalFrameLeft = screenCenter.X - (swapChainWidth / 2);
            var portalFrameTop = screenCenter.Y - (swapChainHeight / 2);
            var localFrameLeft = portalFrameLeft - canvasBounds.Left;
            var localFrameTop = portalFrameTop - canvasBounds.Top;

            for (var index = 0; index < MultilayerWindowResolver.MaximumLayerCount; index++)
            {
                if (index < count)
                {
                    var textureDescription = captureSources[index].Texture!.Description;
                    reusableSourceData[index] = new Vector4(
                        portalFrameLeft - reusableSourceBounds[index].Left,
                        portalFrameTop - reusableSourceBounds[index].Top,
                        textureDescription.Width,
                        textureDescription.Height);
                }
                else
                {
                    reusableSourceData[index] = Vector4.Zero;
                }
            }

            var parameters = new PortalShaderParameters(
                reusableSourceData[0],
                new Vector4(
                    swapChainWidth,
                    swapChainHeight,
                    geometry.Shape == PortalShape.Circle ? 0f : 1f,
                    geometry.EffectiveFeatherWidth),
                new Vector4(
                    geometry.EffectiveCornerRadius,
                    geometry.Radius,
                    count,
                    0f),
                new Vector4(
                    swapChainWidth,
                    swapChainHeight,
                    (swapChainWidth - 1) * 0.5f,
                    (swapChainHeight - 1) * 0.5f),
                reusableSourceData[1],
                reusableSourceData[2],
                reusableSourceData[3]);

            resources.Context.UpdateSubresource(
                in parameters,
                parameterBuffer,
                0,
                0,
                0,
                null);
            resources.Context.OMSetRenderTargets(renderTarget, null!);
            resources.Context.ClearRenderTargetView(
                renderTarget,
                new Color4(0f, 0f, 0f, 0f));
            resources.Context.RSSetViewport(
                0,
                0,
                swapChainWidth,
                swapChainHeight,
                0,
                1);
            resources.Context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            resources.Context.VSSetShader(vertexShader);
            resources.Context.PSSetShader(pixelShader);
            for (var index = 0; index < count; index++)
            {
                resources.Context.PSSetShaderResource(
                    checked((uint)index),
                    captureSources[index].TextureView!);
            }

            resources.Context.PSSetSampler(0, sampler);
            resources.Context.PSSetConstantBuffer(0, parameterBuffer);
            resources.Context.Draw(3, 0);
            for (var index = 0; index < count; index++)
            {
                resources.Context.PSUnsetShaderResource(checked((uint)index));
            }

            resources.Context.UnsetRenderTargets();
            compositionVisual.SetOffsetX(localFrameLeft).CheckError();
            compositionVisual.SetOffsetY(localFrameTop).CheckError();
            resources.CompositionDevice.Commit().CheckError();
            swapChain.Present(0, PresentFlags.None).CheckError();
            Interlocked.Increment(ref presentedFrames);

            if (!windowShown &&
                !NativeMethods.SetWindowPos(
                    form.Handle,
                    NativeMethods.HwndTopMost,
                    canvasBounds.Left,
                    canvasBounds.Top,
                    canvasBounds.Width,
                    canvasBounds.Height,
                    NativeMethods.SwpNoActivate |
                    NativeMethods.SwpNoOwnerZOrder |
                    NativeMethods.SwpShowWindow))
            {
                error = "无法移动 GPU 透视窗口。";
                return false;
            }

            if (!windowShown)
            {
                Interlocked.Increment(ref displayPlacementCount);
            }

            windowShown = true;
            EnsureDisplayAboveProtected();
            lastPresentedCenter = screenCenter;
            for (var index = 0; index < count; index++)
            {
                lastPresentedSourceBounds[index] = reusableSourceBounds[index];
            }

            lastPresentedSourceCount = count;
            presentedCaptureSerial = captureSerial;
            presentedCompositionOrderSerial = orderSerial;
            if (pendingOrderSourceWindow != nint.Zero)
            {
                pendingOrderSourceWindow = nint.Zero;
                pendingOrderSourceFrameSerial = 0;
                pendingOrderDeadlineTimestamp = 0;
            }
        }

        error = null;
        return true;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs eventArgs)
    {
        displayBoundsDirty = true;
    }

    private void RefreshCanvasBoundsIfNeeded()
    {
        if (!displayBoundsDirty)
        {
            return;
        }

        displayBoundsDirty = false;
        try
        {
            var updated = CreateVirtualCanvasBounds(SystemInformation.VirtualScreen);
            canvasBounds = updated;
            form.Bounds = new System.Drawing.Rectangle(
                updated.Left,
                updated.Top,
                updated.Width,
                updated.Height);
        }
        catch
        {
            // Keep existing bounds if display metrics are transiently unavailable.
        }
    }

    private void EnsureDisplayAboveProtected()
    {
        if (!active || !windowShown)
        {
            return;
        }

        var host = protectedWindow;
        var display = displayWindow;
        if (!NativeMethods.IsWindow(display) ||
            !NativeMethods.IsWindow(host) ||
            IsWindowAbove(display, host))
        {
            return;
        }

        if (NativeMethods.SetWindowPos(
                display,
                host,
                0,
                0,
                0,
                0,
                NativeMethods.SwpNoMove |
                NativeMethods.SwpNoSize |
                NativeMethods.SwpNoActivate |
                NativeMethods.SwpNoOwnerZOrder))
        {
            Interlocked.Increment(ref displayZOrderRecoveryCount);
        }
    }

    internal static bool IsWindowAbove(nint candidate, nint reference)
    {
        if (candidate == nint.Zero ||
            reference == nint.Zero ||
            candidate == reference ||
            !NativeMethods.IsWindow(candidate) ||
            !NativeMethods.IsWindow(reference))
        {
            return false;
        }

        var inspected = 0;
        for (var window = NativeMethods.GetWindow(
                 reference,
                 NativeMethods.GwHwndPrevious);
             window != nint.Zero && inspected < 16_384;
             window = NativeMethods.GetWindow(
                 window,
                 NativeMethods.GwHwndPrevious), inspected++)
        {
            if (window == candidate)
            {
                return true;
            }
        }

        return false;
    }

    internal void Hide()
    {
        if (disposed)
        {
            return;
        }

        active = false;
        _ = foregroundHeartbeat.Change(Timeout.Infinite, Timeout.Infinite);
        SourceWindow = nint.Zero;
        protectedWindow = nint.Zero;
        if (windowShown && form.IsHandleCreated)
        {
            _ = NativeMethods.SetWindowPos(
                form.Handle,
                nint.Zero,
                0,
                0,
                0,
                0,
                NativeMethods.SwpNoActivate |
                NativeMethods.SwpNoMove |
                NativeMethods.SwpNoSize |
                NativeMethods.SwpNoZOrder |
                NativeMethods.SwpHideWindow);
        }

        windowShown = false;
        foregroundGuard.Restore();
        ownerGuard.Restore();
        CaptureSource[] oldSources;
        lock (gpuLock)
        {
            oldSources = captureSources.ToArray();
            captureSources.Clear();
            captureSourceByPool.Clear();
        }

        foreach (var source in oldSources)
        {
            source.FramePool.FrameArrived -= OnFrameArrived;
            source.Dispose();
        }

        lock (gpuLock)
        {
            lastPresentedCenter = null;
            lastPresentedSourceCount = 0;
            latestCaptureSerial = 0;
            presentedCaptureSerial = 0;
            presentedFrames = 0;
            compositionOrderSerial = 0;
            presentedCompositionOrderSerial = 0;
            pendingOrderCaptureSerial = 0;
            pendingOrderSourceWindow = nint.Zero;
            pendingOrderSourceFrameSerial = 0;
            pendingOrderDeadlineTimestamp = 0;
            displayPlacementCount = 0;
            sourceReconciliationCount = 0;
            sourceReplacementCount = 0;
            recoverableCaptureFailureCount = 0;
            recoverableUpdateFailureCount = 0;
            sourceReconciliationRetryCount = 0;
            nextSourceReconciliationTimestamp = 0;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Hide();
        disposed = true;
        foregroundHeartbeat.Dispose();
        foregroundGuard.Dispose();
        ownerGuard.Dispose();
        parameterBuffer.Dispose();
        sampler.Dispose();
        pixelShader.Dispose();
        vertexShader.Dispose();
        renderTarget.Dispose();
        backBuffer.Dispose();
        compositionVisual.Dispose();
        compositionClip.Dispose();
        compositionTarget.Dispose();
        swapChain.Dispose();
        form.Dispose();
        resources.Dispose();
    }

    private void OnFrameArrived(
        Direct3D11CaptureFramePool sender,
        object arguments)
    {
        try
        {
            _ = arguments;
            CaptureSource? captureSource;
            lock (gpuLock)
            {
                captureSourceByPool.TryGetValue(sender, out captureSource);
            }

            if (captureSource is null)
            {
                return;
            }

            using var frame = sender.TryGetNextFrame();
            if (frame is null || !active)
            {
                return;
            }

            var contentSize = frame.ContentSize;
            if (contentSize.Width > 0 &&
                contentSize.Height > 0 &&
                (contentSize.Width != captureSource.PoolSize.Width ||
                 contentSize.Height != captureSource.PoolSize.Height))
            {
                captureSource.PoolSize = contentSize;
                sender.Recreate(
                    resources.CaptureDevice,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,
                    2,
                    contentSize);
            }

            var surfacePointer =
                WinRT.MarshalInterface<IDirect3DSurface>.FromManaged(frame.Surface);
            nint accessPointer = nint.Zero;
            try
            {
                var accessInterfaceId = Direct3DDxgiInterfaceAccessId;
                var queryResult = Marshal.QueryInterface(
                    surfacePointer,
                    ref accessInterfaceId,
                    out accessPointer);
                Marshal.ThrowExceptionForHR(queryResult);
            }
            finally
            {
                WinRT.MarshalInterface<IDirect3DSurface>.DisposeAbi(surfacePointer);
            }

            using var access = new IDirect3DDxgiInterfaceAccess(accessPointer);
            using var sourceTexture = access.GetInterface<ID3D11Texture2D>();
            lock (gpuLock)
            {
                if (!active ||
                    !captureSourceByPool.TryGetValue(sender, out var currentSource) ||
                    !ReferenceEquals(captureSource, currentSource))
                {
                    return;
                }

                var description = sourceTexture.Description;
                if (captureSource.Texture is null ||
                    captureSource.Texture.Description.Width != description.Width ||
                    captureSource.Texture.Description.Height != description.Height)
                {
                    captureSource.TextureView?.Dispose();
                    captureSource.Texture?.Dispose();
                    var persistentDescription = new Texture2DDescription(
                        Format.B8G8R8A8_UNorm,
                        description.Width,
                        description.Height,
                        1,
                        1,
                        BindFlags.ShaderResource,
                        ResourceUsage.Default,
                        CpuAccessFlags.None,
                        1,
                        0,
                        ResourceOptionFlags.None);
                    captureSource.Texture = resources.Device.CreateTexture2D(
                        persistentDescription);
                    captureSource.TextureView = resources.Device.CreateShaderResourceView(
                        captureSource.Texture,
                        null);
                }

                resources.Context.CopyResource(captureSource.Texture, sourceTexture);
                captureSource.FrameSerial++;
                Interlocked.Increment(ref latestCaptureSerial);
            }
        }
        catch (Exception exception)
        {
            if (IsDeviceLostException(exception))
            {
                deviceLost = true;
            }

            lock (gpuLock)
            {
                if (active && captureSourceByPool.ContainsKey(sender))
                {
                    Interlocked.Increment(ref recoverableCaptureFailureCount);
                }
            }
        }
    }

    private bool SourceBoundsEqual(int count)
    {
        if (lastPresentedSourceCount != count)
        {
            return false;
        }

        for (var index = 0; index < count; index++)
        {
            if (lastPresentedSourceBounds[index] != reusableSourceBounds[index])
            {
                return false;
            }
        }

        return true;
    }

    internal static NativeMethods.Rect CreateVirtualCanvasBounds(
        System.Drawing.Rectangle virtualScreen)
    {
        if (virtualScreen.Width <= 0 || virtualScreen.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(virtualScreen),
                "Windows 虚拟屏幕尺寸必须为正数。");
        }

        return new NativeMethods.Rect(
            virtualScreen.Left,
            virtualScreen.Top,
            checked(virtualScreen.Left + virtualScreen.Width),
            checked(virtualScreen.Top + virtualScreen.Height));
    }

    internal static NativeMethods.Point ToCanvasCoordinates(
        NativeMethods.Rect virtualBounds,
        NativeMethods.Point screenPoint) =>
        new(
            checked(screenPoint.X - virtualBounds.Left),
            checked(screenPoint.Y - virtualBounds.Top));

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct PortalShaderParameters(
        Vector4 SourceData,
        Vector4 OutputData,
        Vector4 ShapeData,
        Vector4 PortalData,
        Vector4 SourceData1,
        Vector4 SourceData2,
        Vector4 SourceData3);

    private sealed class CaptureSource : IDisposable
    {
        private CaptureSource(
            nint window,
            GraphicsCaptureItem captureItem,
            Direct3D11CaptureFramePool framePool,
            GraphicsCaptureSession session,
            SizeInt32 poolSize)
        {
            Window = window;
            CaptureItem = captureItem;
            FramePool = framePool;
            Session = session;
            PoolSize = poolSize;
        }

        internal nint Window { get; }

        internal GraphicsCaptureItem CaptureItem { get; }

        internal Direct3D11CaptureFramePool FramePool { get; }

        internal GraphicsCaptureSession Session { get; }

        internal SizeInt32 PoolSize { get; set; }

        internal ID3D11Texture2D? Texture { get; set; }

        internal ID3D11ShaderResourceView? TextureView { get; set; }

        internal long FrameSerial { get; set; }

        internal int ConsecutiveInvalidProbeCount { get; set; }

        internal static CaptureSource Create(
            nint window,
            IDirect3DDevice captureDevice)
        {
            var captureItem = GraphicsCaptureInterop.CreateForWindow(window);
            Direct3D11CaptureFramePool? framePool = null;
            GraphicsCaptureSession? session = null;
            try
            {
                var initialSize = captureItem.Size;
                framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(
                    captureDevice,
                    DirectXPixelFormat.B8G8R8A8UIntNormalized,
                    2,
                    initialSize);
                session = framePool.CreateCaptureSession(captureItem);
                session.IsCursorCaptureEnabled = false;
                if (SupportsBorderRequiredControl)
                {
                    GraphicsCaptureInterop.TryDisableCaptureBorder(session);
                }

                return new CaptureSource(
                    window,
                    captureItem,
                    framePool,
                    session,
                    initialSize);
            }
            catch
            {
                session?.Dispose();
                framePool?.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            TextureView?.Dispose();
            TextureView = null;
            Texture?.Dispose();
            Texture = null;
            Session.Dispose();
            FramePool.Dispose();
        }
    }

    private bool TryReconcileSources(
        NativeMethods.Point screenCenter,
        out string? error)
    {
        var now = Stopwatch.GetTimestamp();
        if (now < Volatile.Read(ref nextSourceReconciliationTimestamp))
        {
            error = null;
            return true;
        }

        Volatile.Write(
            ref nextSourceReconciliationTimestamp,
            now + (long)(Stopwatch.Frequency *
                         (SourceReconciliationMilliseconds / 1000d)));
        var sessionProtectedWindow = protectedWindow;
        if (sessionProtectedWindow == nint.Zero ||
            !NativeMethods.IsWindow(sessionProtectedWindow))
        {
            error = "透视会话的宿主窗口已经不可用。";
            return false;
        }

        CaptureSource[] currentSources;
        lock (gpuLock)
        {
            if (!active)
            {
                error = "GPU 透视视觉源尚未启动。";
                return false;
            }

            currentSources = captureSources.ToArray();
        }

        var invalidCurrentSources = new HashSet<nint>();
        foreach (var source in currentSources)
        {
            if (MultilayerWindowResolver.IsEligibleSessionSource(source.Window))
            {
                source.ConsecutiveInvalidProbeCount = 0;
                continue;
            }

            source.ConsecutiveInvalidProbeCount++;
            if (ShouldReconcileInvalidSource(
                    NativeMethods.IsWindow(source.Window),
                    NativeMethods.IsIconic(source.Window),
                    source.ConsecutiveInvalidProbeCount))
            {
                invalidCurrentSources.Add(source.Window);
            }
        }

        if (invalidCurrentSources.Count == 0)
        {
            error = null;
            return true;
        }

        var validCurrentHandles = currentSources
            .Select(source => source.Window)
            .Where(window => !invalidCurrentSources.Contains(window))
            .ToHashSet();
        var deepestValidWindow = currentSources
            .Select(source => source.Window)
            .LastOrDefault(validCurrentHandles.Contains);
        var resolvedSources = deepestValidWindow == nint.Zero
            ? MultilayerWindowResolver.Resolve(
                sessionProtectedWindow,
                geometry.CreateFrameBounds(screenCenter),
                validCurrentHandles)
            : MultilayerWindowResolver.ResolveAfterWindow(
                deepestValidWindow,
                geometry.CreateFrameBounds(screenCenter),
                validCurrentHandles);
        if (resolvedSources.Count <
            MultilayerWindowResolver.MaximumLayerCount -
            validCurrentHandles.Count)
        {
            var excludedWithDeeperCandidates = validCurrentHandles
                .Concat(resolvedSources.Select(source => source.Handle))
                .ToHashSet();
            resolvedSources = resolvedSources
                .Concat(MultilayerWindowResolver.Resolve(
                    sessionProtectedWindow,
                    geometry.CreateFrameBounds(screenCenter),
                    excludedWithDeeperCandidates))
                .Take(MultilayerWindowResolver.MaximumLayerCount)
                .ToArray();
        }

        var currentHandles = currentSources
            .Select(source => source.Window)
            .ToArray();
        var resolvedHandles = MultilayerWindowResolver.ReconcileInvalidSources(
                currentHandles,
                invalidCurrentSources,
                resolvedSources.Select(source => source.Handle))
            .ToArray();
        if (resolvedHandles.Length == 0)
        {
            error = null;
            return true;
        }

        if (currentSources.Select(source => source.Window)
            .SequenceEqual(resolvedHandles))
        {
            error = null;
            return true;
        }

        var existingByWindow = currentSources.ToDictionary(
            source => source.Window);
        var addedSources = new List<CaptureSource>();
        var sourcesCommitted = false;
        var guardUpdated = false;
        try
        {
            foreach (var resolvedHandle in resolvedHandles)
            {
                if (existingByWindow.ContainsKey(resolvedHandle))
                {
                    continue;
                }

                var captureSource = CaptureSource.Create(
                    resolvedHandle,
                    resources.CaptureDevice);
                captureSource.FramePool.FrameArrived += OnFrameArrived;
                addedSources.Add(captureSource);
            }

            lock (gpuLock)
            {
                foreach (var addedSource in addedSources)
                {
                    captureSourceByPool.Add(
                        addedSource.FramePool,
                        addedSource);
                }
            }

            foreach (var addedSource in addedSources)
            {
                addedSource.Session.StartCapture();
            }

            if (!foregroundGuard.TryUpdateSources(resolvedHandles, out error))
            {
                RemovePendingSourcesNoThrow(addedSources);
                Interlocked.Increment(ref sourceReconciliationRetryCount);
                error = null;
                return true;
            }

            guardUpdated = true;

            CaptureSource[] removedSources;
            lock (gpuLock)
            {
                if (!active)
                {
                    RemovePendingSourcesLocked(addedSources);
                    error = "GPU 透视会话在更新来源时已经结束。";
                    return false;
                }

                var addedByWindow = addedSources.ToDictionary(
                    source => source.Window);
                var nextSources = resolvedHandles
                    .Select(window => existingByWindow.TryGetValue(
                            window,
                            out var existingSource)
                        ? existingSource
                        : addedByWindow[window])
                    .ToArray();
                removedSources = currentSources
                    .Where(source => !resolvedHandles.Contains(source.Window))
                    .ToArray();
                foreach (var removedSource in removedSources)
                {
                    captureSourceByPool.Remove(removedSource.FramePool);
                }

                captureSources.Clear();
                captureSources.AddRange(nextSources);
                sourcesCommitted = true;
                SourceWindow = resolvedHandles[0];
                compositionOrderSerial++;
                pendingOrderCaptureSerial = 0;
                pendingOrderSourceWindow = nint.Zero;
                pendingOrderSourceFrameSerial = 0;
                pendingOrderDeadlineTimestamp = 0;
                Interlocked.Increment(ref sourceReconciliationCount);
                Interlocked.Add(
                    ref sourceReplacementCount,
                    addedSources.Count);
            }

            foreach (var removedSource in removedSources)
            {
                removedSource.FramePool.FrameArrived -= OnFrameArrived;
                try
                {
                    removedSource.Dispose();
                }
                catch
                {
                    // Already detached from active frame-pool map.
                }
            }

            if (removedSources.Length > 0)
            {
                foregroundGuard.RestoreProtectedForegroundAfterSourceRemoval();
            }
            else
            {
                foregroundGuard.EnsurePreserved();
            }

            error = null;
            return true;
        }
        catch (Exception)
        {
            if (!sourcesCommitted)
            {
                RemovePendingSourcesNoThrow(addedSources);
                if (guardUpdated)
                {
                    _ = foregroundGuard.TryUpdateSources(
                        currentHandles,
                        out _);
                }
            }

            Interlocked.Increment(ref sourceReconciliationRetryCount);
            error = null;
            return true;
        }
    }

    private void RemovePendingSourcesNoThrow(
        IReadOnlyList<CaptureSource> sources)
    {
        lock (gpuLock)
        {
            RemovePendingSourcesLocked(sources);
        }

        foreach (var source in sources)
        {
            try
            {
                source.FramePool.FrameArrived -= OnFrameArrived;
                source.Dispose();
            }
            catch
            {
                // Best-effort cleanup.
            }
        }
    }

    private void RemovePendingSourcesLocked(
        IReadOnlyList<CaptureSource> sources)
    {
        foreach (var source in sources)
        {
            captureSourceByPool.Remove(source.FramePool);
        }
    }

    internal bool TryPromoteSource(nint sourceWindow, out string? error)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        lock (gpuLock)
        {
            if (!active || captureSources.All(source => source.Window != sourceWindow))
            {
                error = "鼠标命中的窗口不属于当前多层 GPU 会话。";
                return false;
            }
        }

        if (!foregroundGuard.TryPromoteSource(sourceWindow, out error))
        {
            return false;
        }

        lock (gpuLock)
        {
            var sourceIndex = captureSources.FindIndex(
                source => source.Window == sourceWindow);
            if (sourceIndex > 0)
            {
                pendingOrderCaptureSerial = Interlocked.Read(
                    ref latestCaptureSerial);
                var promotedSource = captureSources[sourceIndex];
                pendingOrderSourceWindow = promotedSource.Window;
                pendingOrderSourceFrameSerial = promotedSource.FrameSerial;
                pendingOrderDeadlineTimestamp = Stopwatch.GetTimestamp() +
                    (long)(Stopwatch.Frequency *
                           (OrderSwitchMaximumHoldMilliseconds / 1000d));
                var reordered = MultilayerWindowResolver.PromoteToFront(
                    captureSources,
                    promotedSource);
                captureSources.Clear();
                captureSources.AddRange(reordered);
                SourceWindow = sourceWindow;
                compositionOrderSerial++;
            }
        }

        error = null;
        return true;
    }

    internal bool ContainsSourceWindow(nint sourceWindow)
    {
        lock (gpuLock)
        {
            return active && captureSources.Any(
                source => source.Window == sourceWindow);
        }
    }

    private sealed class PortalGpuForm : Form
    {
        private const int WmNcHitTest = 0x0084;
        private const int WmMouseActivate = 0x0021;
        private const int HtTransparent = -1;
        private const int MaNoActivate = 3;
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExNoRedirectionBitmap = 0x00200000;

        internal PortalGpuForm(int width, int height)
        {
            AutoScaleMode = AutoScaleMode.None;
            BackColor = System.Drawing.Color.Black;
            ClientSize = new System.Drawing.Size(width, height);
            FormBorderStyle = FormBorderStyle.None;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
        }

        protected override bool ShowWithoutActivation => true;

        internal bool HasInputPassThrough
        {
            get
            {
                var extendedStyle = NativeMethods.GetWindowLongPtr(
                    Handle,
                    NativeMethods.GwlExStyle).ToInt64();
                var requiredStyles = WsExLayered | WsExTransparent;
                return (extendedStyle & requiredStyles) == requiredStyles &&
                    NativeMethods.SendMessage(
                        Handle,
                        WmNcHitTest,
                        nint.Zero,
                        nint.Zero) == new nint(HtTransparent) &&
                    NativeMethods.SendMessage(
                        Handle,
                        WmMouseActivate,
                        nint.Zero,
                        nint.Zero) == new nint(MaNoActivate);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |=
                    WsExTransparent |
                    WsExToolWindow |
                    WsExLayered |
                    WsExNoActivate |
                    WsExNoRedirectionBitmap;
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WmNcHitTest)
            {
                message.Result = new nint(HtTransparent);
                return;
            }

            if (message.Msg == WmMouseActivate)
            {
                message.Result = new nint(MaNoActivate);
                return;
            }

            base.WndProc(ref message);
        }
    }
}
