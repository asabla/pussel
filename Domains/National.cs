using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pussel.Domains;

public record PortalDistribution(string Uri, string Title, bool Service, string[] Services, string[] Formats,
    string[] Licences, string[] AccessUrls, string[] Downloads, string[] Endpoints);

public record PortalRecord(string Uri, string Kind, string Title, string[] Titles, string? Publisher,
    string? Modified, string[] Keywords, string[] Themes, string[] Rights, string[] LandingPages,
    string[] Documentation, string[] Endpoints, string[] Services, string[] Formats, string[] Licences,
    PortalDistribution[] Distributions)
{
    [JsonIgnore] public string[] Subjects { get; internal set; } = [];
    public bool HasData => SourceIds.Length > 0;
    public bool HasService => Kind == "SERVICE" || Services.Length > 0 || Distributions.Any(d => d.Service);
    public bool HasDownload => Distributions.Any(d => d.Downloads.Length > 0);
    [JsonIgnore] public string[] SourceIds { get; internal set; } = [];
    internal string Text { get; } = string.Join(' ', new[] { Uri, Publisher, Kind }.Concat(Titles)
        .Concat(Keywords).Concat(Themes).Concat(Formats).Concat(Endpoints));
}

public record AnnualSource(string Id, string Title, string Topic, string Publisher, string Provider,
    string? PortalUri, string Url, string Sha256, string? Updated, string Licence, string Method, string[] Notes)
{
    public SourcePart[] Parts { get; init; } = [];
    public int SeriesCount { get; internal set; }
}

public record SourcePart(string Year, string PortalUri, string Url, string Sha256);
public record AnnualValue(int Year, double? Value, string? Flag, int? Samples)
{
    public string? Publication { get; init; }
    [JsonIgnore] public StatisticalSource? Attribution { get; internal set; }
}
public record AxisValue(string Dimension, string Code, string Label);
public record Indicator(AxisValue[] Axes, string Id, string SourceId, string Label, string Unit, AnnualValue[] Points)
{
    [JsonIgnore] public AnnualSource Source { get; internal set; } = null!;
    internal string Text { get; set; } = "";
    public int FirstYear { get; } = Points.First(p => p.Value.HasValue).Year;
    public int LastYear { get; } = Points.Last(p => p.Value.HasValue).Year;
    public int ObservationCount { get; } = Points.Count(p => p.Value.HasValue);
}

public record AnnualPanel(Indicator[] Columns, PanelRow[] Rows);
public record PanelRow(int Year, double?[] Values, string?[] Flags, int?[] Samples);
public record Facet(string Value, int Count);
public record Coverage(DateOnly Retrieved, string Source, string Sha256, int Records, int Datasets, int DatasetSeries,
    int Services, int Distributions, int ServiceDistributions, int ServiceEndpoints, int ServiceAccessUrls,
    int DatasetsWithService, int MissingDistributions, int LinkedRecords, int Series, int Observations,
    Facet[] Topics, AnnualSource[] Sources);

public record PortalEdge(string Cursor, PortalRecord Node);
public record IndicatorEdge(string Cursor, Indicator Node);
public record PortalPage(int TotalCount, PortalEdge[] Edges, PageInfo PageInfo, Facet[] Publishers, Facet[] Themes, Facet[] Formats, Facet[] Subjects);
public record IndicatorPage(int TotalCount, IndicatorEdge[] Edges, PageInfo PageInfo, Facet[] Topics, Facet[] Publishers);
public record PortalFilter(string? Search, string? Kind, string? Publisher, string? Theme, string? Format,
    string? Licence, string? Access, bool? HasService, bool? HasDownload, bool? HasData);
public record IndicatorFilter(string? Search, string? Topic, string? Publisher, string? SourceId, string? PortalUri, int? Year, string[]? Selections);

public sealed class NationalBudget
{
    // A public graph can contain cycles. Bound collection expansion even at shallow query depths.
    private int related;
    public T[] Traverse<T>(T[] items)
    {
        if (Interlocked.Add(ref related, items.Length) > 3000)
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Narrow the subjects or relationships in this query.");
        return items;
    }
    private int seriesSlots;
    public void ReserveSeries(int first)
    {
        if (first is >= 0 and <= 100 && Interlocked.Add(ref seriesSlots, Math.Max(1, first)) > 1000)
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Select up to 1,000 series per request.");
    }
    private int scans;
    public National Reserve()
    {
        if (Interlocked.Increment(ref scans) > 12)
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Use at most 12 discovery, portal or indicator searches per request.");
        return National.Current.Value;
    }
}

