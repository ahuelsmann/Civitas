namespace Civitas.Application.Presentation;

/// <summary>
/// Computed vertical bounds for the right-docked Figure Placement Toolbox panel.
/// </summary>
public readonly record struct ToolboxVerticalLayout(
    float TopOffset,
    float BottomOffset,
    float ScrollMinHeight);

/// <summary>
/// Pure, engine-free layout calculator for non-overlapping HUD and debug overlay docking.
/// </summary>
public static class HudOverlayDockLayoutCalculator
{
    public const float CompactHudWidthThreshold = 1180.0f;
    public const float PanelEdgeMargin = 10.0f;
    public const float PanelGap = 12.0f;
    public const float TopBarGap = 8.0f;
    public const float DefaultTopOffset = 58.0f;
    public const float CompactTopOffset = 104.0f;
    public const float DefaultToolboxTopOffset = 62.0f;
    public const float DefaultBottomReservedHeight = 148.0f;
    public const float DefaultToolboxMaxHeight = 580.0f;
    public const float DefaultToolboxContentHeight = 488.0f;
    public const float MinToolboxChromeHeight = 48.0f;
    public const float MinToolboxScrollHeight = 48.0f;

    /// <summary>
    /// Computes the top Y offset for panels anchored immediately below the top floating bar.
    /// </summary>
    public static float ComputeBelowTopBarOffset(float viewportWidth, float topBarBottomEdge)
    {
        if (float.IsFinite(topBarBottomEdge) && topBarBottomEdge > 0.0f)
        {
            return MathF.Max(DefaultTopOffset, topBarBottomEdge + TopBarGap);
        }

        bool isCompact = float.IsFinite(viewportWidth) && viewportWidth > 0.0f && viewportWidth < CompactHudWidthThreshold;
        return isCompact ? CompactTopOffset : DefaultTopOffset;
    }

    /// <summary>
    /// Computes non-overlapping top/bottom bounds and scroll height for <c>FigureToolboxOverlay</c>
    /// docked below the top-right Space/Planet HUD and above the bottom-right command hub.
    /// </summary>
    public static ToolboxVerticalLayout ComputeFigureToolboxLayout(
        float viewportHeight,
        float topObstacleBottom,
        float bottomObstacleTop,
        float chromeHeight,
        float desiredContentHeight,
        float preferredMaxHeight = DefaultToolboxMaxHeight)
    {
        float resolvedTop = float.IsFinite(topObstacleBottom) && topObstacleBottom > 0.0f
            ? MathF.Max(DefaultToolboxTopOffset, topObstacleBottom + PanelGap)
            : DefaultToolboxTopOffset;

        float effectiveChrome = float.IsFinite(chromeHeight) && chromeHeight > 0.0f
            ? MathF.Max(MinToolboxChromeHeight, chromeHeight)
            : 76.0f;

        float contentTarget = float.IsFinite(desiredContentHeight) && desiredContentHeight > 0.0f
            ? desiredContentHeight
            : DefaultToolboxContentHeight;

        float maxPanelHeight = float.IsFinite(preferredMaxHeight) && preferredMaxHeight > effectiveChrome
            ? preferredMaxHeight
            : DefaultToolboxMaxHeight;

        float desiredPanelHeight = MathF.Min(maxPanelHeight, effectiveChrome + contentTarget);

        if (!float.IsFinite(viewportHeight) || viewportHeight <= 0.0f)
        {
            float fallbackScroll = MathF.Max(0.0f, desiredPanelHeight - effectiveChrome);
            return new ToolboxVerticalLayout(resolvedTop, resolvedTop + desiredPanelHeight, fallbackScroll);
        }

        float bottomLimitY = float.IsFinite(bottomObstacleTop) && bottomObstacleTop > 0.0f
            ? MathF.Min(viewportHeight - PanelEdgeMargin, bottomObstacleTop - PanelGap)
            : viewportHeight - DefaultBottomReservedHeight;

        float availableHeight = MathF.Max(0.0f, bottomLimitY - resolvedTop);
        float panelHeight = availableHeight >= effectiveChrome + MinToolboxScrollHeight
            ? MathF.Min(desiredPanelHeight, availableHeight)
            : MathF.Min(desiredPanelHeight, MathF.Max(availableHeight, MathF.Min(effectiveChrome, availableHeight)));

        float scrollMinHeight = MathF.Max(0.0f, MathF.Min(contentTarget, panelHeight - effectiveChrome));
        return new ToolboxVerticalLayout(resolvedTop, resolvedTop + panelHeight, scrollMinHeight);
    }

    /// <summary>
    /// Computes the top Y offset for the left-docked <c>DeveloperToolsOverlay</c>, staying below the
    /// top floating bar and also clearing right-side panels on very narrow viewports.
    /// </summary>
    public static float ComputeDeveloperToolsTopOffset(
        float viewportWidth,
        float topBarBottomEdge,
        float rightObstacleLeft,
        float rightObstacleBottom,
        float panelLeft = PanelEdgeMargin,
        float panelWidth = 296.0f)
    {
        float topOffset = ComputeBelowTopBarOffset(viewportWidth, topBarBottomEdge);
        float panelRight = panelLeft + panelWidth;

        if (float.IsFinite(rightObstacleBottom) &&
            rightObstacleBottom > 0.0f &&
            float.IsFinite(rightObstacleLeft) &&
            rightObstacleLeft < panelRight + PanelGap)
        {
            topOffset = MathF.Max(topOffset, rightObstacleBottom + PanelGap);
        }

        return topOffset;
    }
}
