using System;
using System.Runtime.InteropServices;
using System.Text;

namespace WindowPortal;

internal static class NativeMethods
{
	internal delegate bool EnumWindowsCallback(nint window, nint parameter);

	internal delegate void WinEventCallback(nint hook, uint eventType, nint window, int objectId, int childId, uint eventThread, uint eventTime);

	internal readonly record struct Point(int X, int Y);

	internal readonly record struct Rect(int Left, int Top, int Right, int Bottom)
	{
		internal int Width => Right - Left;

		internal int Height => Bottom - Top;

		internal bool Contains(Point point)
		{
			if (point.X >= Left && point.X < Right && point.Y >= Top)
			{
				return point.Y < Bottom;
			}
			return false;
		}
	}

	internal struct DwmThumbnailProperties
	{
		internal uint Flags;

		internal Rect Destination;

		internal Rect Source;

		internal byte Opacity;

		[MarshalAs(UnmanagedType.Bool)]
		internal bool Visible;

		[MarshalAs(UnmanagedType.Bool)]
		internal bool SourceClientAreaOnly;
	}

	internal const int ErrorRegion = 0;

	internal const int NullRegion = 1;

	internal const int SimpleRegion = 2;

	internal const int ComplexRegion = 3;

	internal const int RgnDiff = 4;

	internal const uint GaRoot = 2u;

	internal const uint GaRootOwner = 3u;

	internal const uint GwOwner = 4u;

	internal const uint GwHwndNext = 2u;

	internal const uint GwHwndPrevious = 3u;

	internal const int GwlStyle = -16;

	internal const int GwlExStyle = -20;
	internal const int GwlHwndParent = -8;
	internal const long WsChild = 0x40000000L;
	internal const long WsExToolWindow = 0x00000080L;
	internal const long WsExTopmost = 0x00000008L;
	internal const long WsExNoActivate = 0x08000000L;

	internal const uint DwmwaCloaked = 14u;

	internal const uint DwmwaExtendedFrameBounds = 9u;

	internal const uint DwmTnpRectDestination = 1u;

	internal const uint DwmTnpRectSource = 2u;

	internal const uint DwmTnpOpacity = 4u;

	internal const uint DwmTnpVisible = 8u;

	internal const uint DwmTnpSourceClientAreaOnly = 16u;

	internal const uint SwpNoSize = 1u;

	internal const uint SwpNoMove = 2u;

	internal const uint SwpNoZOrder = 4u;

	internal const uint SwpNoActivate = 16u;

	internal const uint SwpFrameChanged = 32u;

	internal const uint SwpShowWindow = 64u;

	internal const uint SwpHideWindow = 128u;

	internal const uint SwpNoOwnerZOrder = 512u;

	internal const uint UlwAlpha = 2u;

	internal const byte AcSrcOver = 0;

	internal const byte AcSrcAlpha = 1;

	internal const uint PwRenderFullContent = 2u;

	internal const uint SrcCopy = 0x00CC0020;

	internal static readonly nint HwndTopMost = new IntPtr(-1);

	internal static readonly nint HwndNoTopMost = new IntPtr(-2);

	internal static readonly nint HwndTop = nint.Zero;

	[StructLayout(LayoutKind.Sequential)]
	internal struct BlendFunction
	{
		internal byte BlendOp;

		internal byte BlendFlags;

		internal byte SourceConstantAlpha;

		internal byte AlphaFormat;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct Size
	{
		internal int Cx;

		internal int Cy;

		internal Size(int cx, int cy)
		{
			Cx = cx;
			Cy = cy;
		}
	}

	internal const int VkLButton = 1;
	internal const int VkRButton = 2;
	internal const int VkXButton1 = 5;
	internal const int VkXButton2 = 6;
	internal const int VkControl = 0x11;
	internal const int VkCapsLock = 0x14;
	internal const int VkPause = 0x13;
	internal const int VkInsert = 0x2D;
	internal const int VkF6 = 117;
	internal const int VkF7 = 118;
	internal const int VkF8 = 119;
	internal const int VkF9 = 120;
	internal const int VkF10 = 121;
	internal const int VkScroll = 0x91;
	internal const int VkAdd = 0x6B;
	internal const int VkSubtract = 0x6D;
	internal const int VkOemPlus = 0xBB;
	internal const int VkOemMinus = 0xBD;
	internal const int SmSwapButton = 23;
	internal const uint DwmwaUseImmersiveDarkMode = 20u;
	internal const uint DwmwaWindowCornerPreference = 33u;
	internal const uint DwmwaBorderColor = 34u;
	internal const int DwmwcpRound = 2;
	internal const int WmNcLButtonDown = 0x00A1;
	internal const int HtCaption = 2;
	internal const uint SwpAsyncWindowPos = 0x4000u;

