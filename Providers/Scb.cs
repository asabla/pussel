using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace Pussel.Providers;

public record Codes(Dictionary<string, string> Names);

public record Totals(int FirstYear, Dictionary<string, int[]> Values);

public static partial class Scb
{
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(7);
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(365);
    public static readonly string[] Counties =
        "01 03 04 05 06 07 08 09 10 12 13 14 17 18 19 20 21 22 23 24 25".Split(' ');

    public static readonly Import<Codes> Geography = new("scb-regions-2026",
        "https://www.scb.se/contentassets/7a89e48960f741e08918e489ea36354a/kommunlankod-2026.xlsx",
        "counties-2026.xlsx", ReadWorkbook);

    private static void Check(bool valid)
    {
        if (!valid)
        {
            throw new InvalidDataException("Unexpected SCB data.");
        }
    }

    private static void CheckCodes(IEnumerable<string> codes)
    {
        var set = codes.ToHashSet();
        var approved = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "identities.json")))!;
        Check(set.SetEquals(approved.Keys));
        Check(set.Count == 311 && Counties.All(set.Contains) && set.All(c =>
            Counties.Contains(c) || c.Length == 4 && c.All(char.IsAsciiDigit) && Counties.Contains(c[..2])));
    }

    // Only the two XML tables used in the approved XLSX. Never evaluate formulas,
    // follow relationships, or extract archive paths to the filesystem.
    private static Snapshot<Codes> ReadWorkbook(byte[] bytes, DateTimeOffset at)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes));
        XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XDocument Load(string name)
        {
            var entry = zip.GetEntry("xl/" + name + ".xml") ?? throw new InvalidDataException();
            Check(entry.Length <= 500_000);
            using var stream = entry.Open();
            using var reader = System.Xml.XmlReader.Create(stream,
                new()
                {
                    MaxCharactersInDocument = 500_000,
                    DtdProcessing = System.Xml.DtdProcessing.Prohibit
                });
            return XDocument.Load(reader);
        }

        var strings = Load("sharedStrings").Descendants(x + "si").Select(s => s.Value).ToArray();
        var rows = Load("worksheets/sheet1").Descendants(x + "row").ToArray();
        string Text(XElement cell)
        {
            Check((string?)cell.Attribute("t") == "s" && !cell.Elements(x + "f").Any());
            return strings[(int)cell.Element(x + "v")!].Trim();
        }

        Check(Text(rows[2].Elements(x + "c").First()) == "Län och kommuner 2026");
        var names = new Dictionary<string, string>();
        foreach (var row in rows.Skip(6))
        {
            var cells = row.Elements(x + "c").ToArray();
            Check(cells.Length == 2);
            var name = Text(cells[1]);
            Check(name.Length is > 0 and <= 100);
            names.Add(Text(cells[0]), name);
        }

        CheckCodes(names.Keys);
        Check(names["0180"] == "Stockholm" && names["01"] == "Stockholms län");
        return new(new(names), "2026", at);
    }
}
