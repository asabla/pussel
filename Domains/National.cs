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
    [JsonIgnore]
    public string[] Subjects { get; internal set; } = [];
    public bool HasData => SourceIds.Length > 0;
    public bool HasService => Kind == "SERVICE" || Services.Length > 0 || Distributions.Any(d => d.Service);
    public bool HasDownload => Distributions.Any(d => d.Downloads.Length > 0);
    [JsonIgnore]
    public string[] SourceIds { get; internal set; } = [];

    internal string Text
    {
        get;
    } = string.Join(' ', new[] { Uri, Publisher, Kind }.Concat(Titles)
        .Concat(Keywords).Concat(Themes).Concat(Formats).Concat(Endpoints));
}

public record AnnualSource(string Id, string Title, string Topic, string Publisher, string Provider,
    string? PortalUri, string Url, string Sha256, string? Updated, string Licence, string Method, string[] Notes)
{
    internal Dictionary<string, StatisticalSource> Publications { get; set; } = [];
    internal Dictionary<int, StatisticalSource> Reports { get; } = [];

    public DateOnly? Retrieved
    {
        get; init;
    }

    public SourcePart[] Parts { get; init; } = [];

    public int SeriesCount
    {
        get; internal set;
    }
}

public record SourcePart(string Year, string PortalUri, string Url, string Sha256);

public record AnnualValue(int Year, double? Value, string? Flag, int? Samples)
{
    public string? Publication
    {
        get; init;
    }

    [JsonIgnore]
    public StatisticalSource? Attribution
    {
        get; internal set;
    }
}

public record AxisValue(string Dimension, string Code, string Label);

public sealed class Indicator
{
    internal IStatisticsStore Store
    {
        get;
    }

    internal int Ordinal
    {
        get;
    }

    internal string Owner
    {
        get;
    }

    internal string[] Publications
    {
        get;
    }

    private readonly int[] years;

    public string Id
    {
        get;
    }

    public string SourceId => Source.Id;

    public AnnualSource Source
    {
        get;
    }

    public string Label
    {
        get;
    }

    public string Unit
    {
        get;
    }

    public DateOnly? Snapshot
    {
        get;
    }

    public AxisValue[] Axes => Store.Read(this).Axes;
    public AnnualValue[] Points => Store.Read(this).Points;
    public int FirstYear => years[0];
    public int LastYear => years[^1];
    public int ObservationCount => years.Length;

    internal bool HasYear(int year) => years.Contains(year);

    internal string Text => string.Join(' ', Id, Label, Unit, Source.Title, Source.Topic, Source.Publisher, Source.Provider);

    internal Indicator(SeriesSummary row, int ordinal, AnnualSource source, IStatisticsStore store)
    {
        Store = store;
        Ordinal = ordinal;
        Owner = row.Owner;
        Publications = row.Publications;
        years = row.Years;
        Id = row.Id;
        Label = row.Label;
        Unit = row.Unit;
        Snapshot = row.Snapshot;
        Source = source;
    }

    internal void Attribute(AnnualValue[] points)
    {
        foreach (var point in points)
        {
            point.Attribution = point.Publication is { } id
                ? Source.Publications[id] : Source.Reports.GetValueOrDefault(point.Year);
        }
    }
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
    // Allow one complete concept map, the subject list and one page of portal links.
    // Repeated visits through cycles still count against the same request.
    private static int TraversalLimit
    {
        get
        {
            var model = National.Current.Value.Discovery;
            return Math.Max(3000, model.ModelLinkCount + model.Topics.Length + 100);
        }
    }

    private int related;

    public T[] Traverse<T>(T[] items)
    {
        if (Interlocked.Add(ref related, items.Length) > TraversalLimit)
        {
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Narrow the subjects or relationships in this query.");
        }

        return items;
    }

    private int seriesSlots;

    public void ReserveSeries(int first)
    {
        if (first is >= 0 and <= 100 && Interlocked.Add(ref seriesSlots, Math.Max(1, first)) > 1000)
        {
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Select up to 1,000 series per request.");
        }
    }

    private int scans;

    public National Reserve()
    {
        if (Interlocked.Increment(ref scans) > 12)
        {
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Use at most 12 discovery, portal or indicator searches per request.");
        }

        return National.Current.Value;
    }
}

/// <summary>One reviewed release per process. Only the pinned database is consulted during requests.</summary>
public sealed class National
{
    private record Release(DateOnly Retrieved, string Source, string Sha256, int MissingDistributions,
        int DistributionCount, int ServiceDistributionCount, PortalRecord[] Records, AnnualSource[] Sources);

    public static readonly Lazy<National> Current = new(() => new National());

