#if DEBUG
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct FigureToolboxCallbacks(
    Func<FigureToolboxEntry, Texture2D?> ResolveEntryTexture,
    Action<FigureToolboxEntry> DragStarted,
    Action<FigureToolboxEntry, Vector2> DragMoved,
    Action<FigureToolboxEntry, Vector2> DragEnded,
    Action DragCancelled,
    Action Closed);

/// <summary>
/// Sleek toggleable runtime Figure Placement Toolbox docked along the right edge,
/// supporting pointer-tracked drag-and-drop placement and figure replacement on planetary hexes.
/// </summary>
public partial class FigureToolboxOverlay : CanvasLayer
{
    internal const float PanelWidth = 256.0f;

    private FigureToolboxCallbacks? _callbacks;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;
    private ColorRect _sectionDivider = null!;
    private bool _isThemeSubscribed;

    private Control _overlayRoot = null!;
    private PanelContainer _toolboxPanel = null!;
    private HBoxContainer _headerRow = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private Button _closeButton = null!;
    private Label _unitsGroupLabel = null!;
    private Label _showcaseGroupLabel = null!;
    private Label _spaceGroupLabel = null!;
    private VBoxContainer _planetSectionsBox = null!;
    private VBoxContainer _spaceSectionBox = null!;
    private MapScale _activeScale = MapScale.Planet;
    private ScrollContainer _scrollContainer = null!;
    private VBoxContainer _itemsVBox = null!;

    private PanelContainer _dragGhostPanel = null!;
    private ColorRect _dragGhostSwatch = null!;
    private TextureRect _dragGhostIcon = null!;
    private Label _dragGhostTitleLabel = null!;
    private Label _dragGhostStatusLabel = null!;
    private StyleBoxFlat _ghostStyleDefault = null!;
    private StyleBoxFlat _ghostStyleValid = null!;
    private StyleBoxFlat _ghostStyleReplace = null!;
    private StyleBoxFlat _ghostStyleInvalid = null!;
    private ToolboxDropHighlightState? _lastGhostHighlightState;

    private readonly List<ToolboxItemBinding> _itemBindings = [];
    private bool _isOpen;
    private bool _isAvailable = true;
    private FigureToolboxEntry? _draggingEntry;
    private Vector2 _lastViewportSize;
    private float _topObstacleBottom;
    private float _bottomObstacleTop;
    private ToolboxVerticalLayout? _appliedLayout;

    private sealed class ToolboxItemBinding
    {
        public required FigureToolboxEntry Entry { get; init; }
        public required PanelContainer Card { get; init; }
        public required Color SwatchColor { get; init; }
        public required TextureRect IconRect { get; init; }
        public required Label NameLabel { get; init; }
        public required Label RoleLabel { get; init; }
        public required Label GripLabel { get; init; }
        public bool IsHovered { get; set; }
    }

    private ILocalizationService Loc => _localization ??= new EmbeddedJsonLocalizationService(CivitasLanguage.English);

    public bool IsOpen => _isOpen && _isAvailable && _toolboxPanel is not null && _toolboxPanel.Visible;

    public bool IsDragging => _draggingEntry is not null;

    internal void SetLocalizationService(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (ReferenceEquals(_localization, localization) && _subscribedLocalization is not null)
        {
            return;
        }

        UnsubscribeFromLocalization();
        _localization = localization;
        if (IsInsideTree())
        {
            SubscribeToLocalization();
            ApplyLocalization();
        }
    }

    internal void Initialize(FigureToolboxCallbacks callbacks)
    {
        _callbacks = callbacks;
        RefreshEntryIcons();
    }

