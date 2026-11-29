using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;

namespace PiCompanion.Desktop.Design;

internal sealed class DesktopMotionPreferences : INotifyPropertyChanged
{
    public static DesktopMotionPreferences Instance { get; } = new();

    private bool _userAnimationsEnabled = true;
    private bool _effectiveAnimationsEnabled;

    private DesktopMotionPreferences()
    {
        _effectiveAnimationsEnabled = ComputeEffective();
        SystemParameters.StaticPropertyChanged += OnSystemParametersStaticPropertyChanged;
    }

    public bool UserAnimationsEnabled => _userAnimationsEnabled;

    public bool AnimationsEnabled => _effectiveAnimationsEnabled;

    public PopupAnimation PopupAnimation =>
        _effectiveAnimationsEnabled ? PopupAnimation.Fade : PopupAnimation.None;

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? EffectiveAnimationsChanged;

    public void SetUserAnimationsEnabled(bool enabled)
    {
        _userAnimationsEnabled = enabled;
        RefreshEffective();
    }

    internal static bool ResolveEffective(bool userEnabled, bool systemClientAreaAnimation) =>
        userEnabled && systemClientAreaAnimation;

    private bool ComputeEffective() =>
        ResolveEffective(_userAnimationsEnabled, SystemParameters.ClientAreaAnimation);

    private void OnSystemParametersStaticPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.Equals(e.PropertyName, nameof(SystemParameters.ClientAreaAnimation), StringComparison.Ordinal))
        {
            return;
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
        {
            RefreshEffective();
            return;
        }

        _ = dispatcher.InvokeAsync(RefreshEffective);
    }

    private void RefreshEffective()
    {
        var next = ComputeEffective();
        if (next == _effectiveAnimationsEnabled)
        {
            return;
        }

        _effectiveAnimationsEnabled = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AnimationsEnabled)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PopupAnimation)));
        EffectiveAnimationsChanged?.Invoke(this, EventArgs.Empty);
    }
}
