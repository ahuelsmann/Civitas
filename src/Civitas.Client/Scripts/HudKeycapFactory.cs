using System.Globalization;
using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal enum KeycapAccent
{
    Cyan,
    Amber,
}

internal enum KeycapPlacement
{
    Trailing,
    Leading,
}

/// <summary>
/// Reusable factory for glowing Obsidian-Slate + Cyan/Amber keyboard shortcut keycap pills
/// and keycap-equipped native <see cref="Button"/> controls.
/// </summary>
internal static class HudKeycapFactory
{
    private static readonly Dictionary<(string ThemeId, KeycapAccent Accent, bool IsActive, bool IsDisabled, int PadH, int PadV), StyleBoxFlat> StyleCache = [];
    private static readonly ConditionalWeakTable<Button, KeycapButtonBinding> ButtonBindings = [];
    private static readonly ConditionalWeakTable<PanelContainer, KeycapBadgeBinding> BadgeBindings = [];
    private static readonly ConditionalWeakTable<Label, HintLabelBinding> HintLabelBindings = [];

    private sealed class KeycapBadgeBinding
    {
        public required Label KeycapLabel { get; init; }
        public required KeycapAccent Accent { get; init; }
        public required bool IsActive { get; init; }
        public required string KeycapText { get; init; }
    }

    private sealed class HintLabelBinding
    {
        public required Label DescLabel { get; init; }
    }

    private sealed class KeycapButtonBinding
    {
        public required MarginContainer Margin { get; init; }
        public required Label ActionLabel { get; init; }
        public required PanelContainer KeycapBadge { get; init; }
        public required Label KeycapLabel { get; init; }
        public required KeycapAccent Accent { get; init; }
        public required int KeycapFontSize { get; init; }
        public bool IsActive { get; set; }
        public string LastActionText { get; set; } = string.Empty;
        public string LastKeycapText { get; set; } = string.Empty;
    }

    public static PanelContainer CreateKeycapBadge(
        string keycapText,
        KeycapAccent accent,
        bool isActive = false,
        int fontSize = 11,
        int? minWidthOverride = null) =>
        CreateKeycapBadgeInternal(keycapText, accent, isActive, fontSize, minWidthOverride, registerStandaloneBadge: true);

