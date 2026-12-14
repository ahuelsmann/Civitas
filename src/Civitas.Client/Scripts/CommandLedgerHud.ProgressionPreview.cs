using System.Globalization;
using System.Text;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Progression;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void BuildProgressionPreviewPanel()
    {
        _progressionPreviewPanel = new PanelContainer
        {
            Name = "ProgressionDecisionPreviewPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _progressionPreviewPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 14, marginV: 10));

        var previewVbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        previewVbox.AddThemeConstantOverride("separation", 6);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 10);

        _progressionPreviewTitleLabel = new Label
        {
            Text = Loc.Get("hud.ledger.preview_placeholder"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewTitleLabel.AddThemeFontSizeOverride("font_size", 17);
        _progressionPreviewTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _progressionPreviewBadgeLabel = new Label
        {
            Text = "[--]",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewBadgeLabel.AddThemeFontSizeOverride("font_size", 15);
        _progressionPreviewBadgeLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        _progressionUnlockButton = new Button
        {
            Name = "UnlockProgressionNodeButton",
            Text = Loc.Get("hud.ledger.unlock_node"),
            Disabled = true,
            TooltipText = Loc.Get("hud.ledger.unlock_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_progressionUnlockButton, isActive: false, brassAccent: true, padH: 14, padV: 6, fontSize: 15);
        _progressionUnlockButton.Pressed += OnUnlockProgressionNodePressed;

        headerRow.AddChild(_progressionPreviewTitleLabel);
        headerRow.AddChild(_progressionPreviewBadgeLabel);
        headerRow.AddChild(_progressionUnlockButton);

        _progressionPreviewImpactLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _progressionPreviewImpactLabel.AddThemeFontSizeOverride("font_size", 15);
        _progressionPreviewImpactLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        previewVbox.AddChild(headerRow);
        previewVbox.AddChild(_progressionPreviewImpactLabel);
        _progressionPreviewPanel.AddChild(previewVbox);
    }

    private void OnLedgerTreeItemSelected()
    {
        if (_activeLedgerTab != LedgerTabKind.Trees)
        {
            return;
        }

        TreeItem? selected = _ledgerTree.GetSelected();
        if (selected is not null && _treeRowNodeIds.TryGetValue(selected, out string? nodeId))
        {
            _selectedProgressionNodeId = nodeId;
            UpdateProgressionPreviewPanel();
        }
    }

    private void OnUnlockProgressionNodePressed()
    {
        if (_selectedProgressionNodeId is { } nodeId)
        {
            _callbacks?.UnlockProgressionNode(nodeId);
        }
    }

    private void UpdateProgressionPreviewPanel()
    {
        if (_progressionPreviewPanel is null)
        {
            return;
        }

        if (_activeLedgerTab != LedgerTabKind.Trees ||
            _progressionState is null ||
            string.IsNullOrWhiteSpace(_selectedProgressionNodeId) ||
            !_progressionState.Graph.Contains(_selectedProgressionNodeId))
        {
            _progressionPreviewPanel.Visible = false;
            return;
        }

        ProgressionDecisionPreview preview = _progressionState.PreviewUnlock(_selectedProgressionNodeId);
        ProgressionNode node = preview.TargetNode;

        _progressionPreviewPanel.Visible = true;
        _progressionPreviewTitleLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{node.Tree.GetDisplayName()} · {node.Era.GetDisplayName()} — {Loc.GetProgressionNodeName(node)} ({node.CreditCost} Cr)");
        _progressionPreviewBadgeLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"[{preview.Status.GetBadgeLabel()}]");
        _progressionPreviewBadgeLabel.AddThemeColorOverride("font_color", GetStatusBadgeColor(preview.Status));

        _progressionUnlockButton.Text = preview.Status == ProgressionNodeStatus.Unlocked
            ? Loc.Get("hud.ledger.unlocked")
            : Loc.Format("hud.ledger.unlock_cost", node.CreditCost);
        _progressionUnlockButton.TooltipText = Loc.Get("hud.ledger.unlock_tooltip");
        _progressionUnlockButton.Disabled = !preview.CanUnlock;

        var impactBuilder = new StringBuilder();
        if (preview.Status == ProgressionNodeStatus.Unlocked)
        {
            impactBuilder.Append("Status: Unlocked & Active  |  ");
            impactBuilder.Append(Loc.GetProgressionNodeSummary(node));
        }
        else if (preview.Status.IsForbidden())
        {
            impactBuilder.Append("Status: Permanently Forbidden  |  Blocked By: ");
            AppendNodeListOrNone(impactBuilder, preview.BlockingUnlockedNodes, "Conflicting Choice");
            impactBuilder.Append('\n');
            impactBuilder.Append(Loc.GetProgressionNodeSummary(node));
        }
        else
        {
            impactBuilder.Append("Direct Branch Locks: ");
            AppendNodeListOrNone(impactBuilder, preview.DirectBranchLocks, "None (Open Branch)");
            impactBuilder.Append("  |  Cross-Tree Forbids: ");
            AppendNodeListOrNone(impactBuilder, preview.CrossTreeForbiddenNodes, "None");
            AppendSplitCrossTreeUnlockPreview(impactBuilder, preview.CrossTreeUnlockedNodes, preview.CreditsAfterUnlock);

            if (preview.CrossTreeConditionalNodes.Count > 0)
            {
                impactBuilder.Append('\n');
                impactBuilder.Append("Cross-Tree Conditional Paths: ");
                AppendConditionalCrossTreePreview(impactBuilder, _progressionState, node.Id, preview.CrossTreeConditionalNodes);
            }

            if (preview.MissingPrerequisites.Count > 0)
            {
                impactBuilder.Append('\n');
                impactBuilder.Append("Missing Prerequisites: ");
                AppendNodeListOrNone(impactBuilder, preview.MissingPrerequisites, "None");
            }
        }

        _progressionPreviewImpactLabel.Text = impactBuilder.ToString();
    }

    private void AppendSplitCrossTreeUnlockPreview(
        StringBuilder sb,
        IReadOnlyList<ProgressionNode> nodes,
        int creditsAfterUnlock)
    {
        var affordable = new List<ProgressionNode>();
        var creditGated = new List<ProgressionNode>();
        for (int i = 0; i < nodes.Count; i++)
        {
            ProgressionNode candidate = nodes[i];
            if (creditsAfterUnlock >= candidate.CreditCost)
            {
                affordable.Add(candidate);
            }
            else
            {
                creditGated.Add(candidate);
            }
        }

        sb.Append("  |  Cross-Tree Unlocks Now: ");
        AppendNodeListOrNone(sb, affordable, "None");

        if (creditGated.Count > 0)
        {
            sb.Append('\n');
            sb.Append("Cross-Tree Credit-Locked (Prereqs Met): ");
            for (int i = 0; i < creditGated.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                ProgressionNode candidate = creditGated[i];
                sb.Append(string.Create(CultureInfo.InvariantCulture, $"{Loc.GetProgressionNodeName(candidate)} (needs {candidate.CreditCost} Cr)"));
            }
        }
    }

    private void AppendConditionalCrossTreePreview(
        StringBuilder sb,
        ProgressionState progression,
        string sourceNodeId,
        IReadOnlyList<ProgressionNode> nodes)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append("; ");
            }

            ProgressionNode candidate = nodes[i];
            sb.Append(Loc.GetProgressionNodeName(candidate));
            sb.Append(" (also needs ");
            bool firstReq = true;
            foreach (string reqId in candidate.RequiresNodeIds)
            {
                if (string.Equals(reqId, sourceNodeId, StringComparison.Ordinal) || progression.IsUnlocked(reqId))
                {
                    continue;
                }

                if (!firstReq)
                {
                    sb.Append(", ");
                }

                sb.Append(Loc.GetProgressionNodeName(progression.Graph.GetNode(reqId)));
                firstReq = false;
            }

            sb.Append(')');
        }
    }

    private void AppendNodeListOrNone(StringBuilder sb, IReadOnlyList<ProgressionNode> nodes, string emptyText)
    {
        if (nodes.Count == 0)
        {
            sb.Append(emptyText);
            return;
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.Append(Loc.GetProgressionNodeName(nodes[i]));
        }
    }

    private static Color GetStatusBadgeColor(ProgressionNodeStatus status) =>
        status switch
        {
            ProgressionNodeStatus.Unlocked => CivitasUiTheme.FoodAccent,
            ProgressionNodeStatus.Available => CivitasUiTheme.CyanAccent,
            ProgressionNodeStatus.InsufficientCredits => CivitasUiTheme.BrassAccent,
            ProgressionNodeStatus.ForbiddenByExclusiveBranch or ProgressionNodeStatus.ForbiddenByCrossTreeConstraint =>
                new Color(0.95f, 0.42f, 0.36f, 1.0f),
            _ => CivitasUiTheme.TextSecondary,
        };
}
