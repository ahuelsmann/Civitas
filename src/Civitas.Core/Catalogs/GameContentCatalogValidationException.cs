namespace Civitas.Core.Catalogs;

/// <summary>
/// Exception thrown when an <see cref="IGameContentCatalog"/> fails strict fail-closed validation.
/// </summary>
public sealed class GameContentCatalogValidationException : Exception
{
    /// <summary>
    /// Initializes a new instance of <see cref="GameContentCatalogValidationException"/>.
    /// </summary>
    public GameContentCatalogValidationException()
        : base("Game content catalog validation failed.")
    {
        Errors = Array.Empty<string>();
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GameContentCatalogValidationException"/> with a message.
    /// </summary>
    public GameContentCatalogValidationException(string message)
        : base(message)
    {
        Errors = string.IsNullOrWhiteSpace(message) ? Array.Empty<string>() : [message];
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GameContentCatalogValidationException"/> with a message and inner exception.
    /// </summary>
    public GameContentCatalogValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        Errors = string.IsNullOrWhiteSpace(message) ? Array.Empty<string>() : [message];
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GameContentCatalogValidationException"/> from collected validation <paramref name="errors"/>.
    /// </summary>
    public GameContentCatalogValidationException(IReadOnlyList<string> errors)
        : base(FormatMessage(errors))
    {
        Errors = CatalogCollectionHelper.CopyReadOnly(errors);
    }

    /// <summary>
    /// Initializes a new instance of <see cref="GameContentCatalogValidationException"/> with a custom <paramref name="message"/> and <paramref name="errors"/>.
    /// </summary>
    public GameContentCatalogValidationException(string message, IReadOnlyList<string> errors)
        : base(message)
    {
        Errors = CatalogCollectionHelper.CopyReadOnly(errors);
    }

    /// <summary>Gets all collected catalog validation errors.</summary>
    public IReadOnlyList<string> Errors { get; }

    private static string FormatMessage(IReadOnlyList<string>? errors)
    {
        if (errors is null || errors.Count == 0)
        {
            return "Game content catalog validation failed.";
        }

        return $"Game content catalog validation failed with {errors.Count} error(s): {string.Join("; ", errors)}";
    }
}
