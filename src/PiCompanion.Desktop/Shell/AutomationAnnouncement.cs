using System.Windows;
using System.Windows.Automation.Peers;

namespace PiCompanion.Desktop.Shell;

internal static class AutomationAnnouncement
{
    public static void NotifyLiveRegion(UIElement element)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            return;
        }

        var peer = UIElementAutomationPeer.CreatePeerForElement(element);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
