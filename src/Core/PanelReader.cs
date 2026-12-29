using Windows.Globalization;
using Windows.Media.Ocr;

namespace CurrencyScanner;

/// <param name="Known">True when the name is on the price list.</param>
public sealed record Cell(string Name, bool Known, Quantity? Quantity, int Y, int IconX = 0)
{
    /// <summary>Approximate top edge of the item's box.</summary>
    public int Top => Y - PanelReader.CellHeight / 2;
}
public sealed record PanelResult(bool IsPanel, IReadOnlyList<Cell> Cells)
{
    /// <summary>Changes whenever the list has moved.</summary>
    public string Signature => string.Join("|", Cells.Select(c => $"{c.Name}@{c.Y / 6}"));
}

/// <summary>Reads the "I Have" item list from a 1920x1080 frame.</summary>
public sealed class PanelReader
{
    public const int ListLeft = 735, ListTop = 150, ListRight = 1400, ListBottom = 905;
    static readonly int[] IconX = { 737, 960, 1183 };
    const int TextOffset = 41, TextWidth = 173;
    public const int CellHeight = 40;
    readonly OcrEngine _ocr = OcrEngine.TryCreateFromLanguage(new Language("en-US"))
        ?? throw new InvalidOperationException("Windows ไม่มี OCR ภาษาอังกฤษ (en-US)");
    readonly DigitReader _digits = new();
    readonly NameMatcher _names;
    public PanelReader(NameMatcher names) => _names = names;

    async Task<List<(string Text, double Top, double Bottom)>> LinesAsync(Frame f, int x, int y, int w, int h)
    {
        const int scale = 2;
        using var bmp = f.Crop(x, y, w, h, scale);
        var r = await _ocr.RecognizeAsync(bmp);
        return r.Lines.Select(l => (l.Text,
                l.Words.Min(q => q.BoundingRect.Top) / scale + y,
                l.Words.Max(q => q.BoundingRect.Bottom) / scale + y))
            .OrderBy(l => l.Item2).ToList();
    }

    public async Task<PanelResult> ReadAsync(Frame f)
    {
        if (f.Width != 1920 || f.Height != 1080) return new(false, Array.Empty<Cell>());
        string title = string.Concat((await LinesAsync(f, 860, 92, 200, 38)).Select(l => l.Text)).ToUpperInvariant();
        if (title.Contains("WANT")) return new(false, Array.Empty<Cell>());
        var cells = new List<Cell>();
        foreach (int ix in IconX)
        {
            var lines = await LinesAsync(f, ix + TextOffset, ListTop, TextWidth, ListBottom + 7 - ListTop);
            for (int i = 0; i < lines.Count; i++)
            {
                var (text, top, bottom) = lines[i];
                // Two-line names sit about 19 px apart; separate boxes about 47 px.
                while (i + 1 < lines.Count && lines[i + 1].Top - lines[i].Top < 23)
                { i++; text += " " + lines[i].Text; bottom = lines[i].Bottom; }
                double mid = (top + bottom) / 2;
                int cellTop = (int)Math.Round(mid - CellHeight / 2.0);
                string? name = _names.Match(text);
                bool whole = cellTop >= ListTop && cellTop + CellHeight <= ListBottom;
                if (name is null && !whole) continue;
                var q = cellTop >= ListTop - 2 ? _digits.Read(f, ix, cellTop) : null;
                if (name is null && q is null) continue; // section heading
                cells.Add(new(name ?? text, name != null, q, (int)mid, ix));
            }
        }
        return new(cells.Count(c => c.Known) >= 3 || (title.Contains("HAVE") && cells.Count > 0), cells);
    }
}
