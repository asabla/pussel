using System.Text.Json;

namespace Pussel.Providers;

public static partial class Scb
{
    // SCB applies disclosure control separately to each cell from 2025.
    // Always retain the published total, even if the group counts disagree.
    public static readonly Import<Totals> Recent = new("scb-TAB6776-2025",
        "https://statistikdatabasen.scb.se/api/v2/tables/TAB6776/data?lang=en" +
        "&valueCodes%5BRegion%5D=*&valueCodes%5BAlder%5D=TotSA,0-17,18-64,65%2B" +
        "&valueCodes%5BKon%5D=TotSa&valueCodes%5BContentsCode%5D=000008HY&valueCodes%5BTid%5D=2025",
        "TAB6776.json",
        ReadRecent);

    private static Snapshot<Totals> ReadRecent(byte[] bytes, DateTimeOffset at)
    {
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;
        var px = root.GetProperty("extension").GetProperty("px");
        Check(px.GetProperty("tableid").GetString() == "TAB6776" && !px.GetProperty("copyright").GetBoolean());
        var released = root.GetProperty("updated").GetDateTimeOffset();
        Check(released <= at && released >= DateTimeOffset.Parse("2026-02-24T07:00:00Z"));
        Check(root.GetProperty("id").Deserialize<string[]>()!.SequenceEqual(["Region", "Alder", "Kon", "ContentsCode", "Tid"]));
        Check(root.GetProperty("size").Deserialize<int[]>()!.SequenceEqual([312, 4, 1, 1, 1]));
        Dictionary<string, int> Index(string id) => root.GetProperty("dimension").GetProperty(id)
            .GetProperty("category").GetProperty("index").Deserialize<Dictionary<string, int>>()!;
        Check(Index("Alder").OrderBy(p => p.Value).Select(p => p.Key).SequenceEqual(["TotSA", "0-17", "18-64", "65+"]));
        Check(Index("Kon").Single().Key == "TotSa" && Index("ContentsCode").Single().Key == "000008HY" &&
            Index("Tid").Single().Key == "2025");
        var regions = Index("Region");
        Check(regions.Values.Order().SequenceEqual(Enumerable.Range(0, 312)));
        CheckCodes(regions.Keys.Where(code => code != "00"));
        var values = root.GetProperty("value").Deserialize<int[]>()!;
        Check(values.Length == 312 * 4 && values.All(v => v is >= 0 and < 20_000_000));
        var totals = regions.ToDictionary(r => r.Key, r => values.AsSpan(r.Value * 4, 4).ToArray());
        Check(totals.Values.All(v => v[0] > 0 && Math.Abs(v[0] - v[1] - v[2] - v[3]) <= 100));
        return new(new(2025, totals), released.UtcDateTime.ToString("O"), at);
    }
}
