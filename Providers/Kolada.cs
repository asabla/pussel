using System.Text.Json;

namespace Pussel.Providers;

public sealed record Rates(int FirstYear, Dictionary<string, double?[]> Values);

public static class Kolada
{
    // One four-year request contains 3,480 observations. No pagination or
    // provider-supplied links are followed. Rates are published percentages.
    public static readonly Import<Rates>[] Sources =
        Enumerable.Range(0, 6).Select(i => Bind(2003 + 4 * i)).ToArray();

    private static Import<Rates> Bind(int first)
    {
        var years = string.Join(',', Enumerable.Range(first, 4));
        return new($"kolada-tax-{first}-{first + 3}",
            $"https://api.kolada.se/v3/data/kpi/N00900,N00901,N00902/year/{years}?region_type=municipality",
            $"Kolada-{first}.json", (bytes, at) => Read(bytes, first, at));
    }

    private static Snapshot<Rates> Read(byte[] bytes, int first, DateTimeOffset at)
    {
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;
        var ids = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "identities.json")))!;
        var rates = ids.Keys.Where(c => c.Length == 4).ToDictionary(c => c, _ => new double?[12]);
        var seen = new HashSet<(string, int)>();
        void Require(bool ok)
        {
            if (!ok)
            {
                throw new InvalidDataException("Unexpected Kolada tax response.");
            }
        }

        Require(root.GetProperty("next_url").ValueKind == JsonValueKind.Null &&
            root.GetProperty("count").GetInt32() == rates.Count * 12);
        foreach (var row in root.GetProperty("values").EnumerateArray())
        {
            var code = row.GetProperty("municipality").GetString()!;
            var year = row.GetProperty("period").GetInt32();
            var kpi = row.GetProperty("kpi").GetString() switch
            {
                "N00900" => 0,
                "N00901" => 1,
                "N00902" => 2,
                _ => throw new InvalidDataException()
            };
            var index = 3 * (year - first) + kpi;
            Require(index is >= 0 and < 12 && rates.ContainsKey(code) && seen.Add((code, index)));
            var cell = row.GetProperty("values").EnumerateArray().Single();
            Require(cell.GetProperty("gender").GetString() == "T" && !cell.GetProperty("isdeleted").GetBoolean());
            var value = cell.GetProperty("value");
            if (value.ValueKind == JsonValueKind.Null)
            {
                Require(cell.GetProperty("status").GetString() == "Missing" && cell.GetProperty("count").GetInt32() == 0);
                continue;
            }

            double number = value.GetDouble();
            Require(number is >= 0 and <= 100 && cell.GetProperty("status").GetString() == "" && cell.GetProperty("count").GetInt32() == 1);
            rates[code][index] = number;
        }

        Require(seen.Count == rates.Count * 12 && rates.Values.All(values => values.Any(v => v != null)));
        // Kolada does not supply a revision timestamp. Use retrieval order privately.
        return new(new(first, rates), at.UtcDateTime.ToString("O"), at);
    }
}