    public Coverage Coverage
    {
        get;
    }

    public Discovery Discovery
    {
        get;
    }

    private readonly Dictionary<string, PortalRecord> records;
    private readonly Dictionary<string, Indicator> indicators;
    private readonly string revision;
    private readonly Indicator[] allIndicators;
    private readonly Facet[] indicatorPublishers;

    private National() : this(PackageManifest.Read())
    {
    }

    private National(PackageManifest manifest) : this(manifest, new PostgresStatistics(manifest))
    {
    }

    internal National(PackageManifest manifest, IStatisticsStore store)
    {
        Store = store;
        revision = manifest.Revision;
        using var header = store.Header();
        var data = header.RootElement.GetProperty("release").Deserialize<Release>(JsonSerializerOptions.Web)!;
        records = data.Records.ToDictionary(r => r.Uri);
        var sources = data.Sources.ToDictionary(s => s.Id);
        var groups = new Dictionary<string, List<Discovery.Item>>();
        allIndicators = new Indicator[manifest.Catalogue.Series];
        int ordinal = 0;
        foreach (var row in store.Summaries())
        {
            var source = sources[row.SourceId];
            source.SeriesCount++;
            allIndicators[ordinal] = new Indicator(row, ordinal, source, store);
            ordinal++;
            if (row.Item is { } item)
            {
                if (!groups.TryGetValue(row.Field, out var group))
                {
                    group = [];
                    groups.Add(row.Field, group);
                }

                group.Add(new(row.Id, row.Position, item.Values, item.Unit));
            }
        }

        indicators = allIndicators.ToDictionary(s => s.Id);
        LinkSources(data);
        Coverage = DescribeCoverage(data);
        indicatorPublishers = Facets(allIndicators.Select(s => s.Source.Publisher));

        Discovery = new Discovery(manifest, header.RootElement.GetProperty("metadata"), groups, indicators, Coverage);
        foreach (var record in records.Values)
        {
            record.Subjects = Discovery.Subjects(record);
        }
    }

    internal IStatisticsStore Store
    {
        get;
    }

    private void LinkSources(Release data)
    {
        var links = data.Sources.SelectMany(s => s.Parts.Select(p => p.PortalUri).Append(s.PortalUri)
            .OfType<string>().Distinct().Select(uri => (uri, s.Id)));
        foreach (var group in links.GroupBy(link => link.uri))
        {
            records[group.Key].SourceIds = group.Select(link => link.Id).ToArray();
        }
    }

    private Coverage DescribeCoverage(Release data)
    {
        var services = data.Records.Where(r => r.Kind == "SERVICE").ToArray();
        return new(data.Retrieved, data.Source, data.Sha256, records.Count,
            data.Records.Count(r => r.Kind == "DATASET"), data.Records.Count(r => r.Kind == "SERIES"),
            services.Length, data.DistributionCount, data.ServiceDistributionCount,
            services.SelectMany(r => r.Endpoints).Distinct().Count(),
            data.Records.SelectMany(r => r.Distributions).Where(d => d.Service).SelectMany(d => d.AccessUrls).Distinct().Count(),
            data.Records.Count(r => r.Kind == "DATASET" && r.HasService), data.MissingDistributions,
            data.Records.Count(r => r.SourceIds.Length > 0), indicators.Count, allIndicators.Sum(s => s.ObservationCount),
            Facets(allIndicators.Select(s => s.Source.Topic)), data.Sources);
    }

    private static Facet[] Facets(IEnumerable<string?> values) => values.OfType<string>()
        .GroupBy(v => v, StringComparer.OrdinalIgnoreCase).Select(g => new Facet(g.Key, g.Count()))
        .OrderByDescending(f => f.Count).ThenBy(f => f.Value, StringComparer.Ordinal).Take(25).ToArray();

