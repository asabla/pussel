using System.Text.Json;

namespace Pussel.Providers;

// The date of the administrative division can differ from the date of the measure.
// SCB indexes historical Heby under today's code, including before its transfer.
public sealed record VitalSeries(int FirstYear, Dictionary<string, int?[]> Values);

public static partial class Scb
{
    // At most 312 x 102 x 3 = 95,472 cells per approved PxWeb request.
    public static readonly Import<Totals>[] History =
        new[] { 1999, 2002, 2005, 2008, 2011, 2014, 2017, 2020, 2022 }
        .Select(first => BindHistory(first, first == 2020 ? 2021 : first + 2)).ToArray();

    public static Import<Totals> ForYear(int year) => year switch
    {
        >= 1999 and <= 2021 => History[(year - 1999) / 3],
        >= 2022 and <= 2024 => History[^1],
        2025 => Recent,
        _ => throw new ArgumentOutOfRangeException(nameof(year))
    };

    public static readonly Import<VitalSeries> Changes = BindChanges(2000, 2024);
    public static readonly Import<VitalSeries> RecentChanges = BindChanges(2025, 2025);

    private static string Url(string table, params (string Key, string Values)[] selection) =>
        $"https://statistikdatabasen.scb.se/api/v2/tables/{table}/data?lang=en&valueCodes%5BRegion%5D=*" +
        string.Concat(selection.Select(s => $"&valueCodes%5B{s.Key}%5D={s.Values}"));

    // Validate the full axis layout before using offsets. JSON object order
    // has no meaning in JSON-stat, so all source indexes must agree.
    private static Dictionary<string, int> Axis(JsonElement root, string name) =>
        root.GetProperty("dimension").GetProperty(name).GetProperty("category").GetProperty("index")
            .Deserialize<Dictionary<string, int>>()!;

    private static DateTimeOffset Validate(JsonElement root, string table, DateTimeOffset at, params (string Name, string[] Keys)[] axes)
    {
        var px = root.GetProperty("extension").GetProperty("px");
        Check(px.GetProperty("tableid").GetString() == table && !px.GetProperty("copyright").GetBoolean());

        var released = root.GetProperty("updated").GetDateTimeOffset();
        Check(released <= at && released >= DateTimeOffset.Parse(table == "TAB6481" ? "2026-11-11T07:00:00Z" : "2025-02-21T07:00:00Z"));

        var labels = root.GetProperty("id").Deserialize<string[]>()!;
        var sizes = root.GetProperty("size").Deserialize<int[]>()!;
        Check(labels.SequenceEqual(axes.Select(a => a.Name).Prepend("Region")));
        Check(sizes.SequenceEqual(axes.Select(a => a.Keys.Length).Prepend(312)));

        var regions = Axis(root, "Region");
        Check(regions.Values.Order().SequenceEqual(Enumerable.Range(0, 312)));
        CheckCodes(regions.Keys.Where(code => code != "00"));

        foreach (var (name, keys) in axes)
        {
            var index = Axis(root, name);
            Check(index.Count == keys.Length && keys.Select((key, i) => index[key] == i).All(x => x));
        }

        var measure = Axis(root, "ContentsCode").Single().Key;
        var unit = root.GetProperty("dimension").GetProperty("ContentsCode").GetProperty("category").GetProperty("unit").GetProperty(measure);
        Check(unit.GetProperty("decimals").GetInt32() == 0 && unit.GetProperty("base").GetString() == (table == "TAB638" ? "number of persons" : "number"));
        Check(root.GetProperty("value").GetArrayLength() == sizes.Aggregate(1, (a, b) => a * b));
        return released;
    }

    private static Import<Totals> BindHistory(int first, int last)
    {
        var years = Enumerable.Range(first, last - first + 1).Select(y => y.ToString()).ToArray();
        return new($"scb-TAB638-ages-{first}-{last}", Url("TAB638", ("Alder", "*"), ("ContentsCode", "BE0101N1"), ("Tid", string.Join(',', years))),
            $"TAB638-{first}.json", (bytes, at) =>
            {
                using var doc = JsonDocument.Parse(bytes);
                var root = doc.RootElement;
                string[] ages = [.. Enumerable.Range(0, 100).Select(x => x.ToString()), "100+", "tot"];
                var released = Validate(root, "TAB638", at, ("Alder", ages), ("ContentsCode", ["BE0101N1"]), ("Tid", years));

                var raw = root.GetProperty("value").Deserialize<int[]>()!;
                Check(raw.All(v => v is >= 0 and < 20_000_000));

                var rows = ReadAgeBands(root, raw, first, years.Length);
                ValidateTotals(rows, first, years.Length);
                return new(new(first, rows), released.UtcDateTime.ToString("O"), at);
            });
    }

