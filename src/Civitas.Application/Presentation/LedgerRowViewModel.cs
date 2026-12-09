using Civitas.Core.Progression;

namespace Civitas.Application.Presentation;

/// <summary>
/// Engine-free row presentation DTO rendered inside the <c>F1</c>–<c>F7</c> Command Ledger tree.
/// </summary>
public readonly record struct LedgerRowViewModel(
    string Category,
    string Item,
    string Location,
    string Status,
    string? ProgressionNodeId = null,
    ProgressionNodeStatus? NodeStatus = null);
