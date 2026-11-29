using System.Windows;
using DrawingColor = System.Drawing.Color;

namespace PiCompanion.Desktop.Design;

/// <summary>
/// Runtime color tokens for drawing surfaces that cannot consume WPF resources.
/// Values come from the generated cross-renderer design token palette.
/// </summary>
internal static class ColorDesignTokens
{
    public static DrawingColor Transparent { get; } = DrawingColor.Transparent;

    public static DrawingColor Canvas(AppTheme theme) =>
        SystemParameters.HighContrast
            ? ToDrawingColor(System.Windows.SystemColors.WindowColor)
            : ToDrawingColor(GeneratedDesignTokens.For(theme).Tones[0]);

    public static DrawingColor IconSurface(AppTheme theme) =>
        SystemParameters.HighContrast
            ? ToDrawingColor(System.Windows.SystemColors.WindowColor)
            : ToDrawingColor(GeneratedDesignTokens.For(theme).Tones[2]);

    public static DrawingColor IconForeground(AppTheme theme) =>
        SystemParameters.HighContrast
            ? ToDrawingColor(System.Windows.SystemColors.WindowTextColor)
            : ToDrawingColor(GeneratedDesignTokens.For(theme).Tones[15]);

    public static int DwmBorderColorRef(AppTheme theme) =>
        ToColorRef(GeneratedDesignTokens.For(theme).Tones[5]);

    public static int DwmCaptionColorRef(AppTheme theme) =>
        ToColorRef(GeneratedDesignTokens.For(theme).Tones[theme == AppTheme.Dark ? 1 : 0]);

    public static int DwmTextColorRef(AppTheme theme) =>
        ToColorRef(GeneratedDesignTokens.For(theme).Tones[14]);

    private static int ToColorRef(System.Windows.Media.Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    private static DrawingColor ToDrawingColor(System.Windows.Media.Color color) =>
        DrawingColor.FromArgb(color.A, color.R, color.G, color.B);
}
