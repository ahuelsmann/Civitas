#if DEBUG
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

public partial class FigureToolboxOverlay
{
    private void BuildToolboxPanel()
    {
        _toolboxPanel = new PanelContainer
        {
            Name = "FigureToolboxPanel",
            Visible = false,
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = -(PanelWidth + HudOverlayDockLayoutCalculator.PanelEdgeMargin),
            OffsetRight = -HudOverlayDockLayoutCalculator.PanelEdgeMargin,
            OffsetTop = HudOverlayDockLayoutCalculator.DefaultToolboxTopOffset,
            CustomMinimumSize = new Vector2(PanelWidth, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _toolboxPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorder,
                marginH: 8,
                marginV: 8,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 6,
                shadowSize: 12));

        var outerVBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        outerVBox.AddThemeConstantOverride("separation", 5);

        _headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _headerRow.AddThemeConstantOverride("separation", 5);

        var titleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        titleCol.AddThemeConstantOverride("separation", 1);

        _titleLabel = new Label
        {
            Name = "FigureToolboxTitle",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 14);
        _titleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _subtitleLabel = new Label
        {
            Name = "FigureToolboxSubtitle",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _subtitleLabel.AddThemeFontSizeOverride("font_size", 11);
        _subtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        titleCol.AddChild(_titleLabel);
        titleCol.AddChild(_subtitleLabel);

        _closeButton = HudKeycapFactory.CreateKeycapButton(
            string.Empty,
            "T",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "FigureToolboxCloseButton");
        CivitasUiTheme.ApplyPillButtonTheme(_closeButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        _closeButton.Pressed += Close;

        _headerRow.AddChild(titleCol);
        _headerRow.AddChild(_closeButton);
        outerVBox.AddChild(_headerRow);

        _scrollContainer = new ScrollContainer
        {
            Name = "FigureToolboxScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };

        _itemsVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _itemsVBox.AddThemeConstantOverride("separation", 5);

        _planetSectionsBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _planetSectionsBox.AddThemeConstantOverride("separation", 5);

        _unitsGroupLabel = CreateSectionHeader("UnitsHeader");
        _planetSectionsBox.AddChild(_unitsGroupLabel);
        foreach (FigureToolboxEntry entry in FigureToolboxCatalog.StandardUnitEntries)
        {
            _planetSectionsBox.AddChild(CreateFigureCard(entry));
        }

        _sectionDivider = new ColorRect
        {
            CustomMinimumSize = new Vector2(0.0f, 1.0f),
            Color = CivitasUiTheme.HairlineDivider,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _planetSectionsBox.AddChild(_sectionDivider);

        _showcaseGroupLabel = CreateSectionHeader("ShowcaseHeader");
        _planetSectionsBox.AddChild(_showcaseGroupLabel);
        foreach (FigureToolboxEntry entry in FigureToolboxCatalog.ShowcaseEntries)
        {
            _planetSectionsBox.AddChild(CreateFigureCard(entry));
        }

        _spaceSectionBox = new VBoxContainer
        {
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _spaceSectionBox.AddThemeConstantOverride("separation", 5);

        _spaceGroupLabel = CreateSectionHeader("SpaceHeader");
        _spaceSectionBox.AddChild(_spaceGroupLabel);
        foreach (FigureToolboxEntry entry in FigureToolboxCatalog.SpaceUnitEntries)
        {
            _spaceSectionBox.AddChild(CreateFigureCard(entry));
        }

        _itemsVBox.AddChild(_planetSectionsBox);
        _itemsVBox.AddChild(_spaceSectionBox);

        _scrollContainer.AddChild(_itemsVBox);
        outerVBox.AddChild(_scrollContainer);
        _toolboxPanel.AddChild(outerVBox);
    }

    private static Label CreateSectionHeader(string name)
    {
        var label = new Label
        {
            Name = name,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 11);
        label.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        return label;
    }

    private PanelContainer CreateFigureCard(FigureToolboxEntry entry)
    {
        Color swatchColor = Color.FromHtml(entry.AccentColorHex);
        var card = new PanelContainer
        {
            Name = $"ToolboxItem_{entry.Id}",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = true,
            MouseDefaultCursorShape = Control.CursorShape.Drag,
        };

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 6);

        var swatch = new ColorRect
        {
            CustomMinimumSize = new Vector2(3.0f, 28.0f),
            Color = swatchColor,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };

        var iconRect = new TextureRect
        {
            CustomMinimumSize = new Vector2(28.0f, 28.0f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        textCol.AddThemeConstantOverride("separation", 0);

        var nameLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 12);
        nameLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var roleLabel = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        roleLabel.AddThemeFontSizeOverride("font_size", 11);
        roleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        textCol.AddChild(nameLabel);
        textCol.AddChild(roleLabel);

        var gripLabel = new Label
        {
            Text = "::",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        gripLabel.AddThemeFontSizeOverride("font_size", 12);
        gripLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        row.AddChild(swatch);
        row.AddChild(iconRect);
        row.AddChild(textCol);
        row.AddChild(gripLabel);
        card.AddChild(row);

        var binding = new ToolboxItemBinding
        {
            Entry = entry,
            Card = card,
            SwatchColor = swatchColor,
            IconRect = iconRect,
            NameLabel = nameLabel,
            RoleLabel = roleLabel,
            GripLabel = gripLabel,
        };
        ApplyItemCardStyle(binding, hovered: false);

        card.MouseEntered += () =>
        {
            binding.IsHovered = true;
            ApplyItemCardStyle(binding, hovered: true);
        };
        card.MouseExited += () =>
        {
            binding.IsHovered = false;
            ApplyItemCardStyle(binding, hovered: false);
        };
        card.GuiInput += @event => OnItemCardGuiInput(binding, @event);

        _itemBindings.Add(binding);
        return card;
    }

    private static void ApplyItemCardStyle(ToolboxItemBinding binding, bool hovered)
    {
        Color bg = hovered ? CivitasUiTheme.ObsidianButtonHover : CivitasUiTheme.ObsidianButton;
        Color border = hovered
            ? binding.SwatchColor with { A = 0.85f }
            : CivitasUiTheme.CyanBorder with { A = 0.30f };
        binding.Card.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateButtonBox(bg, border, padH: 7, padV: 5, cornerRadius: 5));
    }

    private void BuildDragGhost()
    {
        _ghostStyleDefault = CreateGhostPanelStyle(CivitasUiTheme.CyanBorder);
        _ghostStyleValid = CreateGhostPanelStyle(new Color(0.20f, 0.90f, 0.56f, 0.92f));
        _ghostStyleReplace = CreateGhostPanelStyle(CivitasUiTheme.BrassBorderStrong);
        _ghostStyleInvalid = CreateGhostPanelStyle(new Color(0.96f, 0.34f, 0.28f, 0.92f));

        _dragGhostPanel = new PanelContainer
        {
            Name = "FigureDragGhostBadge",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(216.0f, 0.0f),
        };
        _dragGhostPanel.AddThemeStyleboxOverride("panel", _ghostStyleDefault);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);

        _dragGhostSwatch = new ColorRect
        {
            CustomMinimumSize = new Vector2(4.0f, 32.0f),
            Color = CivitasUiTheme.CyanAccent,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };

        _dragGhostIcon = new TextureRect
        {
            CustomMinimumSize = new Vector2(30.0f, 30.0f),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };

        var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        col.AddThemeConstantOverride("separation", 1);

        _dragGhostTitleLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _dragGhostTitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _dragGhostTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _dragGhostStatusLabel = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        _dragGhostStatusLabel.AddThemeFontSizeOverride("font_size", 11);
        _dragGhostStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        col.AddChild(_dragGhostTitleLabel);
        col.AddChild(_dragGhostStatusLabel);
        row.AddChild(_dragGhostSwatch);
        row.AddChild(_dragGhostIcon);
        row.AddChild(col);
        _dragGhostPanel.AddChild(row);
    }

    private static StyleBoxFlat CreateGhostPanelStyle(Color borderColor) =>
        CivitasUiTheme.CreateGlassPanelStyle(
            borderColor,
            marginH: 10,
            marginV: 7,
            bgOverride: CivitasUiTheme.ObsidianOverlay,
            cornerRadius: 6,
            borderWidth: 1,
            shadowSize: 12);

    private void ApplyLocalization()
    {
        if (_overlayRoot is null)
        {
            return;
        }

        _titleLabel.Text = Loc.Get("toolbox.title");
        _subtitleLabel.Text = Loc.Get("toolbox.subtitle");
        HudKeycapFactory.SetButtonLabel(_closeButton, Loc.Get("toolbox.close"));
        _closeButton.TooltipText = Loc.Get("toolbox.close_tooltip");
        _unitsGroupLabel.Text = Loc.Get("toolbox.group.units");
        _showcaseGroupLabel.Text = Loc.Get("toolbox.group.showcase");
        _spaceGroupLabel.Text = Loc.Get("toolbox.group.space");

        foreach (ToolboxItemBinding binding in _itemBindings)
        {
            binding.NameLabel.Text = Loc.Get(binding.Entry.LocalizationNameKey);
            binding.RoleLabel.Text = Loc.Get(binding.Entry.LocalizationRoleKey);
            binding.Card.TooltipText = $"{binding.NameLabel.Text} — {binding.RoleLabel.Text}";
        }

        if (_draggingEntry is not null)
        {
            _dragGhostTitleLabel.Text = Loc.Get(_draggingEntry.LocalizationNameKey);
        }
    }
}
#endif
