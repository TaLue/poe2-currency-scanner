using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace CurrencyScanner.App;

public sealed class Settings
{
    public string League { get; set; } = "Conquerors of Wraeclast";
    public double MinChaos { get; set; } = 2;
    public bool AutoScroll { get; set; }
    /// <summary>F1 to F11, except keys the game itself needs.</summary>
    public string Hotkey { get; set; } = "F8";
}

public partial class MainWindow : Window
{
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);

    static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    static readonly string SettingsFile = Path.Combine(DataDir, "settings.json");
    readonly Settings _settings = Load();
    readonly PriceService _prices = new(DataDir);
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };
    PriceBook? _book;
    List<Row> _rows = new();
    CancellationTokenSource? _scan;
    bool _ready;

    static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException) { return new(); }
    }
    void Save()
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true }));
    }

    public MainWindow()
    {
        InitializeComponent();
        MinSlider.Value = _settings.MinChaos; AutoBox.IsChecked = _settings.AutoScroll;
        LeagueBox.ItemsSource = new[] { _settings.League }; LeagueBox.SelectedIndex = 0;
        ScanButton.Content = $"สแกน ({_settings.Hotkey})";
        Status($"เปิดหน้า I Have > Owned เลื่อนไปบนสุด แล้วกด {_settings.Hotkey}");
        _clock.Tick += (_, _) => ShowPriceAge(); _clock.Start();
        _ready = true; ShowRows();
        Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) => _scan?.Cancel();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var h = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(h)!.AddHook((IntPtr _, int msg, IntPtr _, IntPtr _, ref bool handled) =>
        { if (msg == 0x0312) { handled = true; ToggleScan(); } return IntPtr.Zero; });
        if (!int.TryParse(_settings.Hotkey.TrimStart('F', 'f'), out int n) || n is < 1 or > 11 || !RegisterHotKey(h, 1, 0x4000, (uint)(0x6F + n)))
            Status($"ใช้ปุ่ม {_settings.Hotkey} ไม่ได้ (อาจมีโปรแกรมอื่นใช้อยู่) กดปุ่มสแกนในหน้าต่างนี้แทน");
    }

    async Task StartAsync()
    {
        await LoadPricesAsync(false);
        try
        {
            var leagues = await _prices.LeaguesAsync();
            if (!leagues.Contains(_settings.League)) leagues.Insert(0, _settings.League);
            _ready = false; LeagueBox.ItemsSource = leagues; LeagueBox.SelectedItem = _settings.League; _ready = true;
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or JsonException) { /* keep the saved league */ }

        // Test mode: --image <screenshot> [--shot <output.png>]
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "--image"), s = Array.IndexOf(a, "--shot");
        if (i > 0 && _book != null)
        {
            var session = new ScanSession();
            session.Add(await new PanelReader(new NameMatcher(_book.Prices.Keys)).ReadAsync(await Frame.LoadAsync(a[i + 1])));
            Finish(session);
            if (s > 0) { await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); Shoot(a[s + 1]); Close(); }
        }
    }

    void Shoot(string path)
    {
        var v = (FrameworkElement)Content;
        var bmp = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen()) dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
        bmp.Render(bg); bmp.Render(v);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path); enc.Save(f);
    }

    void Status(string s) => StatusText.Text = s;

    async Task LoadPricesAsync(bool force)
    {
        string league = _settings.League;
        RefreshButton.IsEnabled = false; PriceText.Text = "กำลังดึงราคา...";
        try
        {
            var book = await _prices.GetAsync(league, force);
            if (league != _settings.League) return; // changed again meanwhile
            _book = book;
            foreach (var r in _rows) r.Price = book.Prices.GetValueOrDefault(r.Name);
            ShowPriceAge(); ShowRows();
        }
        catch (Exception e) when (e is InvalidOperationException or IOException) { _book = null; PriceText.Text = ""; Status(e.Message); }
        finally { RefreshButton.IsEnabled = true; }
    }

    void ShowPriceAge()
    {
        if (_book is null) return;
        int m = (int)(DateTime.UtcNow - _book.FetchedAt).TotalMinutes;
        PriceText.Text = (_book.Stale ? "⚠ ดึงราคาใหม่ไม่ได้ ใช้ราคาเก่า " : "ราคา ") + (m < 1 ? "เมื่อครู่" : m < 120 ? $"{m} นาทีก่อน" : $"{m / 60} ชม.ก่อน")
            + (_book.MissingCategories.Count > 0 ? $" (ขาด {string.Join(", ", _book.MissingCategories)})" : "");
        PriceText.ToolTip = PriceText.Text;
    }

    async void ToggleScan()
    {
        if (_scan != null) { _scan.Cancel(); return; }
        if (_book is null) { Status("ยังไม่มีราคา กด \"ดึงราคาใหม่\" ก่อน"); return; }
        if (!GameWindow.Found) { Status("ไม่พบหน้าต่าง Path of Exile 2"); return; }
        if (GameWindow.Size != (1920, 1080))
        { Status($"รองรับเฉพาะ 1920x1080 ตอนนี้เกมเป็น {GameWindow.Size.W}x{GameWindow.Size.H}"); return; }
        _scan = new CancellationTokenSource();
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowDisplayAffinity(hwnd, 0x11); // keep this window out of our own captures
        ScanButton.Content = $"หยุด ({_settings.Hotkey})";
        var session = new ScanSession();
        try { await ScanAsync(session, _scan.Token); }
        catch (OperationCanceledException) { }
        catch (Exception e) { Status("สแกนไม่สำเร็จ: " + e.Message); return; }
        finally
        {
            SetWindowDisplayAffinity(hwnd, 0);
            _scan.Dispose(); _scan = null; ScanButton.Content = $"สแกน ({_settings.Hotkey})";
        }
        Finish(session);
    }

    async Task ScanAsync(ScanSession session, CancellationToken stop)
    {
        var reader = new PanelReader(new NameMatcher(_book!.Prices.Keys));
        string last = ""; int still = 0; bool wheeled = false;
        while (true)
        {
            stop.ThrowIfCancellationRequested();
            if (!GameWindow.InFront) { Status("สลับกลับไปที่เกมเพื่อสแกนต่อ"); await Task.Delay(200, stop); continue; }
            var r = await Task.Run(() => reader.ReadAsync(GameWindow.Capture()), stop);
            if (!r.IsPanel) { Status("ไม่เห็นหน้า I Have เปิดหน้านั้นก่อน"); wheeled = false; await Task.Delay(200, stop); continue; }
            session.Add(r);
            string found = $"เจอแล้ว {session.Count} รายการ";
            if (AutoBox.IsChecked == true)
            {
                still = wheeled && r.Signature == last ? still + 1 : 0;
                last = r.Signature;
                if (still >= 3) return; // three notches without movement: end of the list
                wheeled = GameWindow.WheelDown();
                Status(wheeled ? $"{found} กำลังเลื่อน..." : $"{found} วางเมาส์บนลิสต์เพื่อให้เลื่อนต่อ");
                await Task.Delay(180, stop); // let the list settle
            }
            else { Status($"{found} เลื่อนลงช้าๆ จนสุด แล้วกด {_settings.Hotkey}"); await Task.Delay(40, stop); }
        }
    }

    void Finish(ScanSession session)
    {
        var items = session.Result();
        if (items.Count == 0) { Status("ไม่ได้รายการเลย เปิดหน้า I Have > Owned แล้วสแกนใหม่"); return; }
        _rows = items.Select(i => new Row(i.Quantity, i.Sure) { Name = i.Name, Price = _book?.Prices.GetValueOrDefault(i.Name) }).ToList();
        int unsure = _rows.Count(r => r.Unsure);
        Status($"สแกนได้ {_rows.Count} รายการ" + (unsure > 0 ? $" มี {unsure} ช่องสีเหลืองที่ควรเช็คจำนวน (ดับเบิลคลิกเพื่อแก้)" : ""));
        ShowRows();
    }

    void ShowRows()
    {
        if (!_ready) return;
        double min = _settings.MinChaos;
        MinText.Text = min == 0 ? "แสดงทั้งหมด" : $"แสดงเมื่อรวมแล้วตั้งแต่ {min:0.#} chaos";
        // Doubtful or unpriced lines always stay visible: hiding them could hide something valuable.
        var shown = _rows.Where(r => r.Unsure || r.Chaos is null || r.Chaos >= min).OrderByDescending(r => r.Chaos ?? -1).ToList();
        Grid.ItemsSource = shown;
        if (_rows.Count > 0) TotalText.Text = $"รวม {_rows.Sum(r => r.Div ?? 0):#,0.0} div";
        int hidden = _rows.Count - shown.Count;
        HiddenText.Text = hidden > 0 ? $"ซ่อน {hidden} รายการ รวม {_rows.Except(shown).Sum(r => r.Chaos ?? 0):0.#} chaos" : "";
    }

    void Scan_Click(object s, RoutedEventArgs e) => ToggleScan();
    async void Refresh_Click(object s, RoutedEventArgs e) => await LoadPricesAsync(true);
    void Auto_Click(object s, RoutedEventArgs e) { _settings.AutoScroll = AutoBox.IsChecked == true; Save(); }
    void Min_Changed(object s, RoutedPropertyChangedEventArgs<double> e) { if (!_ready) return; _settings.MinChaos = e.NewValue; Save(); ShowRows(); }
    async void League_Changed(object s, SelectionChangedEventArgs e)
    {
        if (!_ready || LeagueBox.SelectedItem is not string l) return;
        _settings.League = l; Save(); await LoadPricesAsync(false);
    }
    void Grid_CellEditEnding(object? s, DataGridCellEditEndingEventArgs e) => Dispatcher.BeginInvoke(ShowRows, DispatcherPriority.Background);
}
