namespace CurrencyScanner;

/// <summary>Maps text read off the screen to a known item name, tolerating small OCR slips.</summary>
public sealed class NameMatcher
{
    readonly List<(string Name, string Key, string Digits)> _names;
    public NameMatcher(IEnumerable<string> names) =>
        _names = names.Distinct().Select(n => (n, Key(n), Digits(n))).ToList();

    public static string Key(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    static string Digits(string s) => new(s.Where(char.IsDigit).ToArray());

    public string? Match(string text)
    {
        string k = Key(text), dg = Digits(text);
        if (k.Length < 4) return null;
        string? best = null; int bd = int.MaxValue, second = int.MaxValue;
        foreach (var (name, key, digits) in _names)
        {
            if (Math.Abs(key.Length - k.Length) > 4) continue;
            // "Level 12" and "Level 14" differ by one letter but are different items.
            if (digits != dg && digits.Length > 0) continue;
            int d = Distance(k, key);
            if (d < bd) { second = bd; bd = d; best = name; } else if (d < second) second = d;
        }
        return best != null && bd <= Math.Max(1, k.Length / 8) && bd < second ? best : null;
    }

    static int Distance(string a, string b)
    {
        var p = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int diag = p[0]; p[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int t = p[j];
                p[j] = Math.Min(Math.Min(p[j], p[j - 1]) + 1, diag + (a[i - 1] == b[j - 1] ? 0 : 1));
                diag = t;
            }
        }
        return p[b.Length];
    }
}
