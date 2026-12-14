namespace Civitas.Application.UndoRedo;

/// <summary>
/// Represents a single reversible in-turn gameplay command executed through <see cref="IUndoRedoService"/>.
/// </summary>
public interface IGameCommand
{
    /// <summary>Gets the localization key describing this command (for example <c>undo.action.build_road</c>).</summary>
    string ActionKey { get; }

    /// <summary>Gets optional arguments formatted into <see cref="ActionKey"/> when displaying Undo/Redo labels.</summary>
    IReadOnlyList<object> ActionArgs { get; }

    /// <summary>Executes (or re-applies during Redo) this command, returning <see langword="true"/> if state mutated.</summary>
    bool Execute();

    /// <summary>Reverts the state mutation performed by <see cref="Execute"/>.</summary>
    void Undo();
}
