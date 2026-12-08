namespace Ww.Blaze.Rules;

/// <summary>
/// A small map that enumerates in the order <see cref="Dictionary{TKey,TValue}"/> does (entries in slots; a removed slot is reused by the next add,
/// the last freed first), and whose whole layout can be saved and loaded. Enumeration order decides the order of saving throws and ongoing ticks,
/// so a fight saved in the middle must come back with the same layout, not merely the same contents (review E1, mid-fight saves).
/// Lookups are linear: the maps on a creature hold a handful of entries.
/// </summary>
public sealed class SlotMap<TKey, TValue> where TKey : notnull
{
    private readonly List<(TKey Key, TValue Value, bool Used)> _slots = [];
    private readonly List<int> _free = [];   // a stack: the last one is the next slot to reuse
    private static readonly EqualityComparer<TKey> Eq = EqualityComparer<TKey>.Default;

    public int Count => _slots.Count - _free.Count;

    private int Find(TKey key)
    {
        for (int i = 0; i < _slots.Count; i++)
            if (_slots[i].Used && Eq.Equals(_slots[i].Key, key)) return i;
        return -1;
    }

    public bool ContainsKey(TKey key) => Find(key) >= 0;

    public bool TryGetValue(TKey key, out TValue value)
    {
        int i = Find(key);
        value = i >= 0 ? _slots[i].Value : default!;
        return i >= 0;
    }

    public TValue this[TKey key]
    {
        set
        {
            int i = Find(key);
            if (i >= 0) { _slots[i] = (key, value, true); return; }
            if (_free.Count > 0) { i = _free[^1]; _free.RemoveAt(_free.Count - 1); _slots[i] = (key, value, true); }
            else _slots.Add((key, value, true));
        }
    }

    public bool Remove(TKey key)
    {
        int i = Find(key);
        if (i < 0) return false;
        _slots[i] = (default!, default!, false);
        _free.Add(i);
        return true;
    }

    public void Clear()
    {
        _slots.Clear();
        _free.Clear();
    }

    public IEnumerable<(TKey Key, TValue Value)> Entries()
    {
        foreach (var s in _slots)
            if (s.Used) yield return (s.Key, s.Value);
    }

    public TKey[] KeysArray() => Entries().Select(e => e.Key).ToArray();

    /// <summary>The layout: every slot (null when free) and the free slots, the next to reuse last.</summary>
    public (IReadOnlyList<(TKey Key, TValue Value)?> Slots, IReadOnlyList<int> Free) Layout() =>
        (_slots.Select(s => s.Used ? ((TKey, TValue)?)(s.Key, s.Value) : null).ToList(), _free.ToList());

    public void Load(IEnumerable<(TKey Key, TValue Value)?> slots, IEnumerable<int> free)
    {
        Clear();
        foreach (var s in slots) _slots.Add(s is { } e ? (e.Key, e.Value, true) : (default!, default!, false));
        _free.AddRange(free);
    }
}