/// <summary>One reviewed release per process. No network activity or mutable data in request paths.</summary>
public sealed class National
{
    private record Release(DateOnly Retrieved, string Source, string Sha256, int MissingDistributions,
        int DistributionCount, int ServiceDistributionCount, PortalRecord[] Records, AnnualSource[] Sources, Indicator[] Series);

    public static readonly Lazy<National> Current = new(() => new National());
    public Coverage Coverage { get; }
    public Discovery Discovery { get; }
    private readonly Dictionary<string, PortalRecord> records;
    private readonly Dictionary<string, Indicator> indicators;
    private readonly string revision;
    private readonly Indicator[] allIndicators;
    private readonly Facet[] indicatorPublishers;

    private National()
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Data", "national.json.gz"));
        revision = Convert.ToHexStringLower(SHA256.HashData(file));
        if (revision != "52b72d94c66c4fb4e456a7c8ac3ee1457ce54025ff3e840a13f3ccd23c0d2dcb")
            throw new InvalidDataException("Unreviewed national snapshot.");
        file.Position = 0;
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        var data = JsonSerializer.Deserialize<Release>(gzip, JsonSerializerOptions.Web)!;
        records = data.Records.ToDictionary(r => r.Uri);
        allIndicators = data.Series;
        indicators = data.Series.ToDictionary(s => s.Id);
        var sources = data.Sources.ToDictionary(s => s.Id);
        var links = data.Sources.SelectMany(s => s.Parts.Select(p => p.PortalUri).Append(s.PortalUri)
            .OfType<string>().Distinct().Select(uri => (uri, s.Id)));
        foreach (var group in links.GroupBy(link => link.uri))
            records[group.Key].SourceIds = group.Select(link => link.Id).ToArray();
        foreach (var s in data.Series)
        {
            s.Source = sources[s.SourceId];
            s.Source.SeriesCount++;
            s.Text = string.Join(' ', s.Id, s.Label, s.Unit, s.Source.Title, s.Source.Topic, s.Source.Publisher, s.Source.Provider);
        }
        var services = data.Records.Where(r => r.Kind == "SERVICE").ToArray();
        Coverage = new(data.Retrieved, data.Source, data.Sha256, records.Count,
            data.Records.Count(r => r.Kind == "DATASET"), data.Records.Count(r => r.Kind == "SERIES"),
            services.Length, data.DistributionCount, data.ServiceDistributionCount,
            services.SelectMany(r => r.Endpoints).Distinct().Count(),
            data.Records.SelectMany(r => r.Distributions).Where(d => d.Service).SelectMany(d => d.AccessUrls).Distinct().Count(),
            data.Records.Count(r => r.Kind == "DATASET" && r.HasService), data.MissingDistributions,
            data.Records.Count(r => r.SourceIds.Length > 0), indicators.Count, data.Series.Sum(s => s.ObservationCount),
            Facets(data.Series.Select(s => s.Source.Topic)), data.Sources);
        indicatorPublishers = Facets(data.Series.Select(s => s.Source.Publisher));
        Discovery = new Discovery(revision, indicators, Coverage);
        foreach (var record in records.Values) record.Subjects = Discovery.Subjects(record);
    }

    private static Facet[] Facets(IEnumerable<string?> values) => values.OfType<string>()
        .GroupBy(v => v, StringComparer.OrdinalIgnoreCase).Select(g => new Facet(g.Key, g.Count()))
        .OrderByDescending(f => f.Count).ThenBy(f => f.Value, StringComparer.Ordinal).Take(25).ToArray();

    private static string[] Terms(string? search, params string?[] filters)
    {
        var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (search?.Length > 200 || words.Length > 8 || filters.Any(f => f?.Length > 2048))
            throw Errors.Field("INVALID_FILTER", "Use up to eight words and 200 characters. Filters have a 2048 character limit.");
        return words;
    }
    private static bool Like(string? text, string? term) =>
        term == null || text?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;
    private static bool Match(string[] values, string? term) =>
        term == null || values.Contains(term, StringComparer.OrdinalIgnoreCase);

    public PortalRecord? Find(string uri) => records.GetValueOrDefault(uri);

    public PortalPage Portal(PortalFilter f, int first, string? after)
    {
        var terms = Terms(f.Search, f.Publisher, f.Theme, f.Format, f.Licence, f.Access);
        var rows = records.Values.Where(r => (f.Kind == null || r.Kind == f.Kind)
            && (f.HasData == null || f.HasData == (r.SourceIds.Length > 0))
            && (f.HasService == null || f.HasService == r.HasService)
            && (f.HasDownload == null || f.HasDownload == r.HasDownload)
            && Like(r.Publisher, f.Publisher) && (Match(r.Themes, f.Theme) || Match(r.Subjects, f.Theme)) && Match(r.Formats, f.Format)
            && (f.Access == null || r.Rights.Any(v => v.Equals(f.Access, StringComparison.OrdinalIgnoreCase)
                || v.EndsWith("/" + f.Access, StringComparison.OrdinalIgnoreCase)))
            && (f.Licence == null || r.Licences.Any(v => Like(v, f.Licence)))
            && terms.All(w => Like(r.Text, w) || r.Subjects.Any(s => Like(s, w)))).ToArray();
        var page = Paging.Page(rows, first, after, "portal|" + Discovery.Version + JsonSerializer.Serialize(f),
            (r, c) => new PortalEdge(c, r), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo, Facets(rows.Select(r => r.Publisher)),
            Facets(rows.SelectMany(r => r.Themes.Distinct(StringComparer.OrdinalIgnoreCase))),
            Facets(rows.SelectMany(r => r.Formats.Distinct(StringComparer.OrdinalIgnoreCase))),
            Facets(rows.SelectMany(r => r.Subjects)));
    }

    public IndicatorPage Indicators(IndicatorFilter f, int first, string? after)
    {
        var terms = Terms(f.Search, f.Topic, f.Publisher, f.SourceId, f.PortalUri);
        var selections = f.Selections ?? [];
        if (selections.Length > 10 || selections.Any(s => s.Length > 256 || s.IndexOf('=') < 1 || s.EndsWith('=')))
            throw Errors.Field("INVALID_SELECTION", "Use up to 10 dimension=code pairs.");
        var pairs = selections.Select(s => s.Split('=', 2)).ToArray();
        // Paging an entire release should not rescan and regroup it for each page.
        bool unfiltered = f.Topic == null && f.SourceId == null && f.PortalUri == null &&
            f.Publisher == null && f.Year == null && terms.Length == 0 && pairs.Length == 0;
        var rows = unfiltered ? allIndicators : allIndicators.Where(i => (f.Topic == null || f.Topic.Equals(i.Source.Topic, StringComparison.OrdinalIgnoreCase))
            && (f.SourceId == null || i.SourceId == f.SourceId)
            && (f.PortalUri == null || i.Source.PortalUri == f.PortalUri || i.Source.Parts.Any(p => p.PortalUri == f.PortalUri)
                || i.Points.Any(p => p.Attribution?.PortalUri == f.PortalUri))
            && Like(i.Source.Publisher, f.Publisher) && terms.All(w => Like(i.Text, w))
            && pairs.All(p => i.Axes.Any(a => a.Dimension == p[0] && a.Code == p[1]))
            && (f.Year == null || i.Points.Any(p => p.Year == f.Year && p.Value.HasValue))).ToArray();
        var page = Paging.Page(rows, first, after, "series|" + revision + JsonSerializer.Serialize(f),
            (r, c) => new IndicatorEdge(c, r), indexed: true);
        if (unfiltered) return new(rows.Length, page.Edges, page.PageInfo, Coverage.Topics, indicatorPublishers);
        return new(rows.Length, page.Edges, page.PageInfo, Facets(rows.Select(i => i.Source.Topic)),
            Facets(rows.Select(i => i.Source.Publisher)));
    }

    public AnnualPanel Compare(string[] ids, int from, int to)
    {
        if (from < 1950 || to > 2025 || from > to)
            throw Errors.Field("INVALID_YEAR_RANGE", "Use a year range from 1950 to 2025 in ascending order.");
        if (ids.Length is < 1 or > 20 || ids.Distinct().Count() != ids.Length)
            throw Errors.Field("INVALID_SELECTION", "Choose between 1 and 20 distinct indicator IDs.");
        var columns = ids.Select(id => indicators.GetValueOrDefault(id) ??
            throw Errors.Field("UNKNOWN_INDICATOR", "Unknown indicator ID. Use indicators to find a series.")).ToArray();
        var rows = Enumerable.Range(from, to - from + 1).Select(year =>
        {
            var cells = columns.Select(i => i.Points.FirstOrDefault(p => p.Year == year)).ToArray();
            return new PanelRow(year, cells.Select(p => p?.Value).ToArray(), cells.Select(p => p?.Flag).ToArray(),
                cells.Select(p => p?.Samples).ToArray());
        }).ToArray();
        return new(columns, rows);
    }
}
