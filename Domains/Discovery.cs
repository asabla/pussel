using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Pussel.Domains;

public record StatisticalSource(string Publisher, string Title, string Method, string Licence,
    DateOnly Retrieved, string? Updated, string[] Notes, string? PortalUri = null, string? Url = null);

public record Reading(int Year, double? Value, string Unit, string? Note, string? Flag,
    int? Samples, StatisticalSource Source)
{
    public string Status => Value.HasValue ? "AVAILABLE" : "NO_OBSERVATION";
}

public record BreakdownFilter(string Dimension, string Value);

public record Category(string Dimension, string Value);

public record Breakdown(string Dimension, string[] Options);

public record Subject(string Field, string Name, string Description, int MeasureCount, int SeriesCount);

public record SwedenYear(int Year)
{
    public static IEnumerable<int> Range(int from, int to)
    {
        if (from < 1950 || to > 2026 || from > to)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Use an ascending year range within 1950–2026.");
        }

        return Enumerable.Range(from, to - from + 1);
    }
}

public record StatisticalSeries(string Topic, string Measure, string Name, string Description, string Unit, Category[] Categories,
    string? Path, StatisticalSource Source, Indicator Data, string Search)
{
    public string Selector { get; internal set; } = "";
    public int FirstYear => Data.FirstYear;
    public int LastYear => Data.LastYear;
    public int ObservationCount => Data.ObservationCount;
    public Reading Latest => At(LastYear);

    public Reading At(int year)
    {
        if (year is < 1950 or > 2026)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Select a year within 1950–2026.");
        }

        var point = Data.Points.FirstOrDefault(p => p.Year == year);
        var note = point?.Value == null ? point?.Flag != null
            ? "The publisher provided a marker without a numeric value. Check the source notes."
            : year < FirstYear || year > LastYear ? "Outside this series’ numeric coverage."
            : "No observation for this year." : point.Flag switch
            {
                "p" => "Provisional value.",
                "b" => "Break in the time series. Comparisons across this year may be misleading.",
                "d" => "Definition differs. Check the source methodology.",
                "e" => "Estimated value.",
                "be" => "Estimated value and break in the time series.",
                "i" => "See the publisher’s information for this value.",
                "Y" or "G,Y" => "Includes monthly readings marked as aggregated or of uncertain quality.",
                _ => null
            };
        return new(year, point?.Value, Unit, note, point?.Flag, point?.Samples, point?.Attribution ?? Source);
    }

    public Reading[] Observations(int? from, int? to)
    {
        if (from is < 1950 or > 2026 || to is < 1950 or > 2026 || (from.HasValue && to.HasValue && from > to))
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Use an ascending year range within 1950–2026.");
        }

        int start = from ?? FirstYear, end = to ?? LastYear;
        return start > end ? [] : SwedenYear.Range(start, end).Select(At).ToArray();
    }
}

public record MeasureEdge(string Cursor, Measure Node);

public record MeasureConnection(int TotalCount, MeasureEdge[] Edges, PageInfo PageInfo);

public record StatisticalSeriesEdge(string Cursor, StatisticalSeries Node);

public record StatisticalSeriesConnection(int TotalCount, StatisticalSeriesEdge[] Edges, PageInfo PageInfo,
    Breakdown[] Breakdowns);