    private static string[] Terms(string? search, params string?[] filters)
    {
        var words = (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (search?.Length > 200 || words.Length > 8 || filters.Any(f => f?.Length > 2048))
        {
            throw Errors.Field("INVALID_FILTER", "Use up to eight words and 200 characters. Filters have a 2048 character limit.");
        }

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
        var rows = records.Values.Where(record =>
            MatchesAvailability(record, f) &&
            MatchesMetadata(record, f) &&
            terms.All(word => Like(record.Text, word) || record.Subjects.Any(subject => Like(subject, word)))).ToArray();

        var page = Paging.Page(rows, first, after, "portal|" + Discovery.Version + JsonSerializer.Serialize(f),
            (r, c) => new PortalEdge(c, r), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo, Facets(rows.Select(r => r.Publisher)),
            Facets(rows.SelectMany(r => r.Themes.Distinct(StringComparer.OrdinalIgnoreCase))),
            Facets(rows.SelectMany(r => r.Formats.Distinct(StringComparer.OrdinalIgnoreCase))),
            Facets(rows.SelectMany(r => r.Subjects)));
    }

    private static bool MatchesAvailability(PortalRecord record, PortalFilter filter) =>
        (filter.Kind == null || record.Kind == filter.Kind) &&
        (filter.HasData == null || filter.HasData == (record.SourceIds.Length > 0)) &&
        (filter.HasService == null || filter.HasService == record.HasService) &&
        (filter.HasDownload == null || filter.HasDownload == record.HasDownload);

    private static bool MatchesMetadata(PortalRecord record, PortalFilter filter) =>
        Like(record.Publisher, filter.Publisher) &&
        (Match(record.Themes, filter.Theme) || Match(record.Subjects, filter.Theme)) &&
        Match(record.Formats, filter.Format) &&
        (filter.Access == null || record.Rights.Any(right =>
            right.Equals(filter.Access, StringComparison.OrdinalIgnoreCase) ||
            right.EndsWith("/" + filter.Access, StringComparison.OrdinalIgnoreCase))) &&
        (filter.Licence == null || record.Licences.Any(value => Like(value, filter.Licence)));

    public IndicatorPage Indicators(IndicatorFilter f, int first, string? after)
    {
        var terms = Terms(f.Search, f.Topic, f.Publisher, f.SourceId, f.PortalUri);
        var pairs = ParseSelections(f.Selections ?? []);

        // Paging an entire release should not rescan and regroup it for each page.
        bool unfiltered = IsUnfiltered(f, terms, pairs);
        var rows = unfiltered ? allIndicators : allIndicators.Where(indicator =>
            MatchesSource(indicator, f) &&
            terms.All(word => Like(indicator.Text, word)) &&
            (f.Year == null || indicator.HasYear(f.Year.Value))).ToArray();

        if (pairs.Length > 0 && rows.Length > 0)
        {
            var matching = Store.SelectAxes(pairs, rows);
            rows = rows.Where(row => matching.Contains(row.Id)).ToArray();
        }

        var page = Paging.Page(rows, first, after, "series|" + revision + JsonSerializer.Serialize(f),
            (r, c) => new IndicatorEdge(c, r), indexed: true);
        Store.Prefetch(page.Edges.Select(edge => edge.Node));
        if (unfiltered)
        {
            return new(rows.Length, page.Edges, page.PageInfo, Coverage.Topics, indicatorPublishers);
        }

        return new(rows.Length, page.Edges, page.PageInfo, Facets(rows.Select(i => i.Source.Topic)),
            Facets(rows.Select(i => i.Source.Publisher)));
    }

    private static (string Dimension, string Code)[] ParseSelections(string[] selections)
    {
        if (selections.Length > 10 || selections.Any(s => s.Length > 256 || s.IndexOf('=') < 1 || s.EndsWith('=')))
        {
            throw Errors.Field("INVALID_SELECTION", "Use up to 10 dimension=code pairs.");
        }

        return selections.Select(value => value.Split('=', 2)).Select(pair => (pair[0], pair[1])).ToArray();
    }

    private static bool IsUnfiltered(IndicatorFilter f, string[] terms, (string Dimension, string Code)[] pairs) =>
        f.Topic == null && f.SourceId == null && f.PortalUri == null &&
        f.Publisher == null && f.Year == null && terms.Length == 0 && pairs.Length == 0;

    private static bool MatchesSource(Indicator indicator, IndicatorFilter filter) =>
        (filter.Topic == null || filter.Topic.Equals(indicator.Source.Topic, StringComparison.OrdinalIgnoreCase)) &&
        (filter.SourceId == null || indicator.SourceId == filter.SourceId) &&
        (filter.PortalUri == null || indicator.Source.PortalUri == filter.PortalUri ||
            indicator.Source.Parts.Any(part => part.PortalUri == filter.PortalUri) ||
            indicator.Publications.Any(id => indicator.Source.Publications[id].PortalUri == filter.PortalUri)) &&
        Like(indicator.Source.Publisher, filter.Publisher);

    public AnnualPanel Compare(string[] ids, int from, int to)
    {
        if (from < 1950 || to > 2026 || from > to)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Use a year range from 1950 to 2026 in ascending order.");
        }

        if (ids.Length is < 1 or > 20 || ids.Distinct().Count() != ids.Length)
        {
            throw Errors.Field("INVALID_SELECTION", "Choose between 1 and 20 distinct indicator IDs.");
        }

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
