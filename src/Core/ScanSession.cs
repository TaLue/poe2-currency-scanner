namespace CurrencyScanner;

public sealed record ScannedItem(string Name, bool Known, int? Quantity, bool Sure);

/// <summary>Merges many frames of a scrolling list into one entry per item.</summary>
public sealed class ScanSession
{
    sealed class Entry { public string Name = ""; public bool Known; public int Seen; public Dictionary<int, (int Sure, int Unsure)> Votes = new(); }
    readonly Dictionary<string, Entry> _items = new();
    int _frames;
    public int Count => _items.Count;

    public void Add(PanelResult r)
    {
        if (!r.IsPanel) return;
        _frames++;
        foreach (var c in r.Cells)
        {
            string key = NameMatcher.Key(c.Name);
            if (!_items.TryGetValue(key, out var e)) _items[key] = e = new() { Name = c.Name, Known = c.Known };
            e.Seen++;
            if (c.Quantity is not { } q) continue;
            var v = e.Votes.GetValueOrDefault(q.Value);
            e.Votes[q.Value] = q.Sure ? (v.Sure + 1, v.Unsure) : (v.Sure, v.Unsure + 1);
        }
    }

    public IReadOnlyList<ScannedItem> Result() => _items.Values
        // Unknown text seen once while the list was moving is usually a misread.
        .Where(e => e.Known || e.Seen >= 2 || _frames == 1)
        .Select(e =>
        {
            if (e.Votes.Count == 0) return new ScannedItem(e.Name, e.Known, null, false);
            var ranked = e.Votes.OrderByDescending(v => v.Value.Sure).ThenByDescending(v => v.Value.Unsure).ToList();
            var top = ranked[0];
            bool rival = ranked.Skip(1).Any(v => v.Value.Sure * 2 > top.Value.Sure);
            return new ScannedItem(e.Name, e.Known, top.Key, top.Value.Sure > 0 && !rival);
        }).ToList();
}
