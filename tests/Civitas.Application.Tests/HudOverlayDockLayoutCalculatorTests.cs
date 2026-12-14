using Civitas.Application.Presentation;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class HudOverlayDockLayoutCalculatorTests
{
    [Test]
    public void ComputeFigureToolboxLayoutPlacesPanelBelowSpaceOperationsHudWithGap()
    {
        const float spaceHudBottom = 192.0f;
        const float bottomHudTop = 956.0f;

        ToolboxVerticalLayout layout = HudOverlayDockLayoutCalculator.ComputeFigureToolboxLayout(
            viewportHeight: 1080.0f,
            topObstacleBottom: spaceHudBottom,
            bottomObstacleTop: bottomHudTop,
            chromeHeight: 76.0f,
            desiredContentHeight: 488.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(layout.TopOffset, Is.EqualTo(spaceHudBottom + HudOverlayDockLayoutCalculator.PanelGap));
            Assert.That(layout.BottomOffset, Is.EqualTo(layout.TopOffset + 564.0f));
            Assert.That(layout.BottomOffset, Is.LessThanOrEqualTo(bottomHudTop - HudOverlayDockLayoutCalculator.PanelGap));
            Assert.That(layout.ScrollMinHeight, Is.EqualTo(488.0f));
        }
    }

    [Test]
    public void ComputeFigureToolboxLayoutShiftsDownWhenSpaceHudGrowsWithColonySwitcher()
    {
        const float expandedSpaceHudBottom = 264.0f;
        const float bottomHudTop = 956.0f;

        ToolboxVerticalLayout layout = HudOverlayDockLayoutCalculator.ComputeFigureToolboxLayout(
            viewportHeight: 1080.0f,
            topObstacleBottom: expandedSpaceHudBottom,
            bottomObstacleTop: bottomHudTop,
            chromeHeight: 76.0f,
            desiredContentHeight: 488.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(layout.TopOffset, Is.EqualTo(276.0f));
            Assert.That(layout.BottomOffset, Is.EqualTo(840.0f));
            Assert.That(layout.BottomOffset, Is.LessThanOrEqualTo(bottomHudTop - HudOverlayDockLayoutCalculator.PanelGap));
        }
    }

    [Test]
    public void ComputeFigureToolboxLayoutShrinksScrollContainerAboveBottomHudOn720p()
    {
        const float spaceHudBottom = 192.0f;
        const float bottomHudTop = 596.0f;

        ToolboxVerticalLayout layout = HudOverlayDockLayoutCalculator.ComputeFigureToolboxLayout(
            viewportHeight: 720.0f,
            topObstacleBottom: spaceHudBottom,
            bottomObstacleTop: bottomHudTop,
            chromeHeight: 76.0f,
            desiredContentHeight: 488.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(layout.TopOffset, Is.EqualTo(204.0f));
            Assert.That(layout.BottomOffset, Is.EqualTo(584.0f));
            Assert.That(layout.ScrollMinHeight, Is.EqualTo(304.0f));
            Assert.That(layout.BottomOffset - layout.TopOffset, Is.EqualTo(76.0f + layout.ScrollMinHeight));
        }
    }

    [Test]
    public void ComputeFigureToolboxLayoutFallsBackToDefaultMarginsWhenObstaclesUnavailable()
    {
        ToolboxVerticalLayout layout = HudOverlayDockLayoutCalculator.ComputeFigureToolboxLayout(
            viewportHeight: 720.0f,
            topObstacleBottom: 0.0f,
            bottomObstacleTop: 0.0f,
            chromeHeight: 0.0f,
            desiredContentHeight: 0.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(layout.TopOffset, Is.EqualTo(HudOverlayDockLayoutCalculator.DefaultToolboxTopOffset));
            Assert.That(layout.BottomOffset, Is.LessThanOrEqualTo(720.0f - HudOverlayDockLayoutCalculator.DefaultBottomReservedHeight));
            Assert.That(layout.ScrollMinHeight, Is.GreaterThan(0.0f));
        }
    }

    [Test]
    public void ComputeBelowTopBarOffsetRespectsCompactWrappingAndDynamicTopBarBottom()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                HudOverlayDockLayoutCalculator.ComputeBelowTopBarOffset(1920.0f, 0.0f),
                Is.EqualTo(HudOverlayDockLayoutCalculator.DefaultTopOffset));
            Assert.That(
                HudOverlayDockLayoutCalculator.ComputeBelowTopBarOffset(1024.0f, 0.0f),
                Is.EqualTo(HudOverlayDockLayoutCalculator.CompactTopOffset));
            Assert.That(
                HudOverlayDockLayoutCalculator.ComputeBelowTopBarOffset(1024.0f, 126.0f),
                Is.EqualTo(134.0f));
            Assert.That(
                HudOverlayDockLayoutCalculator.ComputeBelowTopBarOffset(1920.0f, 68.0f),
                Is.EqualTo(76.0f));
        }
    }

    [Test]
    public void ComputeDeveloperToolsTopOffsetStaysIndependentOnWideViewportAndClearsRightPanelsOnNarrowViewport()
    {
        float wideTop = HudOverlayDockLayoutCalculator.ComputeDeveloperToolsTopOffset(
            viewportWidth: 1920.0f,
            topBarBottomEdge: 68.0f,
            rightObstacleLeft: 1524.0f,
            rightObstacleBottom: 204.0f);

        float narrowTop = HudOverlayDockLayoutCalculator.ComputeDeveloperToolsTopOffset(
            viewportWidth: 640.0f,
            topBarBottomEdge: 126.0f,
            rightObstacleLeft: 244.0f,
            rightObstacleBottom: 250.0f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(wideTop, Is.EqualTo(76.0f));
            Assert.That(narrowTop, Is.EqualTo(262.0f));
        }
    }
}