    private static PanelContainer CreateKeycapBadgeInternal(
        string keycapText,
        KeycapAccent accent,
        bool isActive,
        int fontSize,
        int? minWidthOverride,
        bool registerStandaloneBadge)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keycapText);

        var pill = new PanelContainer
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"Keycap_{keycapText}"),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(minWidthOverride ?? ResolveMinWidth(keycapText), 0.0f),
        };

        var label = new Label
        {
            Name = "KeycapText",
            Text = keycapText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeConstantOverride("outline_size", 1);

        pill.AddChild(label);
        ApplyKeycapBadgeStyle(pill, label, accent, isActive, isDisabled: false, keycapText);
        if (registerStandaloneBadge)
        {
            BadgeBindings.Add(pill, new KeycapBadgeBinding
            {
                KeycapLabel = label,
                Accent = accent,
                IsActive = isActive,
                KeycapText = keycapText,
            });
        }

        return pill;
    }

    public static Button CreateKeycapButton(
        string label,
        string keycapText,
        KeycapAccent accent,
        bool isActive = false,
        KeycapPlacement placement = KeycapPlacement.Trailing,
        int padH = 8,
        int padV = 3,
        int fontSize = 13,
        int keycapFontSize = 11,
        string? name = null,
        string? tooltipText = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(keycapText);

        var button = new Button
        {
            Text = string.Empty,
            ClipText = false,
        };

        if (!string.IsNullOrWhiteSpace(name))
        {
            button.Name = name;
        }

        if (!string.IsNullOrWhiteSpace(tooltipText))
        {
            button.TooltipText = tooltipText;
        }

        var margin = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", padH);
        margin.AddThemeConstantOverride("margin_right", padH);
        margin.AddThemeConstantOverride("margin_top", padV);
        margin.AddThemeConstantOverride("margin_bottom", padV);

        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 5);

        var actionLabel = new Label
        {
            Name = "ActionLabel",
            Text = label,
            Visible = !string.IsNullOrEmpty(label),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        actionLabel.AddThemeFontSizeOverride("font_size", fontSize);

        PanelContainer keycapBadge = CreateKeycapBadgeInternal(keycapText, accent, isActive, keycapFontSize, minWidthOverride: null, registerStandaloneBadge: false);
        var keycapLabel = keycapBadge.GetNode<Label>("KeycapText");

        if (placement == KeycapPlacement.Leading)
        {
            row.AddChild(keycapBadge);
            row.AddChild(actionLabel);
        }
        else
        {
            row.AddChild(actionLabel);
            row.AddChild(keycapBadge);
        }

        margin.AddChild(row);
        button.AddChild(margin);

        var binding = new KeycapButtonBinding
        {
            Margin = margin,
            ActionLabel = actionLabel,
            KeycapBadge = keycapBadge,
            KeycapLabel = keycapLabel,
            Accent = accent,
            KeycapFontSize = keycapFontSize,
            IsActive = isActive,
            LastActionText = label,
            LastKeycapText = keycapText,
        };
        ButtonBindings.Add(button, binding);

        margin.MinimumSizeChanged += () => SyncMinimumSize(button, margin);
        button.MouseEntered += () => RefreshButtonBinding(button, binding);
        button.MouseExited += () => RefreshButtonBinding(button, binding);
        button.ButtonDown += () => RefreshButtonBinding(button, binding);
        button.ButtonUp += () => RefreshButtonBinding(button, binding);

        SyncMinimumSize(button, margin);
        RefreshButtonBinding(button, binding);
        return button;
    }

    public static HBoxContainer CreateKeycapHint(
        string keycapText,
        string description,
        KeycapAccent accent,
        int fontSize = 12,
        int keycapFontSize = 11)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keycapText);
        ArgumentNullException.ThrowIfNull(description);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 4);

        PanelContainer badge = CreateKeycapBadge(keycapText, accent, isActive: false, fontSize: keycapFontSize);
        var descLabel = new Label
        {
            Name = "HintText",
            Text = description,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        descLabel.AddThemeFontSizeOverride("font_size", fontSize);
        descLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        HintLabelBindings.Add(descLabel, new HintLabelBinding { DescLabel = descLabel });

        row.AddChild(badge);
        row.AddChild(descLabel);
        return row;
    }

    public static void RefreshAllForActiveTheme()
    {
        StyleCache.Clear();

        foreach ((Button button, KeycapButtonBinding binding) in ButtonBindings)
        {
            if (GodotObject.IsInstanceValid(button) && !button.IsQueuedForDeletion())
            {
                RefreshButtonBinding(button, binding);
            }
        }

        foreach ((PanelContainer pill, KeycapBadgeBinding badge) in BadgeBindings)
        {
            if (GodotObject.IsInstanceValid(pill) && !pill.IsQueuedForDeletion() &&
                GodotObject.IsInstanceValid(badge.KeycapLabel))
            {
                ApplyKeycapBadgeStyle(pill, badge.KeycapLabel, badge.Accent, badge.IsActive, isDisabled: false, badge.KeycapText);
            }
        }

        foreach ((Label descLabel, HintLabelBinding _) in HintLabelBindings)
        {
            if (GodotObject.IsInstanceValid(descLabel) && !descLabel.IsQueuedForDeletion())
            {
                descLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
            }
        }
    }

    public static void SetKeycapHintText(HBoxContainer hintRow, string description)
    {
        ArgumentNullException.ThrowIfNull(hintRow);
        ArgumentNullException.ThrowIfNull(description);

        if (hintRow.GetNodeOrNull<Label>("HintText") is { } label)
        {
            label.Text = description;
        }
    }

    public static void SetButtonLabel(Button button, string label)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(label);

        if (!ButtonBindings.TryGetValue(button, out KeycapButtonBinding? binding))
        {
            button.Text = label;
            return;
        }

        if (string.Equals(binding.LastActionText, label, StringComparison.Ordinal))
        {
            return;
        }

        binding.LastActionText = label;
        binding.ActionLabel.Text = label;
        binding.ActionLabel.Visible = !string.IsNullOrEmpty(label);
        SyncMinimumSize(button, binding.Margin);
    }

    public static void SetKeycapText(Button button, string keycapText)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentException.ThrowIfNullOrWhiteSpace(keycapText);

        if (!ButtonBindings.TryGetValue(button, out KeycapButtonBinding? binding))
        {
            return;
        }

        if (string.Equals(binding.LastKeycapText, keycapText, StringComparison.Ordinal))
        {
            return;
        }

        binding.LastKeycapText = keycapText;
        binding.KeycapLabel.Text = keycapText;
        binding.KeycapBadge.CustomMinimumSize = new Vector2(ResolveMinWidth(keycapText), 0.0f);
        RefreshButtonBinding(button, binding);
        SyncMinimumSize(button, binding.Margin);
    }

    public static void SetButtonDisabled(Button button, bool disabled)
    {
        ArgumentNullException.ThrowIfNull(button);

        if (button.Disabled != disabled)
        {
            button.Disabled = disabled;
        }

        if (ButtonBindings.TryGetValue(button, out KeycapButtonBinding? binding))
        {
            RefreshButtonBinding(button, binding);
        }
    }

    public static void SyncButtonVisualState(Button button, bool isActive, int? padH = null, int? padV = null, int? fontSize = null)
    {
        ArgumentNullException.ThrowIfNull(button);

        if (!ButtonBindings.TryGetValue(button, out KeycapButtonBinding? binding))
        {
            return;
        }

        bool sizeChanged = false;
        if (padH.HasValue)
        {
            binding.Margin.AddThemeConstantOverride("margin_left", padH.Value);
            binding.Margin.AddThemeConstantOverride("margin_right", padH.Value);
            sizeChanged = true;
        }

        if (padV.HasValue)
        {
            binding.Margin.AddThemeConstantOverride("margin_top", padV.Value);
            binding.Margin.AddThemeConstantOverride("margin_bottom", padV.Value);
            sizeChanged = true;
        }

        if (fontSize.HasValue)
        {
            binding.ActionLabel.AddThemeFontSizeOverride("font_size", fontSize.Value);
            sizeChanged = true;
        }

        binding.IsActive = isActive;
        RefreshButtonBinding(button, binding);
        if (sizeChanged)
        {
            SyncMinimumSize(button, binding.Margin);
        }
    }

    private static void RefreshButtonBinding(Button button, KeycapButtonBinding binding)
    {
        bool disabled = button.Disabled;
        bool hoveredOrPressed = !disabled && (button.IsHovered() || button.ButtonPressed);
        bool glowActive = !disabled && (binding.IsActive || hoveredOrPressed);

        Color actionColor = disabled
            ? CivitasUiTheme.TextMuted
            : (binding.IsActive || hoveredOrPressed ? CivitasUiTheme.TextPrimary : CivitasUiTheme.TextSecondary);
        binding.ActionLabel.AddThemeColorOverride("font_color", actionColor);

        ApplyKeycapBadgeStyle(
            binding.KeycapBadge,
            binding.KeycapLabel,
            binding.Accent,
            glowActive,
            disabled,
            binding.LastKeycapText);
    }

    private static void ApplyKeycapBadgeStyle(
        PanelContainer pill,
        Label keyLabel,
        KeycapAccent accent,
        bool isActive,
        bool isDisabled,
        string keycapText)
    {
        int padH = keycapText.Length <= 1 ? 5 : 6;
        const int padV = 1;

        StyleBoxFlat style = GetOrCreateKeycapStyle(accent, isActive, isDisabled, padH, padV);
        pill.AddThemeStyleboxOverride("panel", style);

        KeycapPaletteColors colors = ResolveKeycapColors(accent);
        Color textColor = isDisabled
            ? CivitasUiTheme.TextMuted
            : (isActive ? colors.TextActive : colors.Text);

        keyLabel.AddThemeColorOverride("font_color", textColor);
        keyLabel.AddThemeColorOverride("font_outline_color", colors.Outline);
    }

    private static KeycapPaletteColors ResolveKeycapColors(KeycapAccent accent) =>
        accent == KeycapAccent.Amber
            ? CivitasUiTheme.ActivePalette.SecondaryKeycap
            : CivitasUiTheme.ActivePalette.PrimaryKeycap;

    private static StyleBoxFlat GetOrCreateKeycapStyle(
        KeycapAccent accent,
        bool isActive,
        bool isDisabled,
        int padH,
        int padV)
    {
        string themeId = CivitasUiTheme.ActiveThemeId;
        var key = (themeId, accent, isActive, isDisabled, padH, padV);
        if (StyleCache.TryGetValue(key, out StyleBoxFlat? cached))
        {
            return cached;
        }

        KeycapPaletteColors colors = ResolveKeycapColors(accent);
        Color bg = isDisabled ? colors.FillDisabled : (isActive ? colors.FillActive : colors.Fill);
        Color border = isDisabled ? colors.BorderDisabled : (isActive ? colors.BorderActive : colors.Border);
        Color glow = isDisabled ? Colors.Transparent : (isActive ? colors.GlowActive : colors.Glow);
        int shadowSize = isDisabled || glow.A <= 0.01f ? 0 : (isActive ? 5 : 3);

        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            ShadowColor = glow,
            ShadowSize = shadowSize,
            ShadowOffset = Vector2.Zero,
        };

        StyleCache[key] = style;
        return style;
    }

    private static int ResolveMinWidth(string keycapText) =>
        keycapText.Length switch
        {
            <= 1 => 18,
            2 => 24,
            3 => 30,
            _ => 40,
        };

    private static void SyncMinimumSize(Button button, MarginContainer margin)
    {
        Vector2 combined = margin.GetCombinedMinimumSize();
        if (button.CustomMinimumSize != combined)
        {
            button.CustomMinimumSize = combined;
        }
    }
}
