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
    // Cyan Glow Palette (#38BDF8 border, #E0F9FF text, #092238 fill, #22D3EE soft glow)
    private static readonly Color CyanFill = Color.FromHtml("#092238") with { A = 0.96f };
    private static readonly Color CyanFillActive = Color.FromHtml("#103D63") with { A = 0.98f };
    private static readonly Color CyanFillDisabled = Color.FromHtml("#061523") with { A = 0.68f };
    private static readonly Color CyanBorder = Color.FromHtml("#38BDF8");
    private static readonly Color CyanBorderActive = Color.FromHtml("#7DD3FC");
    private static readonly Color CyanBorderDisabled = Color.FromHtml("#38BDF8") with { A = 0.24f };
    private static readonly Color CyanText = Color.FromHtml("#E0F9FF");
    private static readonly Color CyanTextActive = Color.FromHtml("#F4FCFF");
    private static readonly Color CyanOutline = Color.FromHtml("#04101C");
    private static readonly Color CyanGlow = Color.FromHtml("#22D3EE") with { A = 0.48f };
    private static readonly Color CyanGlowActive = Color.FromHtml("#22D3EE") with { A = 0.84f };

    // Amber / Brass Glow Palette (#FBBF24 border, #FEF3C7 text, #2A1D08 fill, #F59E0B soft glow)
    private static readonly Color AmberFill = Color.FromHtml("#2A1D08") with { A = 0.96f };
    private static readonly Color AmberFillActive = Color.FromHtml("#4A310B") with { A = 0.98f };
    private static readonly Color AmberFillDisabled = Color.FromHtml("#191205") with { A = 0.68f };
    private static readonly Color AmberBorder = Color.FromHtml("#FBBF24");
    private static readonly Color AmberBorderActive = Color.FromHtml("#FDE68A");
    private static readonly Color AmberBorderDisabled = Color.FromHtml("#FBBF24") with { A = 0.24f };
    private static readonly Color AmberText = Color.FromHtml("#FEF3C7");
    private static readonly Color AmberTextActive = Color.FromHtml("#FFFBEB");
    private static readonly Color AmberOutline = Color.FromHtml("#170E02");
    private static readonly Color AmberGlow = Color.FromHtml("#F59E0B") with { A = 0.50f };
    private static readonly Color AmberGlowActive = Color.FromHtml("#F59E0B") with { A = 0.85f };

    private static readonly Dictionary<(KeycapAccent Accent, bool IsActive, bool IsDisabled, int PadH, int PadV), StyleBoxFlat> StyleCache = [];
    private static readonly ConditionalWeakTable<Button, KeycapButtonBinding> ButtonBindings = [];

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
        int fontSize = 13,
        int? minWidthOverride = null)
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
        return pill;
    }

    public static Button CreateKeycapButton(
        string label,
        string keycapText,
        KeycapAccent accent,
        bool isActive = false,
        KeycapPlacement placement = KeycapPlacement.Trailing,
        int padH = 11,
        int padV = 5,
        int fontSize = 15,
        int keycapFontSize = 13,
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

        PanelContainer keycapBadge = CreateKeycapBadge(keycapText, accent, isActive, keycapFontSize);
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
        int fontSize = 14,
        int keycapFontSize = 12)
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

        row.AddChild(badge);
        row.AddChild(descLabel);
        return row;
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

        Color textColor = isDisabled
            ? CivitasUiTheme.TextMuted
            : accent == KeycapAccent.Amber
                ? (isActive ? AmberTextActive : AmberText)
                : (isActive ? CyanTextActive : CyanText);
        Color outlineColor = accent == KeycapAccent.Amber ? AmberOutline : CyanOutline;

        keyLabel.AddThemeColorOverride("font_color", textColor);
        keyLabel.AddThemeColorOverride("font_outline_color", outlineColor);
    }

    private static StyleBoxFlat GetOrCreateKeycapStyle(
        KeycapAccent accent,
        bool isActive,
        bool isDisabled,
        int padH,
        int padV)
    {
        var key = (accent, isActive, isDisabled, padH, padV);
        if (StyleCache.TryGetValue(key, out StyleBoxFlat? cached))
        {
            return cached;
        }

        Color bg;
        Color border;
        Color glow;
        int shadowSize;

        if (accent == KeycapAccent.Amber)
        {
            bg = isDisabled ? AmberFillDisabled : (isActive ? AmberFillActive : AmberFill);
            border = isDisabled ? AmberBorderDisabled : (isActive ? AmberBorderActive : AmberBorder);
            glow = isDisabled ? Colors.Transparent : (isActive ? AmberGlowActive : AmberGlow);
            shadowSize = isDisabled ? 0 : (isActive ? 6 : 4);
        }
        else
        {
            bg = isDisabled ? CyanFillDisabled : (isActive ? CyanFillActive : CyanFill);
            border = isDisabled ? CyanBorderDisabled : (isActive ? CyanBorderActive : CyanBorder);
            glow = isDisabled ? Colors.Transparent : (isActive ? CyanGlowActive : CyanGlow);
            shadowSize = isDisabled ? 0 : (isActive ? 6 : 4);
        }

        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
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
            <= 1 => 22,
            2 => 28,
            3 => 36,
            _ => 48,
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