public record Measure(string Name, string Description, string Topic, string Path, string Search,
    StatisticalSeries[] Items, string Scope)
{
    public int SeriesCount => Items.Length;
    public int FirstYear => Items.Min(s => s.FirstYear);
    public int LastYear => Items.Max(s => s.LastYear);
    public string[] Units => Items.Select(s => s.Unit).Distinct().ToArray();
    public Breakdown[] Breakdowns => Options(Items);

    internal static Breakdown[] Options(StatisticalSeries[] rows) => rows.SelectMany(s => s.Categories)
        .GroupBy(c => c.Dimension).Select(g => new Breakdown(g.Key, g.Select(c => c.Value).Distinct().ToArray())).ToArray();

    public StatisticalSeriesConnection Series(string? search, BreakdownFilter[]? filters, int? year, int first, string? after)
    {
        var words = Discovery.Words(search);
        filters ??= [];
        if (year is < 1950 or > 2026)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Select a year within 1950–2026.");
        }

        ValidateFilters(filters);
        var rows = Items.Where(s => words.All(w => Discovery.MatchesWord(s.Search, w))
            && filters.All(f => Matches(s, f))
            && (year == null || s.Data.Points.Any(p => p.Year == year && p.Value.HasValue))).ToArray();

        var scope = Scope + JsonSerializer.Serialize(new
        {
            search,
            filters,
            year
        });
        var page = Paging.Page(rows, first, after, scope,
            (s, c) => new StatisticalSeriesEdge(c, s), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo, Options(rows));
    }

    private void ValidateFilters(BreakdownFilter[] filters)
    {
        if (filters.Length > 10 || filters.Any(f => f.Dimension.Length > 100 || f.Value.Length > 1024) ||
            filters.Select(f => f.Dimension).Distinct(StringComparer.OrdinalIgnoreCase).Count() != filters.Length)
        {
            throw Errors.Field("INVALID_FILTER", "Choose at most one value per breakdown and up to ten breakdowns.");
        }

        foreach (var filter in filters)
        {
            if (!Items[0].Categories.Any(c => c.Dimension.Equals(filter.Dimension, StringComparison.OrdinalIgnoreCase)))
            {
                throw Errors.Field("INVALID_FILTER", "Unknown breakdown. Select a dimension from breakdowns.");
            }

            if (!Items.Any(s => Matches(s, filter)))
            {
                throw Errors.Field("INVALID_FILTER", "Unknown category. Select a value from the breakdown options.");
            }
        }
    }

    private static bool Matches(StatisticalSeries s, BreakdownFilter f) => s.Categories.Any(c =>
        c.Dimension.Equals(f.Dimension, StringComparison.OrdinalIgnoreCase) && c.Value.Replace('–', '-').Equals(f.Value.Replace('–', '-'), StringComparison.OrdinalIgnoreCase));
}

public record StatisticsTopic(Subject Subject, string Type, Dictionary<string, Measure> Groups,
    Dictionary<string, StatisticalSeries> Headlines);

/// <summary>Bind the locally reviewed semantic vocabulary to exactly one national release.</summary>
public sealed partial class Discovery
{
    private record Metadata(string Revision, TopicSpec[] Topics, Dictionary<string, string> Themes, Bindings Bindings, EvidenceRule[] Evidence);

    private record TopicSpec(string Field, string Name, string Type, string Description, Group[] Groups, Headline[] Headlines);

    private record Group(string Field, string Name, string Description, string Aliases, string[] Inputs, string[] Dimensions, Item[] Items);

    private record Item(string Id, string[] Values, string Unit, string Aliases);

    private record Headline(string Id, string Field, string Name, string Description, string Aliases);

    public StatisticsTopic[] Areas
    {
        get;
    }

    public Subject[] Topics
    {
        get;
    }

    private readonly Dictionary<string, Measure> bySource = [];
    private readonly Dictionary<string, HashSet<string>> continuations = [];
    private readonly Dictionary<string, string> themes;
    private readonly string version;

    internal string Version => version;

    internal Discovery(string revision, Dictionary<string, Indicator> all, Coverage coverage)
    {
        var map = ReadMetadata(revision, out version);
        themes = map.Themes;

        var sources = AttributeObservations(coverage, all.Values);
        var typed = new Dictionary<string, StatisticalSeries>();
        Areas = BuildTopics(map, all, sources, typed);

        filters = map.Bindings.Filters;
        BindSelections(map.Bindings, typed);
        Topics = Areas.Select(a => a.Subject).ToArray();
        foreach (var (area, spec) in Areas.Zip(map.Topics))
        {
            foreach (var h in spec.Headlines)
            {
                area.Headlines.Add(h.Field, typed[h.Id]);
            }
        }

        BuildModel();
        BindEvidence(map.Evidence, typed, all, sources);
        if (typed.Count != all.Count || bySource.Count != sources.Count)
        {
            throw new InvalidDataException("Unmapped series or input.");
        }
    }

    private static Metadata ReadMetadata(string revision, out string version)
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Data", "semantics.json.gz"));
        version = Convert.ToHexStringLower(SHA256.HashData(file));
        if (version != "dfc170c664ef8db2f97bba6e3ef986ccab7d4882620789d52adf2367d21504e9")
        {
            throw new InvalidDataException("Unreviewed semantic map.");
        }

