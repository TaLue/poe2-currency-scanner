using System.Text.Json;
using System.Text.Json.Nodes;
using CurrencyScanner;

// Usage: LearnDigits <screenshot 1920x1080> "<item name>" <real count> [digits.json to add to]
if (args.Length < 3 || !args[2].All(char.IsDigit))
{ Console.Error.WriteLine("usage: LearnDigits <screenshot> \"<item name>\" <real count> [path to digits.json]"); return 2; }

var frame = await Frame.LoadAsync(args[0]);
var panel = await new PanelReader(new NameMatcher(new[] { args[1] })).ReadAsync(frame);
var cell = panel.Cells.FirstOrDefault(c => c.Known);
if (cell is null) { Console.Error.WriteLine($"'{args[1]}' not found in the screenshot"); return 1; }
Console.WriteLine($"currently read as: {cell.Quantity?.Value.ToString() ?? "nothing"}");

var learned = new DigitReader().Learn(frame, cell.IconX, cell.Top, args[2]);
if (learned.Count == 0) { Console.Error.WriteLine("could not locate the digits"); return 1; }
foreach (var (digit, score, rows) in learned)
{
    Console.WriteLine($"\ndigit {digit}  similarity to known pictures {score:0.00}");
    foreach (var r in rows) Console.WriteLine(string.Concat(r.Select(v => v > 200 ? "##" : v > 130 ? "++" : "  ")));
}
if (args.Length < 4) { Console.WriteLine("\npreview only; pass the path to digits.json to save"); return 0; }

var all = JsonNode.Parse(File.ReadAllText(args[3]))!.AsArray();
foreach (var (digit, _, rows) in learned) all.Add(JsonSerializer.SerializeToNode(new object[] { digit.ToString(), rows }));
File.WriteAllText(args[3], all.ToJsonString());
Console.WriteLine($"\nsaved, {all.Count} pictures in total");
return 0;
