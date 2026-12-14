namespace Civitas.Application.UndoRedo;

/// <summary>
/// Centralized multi-scale command history service supporting bounded Undo/Redo,
/// fail-safe rollback on command failure, localized action labels, and exploit-safe checkpoints.
/// </summary>
public interface IUndoRedoService
{
    /// <summary>Gets the maximum number of reversible steps retained in the Undo stack.</summary>
    int MaxHistoryDepth { get; }

    /// <summary>Gets or sets whether newly revealing unexplored Fog-of-War tiles clears the history stack.</summary>
    bool ClearOnFogReveal { get; set; }

    /// <summary>Gets whether at least one command can currently be undone.</summary>
    bool CanUndo { get; }

    /// <summary>Gets whether at least one undone command can currently be redone.</summary>
    bool CanRedo { get; }

    /// <summary>Gets the current number of commands in the Undo stack.</summary>
    int UndoCount { get; }

    /// <summary>Gets the current number of commands in the Redo stack.</summary>
    int RedoCount { get; }

    /// <summary>Gets the localized human-readable label of the next command to undo, or <see langword="null"/>.</summary>
    string? NextUndoLabel { get; }

    /// <summary>Gets the localized human-readable label of the next command to redo, or <see langword="null"/>.</summary>
    string? NextRedoLabel { get; }

    /// <summary>Raised whenever Undo/Redo stacks or availability change.</summary>
    event EventHandler? HistoryChanged;

    /// <summary>
    /// Executes <paramref name="command"/> and pushes it onto the Undo stack if it succeeds.
    /// Clears the Redo stack on success, and leaves history unchanged if <paramref name="command"/> returns <see langword="false"/> or throws.
    /// </summary>
    bool Execute(IGameCommand command);

    /// <summary>Reverts the most recent command and pushes it onto the Redo stack.</summary>
    bool Undo();

    /// <summary>Re-executes the most recently undone command and pushes it back onto the Undo stack.</summary>
    bool Redo();

    /// <summary>Clears both Undo and Redo history (for example on End Turn, Load, New Game, or Fog reveal).</summary>
    void Clear(string? reason = null);
}
