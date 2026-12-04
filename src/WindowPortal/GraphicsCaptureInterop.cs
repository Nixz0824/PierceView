using System.Runtime.InteropServices;
using Windows.Graphics.Capture;

namespace WindowPortal;

internal static class GraphicsCaptureInterop
{
    private static readonly Guid GraphicsCaptureItemInterfaceId =
        new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    private static readonly Guid GraphicsCaptureItemInteropId =
        new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid GraphicsCaptureSession3Id =
        new("F2CDD966-22AE-5EA1-9596-3A289344C3BE");
    private const string GraphicsCaptureItemRuntimeClass =
        "Windows.Graphics.Capture.GraphicsCaptureItem";

    internal static void TryDisableCaptureBorder(GraphicsCaptureSession session)
    {
        nint abiPointer = nint.Zero;
        nint session3Pointer = nint.Zero;
        try
        {
            abiPointer = WinRT.MarshalInterface<GraphicsCaptureSession>.FromManaged(session);
            if (abiPointer == nint.Zero)
            {
                return;
            }

            var iid = GraphicsCaptureSession3Id;
            var hr = Marshal.QueryInterface(abiPointer, ref iid, out session3Pointer);
            if (hr < 0 || session3Pointer == nint.Zero)
            {
                return;
            }

            // IInspectable has 6 slots (IUnknown:3 + IInspectable:3);
            // IGraphicsCaptureSession3 slots: [6] get_IsBorderRequired, [7] put_IsBorderRequired.
            var vtable = Marshal.ReadIntPtr(session3Pointer);
            var putIsBorderRequiredPtr = Marshal.ReadIntPtr(vtable, 7 * nint.Size);
            var putIsBorderRequired = Marshal.GetDelegateForFunctionPointer<PutBorderRequiredDelegate>(
                putIsBorderRequiredPtr);
            _ = putIsBorderRequired(session3Pointer, 0);
        }
        catch
        {
            // Older Windows 10 builds or restricted environments simply keep the default border.
        }
        finally
        {
            if (session3Pointer != nint.Zero)
            {
                _ = Marshal.Release(session3Pointer);
            }

            if (abiPointer != nint.Zero)
            {
                WinRT.MarshalInterface<GraphicsCaptureSession>.DisposeAbi(abiPointer);
            }
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int PutBorderRequiredDelegate(nint thisPtr, byte value);

    internal static GraphicsCaptureItem CreateForWindow(nint window)
    {
        if (window == nint.Zero || !NativeMethods.IsWindow(window))
        {
            throw new ArgumentException("指定的 HWND 不是有效窗口。", nameof(window));
        }

        var createStringResult = WindowsCreateString(
            GraphicsCaptureItemRuntimeClass,
            GraphicsCaptureItemRuntimeClass.Length,
            out var runtimeClassName);
        Marshal.ThrowExceptionForHR(createStringResult);
        try
        {
            var factoryInterfaceId = GraphicsCaptureItemInteropId;
            var factoryResult = RoGetActivationFactory(
                runtimeClassName,
                ref factoryInterfaceId,
                out var factoryPointer);
            Marshal.ThrowExceptionForHR(factoryResult);
            object? activationFactory = null;
            try
            {
                activationFactory = Marshal.GetObjectForIUnknown(factoryPointer);
                var interop = (IGraphicsCaptureItemInterop)activationFactory;
                var itemInterfaceId = GraphicsCaptureItemInterfaceId;
                var result = interop.CreateForWindow(
                    window,
                    ref itemInterfaceId,
                    out var itemPointer);
                Marshal.ThrowExceptionForHR(result);
                if (itemPointer == nint.Zero)
                {
                    throw new InvalidOperationException(
                        "WGC 未返回 GraphicsCaptureItem。");
                }

                try
                {
                    return WinRT.MarshalInterface<GraphicsCaptureItem>.FromAbi(
                        itemPointer);
                }
                finally
                {
                    _ = Marshal.Release(itemPointer);
                }
            }
            finally
            {
                if (activationFactory is not null &&
                    Marshal.IsComObject(activationFactory))
                {
                    _ = Marshal.FinalReleaseComObject(activationFactory);
                }

                _ = Marshal.Release(factoryPointer);
            }
        }
        finally
        {
            _ = WindowsDeleteString(runtimeClassName);
        }
    }

    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(
        string sourceString,
        int length,
        out nint hstring);

    [DllImport("combase.dll")]
    private static extern int WindowsDeleteString(nint hstring);

    [DllImport("combase.dll")]
    private static extern int RoGetActivationFactory(
        nint activatableClassId,
        ref Guid interfaceId,
        out nint factory);

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        [PreserveSig]
        int CreateForWindow(
            nint window,
            ref Guid interfaceId,
            out nint result);

        [PreserveSig]
        int CreateForMonitor(
            nint monitor,
            ref Guid interfaceId,
            out nint result);
    }
}
