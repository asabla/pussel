namespace Pussel.Domains;

public record Dataset(string Id, string Title, string PublisherName, string Uri, string Licence,
    int FirstYear = 0, int LastYear = 0, string Description = "", string Attribution = "Statistics Sweden") : INode;

public record DatasetEdge(string Cursor, Dataset Node);

// Only these reviewed resources are visible, including through node(). The
// private DCAT staging area is deliberately outside this lookup.
public static class Catalogue
{
    private const string Cc0 = "https://creativecommons.org/publicdomain/zero/1.0/";

    private static Dataset Table(string id, string code, string title, int first, int last, string description) =>
        new(id, title, "Statistics Sweden", "https://statistikdatabasen.scb.se/api/v2/tables/" + code,
            Cc0, first, last, description);

    public static readonly Dataset Annual = Table("12d535dbb722408f92e24f6966bf8758", "TAB638",
        "Population by region, marital status, age and sex. Year 1968–2024", 1999, 2024,
        "Year-end population totals and age groups aggregated from single ages.");

    public static readonly Dataset Recent = Table("cf8a18e88450493889099b3ae03631e7", "TAB6776",
        "Population by region, age (extended age groups) and sex. Year 2025", 2025, 2025,
        "Published population totals and age groups with disclosure control.");

    private const string Movement = "Annual births, deaths, population growth and migration, including international movements.";
    public static readonly Dataset Changes = Table("f614e66c88534c55badcc9c1e19a48e4", "TAB5169",
        "Population statistics per quarter/half year/year by region and sex. Year 2000–2024", 2000, 2024, Movement);

    public static readonly Dataset RecentChanges = Table("097c96a309b94d56940cd4c2ed972881", "TAB6481",
        "Population statistics per quarter/half year/year by region and sex. Year 2025–2026", 2025, 2025, Movement);

    private static Dataset Tax(string id, string kpi, string title, string description) =>
        new(id, title, "RKA / Kolada", "https://api.kolada.se/v3/kpi/" + kpi, "https://kolada.se/om-oss/api/",
            2003, 2026, description, "Källa: Kolada");

    public static readonly Dataset[] Taxes = [
        Tax("2d949cb1fc5941fea9c1eb09581f1ed3","N00900","Skattesats, totalt (%)","Total local income tax rate, percent."),
        Tax("84e227675ad84baf864b155878cfb671","N00901","Skattesats till kommun (%)","Municipal income tax rate, percent."),
        Tax("eeb575e82d3b4adde51556baec62f4ba","N00902","Skattesats till region, (%)","Regional income tax rate, percent.")
    ];

    private static readonly Dataset[] Public = [
        Annual,Recent,Changes,RecentChanges,..Taxes,
        new("49990d4302c3405cbd6ff7cdd0444368","Län och kommuner 2026","Statistics Sweden",
            Scb.Geography.Url,Cc0,2026,2026,"Official county and municipality names and codes."),
        new("85e41df8ef314ea2a1cfbf196bdf1e86","Kommunändringar 1974–idag","Statistics Sweden",
            "https://www.scb.se/contentassets/6a74a52b28994e2bbe23dcdd6754987c/knkodnyckel.xls",
            Cc0,1999,2026,"Municipality code and name changes used in the historical registry.")
    ];

    public static Dataset? Node(string id) => Public.SingleOrDefault(x => x.Id == id);

    public static Connection<DatasetEdge> Search(string? search, int first, string? after)
    {
        var term = search?.Trim().ToUpperInvariant() ?? "";
        if (term.Length > 150)
        {
            throw Errors.Field("INVALID_SEARCH", "Search text must be at most 150 characters.");
        }

        var rows = Public.Where(d => new[] { d.Title, d.Description, d.PublisherName, d.Uri }.Any(s =>
            s.Contains(term, StringComparison.OrdinalIgnoreCase))).OrderBy(x => x.Title, StringComparer.Ordinal).ThenBy(x => x.Id).ToArray();
        return Paging.Page(rows, first, after, $"catalogue-1|{term}|{string.Join(',', rows.Select(x => x.Id))}",
            (r, cursor) => new DatasetEdge(cursor, r));
    }
}
