using PiCompanion.Core.Activation;

namespace PiCompanion.Core.Tests;

public sealed class WindowPlacementCalculatorTests
{
    [Fact]
    public void ClampToWorkArea_ProtectsEveryEdge()
    {
        var workArea = new PixelRect(0, 0, 1920, 1040);

        Assert.Equal(
            new PixelRect(0, 0, 440, 620),
            WindowPlacementCalculator.ClampToWorkArea(
                new PixelRect(-200, -100, 240, 520),
                workArea));
        Assert.Equal(
            new PixelRect(1480, 420, 1920, 1040),
            WindowPlacementCalculator.ClampToWorkArea(
                new PixelRect(1800, 900, 2240, 1520),
                workArea));
    }

    [Fact]
    public void ClampToWorkArea_PreservesNegativeCoordinateSecondaryMonitor()
    {
        var result = WindowPlacementCalculator.ClampToWorkArea(
            new PixelRect(-2200, 800, -1760, 1420),
            new PixelRect(-1920, 0, 0, 1040));

        Assert.Equal(new PixelRect(-1920, 420, -1480, 1040), result);
    }

    [Fact]
    public void PlaceNearPoint_FlipsLeftAndUpAtBottomRightEdge()
    {
        var result = WindowPlacementCalculator.PlaceNearPoint(
            new ScreenPoint(1900, 1040),
            new PixelSize(660, 670),
            new PixelRect(0, 0, 1920, 1080),
            18);

        Assert.Equal(new PixelRect(1222, 352, 1882, 1022), result);
    }

    [Fact]
    public void PlaceNearPoint_ClampsToNegativeCoordinateWorkArea()
    {
        var result = WindowPlacementCalculator.PlaceNearPoint(
            new ScreenPoint(-1915, -10),
            new PixelSize(800, 700),
            new PixelRect(-1920, 0, 0, 1040),
            18);

        Assert.Equal(-1897, result.Left);
        Assert.Equal(8, result.Top);
        Assert.True(result.Right <= 0);
        Assert.True(result.Bottom <= 1040);
    }

    [Fact]
    public void PlaceNearPoint_ShrinksOversizedWindowToWorkArea()
    {
        var workArea = new PixelRect(100, 50, 500, 350);

        var result = WindowPlacementCalculator.PlaceNearPoint(
            new ScreenPoint(250, 150),
            new PixelSize(900, 800),
            workArea,
            18);

        Assert.Equal(workArea, result);
    }

    [Fact]
    public void PlacePopupAlignedToTarget_ClampsTaskPickerAtAllFourScreenCorners()
    {
        var workArea = new PixelRect(0, 0, 1920, 1040);
        var popupSize = new PixelSize(310, 282);

        // Top-right corner: selected row near bottom would push popup above top edge
        var topRight = WindowPlacementCalculator.PlacePopupAlignedToTarget(
            new ScreenPoint(1640, -140),
            popupSize,
            workArea);
        Assert.Equal(new PixelRect(1610, 0, 1920, 282), topRight);

        // Top-left corner: overflows left and top
        var topLeft = WindowPlacementCalculator.PlacePopupAlignedToTarget(
            new ScreenPoint(-30, -80),
            popupSize,
            workArea);
        Assert.Equal(new PixelRect(0, 0, 310, 282), topLeft);

        // Bottom-right corner: overflows right and bottom
        var bottomRight = WindowPlacementCalculator.PlacePopupAlignedToTarget(
            new ScreenPoint(1680, 860),
            popupSize,
            workArea);
        Assert.Equal(new PixelRect(1610, 758, 1920, 1040), bottomRight);

        // Bottom-left corner: overflows left and bottom
        var bottomLeft = WindowPlacementCalculator.PlacePopupAlignedToTarget(
            new ScreenPoint(-12, 900),
            popupSize,
            workArea);
        Assert.Equal(new PixelRect(0, 758, 310, 1040), bottomLeft);

        // Center: preserves exact preferred alignment without shifting
        var centered = WindowPlacementCalculator.PlacePopupAlignedToTarget(
            new ScreenPoint(800, 340),
            popupSize,
            workArea);
        Assert.Equal(new PixelRect(800, 340, 1110, 622), centered);
    }

    [Fact]
    public void ResolveRestoredBounds_PreservesPhysicalCoordinatesAcrossMixedDpiMonitors()
    {
        // Secondary 100% DPI monitor positioned to the right of a 150% DPI primary monitor
        var secondaryWorkArea = new PixelRect(2560, 0, 4480, 1040);

        var restored = WindowPlacementCalculator.ResolveRestoredBounds(
            savedLeft: 2700,
            savedTop: 120,
            savedWidth: 1200,
            savedHeight: 800,
            isPhysicalPixels: true,
            minLogicalWidth: 760,
            minLogicalHeight: 520,
            targetWorkArea: secondaryWorkArea,
            targetMonitorDpi: 96,
            legacySourceDpiScale: 1.5);

        Assert.Equal(new PixelRect(2700, 120, 3900, 920), restored);
    }

    [Fact]
    public void ResolveRestoredBounds_EnforcesTargetMonitorDpiMinimumsAndClampsToSmallHighDpiWorkArea()
    {
        // 1366x768 at 150% DPI (144 DPI): work area 1366x728 physical pixels
        var smallHighDpiWorkArea = new PixelRect(0, 0, 1366, 728);

        var restored = WindowPlacementCalculator.ResolveRestoredBounds(
            savedLeft: 1200,
            savedTop: 500,
            savedWidth: 900,
            savedHeight: 900,
            isPhysicalPixels: true,
            minLogicalWidth: 760,
            minLogicalHeight: 480,
            targetWorkArea: smallHighDpiWorkArea,
            targetMonitorDpi: 144);

        // minWidth = 760 * 1.5 = 1140; height clamped to work area 728
        Assert.Equal(new PixelRect(226, 0, 1366, 728), restored);
    }

    [Fact]
    public void ResolveRestoredBounds_ConvertsLegacyLogicalPlacementOnNegativeSecondaryMonitor()
    {
        // Secondary 125% DPI monitor on the left (-1920..0)
        var leftWorkArea = new PixelRect(-1920, 0, 0, 1040);

        var restored = WindowPlacementCalculator.ResolveRestoredBounds(
            savedLeft: -1200,
            savedTop: 80,
            savedWidth: 1000,
            savedHeight: 700,
            isPhysicalPixels: false,
            minLogicalWidth: 760,
            minLogicalHeight: 520,
            targetWorkArea: leftWorkArea,
            targetMonitorDpi: 120,
            legacySourceDpiScale: 1.25);

        // Left = -1500, Width = 1250 -> Right = -250 (stays inside -1920..0)
        Assert.Equal(new PixelRect(-1500, 100, -250, 975), restored);
    }
}