    public void Toggle()
    {
        if (!_isAvailable)
        {
            return;
        }

        if (_isOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Open()
    {
        if (!_isAvailable)
        {
            return;
        }

        _isOpen = true;
        if (_toolboxPanel is not null)
        {
            _toolboxPanel.Visible = true;
            RefreshEntryIcons();
            _appliedLayout = null;
            UpdatePanelHeightLimit();
        }
    }

    public void Close()
    {
        CancelDrag();
        _isOpen = false;
        if (_toolboxPanel is not null)
        {
            _toolboxPanel.Visible = false;
        }

        _callbacks?.Closed();
    }

    public void SetAvailable(bool available, MapScale activeScale = MapScale.Planet)
    {
        bool scaleChanged = _activeScale != activeScale;
        _activeScale = activeScale;
        _isAvailable = available;
        if (!available)
        {
            CancelDrag();
        }

        if (_planetSectionsBox is not null && _spaceSectionBox is not null)
        {
            bool isSpace = activeScale is MapScale.StarSystem or MapScale.Galaxy;
            _planetSectionsBox.Visible = !isSpace;
            _spaceSectionBox.Visible = isSpace;
            if (scaleChanged)
            {
                _appliedLayout = null;
                UpdatePanelHeightLimit();
            }
        }

        if (_toolboxPanel is not null)
        {
            _toolboxPanel.Visible = _isOpen && _isAvailable;
        }
    }

    public bool ContainsPoint(Vector2 screenPosition) =>
        IsOpen && _toolboxPanel.GetGlobalRect().HasPoint(screenPosition);

    internal Rect2? GetVisiblePanelRect() =>
        IsOpen && _toolboxPanel.Size.Y > 0.0f
            ? _toolboxPanel.GetGlobalRect()
            : null;

    internal void SetDockBounds(float topObstacleBottom, float bottomObstacleTop)
    {
        float sanitizedTop = float.IsFinite(topObstacleBottom) && topObstacleBottom > 0.0f ? topObstacleBottom : 0.0f;
        float sanitizedBottom = float.IsFinite(bottomObstacleTop) && bottomObstacleTop > 0.0f ? bottomObstacleTop : 0.0f;

        bool boundsChanged =
            _appliedLayout is null ||
            MathF.Abs(sanitizedTop - _topObstacleBottom) >= 0.5f ||
            MathF.Abs(sanitizedBottom - _bottomObstacleTop) >= 0.5f;

        _topObstacleBottom = sanitizedTop;
        _bottomObstacleTop = sanitizedBottom;
        if (boundsChanged)
        {
            UpdatePanelHeightLimit();
        }
    }

    public void CancelDrag()
    {
        if (_draggingEntry is null)
        {
            return;
        }

        _draggingEntry = null;
        _lastGhostHighlightState = null;
        if (_dragGhostPanel is not null)
        {
            _dragGhostPanel.Visible = false;
        }

        _callbacks?.DragCancelled();
    }

    internal void UpdateDragGhostFeedback(
        Vector2 screenPosition,
        ToolboxDropHighlightState highlightState,
        string statusText)
    {
        if (_draggingEntry is null || _dragGhostPanel is null)
        {
            return;
        }

        _dragGhostStatusLabel.Text = statusText;
        if (_lastGhostHighlightState != highlightState)
        {
            _lastGhostHighlightState = highlightState;
            (StyleBoxFlat panelStyle, Color statusColor) = highlightState switch
            {
                ToolboxDropHighlightState.ValidEmpty => (_ghostStyleValid, new Color(0.36f, 0.95f, 0.64f)),
                ToolboxDropHighlightState.ValidReplace => (_ghostStyleReplace, CivitasUiTheme.BrassAccent),
                ToolboxDropHighlightState.Invalid => (_ghostStyleInvalid, new Color(0.98f, 0.45f, 0.38f)),
                _ => (_ghostStyleDefault, CivitasUiTheme.TextSecondary),
            };

            _dragGhostPanel.AddThemeStyleboxOverride("panel", panelStyle);
            _dragGhostStatusLabel.AddThemeColorOverride("font_color", statusColor);
        }

        PositionDragGhost(screenPosition);
    }

    public override void _EnterTree()
    {
        SubscribeToLocalization();
        SubscribeToThemeChanges();
        ApplyLocalization();
    }

    public override void _ExitTree()
    {
        CancelDrag();
        UnsubscribeFromLocalization();
        UnsubscribeFromThemeChanges();
    }

    public override void _Ready()
    {
        Layer = 12;

        _overlayRoot = new Control
        {
            Name = "FigureToolboxRoot",
            Theme = CivitasUiTheme.SharedHudTheme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _overlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        BuildToolboxPanel();
        BuildDragGhost();

        _overlayRoot.AddChild(_toolboxPanel);
        _overlayRoot.AddChild(_dragGhostPanel);
        AddChild(_overlayRoot);

        RefreshEntryIcons();
        ApplyLocalization();
        SetAvailable(_isAvailable, _activeScale);
        UpdatePanelHeightLimit();
    }

    public override void _Process(double delta)
    {
        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        if (viewportSize != _lastViewportSize)
        {
            _lastViewportSize = viewportSize;
            _appliedLayout = null;
            UpdatePanelHeightLimit();
        }
        else if (IsOpen)
        {
            UpdatePanelHeightLimit();
        }

        if (_draggingEntry is not null && (Input.GetMouseButtonMask() & MouseButtonMask.Left) == 0)
        {
            CancelDrag();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_draggingEntry is null)
        {
            return;
        }

        if (@event is InputEventKey keyEvent &&
            keyEvent.Pressed &&
            !keyEvent.Echo &&
            keyEvent.Keycode == Key.Escape)
        {
            CancelDrag();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseMotion mouseMotion)
        {
            PositionDragGhost(mouseMotion.Position);
            _callbacks?.DragMoved(_draggingEntry, mouseMotion.Position);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left &&
            !mouseButton.Pressed)
        {
            FigureToolboxEntry entry = _draggingEntry;
            _draggingEntry = null;
            _lastGhostHighlightState = null;
            if (_dragGhostPanel is not null)
            {
                _dragGhostPanel.Visible = false;
            }

            _callbacks?.DragEnded(entry, mouseButton.Position);
            // Leave mouse-up unhandled by _Input so Godot's GUI subsystem delivers it to the
            // pressed card and releases Control mouse focus cleanly.
        }
    }

    private void OnItemCardGuiInput(ToolboxItemBinding binding, InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left &&
            mouseButton.Pressed &&
            IsOpen &&
            !IsDragging)
        {
            StartDragging(binding.Entry, GetViewport().GetMousePosition());
            GetViewport().SetInputAsHandled();
        }
    }

    private void StartDragging(FigureToolboxEntry entry, Vector2 screenPosition)
    {
        _draggingEntry = entry;
        _lastGhostHighlightState = null;
        _dragGhostSwatch.Color = Color.FromHtml(entry.AccentColorHex);
        _dragGhostIcon.Texture = _callbacks?.ResolveEntryTexture(entry);
        _dragGhostTitleLabel.Text = Loc.Get(entry.LocalizationNameKey);
        _dragGhostStatusLabel.Text = Loc.Get("toolbox.drag.cancel");
        _dragGhostPanel.AddThemeStyleboxOverride("panel", _ghostStyleDefault);
        _dragGhostStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        _dragGhostPanel.Visible = true;
        PositionDragGhost(screenPosition);

        _callbacks?.DragStarted(entry);
        _callbacks?.DragMoved(entry, screenPosition);
    }

    private void PositionDragGhost(Vector2 screenPosition)
    {
        if (_dragGhostPanel is null)
        {
            return;
        }

        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        Vector2 ghostSize = _dragGhostPanel.GetCombinedMinimumSize();
        float x = Math.Clamp(screenPosition.X + 16.0f, 8.0f, MathF.Max(8.0f, viewportSize.X - ghostSize.X - 8.0f));
        float y = Math.Clamp(screenPosition.Y + 12.0f, 8.0f, MathF.Max(8.0f, viewportSize.Y - ghostSize.Y - 8.0f));
        _dragGhostPanel.Position = new Vector2(x, y);
    }

    private void UpdatePanelHeightLimit()
    {
        if (_toolboxPanel is null || _scrollContainer is null)
        {
            return;
        }

        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        if (viewportSize.Y <= 0.0f)
        {
            return;
        }

        float chromeHeight = _headerRow is { Size.Y: > 0.0f }
            ? 26.0f + _headerRow.Size.Y
            : 76.0f;
        float desiredContentHeight = _itemsVBox is not null
            ? _itemsVBox.GetCombinedMinimumSize().Y
            : HudOverlayDockLayoutCalculator.DefaultToolboxContentHeight;

        ToolboxVerticalLayout layout = HudOverlayDockLayoutCalculator.ComputeFigureToolboxLayout(
            viewportSize.Y,
            _topObstacleBottom,
            _bottomObstacleTop,
            chromeHeight,
            desiredContentHeight);

        if (_appliedLayout is { } prev &&
            MathF.Abs(layout.TopOffset - prev.TopOffset) < 0.5f &&
            MathF.Abs(layout.BottomOffset - prev.BottomOffset) < 0.5f &&
            MathF.Abs(layout.ScrollMinHeight - prev.ScrollMinHeight) < 0.5f)
        {
            return;
        }

        _appliedLayout = layout;
        _scrollContainer.CustomMinimumSize = new Vector2(0.0f, layout.ScrollMinHeight);
        _toolboxPanel.OffsetTop = layout.TopOffset;
        _toolboxPanel.OffsetBottom = layout.BottomOffset;
    }

    private void RefreshEntryIcons()
    {
        if (_callbacks is null)
        {
            return;
        }

        foreach (ToolboxItemBinding binding in _itemBindings)
        {
            binding.IconRect.Texture = _callbacks.Value.ResolveEntryTexture(binding.Entry);
        }
    }

    private void SubscribeToThemeChanges()
    {
        if (_isThemeSubscribed) return;
        CivitasUiTheme.ThemeChanged += OnThemeChanged;
        _isThemeSubscribed = true;
    }

    private void UnsubscribeFromThemeChanges()
    {
        if (!_isThemeSubscribed) return;
        CivitasUiTheme.ThemeChanged -= OnThemeChanged;
        _isThemeSubscribed = false;
    }

    private void OnThemeChanged()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            Callable.From(ApplyActiveTheme).CallDeferred();
        }
    }

