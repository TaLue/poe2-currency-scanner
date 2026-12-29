using System.Net;
using CurrencyScanner;
using Xunit;

public class ScannerTests
{
    static readonly string Fx = Path.Combine(AppContext.BaseDirectory, "fixtures");
    static readonly Dictionary<string, Price> Prices = PriceService.Parse(File.ReadAllText(Path.Combine(Fx, "currency.json")));
    static readonly Dictionary<string, int> Expected = new()
    {
        ["Orb of Augmentation"] = 95, ["Greater Orb of Augmentation"] = 353, ["Perfect Orb of Augmentation"] = 10,
        ["Orb of Transmutation"] = 159, ["Greater Orb of Transmutation"] = 211, ["Perfect Orb of Transmutation"] = 2,
        ["Regal Orb"] = 103, ["Greater Regal Orb"] = 24, ["Perfect Regal Orb"] = 1, ["Exalted Orb"] = 148,
        ["Greater Exalted Orb"] = 5, ["Chaos Orb"] = 119, ["Greater Chaos Orb"] = 2, ["Vaal Orb"] = 88,
        ["Orb of Alchemy"] = 42, ["Divine Orb"] = 74, ["Orb of Chance"] = 2, ["Orb of Annulment"] = 2, ["Artificer's Orb"] = 53,
        ["Lesser Jeweller's Orb"] = 38, ["Greater Jeweller's Orb"] = 24, ["Perfect Jeweller's Orb"] = 1,
        ["Transmutation Shard"] = 9, ["Regal Shard"] = 4, ["Artificer's Shard"] = 1, ["Chance Shard"] = 2,
        ["Armourer's Scrap"] = 22, ["Blacksmith's Whetstone"] = 29, ["Arcanist's Etcher"] = 22,
        ["Glassblower's Bauble"] = 16, ["Gemcutter's Prism"] = 21, ["Scroll of Wisdom"] = 14
    };

    [Fact]
    public async Task Reads_every_item_and_count_in_the_real_screenshot()
    {
        var r = await new PanelReader(new NameMatcher(Prices.Keys)).ReadAsync(await Frame.LoadAsync(Path.Combine(Fx, "owned.png")));
        Assert.True(r.IsPanel);
        Assert.Equal(Expected.OrderBy(e => e.Key).Select(e => $"{e.Key}={e.Value}"),
            r.Cells.OrderBy(c => c.Name).Select(c => $"{c.Name}={c.Quantity?.Value}"));
    }

    [Theory] // the list scrolled to in-between positions
    [InlineData(7)] [InlineData(23)] [InlineData(40)] [InlineData(61)]
    public async Task Never_reports_a_wrong_sure_count_when_scrolled(int dy)
    {
        var f = await Frame.LoadAsync(Path.Combine(Fx, "owned.png"));
        var px = (byte[])f.Bgra.Clone();
        for (int y = PanelReader.ListTop; y < PanelReader.ListBottom; y++)
            for (int x = 735; x < 1405; x++)
                for (int c = 0; c < 4; c++)
                    px[(y * 1920 + x) * 4 + c] = y + dy < PanelReader.ListBottom ? f.Bgra[((y + dy) * 1920 + x) * 4 + c] : (byte)40;
        var r = await new PanelReader(new NameMatcher(Prices.Keys)).ReadAsync(new Frame(px, 1920, 1080));
        Assert.True(r.Cells.Count >= 25, $"{r.Cells.Count} cells");
        foreach (var c in r.Cells.Where(c => c.Quantity is { Sure: true })) Assert.Equal(Expected[c.Name], c.Quantity!.Value);
    }

    [Fact]
    public async Task Learns_the_right_digits_from_a_labelled_box()
    {
        var f = await Frame.LoadAsync(Path.Combine(Fx, "owned.png"));
        var cell = (await new PanelReader(new NameMatcher(Prices.Keys)).ReadAsync(f)).Cells.Single(c => c.Name == "Lesser Jeweller's Orb");
        var learned = new DigitReader().Learn(f, cell.IconX, cell.Top, "38");
        Assert.Equal("38", string.Concat(learned.Select(l => l.Digit)));
        Assert.All(learned, l => { Assert.True(l.Score > .95); Assert.Equal(13, l.Rows.Length); });
    }

    [Fact]
    public async Task Blank_screen_is_not_the_panel() =>
        Assert.False((await new PanelReader(new NameMatcher(Prices.Keys)).ReadAsync(new Frame(new byte[1920 * 1080 * 4], 1920, 1080))).IsPanel);

    [Theory]
    [InlineData("Scroll ofWisdom", "Scroll of Wisdom")] [InlineData("Orb of Augmentatlon", "Orb of Augmentation")]
    [InlineData("Perfect Orb of Augmentation", "Perfect Orb of Augmentation")] [InlineData("QUALITY CURRENCY", null)] [InlineData("Greater Orb of", null)]
    public void Matches_names(string text, string? want) => Assert.Equal(want, new NameMatcher(Prices.Keys).Match(text));

    [Fact]
    public void Gem_levels_are_not_confused() =>
        Assert.Null(new NameMatcher(new[] { "Uncut Skill Gem (Level 12)" }).Match("Uncut Skill Gem (Level 14)"));

    static PanelResult Panel(params Cell[] c) => new(true, c);
    [Fact]
    public void Clear_reading_beats_repeated_doubtful_ones()
    {
        var s = new ScanSession();
        for (int i = 0; i < 3; i++) s.Add(Panel(new Cell("Vaal Orb", true, new(8, false), 160)));
        s.Add(Panel(new Cell("Vaal Orb", true, new(88, true), 300)));
        Assert.Equal(new ScannedItem("Vaal Orb", true, 88, true), Assert.Single(s.Result()));
    }

    [Fact]
    public void Unpriced_item_is_kept()
    {
        var s = new ScanSession();
        for (int i = 0; i < 2; i++) s.Add(Panel(new Cell("New Orb", false, new(3, true), 300)));
        Assert.Equal(3, Assert.Single(s.Result()).Quantity);
    }

    [Fact]
    public void Prices_convert()
    {
        Assert.Equal(1, Prices["Divine Orb"].Div, 6); Assert.Equal(16.74, Prices["Divine Orb"].Chaos, 2);
        Assert.InRange(Prices["Exalted Orb"].Ex, .99, 1.01);
    }

    sealed class Net : HttpMessageHandler
    {
        public bool Down;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage q, CancellationToken t) => Down
            ? throw new HttpRequestException("offline")
            : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(File.ReadAllText(Path.Combine(Fx, "currency.json"))) });
    }
    [Fact]
    public async Task Offline_uses_old_prices_and_says_so()
    {
        var net = new Net(); var dir = Directory.CreateTempSubdirectory().FullName; var p = new PriceService(dir, net);
        Assert.False((await p.GetAsync("X")).Stale);
        net.Down = true;
        var b = await p.GetAsync("X", force: true);
        Assert.True(b.Stale); Assert.True(b.Prices.ContainsKey("Vaal Orb"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => p.GetAsync("Y"));
    }
}
