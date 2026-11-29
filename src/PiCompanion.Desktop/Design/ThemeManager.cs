using System.ComponentModel;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;

namespace PiCompanion.Desktop.Design;

internal enum AppTheme
{
    Dark,
    Light,
}

internal sealed class ThemeManager : IDisposable
{
    private static readonly string[] NeutralResourceKeys =
    [
        "ColorNeutral1000",
        "ColorNeutral950",
        "ColorNeutral900",
        "ColorNeutral850",
        "ColorNeutral800",
        "ColorNeutral750",
        "ColorNeutral700",
        "ColorNeutral650",
        "ColorNeutral600",
        "ColorNeutral500",
        "ColorNeutral400",
        "ColorNeutral350",
        "ColorNeutral300",
        "ColorNeutral200",
        "ColorNeutral100",
        "ColorNeutral50",
    ];

    private const string PersonalizeRegistryPath =
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private string _preference;
    private bool _disposed;

    public ThemeManager(string preference)
    {
        _preference = preference;
        CurrentTheme = ResolveTheme(preference, SystemUsesLightTheme());
        IsHighContrast = SystemParameters.HighContrast;
        ApplyThemeResources(CurrentTheme, IsHighContrast);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersStaticPropertyChanged;
    }

    public AppTheme CurrentTheme { get; private set; }

    public bool IsHighContrast { get; private set; }

    public event Action<AppTheme>? ThemeChanged;

    public void SetPreference(string preference)
    {
        _preference = preference;
        ApplyResolvedTheme();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemParameters.StaticPropertyChanged -= OnSystemParametersStaticPropertyChanged;
    }

    internal static AppTheme ResolveTheme(string preference, bool systemUsesLightTheme) =>
        preference.ToLowerInvariant() switch
        {
            "light" => AppTheme.Light,
            "system" when systemUsesLightTheme => AppTheme.Light,
            _ => AppTheme.Dark,
        };

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (!string.Equals(_preference, "system", StringComparison.OrdinalIgnoreCase) &&
            e.Category != UserPreferenceCategory.Accessibility)
        {
            return;
        }