	[StructLayout(LayoutKind.Sequential)]
	internal struct LastInputInfo
	{
		internal uint Size;
		internal uint Time;
	}

	[StructLayout(LayoutKind.Sequential)]
	internal struct UpdateLayeredWindowInfo
	{
		internal uint Size;
		internal nint HdcDst;
		internal nint PptDst;
		internal nint Psize;
		internal nint HdcSrc;
		internal nint PptSrc;
		internal int CrKey;
		internal nint Pblend;
		internal uint Flags;
		internal nint PrcDirty;
	}

	private static readonly nint DpiAwarenessContextPerMonitorAwareV2 = new IntPtr(-4);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetProcessDpiAwarenessContext(nint dpiContext);

	[DllImport("user32.dll")]
	internal static extern short GetAsyncKeyState(int virtualKey);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool GetCursorPos(out Point point);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool SetCursorPos(int x, int y);

	[DllImport("user32.dll")]
	internal static extern nint WindowFromPoint(Point point);

	[DllImport("user32.dll")]
	internal static extern nint GetAncestor(nint window, uint flags);

	[DllImport("user32.dll")]
	internal static extern nint GetParent(nint window);

	[DllImport("user32.dll")]
	internal static extern nint GetWindow(nint window, uint command);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool EnumChildWindows(nint parent, EnumWindowsCallback callback, nint parameter);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool IsWindowEnabled(nint window);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
	internal static extern nint GetWindowLongPtr(nint window, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
	internal static extern nint SetWindowLongPtr(nint window, int index, nint newValue);

	[DllImport("user32.dll")]
	internal static extern nint GetDesktopWindow();

	[DllImport("user32.dll")]
	internal static extern nint GetShellWindow();

	[DllImport("user32.dll")]
	internal static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool SetForegroundWindow(nint window);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool BringWindowToTop(nint window);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool AttachThreadInput(uint firstThread, uint secondThread, [MarshalAs(UnmanagedType.Bool)] bool attach);

	[DllImport("kernel32.dll")]
	internal static extern uint GetCurrentThreadId();

	[DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
	internal static extern void CopyMemory(nint destination, nint source, nuint length);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern nint SetWinEventHook(uint eventMinimum, uint eventMaximum, nint eventHookModule, WinEventCallback callback, uint processId, uint threadId, uint flags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool UnhookWinEvent(nint hook);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool GetWindowRect(nint window, out Rect rect);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	internal static extern nint SendMessage(
		nint window,
		int message,
		nint wParam,
		nint lParam);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern nint BeginDeferWindowPos(int windowCount);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern nint DeferWindowPos(nint deferredWindowPosition, nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool EndDeferWindowPos(nint deferredWindowPosition);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern int SetWindowRgn(nint window, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern int GetWindowRgn(nint window, nint region);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool IsWindow(nint window);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool IsIconic(nint window);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern uint GetWindowThreadProcessId(nint window, out uint processId);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	internal static extern int GetWindowText(nint window, StringBuilder text, int maximumCount);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern int GetWindowTextLength(nint window);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	internal static extern int GetClassName(nint window, StringBuilder className, int maximumCount);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint CreateRectRgn(int left, int top, int right, int bottom);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint CreateRoundRectRgn(
		int left,
		int top,
		int right,
		int bottom,
		int ellipseWidth,
		int ellipseHeight);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint CreateEllipticRgn(int left, int top, int right, int bottom);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern int CombineRgn(nint destination, nint source1, nint source2, int mode);

	[DllImport("gdi32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool DeleteObject(nint value);

	[DllImport("gdi32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool PtInRegion(nint region, int x, int y);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int valueSize);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int valueSize);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmUnregisterThumbnail(nint thumbnail);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmFlush();

	[DllImport("dwmapi.dll")]
	internal static extern int DwmUpdateThumbnailProperties(nint thumbnail, ref DwmThumbnailProperties properties);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool UpdateLayeredWindow(
		nint window,
		nint hdcDst,
		ref Point pptDst,
		ref Size psize,
		nint hdcSrc,
		ref Point pptSrc,
		int crKey,
		ref BlendFunction pblend,
		uint dwFlags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool PrintWindow(nint window, nint hdcBlt, uint flags);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern nint GetDC(nint window);

	[DllImport("user32.dll", SetLastError = true)]
	internal static extern int ReleaseDC(nint window, nint hdc);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint CreateCompatibleDC(nint hdc);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool DeleteDC(nint hdc);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint SelectObject(nint hdc, nint obj);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool BitBlt(
		nint hdcDest,
		int xDest,
		int yDest,
		int width,
		int height,
		nint hdcSrc,
		int xSrc,
		int ySrc,
		uint rop);

	[DllImport("gdi32.dll", SetLastError = true)]
	internal static extern nint CreateDIBSection(
		nint hdc,
		ref BitmapInfoHeader bmi,
		uint usage,
		out nint bits,
		nint section,
		uint offset);

	[StructLayout(LayoutKind.Sequential)]
	internal struct BitmapInfoHeader
	{
		internal uint BiSize;

		internal int BiWidth;

		internal int BiHeight;

		internal ushort BiPlanes;

		internal ushort BiBitCount;

		internal uint BiCompression;

		internal uint BiSizeImage;

		internal int BiXPelsPerMeter;

		internal int BiYPelsPerMeter;

		internal uint BiClrUsed;

		internal uint BiClrImportant;
	}

	internal const int QunsRunningD3DFullScreen = 3;

	[DllImport("shell32.dll")]
	internal static extern int SHQueryUserNotificationState(out int state);

	internal static bool IsRunningD3DFullScreen()
	{
		try
		{
			return SHQueryUserNotificationState(out var state) == 0 &&
			       state == QunsRunningD3DFullScreen;
		}
		catch
		{
			return false;
		}
	}

	[DllImport("user32.dll")]
	internal static extern int GetSystemMetrics(int index);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool GetLastInputInfo(ref LastInputInfo info);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool IsHungAppWindow(nint window);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool UpdateLayeredWindowIndirect(
		nint window,
		ref UpdateLayeredWindowInfo info);

	[DllImport("dwmapi.dll")]
	internal static extern int DwmSetWindowAttribute(
		nint window,
		uint attribute,
		ref int value,
		int valueSize);

	[DllImport("uxtheme.dll", EntryPoint = "#132")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool ShouldAppsUseDarkModeNative();

	internal static int GetPrimaryMouseButtonVirtualKey() =>
		GetSystemMetrics(SmSwapButton) != 0 ? VkRButton : VkLButton;

	internal static uint GetIdleMilliseconds()
	{
		var info = new LastInputInfo
		{
			Size = (uint)Marshal.SizeOf<LastInputInfo>()
		};
		if (!GetLastInputInfo(ref info))
		{
			return 0;
		}

		return unchecked((uint)Environment.TickCount - info.Time);
	}

	internal static bool ShouldUseDarkMode()
	{
		try
		{
			return ShouldAppsUseDarkModeNative();
		}
		catch
		{
			return false;
		}
	}

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	internal static extern bool ReleaseCapture();

	internal static void BeginWindowDrag(nint window)
	{
		_ = ReleaseCapture();
		_ = SendMessage(window, WmNcLButtonDown, new nint(HtCaption), nint.Zero);
	}

	internal static void TryApplyModernWindowChrome(nint window, bool dark, Color borderColor)
	{
		TryApplyImmersiveDarkTitleBar(window, dark);
		try
		{
			var corner = DwmwcpRound;
			_ = DwmSetWindowAttribute(
				window,
				DwmwaWindowCornerPreference,
				ref corner,
				Marshal.SizeOf<int>());

			var colorRef = borderColor.R | (borderColor.G << 8) | (borderColor.B << 16);
			_ = DwmSetWindowAttribute(
				window,
				DwmwaBorderColor,
				ref colorRef,
				Marshal.SizeOf<int>());
		}
		catch
		{
			// Gracefully ignored on Windows 10.
		}
	}

	internal static void TryApplyImmersiveDarkTitleBar(nint window, bool enabled)
	{
		try
		{
			var value = enabled ? 1 : 0;
			_ = DwmSetWindowAttribute(
				window,
				DwmwaUseImmersiveDarkMode,
				ref value,
				Marshal.SizeOf<int>());
		}
		catch
		{
			// Unsupported on older Windows 10 builds.
		}
	}

	internal static void TryEnablePerMonitorDpiAwareness()
	{
		SetProcessDpiAwarenessContext(DpiAwarenessContextPerMonitorAwareV2);
	}

	internal static bool IsKeyDown(int virtualKey)
	{
		return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
	}

	internal static string GetWindowTitle(nint window)
	{
		StringBuilder stringBuilder = new StringBuilder(Math.Max(GetWindowTextLength(window) + 1, 2));
		GetWindowText(window, stringBuilder, stringBuilder.Capacity);
		if (!string.IsNullOrWhiteSpace(stringBuilder.ToString()))
		{
			return stringBuilder.ToString();
		}
		return "（无标题）";
	}

	internal static string GetWindowClassName(nint window)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		GetClassName(window, stringBuilder, stringBuilder.Capacity);
		if (!string.IsNullOrWhiteSpace(stringBuilder.ToString()))
		{
			return stringBuilder.ToString();
		}
		return "（未知类名）";
	}
}