    private static Dictionary<string, int[]> ReadAgeBands(JsonElement root, int[] raw, int first, int yearCount)
    {
        Dictionary<string, int[]> rows = [];
        foreach (var (code, i) in Axis(root, "Region"))
        {
            var values = rows[code] = new int[4 * yearCount];
            for (int t = 0; t < yearCount; t++)
            {
                var start = (i * 102) * yearCount + t;
                // Preserve the published total. Aggregate only the requested age bands.
                values[t * 4] = raw[start + 101 * yearCount];
                for (int age = 0; age <= 100; age++)
                {
                    values[t * 4 + (age < 18 ? 1 : age < 65 ? 2 : 3)] += raw[start + age * yearCount];
                }

                Check(values[t * 4] == values[t * 4 + 1] + values[t * 4 + 2] + values[t * 4 + 3]);
                Check(values[t * 4] > 0 || (code == "0330" && first + t < 2002));
            }
        }

        return rows;
    }

    private static void ValidateTotals(Dictionary<string, int[]> rows, int first, int yearCount)
    {
        for (int offset = 0; offset < yearCount * 4; offset++)
        {
            var divisionYear = first + offset / 4 + 1;
            Check(Counties.Sum(c => rows[c][offset]) == rows["00"][offset]);
            foreach (var county in Counties)
            {
                Check(rows.Where(r => r.Key.Length == 4 &&
                    (r.Key == "0331" && divisionYear < 2007 ? "19" : r.Key[..2]) == county)
                    .Sum(r => r.Value[offset]) == rows[county][offset]);
            }
        }
    }

    private static Import<VitalSeries> BindChanges(int first, int last)
    {
        var years = Enumerable.Range(first, last - first + 1).Select(y => y.ToString()).ToArray();
        bool recent = first == 2025;
        string table = recent ? "TAB6481" : "TAB5169";
        string measure = recent ? "000007TB" : "000002Z9";
        string sex = recent ? "TotSa" : "1+2";
        string[] fields = ["110", "115", "130", "135", "140", "150", "175", "220", "230", "260", "270"];

        return new($"scb-{table}-change-{first}-{last}", Url(table, ("Forandringar", string.Join(',', fields)),
            ("Period", "hel"), ("Kon", Uri.EscapeDataString(sex)), ("ContentsCode", measure), ("Tid", string.Join(',', years))),
            $"{table}-{first}.json", (bytes, at) =>
            {
                using var doc = JsonDocument.Parse(bytes);
                var root = doc.RootElement;
                var released = Validate(root, table, at, ("Forandringar", fields), ("Period", ["hel"]),
                    ("Kon", [sex]), ("ContentsCode", [measure]), ("Tid", years));
                var raw = root.GetProperty("value").Deserialize<int?[]>()!;
                var rows = ReadChanges(root, raw, first, years.Length, fields.Length, recent);
                return new(new(first, rows), released.UtcDateTime.ToString("O"), at);
            });
    }

    private static Dictionary<string, int?[]> ReadChanges(JsonElement root, int?[] raw, int first,
        int yearCount, int fieldCount, bool recent)
    {
        Dictionary<string, int?[]> rows = [];
        foreach (var (code, i) in Axis(root, "Region"))
        {
            var values = rows[code] = new int?[fieldCount * yearCount];
            for (int t = 0; t < yearCount; t++)
            {
                if (code == "0330" && first + t < 2003)
                {
                    continue;
                }

                for (int field = 0; field < fieldCount; field++)
                {
                    var v = raw[(i * fieldCount + field) * yearCount + t];
                    Check(v is > -20_000_000 and < 20_000_000);
                    if (field is 1 or 2 or 4 or 5 or 6 or 7)
                    {
                        Check(v >= 0);
                    }

                    values[t * fieldCount + field] = v;
                }

                // Before disclosure control the published components must reconcile.
                if (!recent)
                {
                    var row = values.AsSpan(t * fieldCount, fieldCount);
                    Check(row[3] == row[1] - row[2] && row[8] == row[4] - row[5] && row[9] == row[6] - row[7]);
                    Check(row[0] == row[3] + row[8] + row[10]);
                }
            }
        }


        return rows;
    }
}
