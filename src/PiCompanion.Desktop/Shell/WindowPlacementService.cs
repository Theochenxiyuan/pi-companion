using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using PiCompanion.Application.Settings;
using PiCompanion.Core.Activation;

namespace PiCompanion.Desktop.Shell;

internal static partial class WindowPlacementService
{
    private const uint MonitorDefaultToNearest = 0x00000002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const int EffectiveDpi = 0;

    public static void PlaceNearCursor(Window window)
    {
        _ = GetCursorPos(out var cursor);
        Place(window, cursor, nearCursor: true);
    }

    public static void PlaceNearActivation(
        Window window,
        ScreenPoint? cursorPosition,
        long explorerWindowHandle)
    {
        NativePoint anchor;
        if (cursorPosition is not null)
        {
            anchor = new NativePoint { X = cursorPosition.X, Y = cursorPosition.Y };
        }
        else if (TryGetWindowCenter(explorerWindowHandle, out var windowCenter))
        {
            anchor = windowCenter;
        }
        else if (!GetCursorPos(out anchor))
        {
            anchor = new NativePoint();
        }

        Place(window, anchor, nearCursor: true);
    }

    public static void PlaceTopRight(Window window)
    {
        _ = GetCursorPos(out var cursor);
        Place(window, cursor, nearCursor: false);
    }

    public static void PlaceAtCorner(Window window, string corner)
    {
        _ = GetCursorPos(out var cursor);
        Place(window, cursor, nearCursor: false, corner);
    }

    public static void ConstrainToCursorWorkArea(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero ||
            !GetWindowRect(handle, out var windowRect) ||
            !GetCursorPos(out var cursor))
        {
            return;
        }

        var monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var constrained = WindowPlacementCalculator.ClampToWorkArea(
            new PixelRect(windowRect.Left, windowRect.Top, windowRect.Right, windowRect.Bottom),
            new PixelRect(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom));
        if (constrained.Left == windowRect.Left && constrained.Top == windowRect.Top)
        {
            return;
        }

