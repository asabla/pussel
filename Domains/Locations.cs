using System.Text.Json;

namespace Pussel.Domains;

public record MappedSite(string Id, string? Name, double Longitude, double Latitude);

public record SiteEdge(string Cursor, MappedSite Node);

public record SitePage(DateOnly Snapshot, int TotalCount, SiteEdge[] Edges, PageInfo PageInfo);

public record MapBounds(double West, double South, double East, double North)
{
    public void Validate()
    {
        if (!(West >= -180 && East <= 180 && West <= East &&
            South >= -90 && North <= 90 && South <= North))
        {
            throw Errors.Field("INVALID_BOUNDS", "Use ordered WGS 84 bounds within ±180° longitude and ±90° latitude.");
        }
    }

    public bool Contains(MappedSite site) =>
        site.Longitude >= West && site.Longitude <= East &&
        site.Latitude >= South && site.Latitude <= North;
}

public static class Locations
{
    public static SitePage? Browse(Indicator series, MapBounds? within, string? search, int first, string? after)
    {
        within?.Validate();
        if (series.Snapshot is not DateOnly snapshot)
        {
            return null;
        }

        string term = search?.Trim() ?? "";
        var rows = series.Store.Sites(series, within).Where(site =>
            (within == null || within.Contains(site)) &&
            (term.Length == 0 || site.Name?.Contains(term, StringComparison.OrdinalIgnoreCase) == true)).ToArray();

        // Site IDs have a stable order within the snapshot. A different map
        // extent, search or source revision must start a new page sequence.
        string scope = JsonSerializer.Serialize(new
        {
            series.Id,
            series.Source.Sha256,
            within,
            term
        });
        var page = Paging.Page(rows, first, after, scope, (site, cursor) => new SiteEdge(cursor, site), indexed: true);
        return new(snapshot, rows.Length, page.Edges, page.PageInfo);
    }
}
