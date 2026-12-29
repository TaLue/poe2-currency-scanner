namespace CurrencyScanner.App;

/// <summary>One line of the table.</summary>
public sealed class Row
{
    public string Name { get; init; } = "";
    public Price? Price { get; set; }
    public int? Quantity { get; private set; }
    public bool Unsure { get; private set; }
    public Row(int? quantity, bool sure) { Quantity = quantity; Unsure = !sure; }

    public string QuantityText
    {
        get => Quantity?.ToString() ?? "?";
        set { if (int.TryParse(value.Replace(",", ""), out int q) && q >= 0) { Quantity = q; Unsure = false; } }
    }
    double? Total(Func<Price, double> f) => Price != null && Quantity is { } q ? f(Price) * q : null;
    public double? Each => Price?.Ex;
    public double? Ex => Total(p => p.Ex);
    public double? Chaos => Total(p => p.Chaos);
    public double? Div => Total(p => p.Div);
    public string EachText => Each?.ToString("#,0.##") ?? "";
    public string ExText => Ex?.ToString("#,0.#") ?? "";
    public string ChaosText => Chaos?.ToString("#,0.0") ?? "";
    public string DivText => Div?.ToString("#,0.00") ?? "";
    public string Note => Price is null ? "ไม่มีราคา" : Price.ThinMarket ? "ซื้อขายน้อย" : "";
}
