using System.Collections;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace Ww.Blaze.Rules;

/// <summary>
/// A read-only array that compares by its items (review E5), for the lists inside immutable records such as <see cref="CampaignState"/>. <see cref="ImmutableArray{T}"/> alone is not enough:
/// its equality is the reference of the array under it, so two equal states would not be equal. Made from an array (copied) or a collection expression; <see cref="ToArray"/> gives a copy to change.
/// </summary>
[CollectionBuilder(typeof(ValueArray), nameof(ValueArray.Create))]
public sealed class ValueArray<T> : IReadOnlyList<T>, IEquatable<ValueArray<T>>
{
    private readonly ImmutableArray<T> _items;

    public ValueArray(ImmutableArray<T> items) => _items = items.IsDefault ? [] : items;
    public ValueArray(IEnumerable<T> items) => _items = [.. items];

    public static ValueArray<T> Empty { get; } = new(ImmutableArray<T>.Empty);

    public T this[int index] => _items[index];
    public int Length => _items.Length;
    public int Count => _items.Length;

    /// <summary>A copy of the items as a plain array (to change and make a new state from, or to save).</summary>
    public T[] ToArray() => [.. _items];

    public ReadOnlySpan<T> AsSpan() => _items.AsSpan();
    public ReadOnlySpan<T> AsSpan(int start, int length) => _items.AsSpan(start, length);

    /// <summary>The same items with one replaced.</summary>
    public ValueArray<T> SetItem(int index, T value) => new(_items.SetItem(index, value));

    /// <summary>The same items and one more at the end.</summary>
    public ValueArray<T> Add(T value) => new(_items.Add(value));

    /// <summary>The same items without the first one equal to <paramref name="value"/> (the same list when there is none).</summary>
    public ValueArray<T> Remove(T value) => _items.IndexOf(value) < 0 ? this : new(_items.Remove(value));

    public ImmutableArray<T>.Enumerator GetEnumerator() => _items.GetEnumerator();
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_items).GetEnumerator();

    public bool Equals(ValueArray<T>? other) => other is not null && (ReferenceEquals(this, other) || _items.AsSpan().SequenceEqual(other._items.AsSpan(), EqualityComparer<T>.Default));
    public override bool Equals(object? obj) => obj is ValueArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items) hash.Add(item);
        return hash.ToHashCode();
    }

    public static bool operator ==(ValueArray<T>? a, ValueArray<T>? b) => a is null ? b is null : a.Equals(b);
    public static bool operator !=(ValueArray<T>? a, ValueArray<T>? b) => !(a == b);

    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(items))]
    public static implicit operator ValueArray<T>?(T[]? items) => items is null ? null : new(ImmutableArray.Create(items));   // a missing list stays missing
    public static implicit operator ValueArray<T>(ImmutableArray<T> items) => new(items);

    public override string ToString() => $"[{string.Join(", ", _items)}]";
}

public static class ValueArray
{
    public static ValueArray<T> Create<T>(ReadOnlySpan<T> items) => new(ImmutableArray.Create(items));

    public static ValueArray<T> ToValueArray<T>(this IEnumerable<T> items) => new(items);
}