    private void ApplyActiveTheme()
    {
        if (_toolboxPanel is null || !IsInsideTree() || IsQueuedForDeletion()) return;
        _toolboxPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 8, bgOverride: CivitasUiTheme.ObsidianOverlay, cornerRadius: 6, shadowSize: 12));
        _titleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _subtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        _unitsGroupLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        _showcaseGroupLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        if (_sectionDivider is not null) _sectionDivider.Color = CivitasUiTheme.HairlineDivider;
        CivitasUiTheme.ApplyPillButtonTheme(_closeButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        foreach (ToolboxItemBinding binding in _itemBindings)
        {
            binding.NameLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
            binding.RoleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            binding.GripLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
            ApplyItemCardStyle(binding, binding.IsHovered);
        }

        _dragGhostTitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        _dragGhostStatusLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        _ghostStyleDefault = CreateGhostPanelStyle(CivitasUiTheme.CyanBorder);
        _ghostStyleValid = CreateGhostPanelStyle(new Color(0.20f, 0.90f, 0.56f, 0.92f));
        _ghostStyleReplace = CreateGhostPanelStyle(CivitasUiTheme.BrassBorderStrong);
        _ghostStyleInvalid = CreateGhostPanelStyle(new Color(0.96f, 0.34f, 0.28f, 0.92f));
        _lastGhostHighlightState = null;
    }

    private void SubscribeToLocalization()
    {
        ILocalizationService target = Loc;
        if (ReferenceEquals(_subscribedLocalization, target))
        {
            return;
        }

        UnsubscribeFromLocalization();
        _subscribedLocalization = target;
        _subscribedLocalization.LanguageChanged += OnLanguageChanged;
    }

    private void UnsubscribeFromLocalization()
    {
        if (_subscribedLocalization is not null)
        {
            _subscribedLocalization.LanguageChanged -= OnLanguageChanged;
            _subscribedLocalization = null;
        }
    }

    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        if (!IsInsideTree())
        {
            return;
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            ApplyLocalization();
            return;
        }

        Callable.From(ApplyLocalizationIfInsideTree).CallDeferred();
    }

    private void ApplyLocalizationIfInsideTree()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            ApplyLocalization();
        }
    }
}
#endif
