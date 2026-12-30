namespace Civitas.Rendering.Contracts.Assets;

/// <summary>
/// Enforces the permanent Zero Procedural Placeholders and Asset Provenance quality gate.
/// </summary>
public static class AssetManifestValidator
{
    private static readonly string[] AllowedExtensions = [".glb", ".png", ".jpg"];

    public static AssetValidationResult ValidateSingle(TileAssetDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        var errors = new List<string>();
        ValidateDescriptor(descriptor, errors);
        return new AssetValidationResult(errors.Count == 0, errors);
    }

    public static AssetValidationResult Validate(IEnumerable<TileAssetDescriptor> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);

        var errors = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;

        foreach (TileAssetDescriptor? descriptor in descriptors)
        {
            count++;
            if (descriptor is null)
            {
                errors.Add($"Asset entry at index {count - 1} is null.");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(descriptor.AssetId) && !seenIds.Add(descriptor.AssetId))
            {
                errors.Add($"Duplicate AssetId '{descriptor.AssetId}' detected in asset manifest.");
            }

            ValidateDescriptor(descriptor, errors);
        }

        if (count == 0)
        {
            errors.Add("Asset manifest must contain at least one registered asset descriptor.");
        }

        return new AssetValidationResult(errors.Count == 0, errors);
    }

    private static void ValidateDescriptor(TileAssetDescriptor descriptor, List<string> errors)
    {
        string label = string.IsNullOrWhiteSpace(descriptor.AssetId) ? "<unnamed>" : descriptor.AssetId;

        if (string.IsNullOrWhiteSpace(descriptor.AssetId))
        {
            errors.Add("AssetId must not be empty.");
        }

        if (descriptor.IsProceduralPlaceholder)
        {
            errors.Add($"Asset '{label}' violates the Zero Procedural Placeholders gate (IsProceduralPlaceholder == true).");
        }

        if (string.IsNullOrWhiteSpace(descriptor.RelativePath))
        {
            errors.Add($"Asset '{label}' must specify a non-empty .glb, .png, or .jpg RelativePath.");
        }
        else
        {
            if (descriptor.RelativePath.Contains("..", StringComparison.Ordinal))
            {
                errors.Add($"Asset '{label}' RelativePath '{descriptor.RelativePath}' must not contain parent-directory traversal ('..').");
            }

            string extension = Path.GetExtension(descriptor.RelativePath);
            bool hasAllowedExtension = AllowedExtensions.Any(
                ext => string.Equals(extension, ext, StringComparison.OrdinalIgnoreCase));
            if (!hasAllowedExtension)
            {
                errors.Add($"Asset '{label}' RelativePath '{descriptor.RelativePath}' must end with .glb, .png, or .jpg.");
            }
        }

        if (descriptor.Provenance is null)
        {
            errors.Add($"Asset '{label}' must include AssetProvenance metadata.");
            return;
        }

        if (string.IsNullOrWhiteSpace(descriptor.Provenance.SourceName))
        {
            errors.Add($"Asset '{label}' provenance SourceName must not be empty.");
        }

        if (string.IsNullOrWhiteSpace(descriptor.Provenance.Author))
        {
            errors.Add($"Asset '{label}' provenance Author must not be empty.");
        }

        if (descriptor.Provenance.License is not (AssetLicenseKind.Cc0PublicDomain or AssetLicenseKind.AuthoredOriginal))
        {
            errors.Add($"Asset '{label}' must declare a verified CC0 1.0 or AuthoredOriginal license (found '{descriptor.Provenance.License}').");
        }
    }
}