        _ = SetWindowPos(
            handle,
            IntPtr.Zero,
            constrained.Left,
            constrained.Top,
            constrained.Width,
            constrained.Height,
            SwpNoActivate | SwpNoZOrder);
    }

    public static void NormalizeFixedBounds(
        Window window,
        double logicalWidth,
        double? logicalHeight = null)
    {
        if (!double.IsFinite(logicalWidth) || logicalWidth <= 0 ||
            (logicalHeight is not null &&
             (!double.IsFinite(logicalHeight.Value) || logicalHeight.Value <= 0)))
        {
            var parameterName = !double.IsFinite(logicalWidth) || logicalWidth <= 0
                ? nameof(logicalWidth)
                : nameof(logicalHeight);
            throw new ArgumentOutOfRangeException(parameterName);
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !GetWindowRect(handle, out var windowRect))
        {
            return;
        }

        var dpi = GetDpiForWindow(handle);
        var scale = (dpi == 0 ? 96u : dpi) / 96d;
        var width = Math.Max(1, (int)Math.Round(logicalWidth * scale));
        var height = logicalHeight is null
            ? Math.Max(1, windowRect.Bottom - windowRect.Top)
            : Math.Max(1, (int)Math.Round(logicalHeight.Value * scale));
        var center = new NativePoint
        {
            X = windowRect.Left + (width / 2),
            Y = windowRect.Top + (height / 2),
        };
        var monitor = MonitorFromPoint(center, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var constrained = WindowPlacementCalculator.ClampToWorkArea(
            new PixelRect(
                windowRect.Left,
                windowRect.Top,
                windowRect.Left + width,
                windowRect.Top + height),
            new PixelRect(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom));
        _ = SetWindowPos(
            handle,
            IntPtr.Zero,
            constrained.Left,
            constrained.Top,
            constrained.Width,
            constrained.Height,
            SwpNoActivate | SwpNoZOrder);
    }

    public static WindowPlacementState Capture(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero)
        {
            if (window.WindowState == WindowState.Normal &&
                GetWindowRect(handle, out var windowRect) &&
                windowRect.Right > windowRect.Left &&
                windowRect.Bottom > windowRect.Top)
            {
                return new WindowPlacementState(
                    windowRect.Left,
                    windowRect.Top,
                    windowRect.Right - windowRect.Left,
                    windowRect.Bottom - windowRect.Top,
                    IsMaximized: false,
                    IsPhysicalPixels: true);
            }

            var placement = new WindowPlacement { Length = Marshal.SizeOf<WindowPlacement>() };
            if (GetWindowPlacement(handle, ref placement))
            {
                var normalRect = WorkspaceRectToScreenRect(placement.NormalPosition);
                if (normalRect.Width > 0 && normalRect.Height > 0)
                {
                    return new WindowPlacementState(
                        normalRect.Left,
                        normalRect.Top,
                        normalRect.Width,
                        normalRect.Height,
                        IsMaximized: window.WindowState == WindowState.Maximized,
                        IsPhysicalPixels: true);
                }
            }
        }

        var bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight)
            : window.RestoreBounds;
        return new WindowPlacementState(
            bounds.Left,
            bounds.Top,
            bounds.Width,
            bounds.Height,
            window.WindowState == WindowState.Maximized,
            IsPhysicalPixels: false);
    }

    public static bool Restore(Window window, WindowPlacementState state, bool restoreSize)
    {
        if (!IsUsable(state))
        {
            return false;
        }

        var handle = new WindowInteropHelper(window).Handle;
        var legacyScale = GetLegacyDpiScale(window, handle);
        var anchorPoint = state.IsPhysicalPixels
            ? new NativePoint
            {
                X = (int)Math.Round(state.Left + (state.Width / 2)),
                Y = (int)Math.Round(state.Top + (state.Height / 2)),
            }
            : new NativePoint
            {
                X = (int)Math.Round((state.Left + (state.Width / 2)) * legacyScale),
                Y = (int)Math.Round((state.Top + (state.Height / 2)) * legacyScale),
            };

        if (!TryGetMonitorInfoForPoint(anchorPoint, out var workArea, out var targetDpi))
        {
            var fallback = SystemParameters.WorkArea;
            var fallbackWidth = restoreSize ? Math.Max(window.MinWidth, state.Width) : window.Width;
            var fallbackHeight = restoreSize ? Math.Max(window.MinHeight, state.Height) : window.Height;
            var clampedWidth = Math.Min(fallbackWidth, Math.Max(window.MinWidth, fallback.Width));
            var clampedHeight = Math.Min(fallbackHeight, Math.Max(window.MinHeight, fallback.Height));
            var clampedLeft = Math.Clamp(state.Left, fallback.Left, Math.Max(fallback.Left, fallback.Right - clampedWidth));
            var clampedTop = Math.Clamp(state.Top, fallback.Top, Math.Max(fallback.Top, fallback.Bottom - clampedHeight));

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            if (restoreSize)
            {
                window.Width = clampedWidth;
                window.Height = clampedHeight;
            }
            window.Left = clampedLeft;
            window.Top = clampedTop;
            if (restoreSize && state.IsMaximized)
            {
                window.WindowState = WindowState.Maximized;
            }

            return true;
        }

        var targetScale = targetDpi / 96d;
        var savedWidth = restoreSize
            ? state.Width
            : (state.IsPhysicalPixels ? window.Width * targetScale : window.Width);
        var savedHeight = restoreSize
            ? state.Height
            : (state.IsPhysicalPixels ? window.Height * targetScale : window.Height);

        var restored = WindowPlacementCalculator.ResolveRestoredBounds(
            state.Left,
            state.Top,
            savedWidth,
            savedHeight,
            state.IsPhysicalPixels,
            window.MinWidth,
            window.MinHeight,
            workArea,
            targetDpi,
            legacyScale);

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        if (handle != IntPtr.Zero)
        {
            _ = SetWindowPos(
                handle,
                IntPtr.Zero,
                restored.Left,
                restored.Top,
                restored.Width,
                restored.Height,
                SwpNoActivate | SwpNoZOrder);
        }
        else
        {
            if (restoreSize)
            {
                window.Width = restored.Width / targetScale;
                window.Height = restored.Height / targetScale;
            }

            window.Left = restored.Left / targetScale;
            window.Top = restored.Top / targetScale;
        }

        if (restoreSize && state.IsMaximized)
        {
            window.WindowState = WindowState.Maximized;
        }

        return true;
    }

    public static bool TryGetMonitorWorkAreaForPoint(ScreenPoint point, out PixelRect workArea)
    {
        if (TryGetMonitorInfoForPoint(new NativePoint { X = point.X, Y = point.Y }, out workArea, out _))
        {
            return true;
        }

        workArea = default;
        return false;
    }

    public static void PositionPopupWithinWorkArea(
        IntPtr popupHandle,
        ScreenPoint preferredTopLeft,
        ScreenPoint anchorCenter,
        PixelSize fallbackPopupSize)
    {
        if (popupHandle == IntPtr.Zero)
        {
            return;
        }

        var popupSize = GetWindowRect(popupHandle, out var popupRect) &&
            popupRect.Right > popupRect.Left &&
            popupRect.Bottom > popupRect.Top
            ? new PixelSize(popupRect.Right - popupRect.Left, popupRect.Bottom - popupRect.Top)
            : fallbackPopupSize;
        if (popupSize.Width <= 0 || popupSize.Height <= 0)
        {
            return;
        }

        var targetX = preferredTopLeft.X;
        var targetY = preferredTopLeft.Y;
        if (TryGetMonitorInfoForPoint(
                new NativePoint { X = anchorCenter.X, Y = anchorCenter.Y },
                out var workArea,
                out _))
        {
            var clamped = WindowPlacementCalculator.PlacePopupAlignedToTarget(
                preferredTopLeft,
                popupSize,
                workArea);
            targetX = clamped.Left;
            targetY = clamped.Top;
        }

        _ = SetWindowPos(
            popupHandle,
            IntPtr.Zero,
            targetX,
            targetY,
            0,
            0,
            SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    public static Rect GetLogicalWorkArea(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero && GetWindowRect(handle, out var windowRect))
        {
            var center = new NativePoint
            {
                X = windowRect.Left + ((windowRect.Right - windowRect.Left) / 2),
                Y = windowRect.Top + ((windowRect.Bottom - windowRect.Top) / 2),
            };
            if (TryGetMonitorInfoForPoint(center, out var workArea, out var dpi))
            {
                var scale = dpi / 96d;
                return new Rect(
                    workArea.Left / scale,
                    workArea.Top / scale,
                    workArea.Width / scale,
                    workArea.Height / scale);
            }
        }

        return SystemParameters.WorkArea;
    }

    public static void ClampResizeToWorkArea(
        Window window,
        double requestedLogicalWidth,
        double requestedLogicalHeight)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero && GetWindowRect(handle, out var windowRect))
        {
            var center = new NativePoint
            {
                X = windowRect.Left + ((windowRect.Right - windowRect.Left) / 2),
                Y = windowRect.Top + ((windowRect.Bottom - windowRect.Top) / 2),
            };
            if (TryGetMonitorInfoForPoint(center, out var workArea, out var dpi))
            {
                var scale = dpi / 96d;
                var maxLogicalWidth = Math.Max(window.MinWidth, (workArea.Right - windowRect.Left) / scale);
                var maxLogicalHeight = Math.Max(window.MinHeight, (workArea.Bottom - windowRect.Top) / scale);
                window.Width = Math.Clamp(requestedLogicalWidth, window.MinWidth, maxLogicalWidth);
                window.Height = Math.Clamp(requestedLogicalHeight, window.MinHeight, maxLogicalHeight);
                return;
            }
        }

        var fallback = SystemParameters.WorkArea;
        var fallbackMaxWidth = Math.Max(window.MinWidth, fallback.Right - window.Left);
        var fallbackMaxHeight = Math.Max(window.MinHeight, fallback.Bottom - window.Top);
        window.Width = Math.Clamp(requestedLogicalWidth, window.MinWidth, fallbackMaxWidth);
        window.Height = Math.Clamp(requestedLogicalHeight, window.MinHeight, fallbackMaxHeight);
    }

    private static bool TryGetMonitorInfoForPoint(NativePoint point, out PixelRect workArea, out uint dpi)
    {
        var monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            workArea = default;
            dpi = 96u;
            return false;
        }

        workArea = new PixelRect(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom);
        dpi = GetMonitorDpi(monitor);
        return workArea.Width > 0 && workArea.Height > 0;
    }

    private static PixelRect WorkspaceRectToScreenRect(NativeRect workspaceRect)
    {
        var center = new NativePoint
        {
            X = workspaceRect.Left + ((workspaceRect.Right - workspaceRect.Left) / 2),
            Y = workspaceRect.Top + ((workspaceRect.Bottom - workspaceRect.Top) / 2),
        };
        var monitor = MonitorFromPoint(center, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return new PixelRect(workspaceRect.Left, workspaceRect.Top, workspaceRect.Right, workspaceRect.Bottom);
        }

        var offsetX = info.Work.Left - info.Monitor.Left;
        var offsetY = info.Work.Top - info.Monitor.Top;
        return new PixelRect(
            workspaceRect.Left + offsetX,
            workspaceRect.Top + offsetY,
            workspaceRect.Right + offsetX,
            workspaceRect.Bottom + offsetY);
    }

    private static uint GetMonitorDpi(IntPtr monitor)
    {
        try
        {
            if (GetDpiForMonitor(monitor, EffectiveDpi, out var dpiX, out _) == 0 && dpiX > 0)
            {
                return dpiX;
            }
        }
        catch (DllNotFoundException)
        {
        }

        return 96u;
    }

    private static double GetLegacyDpiScale(Window window, IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            var windowDpi = GetDpiForWindow(handle);
            if (windowDpi > 0)
            {
                return windowDpi / 96d;
            }
        }

        var source = PresentationSource.FromVisual(window);
        if (source?.CompositionTarget is { } compositionTarget &&
            compositionTarget.TransformToDevice.M11 > 0)
        {
            return compositionTarget.TransformToDevice.M11;
        }

        var systemDpi = GetDpiForSystem();
        return (systemDpi == 0 ? 96u : systemDpi) / 96d;
    }

    private static bool IsUsable(WindowPlacementState state) =>
        double.IsFinite(state.Left) &&
        double.IsFinite(state.Top) &&
        double.IsFinite(state.Width) &&
        double.IsFinite(state.Height) &&
        state.Width > 0 &&
        state.Height > 0;

    private static void Place(Window window, NativePoint cursor, bool nearCursor, string corner = "top-right")
    {
        var monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var dpi = 96u;
        try
        {
            if (GetDpiForMonitor(monitor, EffectiveDpi, out var dpiX, out _) == 0)
            {
                dpi = dpiX;
            }
        }
        catch (DllNotFoundException)
        {
            dpi = 96;
        }

        var scale = dpi / 96d;
        var logicalWorkAreaHeight = (info.Work.Bottom - info.Work.Top) / scale;
        var logicalWorkAreaWidth = (info.Work.Right - info.Work.Left) / scale;
        if (nearCursor)
        {
            if (window.MinHeight > logicalWorkAreaHeight && logicalWorkAreaHeight > 0)
            {
                window.MinHeight = Math.Floor(logicalWorkAreaHeight);
            }

            if (window.MinWidth > logicalWorkAreaWidth && logicalWorkAreaWidth > 0)
            {
                window.MinWidth = Math.Floor(logicalWorkAreaWidth);
            }
        }

        var logicalWidth = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
        var logicalHeight = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
        var width = (int)Math.Round(logicalWidth * scale);
        var height = (int)Math.Round(logicalHeight * scale);
        var margin = (int)Math.Round(18 * scale);

        int x;
        int y;
        if (nearCursor)
        {
            var placement = WindowPlacementCalculator.PlaceNearPoint(
                new ScreenPoint(cursor.X, cursor.Y),
                new PixelSize(width, height),
                new PixelRect(info.Work.Left, info.Work.Top, info.Work.Right, info.Work.Bottom),
                margin);
            x = placement.Left;
            y = placement.Top;
            width = placement.Width;
            height = placement.Height;
        }
        else
        {
            var placeLeft = corner is "top-left" or "bottom-left";
            var placeBottom = corner is "bottom-left" or "bottom-right";
            x = placeLeft ? info.Work.Left + margin : info.Work.Right - width - margin;
            y = placeBottom ? info.Work.Bottom - height - margin : info.Work.Top + margin;
        }

        x = Math.Clamp(x, info.Work.Left, Math.Max(info.Work.Left, info.Work.Right - width));
        y = Math.Clamp(y, info.Work.Top, Math.Max(info.Work.Top, info.Work.Bottom - height));

        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero)
        {
            _ = SetWindowPos(handle, IntPtr.Zero, x, y, width, height, SwpNoActivate | SwpNoZOrder);
        }
    }

    private static bool TryGetWindowCenter(long windowHandle, out NativePoint center)
    {
        center = default;
        if (windowHandle == 0)
        {
            return false;
        }

        var handle = new IntPtr(windowHandle);
        if (!IsWindow(handle) || !GetWindowRect(handle, out var rect))
        {
            return false;
        }

        center = new NativePoint
        {
            X = rect.Left + ((rect.Right - rect.Left) / 2),
            Y = rect.Top + ((rect.Bottom - rect.Top) / 2),
        };
        return true;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr window, out NativeRect rect);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(IntPtr window);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowPlacement(IntPtr window, ref WindowPlacement placement);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        IntPtr window,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length;
        public uint Flags;
        public uint ShowCmd;
        public NativePoint MinPosition;
        public NativePoint MaxPosition;
        public NativeRect NormalPosition;
    }
}
