namespace PiCompanion.Core.Activation;

public sealed record ScreenPoint(int X, int Y);

public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);

    public int Height => Math.Max(0, Bottom - Top);
}

public readonly record struct PixelSize(int Width, int Height);

public static class WindowPlacementCalculator
{
    public static PixelRect ClampToWorkArea(PixelRect windowBounds, PixelRect workArea)
    {
        if (workArea.Width <= 0 || workArea.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workArea));
        }
        if (windowBounds.Width <= 0 || windowBounds.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowBounds));
        }

        var left = Math.Clamp(
            windowBounds.Left,
            workArea.Left,
            Math.Max(workArea.Left, workArea.Right - windowBounds.Width));
        var top = Math.Clamp(
            windowBounds.Top,
            workArea.Top,
            Math.Max(workArea.Top, workArea.Bottom - windowBounds.Height));
        return new PixelRect(
            left,
            top,
            left + windowBounds.Width,
            top + windowBounds.Height);
    }

    public static PixelRect PlaceNearPoint(
        ScreenPoint anchor,
        PixelSize requestedSize,
        PixelRect workArea,
        int margin)
    {
        if (workArea.Width <= 0 || workArea.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workArea));
        }

        var width = Math.Clamp(requestedSize.Width, 1, workArea.Width);
        var height = Math.Clamp(requestedSize.Height, 1, workArea.Height);
        var safeMargin = Math.Max(0, margin);

        var x = anchor.X + safeMargin;
        var y = anchor.Y + safeMargin;
        if (x + width > workArea.Right)
        {
            x = anchor.X - width - safeMargin;
        }

        if (y + height > workArea.Bottom)
        {
            y = anchor.Y - height - safeMargin;
        }

        x = Math.Clamp(x, workArea.Left, workArea.Right - width);
        y = Math.Clamp(y, workArea.Top, workArea.Bottom - height);
        return new PixelRect(x, y, x + width, y + height);
    }

    public static PixelRect PlacePopupAlignedToTarget(
        ScreenPoint preferredTopLeft,
        PixelSize popupSize,
        PixelRect workArea)
    {
        if (workArea.Width <= 0 || workArea.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workArea));
        }

        if (popupSize.Width <= 0 || popupSize.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(popupSize));
        }

        var width = Math.Min(popupSize.Width, workArea.Width);
        var height = Math.Min(popupSize.Height, workArea.Height);
        var left = Math.Clamp(preferredTopLeft.X, workArea.Left, workArea.Right - width);
        var top = Math.Clamp(preferredTopLeft.Y, workArea.Top, workArea.Bottom - height);
        return new PixelRect(left, top, left + width, top + height);
    }

    public static PixelRect ResolveRestoredBounds(
        double savedLeft,
        double savedTop,
        double savedWidth,
        double savedHeight,
        bool isPhysicalPixels,
        double minLogicalWidth,
        double minLogicalHeight,
        PixelRect targetWorkArea,
        uint targetMonitorDpi,
        double legacySourceDpiScale = 1.0)
    {
        if (targetWorkArea.Width <= 0 || targetWorkArea.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetWorkArea));
        }

        var targetScale = (targetMonitorDpi == 0 ? 96u : targetMonitorDpi) / 96d;
        var sourceScale = double.IsFinite(legacySourceDpiScale) && legacySourceDpiScale > 0
            ? legacySourceDpiScale
            : targetScale;

        int rawLeft;
        int rawTop;
        int rawWidth;
        int rawHeight;
        if (isPhysicalPixels)
        {
            rawLeft = (int)Math.Round(savedLeft);
            rawTop = (int)Math.Round(savedTop);
            rawWidth = Math.Max(1, (int)Math.Round(savedWidth));
            rawHeight = Math.Max(1, (int)Math.Round(savedHeight));
        }
        else
        {
            rawLeft = (int)Math.Round(savedLeft * sourceScale);
            rawTop = (int)Math.Round(savedTop * sourceScale);
            rawWidth = Math.Max(1, (int)Math.Round(savedWidth * targetScale));
            rawHeight = Math.Max(1, (int)Math.Round(savedHeight * targetScale));
        }

        var minWidth = Math.Max(1, (int)Math.Round(Math.Max(0, minLogicalWidth) * targetScale));
        var minHeight = Math.Max(1, (int)Math.Round(Math.Max(0, minLogicalHeight) * targetScale));
        var width = Math.Clamp(Math.Max(rawWidth, minWidth), 1, targetWorkArea.Width);
        var height = Math.Clamp(Math.Max(rawHeight, minHeight), 1, targetWorkArea.Height);
        var left = Math.Clamp(rawLeft, targetWorkArea.Left, targetWorkArea.Right - width);
        var top = Math.Clamp(rawTop, targetWorkArea.Top, targetWorkArea.Bottom - height);
        return new PixelRect(left, top, left + width, top + height);
    }
}
