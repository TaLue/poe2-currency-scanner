using System.Text.Json;

namespace CurrencyScanner;

/// <param name="Sure">False when the reading may be wrong or may be missing digits.</param>
public sealed record Quantity(int Value, bool Sure);

/// <summary>Reads the stack count in an icon's top-left corner by comparing it with pictures of the game's digits.</summary>
public sealed class DigitReader
{
    const int Rows = 13;
    const double Accept = .72, Suspicious = .60, SureScore = .86;
    sealed record Template(char Digit, int Width, double[] Pixels);
    readonly List<Template> _templates = new();

    public DigitReader()
    {
        using var s = typeof(DigitReader).Assembly.GetManifestResourceStream("digits.json")!;
        foreach (var e in JsonDocument.Parse(s).RootElement.EnumerateArray())
        {
            var rows = e[1].EnumerateArray().Select(r => r.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray();
            var px = rows.SelectMany(r => r).ToArray();
            Normalize(px);
            _templates.Add(new Template(e[0].GetString()![0], rows[0].Length, px));
        }
    }

    static void Normalize(double[] p)
    {
        double mean = p.Average(), sum = 0;
        for (int i = 0; i < p.Length; i++) { p[i] -= mean; sum += p[i] * p[i]; }
        double n = Math.Sqrt(sum) + 1e-9;
        for (int i = 0; i < p.Length; i++) p[i] /= n;
    }

    /// <summary>Best score per digit with its left edge at (x, y).</summary>
    Dictionary<char, (double Score, int Width)> ScoresAt(Frame f, int x, int y)
    {
        var best = new Dictionary<char, (double, int)>();
        foreach (var g in _templates.GroupBy(t => t.Width))
        {
            var p = new double[Rows * g.Key];
            double max = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < g.Key; c++)
                    max = Math.Max(max, p[r * g.Key + c] = f.White(x + c, y + r));
            if (max < 185) continue;
            Normalize(p);
            foreach (var t in g)
            {
                double s = 0;
                for (int i = 0; i < p.Length; i++) s += p[i] * t.Pixels[i];
                if (!best.TryGetValue(t.Digit, out var b) || s > b.Item1) best[t.Digit] = (s, t.Width);
            }
        }
        return best;
    }

    sealed record Path(double Total, string Text, double Worst, int End, (int X, int Width)[] Glyphs);

    /// <summary>Finds the digits; with <paramref name="want"/> set, finds where exactly that number is written.</summary>
    (Path? Path, int Row) Search(Frame f, int iconX, int cellTop, string? want = null)
    {
        Path? best = null; int bestRow = 0;
        for (int row = cellTop - 4; row <= cellTop + 7; row++)
        {
            var cache = new Dictionary<int, Dictionary<char, (double Score, int Width)>>();
            var beam = new List<Path> { new(0, "", 1, 0, Array.Empty<(int, int)>()) };
            for (int n = 0; n < (want?.Length ?? 5); n++)
            {
                var next = new List<Path>();
                foreach (var p in beam)
                {
                    int from = n == 0 ? -1 : p.End - 2, to = n == 0 ? 3 : p.End + 1;
                    for (int c = from; c <= to; c++)
                    {
                        if (!cache.TryGetValue(c, out var at)) cache[c] = at = ScoresAt(f, iconX + c, row);
                        foreach (var (d, (s, w)) in at)
                            if (want != null ? d == want[n] : s >= Accept && !(n == 0 && d == '0'))
                                next.Add(new(p.Total + s - Accept, p.Text + d, Math.Min(p.Worst, s), c + w - 1,
                                    p.Glyphs.Append((iconX + c, w)).ToArray()));
                    }
                }
                if (next.Count == 0) break;
                beam = next.OrderByDescending(p => p.Total).Take(12).ToList();
                bool complete = want is null || n == want.Length - 1;
                if (complete && (best is null || beam[0].Total > best.Total)) { best = beam[0]; bestRow = row; }
            }
        }
        return (best, bestRow);
    }

    /// <param name="iconX">Left edge of the item's icon.</param>
    /// <param name="cellTop">Approximate top edge of the item's box (a few pixels off is fine).</param>
    public Quantity? Read(Frame f, int iconX, int cellTop)
    {
        var (best, row) = Search(f, iconX, cellTop);
        if (best is null) return null;
        // Something digit-like right after the last digit means the count may have been cut short.
        bool cutShort = Enumerable.Range(best.End - 2, 6)
            .Any(c => ScoresAt(f, iconX + c, row).Values.Any(v => v.Score >= Suspicious));
        return new Quantity(int.Parse(best.Text), best.Worst >= SureScore && !cutShort);
    }

    /// <summary>Cuts out new digit pictures from a box whose real count is known, in the format of digits.json.</summary>
    public IReadOnlyList<(char Digit, double Score, int[][] Rows)> Learn(Frame f, int iconX, int cellTop, string count)
    {
        var (best, row) = Search(f, iconX, cellTop, count);
        if (best is null) return Array.Empty<(char, double, int[][])>();
        return best.Glyphs.Select((g, i) => (count[i],
            ScoresAt(f, g.X, row)[count[i]].Score,
            Enumerable.Range(0, Rows).Select(r => Enumerable.Range(0, g.Width).Select(c => f.White(g.X + c, row + r)).ToArray()).ToArray())).ToList();
    }
}
