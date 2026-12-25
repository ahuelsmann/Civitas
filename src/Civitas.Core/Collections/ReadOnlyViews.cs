using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Civitas.Core;

internal sealed class ReadOnlyListView<T>(IReadOnlyList<T> source) : IReadOnlyList<T>
{
    public int Count => source.Count;

    public T this[int index] => source[index];

    public IEnumerator<T> GetEnumerator() => source.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class ReadOnlyDictionaryView<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> source)
    : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    public int Count => source.Count;

    public IEnumerable<TKey> Keys => EnumerateKeys();

    public IEnumerable<TValue> Values => EnumerateValues();

    public TValue this[TKey key] => source[key];

    public bool ContainsKey(TKey key) => source.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) =>
        source.TryGetValue(key, out value);

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => source.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private IEnumerable<TKey> EnumerateKeys()
    {
        foreach (KeyValuePair<TKey, TValue> entry in source)
        {
            yield return entry.Key;
        }
    }

    private IEnumerable<TValue> EnumerateValues()
    {
        foreach (KeyValuePair<TKey, TValue> entry in source)
        {
            yield return entry.Value;
        }
    }
}