        file.Position = 0;
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        var map = JsonSerializer.Deserialize<Metadata>(gzip, JsonSerializerOptions.Web)!;
        if (map.Revision != revision)
        {
            throw new InvalidDataException("Rebuild the mappings for this release.");
        }

        return map;
    }

    private Dictionary<string, StatisticalSource> AttributeObservations(Coverage coverage, IEnumerable<Indicator> indicators)
    {
        var sources = coverage.Sources.ToDictionary(s => s.Id, s => new StatisticalSource(s.Publisher, s.Title, s.Method,
            s.Licence, coverage.Retrieved, s.Updated, s.Notes, s.PortalUri, s.Url));
        var reports = coverage.Sources.SelectMany(s => s.Parts.Select(p => (s.Id, Part: p)))
            .ToDictionary(x => (x.Id, int.Parse(x.Part.Year, CultureInfo.InvariantCulture)),
                x => sources[x.Id] with { PortalUri = x.Part.PortalUri, Url = x.Part.Url });

        foreach (var series in indicators)
        {
            foreach (var point in series.Points)
            {
                if (point.Publication is { } publication)
                {
                    point.Attribution = sources[publication];
                    if (!continuations.TryGetValue(publication, out var previous))
                    {
                        previous = [];
                        continuations.Add(publication, previous);
                    }

                    previous.Add(series.SourceId);
                }
                else if (reports.TryGetValue((series.SourceId, point.Year), out var part))
                {
                    point.Attribution = part;
                }
            }
        }

        return sources;
    }

    private StatisticsTopic[] BuildTopics(Metadata map, Dictionary<string, Indicator> all,
        Dictionary<string, StatisticalSource> sources, Dictionary<string, StatisticalSeries> typed)
    {
        var headlines = map.Topics.SelectMany(topic => topic.Headlines.Select(headline =>
            (Headline: headline, Path: $"sweden.{topic.Field}.{headline.Field}")));
        var direct = headlines.ToDictionary(entry => entry.Headline.Id);

        var subjects = new List<StatisticsTopic>();
        foreach (var topic in map.Topics)
        {
            var groups = new Dictionary<string, Measure>();
            foreach (var group in topic.Groups)
            {
                var rows = new List<StatisticalSeries>();
                foreach (var item in group.Items)
                {
                    var raw = all[item.Id];
                    var (headline, shortcut) = direct.GetValueOrDefault(item.Id);
                    var series = CreateSeries(topic, group, item, raw, headline, shortcut, sources);
                    rows.Add(series);
                    typed.Add(raw.Id, series);
                }

                var measure = CreateMeasure(topic, group, rows);
                groups.Add(group.Field, measure);
                foreach (var id in group.Inputs)
                {
                    bySource.Add(id, measure);
                }
            }

            var seriesCount = groups.Values.Sum(measure => measure.SeriesCount);
            var subject = new Subject(topic.Field, topic.Name, topic.Description, groups.Count, seriesCount);
            subjects.Add(new StatisticsTopic(subject, topic.Type, groups, []));
        }

        return subjects.ToArray();
    }

    private Measure CreateMeasure(TopicSpec topic, Group group, List<StatisticalSeries> rows)
    {
        var path = $"sweden.{topic.Field}.{group.Field}";
        var search = Normalize(string.Join(' ', topic.Name, topic.Field, group.Name, group.Aliases, group.Description, path));
        var ordered = rows.OrderByDescending(series => series.Path != null).ToArray();

        return new Measure(group.Name, group.Description, topic.Name, path, search, ordered, version + "|" + path + "|");
    }

    private static StatisticalSeries CreateSeries(TopicSpec topic, Group group, Item item, Indicator raw,
        Headline? headline, string? shortcut, Dictionary<string, StatisticalSource> sources)
    {
        if (!group.Inputs.Contains(raw.SourceId) || item.Values.Length != group.Dimensions.Length)
        {
            throw new InvalidDataException("Inconsistent semantic category.");
        }

        var categories = group.Dimensions.Zip(item.Values, (k, v) => new Category(k, v)).ToArray();
        var name = headline?.Name ?? (categories.Length == 0 ? group.Name : group.Name + " · " + string.Join(" · ", item.Values));
        var searchable = Normalize(string.Join(' ', name, headline?.Aliases, shortcut, item.Aliases, item.Unit,
            raw.Label, string.Join(' ', item.Values), string.Join(' ', group.Dimensions)));

        return new StatisticalSeries(topic.Name, group.Name, name, headline?.Description ?? group.Description, item.Unit, categories, shortcut,
            sources[raw.SourceId], raw, searchable);
    }

    // Match word prefixes so "employment" does not match "unemployment".
    private static string Normalize(string value)
    {
        var result = new StringBuilder(" ");
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            result.Append(char.IsLetterOrDigit(c) || c == '%' ? char.ToLowerInvariant(c) : ' ');
        }

        return result.Append(' ').ToString();
    }

    // Short sex terms and numbers must not match unrelated prefixes like "mental" or "150".
    private static string WordPattern(string word) =>
        " " + word + (word is "men" or "man" or "male" or "women" or "female" or "kvinnor"
            || char.IsDigit(word[0]) ? " " : "");

    internal static bool MatchesWord(string text, string word) =>
        text.Contains(WordPattern(word), StringComparison.Ordinal);

    private static bool MatchesAll(string text, string[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (!text.Contains(pattern, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    internal static string[] Words(string? search)
    {
        if (search?.Length > 200)
        {
            throw Errors.Field("INVALID_FILTER", "Use at most 200 characters.");
        }

        var words = Normalize(search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0 && !string.IsNullOrWhiteSpace(search))
        {
            throw Errors.Field("INVALID_FILTER", "Enter a word or number.");
        }

        if (words.Length > 8)
        {
            throw Errors.Field("INVALID_FILTER", "Use up to eight search terms.");
        }

        return words;
    }

    private static StatisticalSeries[] MatchItems(Measure g, string[] words)
    {
        if (words.Length == 0)
        {
            return g.Items;
        }

        var hasAge = g.Items[0].Categories.Any(c => c.Dimension == "Age");
        // Build word boundaries once per measure before scanning its series.
        var remaining = words.Where(w => (hasAge && char.IsDigit(w[0])) || !MatchesWord(g.Search, w))
            .Select(WordPattern).ToArray();
        return remaining.Length == 0 ? g.Items : g.Items.Where(s => MatchesAll(s.Search, remaining)).ToArray();
    }

    private IEnumerable<Measure> Matching(string[] words, string? topic)
    {
        foreach (var area in Areas)
        {
            if (topic != null && !IsTopic(area.Subject, topic))
            {
                continue;
            }

            var groups = topic == null ? area.Groups : subjectViews[area.Subject.Field];
            foreach (var g in groups.Values)
            {
                var items = MatchItems(g, words);
                if (items.Length > 0)
                {
                    yield return g with
                    {
                        Items = items
                    };
                }
            }
        }
    }

    public MeasureConnection Find(string? search, string? topic, int first, string? after)
    {
        var words = Words(search);
        var scope = version + JsonSerializer.Serialize(new
        {
            search,
            topic
        });
        var groups = Matching(words, topic).Select(g => g with { Scope = g.Scope + scope });
        var rows = groups.OrderByDescending(g => words.Length > 0 && g.Items.Any(s => s.Path != null && words.All(w => Discovery.MatchesWord(s.Search, w))))
            .ThenByDescending(g => words.Count(w => MatchesWord(Normalize(g.Name), w)))
            // Prefer a general heading to its qualified variants when scores tie.
            .ThenBy(g => words.Length == 0 ? 0 : g.Name.Length).ToArray();
        var page = Paging.Page(rows, first, after, scope, (g, c) => new MeasureEdge(c, g), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo);
    }

    public Measure[] Linked(PortalRecord record) => record.SourceIds
        .SelectMany(id => continuations.TryGetValue(id, out var earlier) ? earlier.Append(id) : [id])
        .Select(id => bySource[id]).Distinct().ToArray();

    public string[] Subjects(PortalRecord record) => record.Themes.Where(themes.ContainsKey).Select(k => themes[k])
        .Concat(Linked(record).Select(g => g.Topic)).Distinct().ToArray();
}
