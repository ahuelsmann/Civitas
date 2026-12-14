namespace Civitas.Core.Catalogs;

internal static class CatalogCollectionHelper
{
    public static IReadOnlyList<string> CopyReadOnly(IEnumerable<string>? source)
    {
        if (source is null)
        {
            return Array.Empty<string>();
        }

        var list = new List<string>();
        foreach (string item in source)
        {
            list.Add(item);
        }

        return list.Count == 0 ? Array.Empty<string>() : list.AsReadOnly();
    }
}