        DispatchApplyResolvedTheme();
    }

    private void OnSystemParametersStaticPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.Equals(e.PropertyName, nameof(SystemParameters.HighContrast), StringComparison.Ordinal))
        {
            return;
        }

        DispatchApplyResolvedTheme();
    }

    private void DispatchApplyResolvedTheme()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
        {
            return;
        }

        _ = dispatcher.InvokeAsync(ApplyResolvedTheme);
    }

    private void ApplyResolvedTheme()
    {
        var resolved = ResolveTheme(_preference, SystemUsesLightTheme());
        var highContrast = SystemParameters.HighContrast;
        if (resolved == CurrentTheme && highContrast == IsHighContrast)
        {
            return;
        }

        CurrentTheme = resolved;
        IsHighContrast = highContrast;
        ApplyThemeResources(resolved, highContrast);
        ThemeChanged?.Invoke(resolved);
    }

    private static bool SystemUsesLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
            return key?.GetValue(AppsUseLightThemeValue, 1) is int value && value != 0;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return false;
        }
    }

    private static void ApplyThemeResources(AppTheme theme, bool highContrast)
    {
        if (highContrast)
        {
            ApplyHighContrastResources();
            return;
        }

        var palette = GeneratedDesignTokens.For(theme);
        for (var index = 0; index < NeutralResourceKeys.Length; index++)
        {
            SetColor(NeutralResourceKeys[index], palette.Tones[index]);
        }

        SetColor("ColorRunning", palette.Running);
        SetColor("ColorRunningSurface", palette.RunningSurface);
        SetColor("ColorSuccess", palette.Success);
        SetColor("ColorSuccessSurface", palette.SuccessSurface);
        SetColor("ColorWarning", palette.Warning);
        SetColor("ColorWarningSurface", palette.WarningSurface);
        SetColor("ColorDanger", palette.Danger);
        SetColor("ColorDangerSurface", palette.DangerSurface);
        SetColor("ColorShadow", palette.Shadow);
        SetColor("ColorGlassWindow", palette.GlassWindow);
        SetColor("ColorGlassPanel", palette.GlassPanel);
        SetColor("ColorAccentHalo", palette.AccentHalo);
        SetColor("ColorWarningTint", palette.WarningTint);

        SetDouble("ShadowOpacity", palette.ShadowOpacity);
        SetDouble("ShadowOpacitySubtle", palette.ShadowOpacitySubtle);
        SetShadowEffects(palette.Shadow, palette.ShadowOpacity, palette.ShadowOpacitySubtle);

        SetBrush("WindowBrush", palette.Tones[0]);
        SetBrush("SurfaceBrush", palette.Tones[1]);
        SetBrush("RaisedBrush", palette.Tones[2]);
        SetBrush("ElevatedBrush", palette.Tones[3]);
        SetBrush("HoverBrush", palette.Tones[4]);
        SetBrush("SelectionBrush", palette.Tones[5]);
        SetBrush("SelectionStrongBrush", palette.Tones[6]);
        SetBrush("StrokeBrush", palette.Tones[5]);
        SetBrush("StrokeStrongBrush", palette.Tones[7]);
        SetBrush("FocusBrush", palette.Tones[11]);
        SetBrush("TextPrimaryBrush", palette.Tones[14]);
        SetBrush("TextSecondaryBrush", palette.Tones[11]);
        SetBrush("TextMutedBrush", palette.Tones[10]);
        SetBrush("TextInverseBrush", palette.Tones[0]);
        SetBrush("AccentBrush", palette.Tones[15]);
        SetBrush("AccentHoverBrush", palette.Tones[13]);
        SetBrush("RunningBrush", palette.Running);
        SetBrush("RunningSurfaceBrush", palette.RunningSurface);
        SetBrush("SuccessBrush", palette.Success);
        SetBrush("SuccessSurfaceBrush", palette.SuccessSurface);
        SetBrush("WarningBrush", palette.Warning);
        SetBrush("WarningSurfaceBrush", palette.WarningSurface);
        SetBrush("DangerBrush", palette.Danger);
        SetBrush("DangerSurfaceBrush", palette.DangerSurface);
        SetBrush("GlassWindowBrush", palette.GlassWindow);
        SetBrush("GlassPanelBrush", palette.GlassPanel);
        SetBrush("AccentHaloBrush", palette.AccentHalo);
        SetBrush("WarningTintBrush", palette.WarningTint);
    }

    private static void ApplyHighContrastResources()
    {
        var window = System.Windows.SystemColors.WindowColor;
        var windowText = System.Windows.SystemColors.WindowTextColor;
        var highlight = System.Windows.SystemColors.HighlightColor;
        var highlightText = System.Windows.SystemColors.HighlightTextColor;
        var control = System.Windows.SystemColors.ControlColor;
        var grayText = System.Windows.SystemColors.GrayTextColor;

        for (var index = 0; index < NeutralResourceKeys.Length; index++)
        {
            SetColor(NeutralResourceKeys[index], index < 5 ? window : index < 10 ? windowText : highlight);
        }

        SetColor("ColorRunning", highlight);
        SetColor("ColorRunningSurface", window);
        SetColor("ColorSuccess", highlight);
        SetColor("ColorSuccessSurface", window);
        SetColor("ColorWarning", highlight);
        SetColor("ColorWarningSurface", window);
        SetColor("ColorDanger", highlight);
        SetColor("ColorDangerSurface", window);
        SetColor("ColorShadow", windowText);
        SetColor("ColorGlassWindow", window);
        SetColor("ColorGlassPanel", window);
        SetColor("ColorAccentHalo", highlight);
        SetColor("ColorWarningTint", window);

        SetDouble("ShadowOpacity", 0d);
        SetDouble("ShadowOpacitySubtle", 0d);
        SetShadowEffects(windowText, 0d, 0d);

        SetBrush("WindowBrush", window);
        SetBrush("SurfaceBrush", window);
        SetBrush("RaisedBrush", control);
        SetBrush("ElevatedBrush", window);
        SetBrush("HoverBrush", highlight);
        SetBrush("SelectionBrush", highlight);
        SetBrush("SelectionStrongBrush", highlight);
        SetBrush("StrokeBrush", windowText);
        SetBrush("StrokeStrongBrush", highlight);
        SetBrush("FocusBrush", highlight);
        SetBrush("TextPrimaryBrush", windowText);
        SetBrush("TextSecondaryBrush", windowText);
        SetBrush("TextMutedBrush", grayText);
        SetBrush("TextInverseBrush", highlightText);
        SetBrush("AccentBrush", highlight);
        SetBrush("AccentHoverBrush", highlight);
        SetBrush("RunningBrush", highlight);
        SetBrush("RunningSurfaceBrush", window);
        SetBrush("SuccessBrush", highlight);
        SetBrush("SuccessSurfaceBrush", window);
        SetBrush("WarningBrush", highlight);
        SetBrush("WarningSurfaceBrush", window);
        SetBrush("DangerBrush", highlight);
        SetBrush("DangerSurfaceBrush", window);
        SetBrush("GlassWindowBrush", window);
        SetBrush("GlassPanelBrush", window);
        SetBrush("AccentHaloBrush", highlight);
        SetBrush("WarningTintBrush", window);
    }

    private static void SetShadowEffects(Color shadowColor, double opacity, double subtleOpacity)
    {
        SetShadowEffect("TooltipShadowEffect", shadowColor, blurRadius: 14, shadowDepth: 4, subtleOpacity);
        SetShadowEffect("PopupShadowEffect", shadowColor, blurRadius: 18, shadowDepth: 5, subtleOpacity);
        SetShadowEffect("CardShadowEffect", shadowColor, blurRadius: 22, shadowDepth: 6, opacity);
        SetShadowEffect("DialogShadowEffect", shadowColor, blurRadius: 24, shadowDepth: 7, opacity);
    }

    private static void SetShadowEffect(
        string resourceKey,
        Color color,
        double blurRadius,
        double shadowDepth,
        double opacity)
    {
        var effect = new DropShadowEffect
        {
            BlurRadius = blurRadius,
            ShadowDepth = shadowDepth,
            Opacity = opacity,
            Color = color,
        };
        effect.Freeze();
        System.Windows.Application.Current.Resources[resourceKey] = effect;
    }

    private static void SetColor(string resourceKey, Color color) =>
        System.Windows.Application.Current.Resources[resourceKey] = color;

    private static void SetDouble(string resourceKey, double value) =>
        System.Windows.Application.Current.Resources[resourceKey] = value;

    private static void SetBrush(string resourceKey, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        System.Windows.Application.Current.Resources[resourceKey] = brush;
    }
}
