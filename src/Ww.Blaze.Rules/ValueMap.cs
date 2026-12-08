using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Ww.Blaze.Rules;

/// <summary>
/// A read-only dictionary that compares by its entries (review E5), the map counterpart of <see cref="ValueArray{T}"/>: <see cref="ImmutableDictionary{TKey, TValue}"/> compares by reference.
/// Two maps are equal when they hold the same keys with equal values, whatever the order they were built in.
/// </summary>
public sealed class ValueMap<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>, IEquatable<ValueMap<TKey, TValue>> where TKey : notnull
{
    private readonly ImmutableDictionary<TKey, TValue> _items;

    public ValueMap(ImmutableDictionary<TKey, TValue> items) => _items = items;
    public ValueMap(IEnumerable<KeyValuePair<TKey, TValue>> items) => _items = ImmutableDictionary.CreateRange(items);

    public static ValueMap<TKey, TValue> Empty { get; } = new(ImmutableDictionary<TKey, TValue>.Empty);

    public TValue this[TKey key] => _items[key];
    public int Count => _items.Count;
    public IEnumerable<TKey> Keys => _items.Keys;
    public IEnumerable<TValue> Values => _items.Values;
    public bool ContainsKey(TKey key) => _items.ContainsKey(key);
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => _items.TryGetValue(key, out value);

    public ValueMap<TKey, TValue> Add(TKey key, TValue value) => new(_items.Add(key, value));
    public ValueMap<TKey, TValue> SetItem(TKey key, TValue value) => new(_items.SetItem(key, value));
    public ValueMap<TKey, TValue> Remove(TKey key) => _items.ContainsKey(key) ? new(_items.Remove(key)) : this;

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(ValueMap<TKey, TValue>? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        if (_items.Count != other._items.Count) return false;
        var values = EqualityComparer<TValue>.Default;
        foreach (var (key, value) in _items)
            if (!other._items.TryGetValue(key, out var theirs) || !values.Equals(value, theirs)) return false;
        return true;
    }

    public override bool Equals(object? obj) => obj is ValueMap<TKey, TValue> other && Equals(other);

    public override int GetHashCode()
    {
        int hash = 0;
        foreach (var (key, value) in _items) hash ^= HashCode.Combine(key, value);   // order-free: the entries of a hash map come in no fixed order
        return HashCode.Combine(_items.Count, hash);
    }

    public static bool operator ==(ValueMap<TKey, TValue>? a, ValueMap<TKey, TValue>? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(ValueMap<TKey, TValue>? a, ValueMap<TKey, TValue>? b) => !(a == b);

    public override string ToString() => $"{{{string.Join(", ", _items.Select(kv => $"{kv.Key}: {kv.Value}"))}}}";
}
