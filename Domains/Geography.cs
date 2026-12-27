using System.Text.Json;

namespace Pussel.Domains;

public interface INode
{
    string Id
    {
        get;
    }
}

public sealed record Municipality(string Id, string RegistryKey) : INode;

public sealed record County(string Id, string RegistryKey) : INode;

public sealed record MunicipalityProfile(string Code, string Name, County County);

// Public IDs are assigned once in identities.json, never recalculated from
// the requested code. The key denotes the registry entry at the 2026 baseline.
public sealed class Geography
{
    private readonly Dictionary<string, INode> byId = [];
    private readonly Dictionary<string, County> counties = [];
    private readonly List<Municipality> municipalities = [];

    public Geography()
    {
        var ids = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "identities.json")))!;
        foreach (var (key, id) in ids)
        {
            if (key.Length == 2)
            {
                byId.Add(id, counties[key] = new(id, key));
            }
            else
            {
                var place = new Municipality(id, key);
                municipalities.Add(place);
                byId.Add(id, place);
            }
        }
    }

    public County[] Counties => counties.Values.OrderBy(c => c.RegistryKey, StringComparer.Ordinal).ToArray();

    public INode? Node(string id) => byId.GetValueOrDefault(id);

    public County? ByCountyCode(string code) => counties.GetValueOrDefault(code);

    public static bool Exists(Municipality m, DateOnly date) => m.RegistryKey != "0330" || date.Year >= 2003;

    private static void Check(DateOnly on)
    {
        if (on.Year is < 1999 or > 2026)
        {
            throw Errors.Field("DATE_OUT_OF_RANGE", "Code assignments cover 1999 through 2026.");
        }
    }

    // SCB Kommunändringar 1974–idag, columns 1999–2002, 2003–2006, 2007, 2008–.
    public static string? Code(Municipality place, DateOnly on)
    {
        Check(on);
        if (!Exists(place, on))
        {
            return null;
        }

        return place.RegistryKey == "0331" && on.Year < 2007 ? "1917" : place.RegistryKey;
    }

    public Municipality? Lookup(string code, DateOnly on) =>
        municipalities.SingleOrDefault(m => Code(m, on) == code);

    public string Name(County county, DateOnly on, Codes codes)
    {
        Check(on);
        return codes.Names[county.RegistryKey];
    }

    public MunicipalityProfile? Profile(Municipality place, DateOnly on, Codes codes)
    {
        if (Code(place, on) is not string code)
        {
            return null;
        }

        string name = place.RegistryKey switch
        {
            "2023" when on.Year < 2008 => "Malung",
            "0114" when on.Year < 2003 => "Upplands-Väsby",
            _ => codes.Names[place.RegistryKey]
        };
        return new(code, name, counties[code[..2]]);
    }

    public Connection<MunicipalityEdge> List(County? county, DateOnly on, int first, string? after)
    {
        var rows = municipalities.Select(m => (Place: m, Code: Code(m, on)))
            .Where(x => x.Code != null && (county == null || x.Code[..2] == county.RegistryKey))
            .OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Place.Id).ToArray();
        return Paging.Page(rows, first, after, $"geo-v1|{county?.Id}|{on:yyyy-MM-dd}",
            (r, cursor) => new MunicipalityEdge(cursor, r.Place));
    }
}
