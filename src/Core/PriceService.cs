using System.Text.Json;

namespace CurrencyScanner;

/// <summary>Value of one item, and how much of it trades (in divines).</summary>
public sealed record Price(double Ex, double Chaos, double Div, double VolumeDiv)
{
    public bool ThinMarket => VolumeDiv < 5;
}
public sealed record PriceBook(string League, DateTime FetchedAt, Dictionary<string, Price> Prices, List<string> MissingCategories)
{
    public bool Stale { get; init; }
}

public sealed class PriceService
{
    public static readonly string[] Categories = { "Currency", "Fragments", "Essences", "Runes", "Ritual", "Breach", "Delirium",
        "Abyss", "SoulCores", "Idols", "UncutGems", "Expedition", "Verisium", "LineageSupportGems" };
    const string Base = "https://poe.ninja/poe2/api/";
    readonly HttpClient _http; readonly string _dir;

    public PriceService(string cacheDir, HttpMessageHandler? handler = null)
    {
        _dir = cacheDir; Directory.CreateDirectory(_dir);
        _http = new HttpClient(handler ?? new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.All })
        { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("poe2-currency-scanner/1.0");
    }

    public static Dictionary<string, Price> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var core = doc.RootElement.GetProperty("core");
        string primary = core.GetProperty("primary").GetString()!;
        var rates = core.GetProperty("rates").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
        rates[primary] = 1;
        var names = doc.RootElement.GetProperty("items").EnumerateArray().Concat(core.GetProperty("items").EnumerateArray())
            .GroupBy(i => i.GetProperty("id").GetString()!).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString()!);
        var result = new Dictionary<string, Price>();
        foreach (var l in doc.RootElement.GetProperty("lines").EnumerateArray())
        {
            if (!names.TryGetValue(l.GetProperty("id").GetString()!, out var name)) continue;
            if (!l.TryGetProperty("primaryValue", out var pv) || pv.ValueKind != JsonValueKind.Number) continue;
            double v = pv.GetDouble();
            double vol = l.TryGetProperty("volumePrimaryValue", out var q) && q.ValueKind == JsonValueKind.Number ? q.GetDouble() : 0;
            result[name] = new(v * rates["exalted"], v * rates["chaos"], v * rates["divine"], vol * rates["divine"]);
        }
        return result;
    }

    public async Task<List<string>> LeaguesAsync()
    {
        using var d = JsonDocument.Parse(await _http.GetStringAsync(Base + "data/index-state"));
        return d.RootElement.GetProperty("economyLeagues").EnumerateArray().Select(l => l.GetProperty("name").GetString()!).ToList();
    }

    string CacheFile(string league) => Path.Combine(_dir, "prices-" + NameMatcher.Key(league) + ".json");

    public async Task<PriceBook> GetAsync(string league, bool force = false)
    {
        PriceBook? old = null;
        try { if (File.Exists(CacheFile(league))) old = JsonSerializer.Deserialize<PriceBook>(await File.ReadAllTextAsync(CacheFile(league))); }
        catch (JsonException) { /* damaged cache: fetch again */ }
        if (!force && old is { MissingCategories.Count: 0 } && DateTime.UtcNow - old.FetchedAt < TimeSpan.FromMinutes(10))
            return old with { Stale = false };

        var prices = new Dictionary<string, Price>(); var missing = new List<string>();
        using var gate = new SemaphoreSlim(4);
        var parts = await Task.WhenAll(Categories.Select(async c =>
        {
            await gate.WaitAsync();
            try { return (c, Prices: Parse(await _http.GetStringAsync($"{Base}economy/exchange/current/overview?league={Uri.EscapeDataString(league)}&type={c}"))); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
            { return (c, Prices: new Dictionary<string, Price>()); }
            finally { gate.Release(); }
        }));
        foreach (var (c, p) in parts)
        {
            if (p.Count == 0) missing.Add(c);
            foreach (var (n, v) in p) prices[n] = v;
        }
        if (!prices.ContainsKey("Divine Orb"))
        {
            if (old != null) return old with { Stale = true };
            throw new InvalidOperationException("ดึงราคาจาก poe.ninja ไม่ได้ และยังไม่มีราคาเก่าเก็บไว้");
        }
        var book = new PriceBook(league, DateTime.UtcNow, prices, missing);
        await File.WriteAllTextAsync(CacheFile(league), JsonSerializer.Serialize(book));
        return book;
    }
}
