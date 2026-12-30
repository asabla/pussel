using System.Collections.Concurrent;
using System.Globalization;
using System.Collections;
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

public record StatisticalSeries(string Topic, string Measure, string? CustomName, string Description, string Unit, Category[] Categories,
    string? Path, StatisticalSource Source, Indicator Data)
{
    public string Name => CustomName ?? (Categories.Length == 0 ? Measure :
        Measure + " · " + string.Join(" · ", Categories.Select(c => c.Value)));

    internal Func<Category[], string>? FormatSelector
    {
        get; set;
    }

    public string Selector => FormatSelector!(Categories);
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

// Each discovery connection shares one filter check across its nested series resolvers.
// Scan the full match set once so validation is independent of page size and cursor.
internal sealed class DiscoveryFilters(Measure[] matches)
{
    private readonly ConcurrentDictionary<string, Lazy<bool>> supported = new();

    internal bool Accepts(BreakdownFilter[] filters) =>
        supported.GetOrAdd(JsonSerializer.Serialize(filters),
            _ => new Lazy<bool>(() => matches.Any(measure => filters.All(measure.Supports)))).Value;
}

public record Measure(string Name, string Description, string Topic, string Path, string Search,
    StatisticalSeries[] Items, string Scope)
{
    internal DiscoveryFilters? SharedFilters
    {
        get; init;
    }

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
        var patterns = Discovery.Patterns(words);
        var rows = Items.Where(s => Discovery.MatchesAll(s, patterns)
            && filters.All(f => Matches(s, f))
            && (year == null || s.Data.HasYear(year.Value))).ToArray();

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

        if (filters.Length > 0 && SharedFilters?.Accepts(filters) == true)
        {
            return;
        }

        foreach (var filter in filters)
        {
            if (!HasDimension(filter))
            {
                throw Errors.Field("INVALID_FILTER", "Unknown breakdown. Select a dimension from breakdowns.");
            }

            if (!Items.Any(s => Matches(s, filter)))
            {
                throw Errors.Field("INVALID_FILTER", "Unknown category. Select a value from the breakdown options.");
            }
        }
    }

    private bool HasDimension(BreakdownFilter filter) => Items[0].Categories.Any(c =>
        c.Dimension.Equals(filter.Dimension, StringComparison.OrdinalIgnoreCase));

    internal bool Supports(BreakdownFilter filter) => HasDimension(filter) && Items.Any(s => Matches(s, filter));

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

    private record Group(string Field, string Name, string Description, string Aliases, string[] Inputs, string[] Dimensions, int Count);

    internal record Item(string Id, int Position, string[] Values, string Unit);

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

    internal Discovery(PackageManifest manifest, JsonElement metadata, Dictionary<string, List<Item>> items,
        Dictionary<string, Indicator> all, Coverage coverage)
    {
        version = manifest.Version;
        var map = metadata.Deserialize<Metadata>(JsonSerializerOptions.Web)!;
        if (map.Revision != manifest.Revision)
        {
            throw new InvalidDataException("Rebuild the mappings for this release.");
        }

        themes = map.Themes;

        var sources = AttributeObservations(coverage, all.Values);
        var typed = new Dictionary<string, StatisticalSeries>();
        Areas = BuildTopics(map, items, all, sources, typed);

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

    private Dictionary<string, StatisticalSource> AttributeObservations(Coverage coverage, IEnumerable<Indicator> indicators)
    {
        var sources = coverage.Sources.ToDictionary(s => s.Id, s => new StatisticalSource(s.Publisher, s.Title, s.Method,
            s.Licence, s.Retrieved ?? coverage.Retrieved, s.Updated, s.Notes, s.PortalUri, s.Url));
        foreach (var source in coverage.Sources)
        {
            source.Publications = sources;
            foreach (var part in source.Parts)
            {
                source.Reports.Add(int.Parse(part.Year, CultureInfo.InvariantCulture),
                    sources[source.Id] with
                    {
                        PortalUri = part.PortalUri,
                        Url = part.Url
                    });
            }
        }

        foreach (var series in indicators)
        {
            foreach (var publication in series.Publications)
            {
                if (!continuations.TryGetValue(publication, out var previous))
                {
                    previous = [];
                    continuations.Add(publication, previous);
                }

                previous.Add(series.SourceId);
            }
        }

        return sources;
    }

    private StatisticsTopic[] BuildTopics(Metadata map, Dictionary<string, List<Item>> items, Dictionary<string, Indicator> all,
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
                var categories = new Dictionary<Category, Category>();
                if (!items.Remove(group.Field, out var members) || members.Count != group.Count)
                {
                    throw new InvalidDataException("Incomplete semantic group " + group.Field);
                }

                foreach (var item in members.OrderBy(i => i.Position))
                {
                    var raw = all[item.Id];
                    var (headline, shortcut) = direct.GetValueOrDefault(item.Id);
                    var series = CreateSeries(categories, topic, group, item, raw, headline, shortcut, sources);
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

    private static StatisticalSeries CreateSeries(Dictionary<Category, Category> pool, TopicSpec topic, Group group, Item item, Indicator raw,
        Headline? headline, string? shortcut, Dictionary<string, StatisticalSource> sources)
    {
        if (!group.Inputs.Contains(raw.SourceId) || item.Values.Length != group.Dimensions.Length)
        {
            throw new InvalidDataException("Inconsistent semantic category.");
        }

        var categories = new Category[item.Values.Length];
        for (int i = 0; i < categories.Length; i++)
        {
            var category = new Category(group.Dimensions[i], item.Values[i]);
            pool.TryAdd(category, category);
            categories[i] = pool[category];
        }

        return new StatisticalSeries(topic.Name, group.Name, headline?.Name, headline?.Description ?? group.Description,
            item.Unit, categories, shortcut, sources[raw.SourceId], raw);
    }

    // Match word prefixes so "employment" does not match "unemployment".
    internal static string Normalize(string value)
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

    internal static BitArray[] Patterns(IEnumerable<string> words) =>
        words.Select(word => National.Current.Value.Store.Matches(WordPattern(word))).ToArray();

    internal static bool MatchesAll(StatisticalSeries series, BitArray[] patterns)
    {
        foreach (var pattern in patterns)
        {
            if (!pattern[series.Data.Ordinal])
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
        var remaining = Patterns(words.Where(w => (hasAge && char.IsDigit(w[0])) || !MatchesWord(g.Search, w)));
        return remaining.Length == 0 ? g.Items : g.Items.Where(s => MatchesAll(s, remaining)).ToArray();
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
        var patterns = Patterns(words);
        var phrase = " " + string.Join(' ', words) + " ";
        var groups = Matching(words, topic).Select(g => g with { Scope = g.Scope + scope });
        var rows = groups.OrderByDescending(g => words.Length > 0 && g.Items.Any(s => s.Path != null && MatchesAll(s, patterns)))
            .ThenByDescending(g => words.Count(w => MatchesWord(Normalize(g.Name), w)))
            // A reviewed phrase outweighs incidental matches in individual categories.
            .ThenByDescending(g => words.Length > 1 && g.Search.Contains(phrase, StringComparison.Ordinal))
            // Prefer a general heading to its qualified variants when scores tie.
            .ThenBy(g => words.Length == 0 ? 0 : g.Name.Length).ToArray();
        var filters = new DiscoveryFilters(rows);
        var page = Paging.Page(rows, first, after, scope,
            (g, c) => new MeasureEdge(c, g with { SharedFilters = filters }), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo);
    }

    public Measure[] Linked(PortalRecord record) => record.SourceIds
        .SelectMany(id => continuations.TryGetValue(id, out var earlier) ? earlier.Append(id) : [id])
        .Select(id => bySource[id]).Distinct().ToArray();

    public string[] Subjects(PortalRecord record) => record.Themes.Where(themes.ContainsKey).Select(k => themes[k])
        .Concat(Linked(record).Select(g => g.Topic)).Distinct().ToArray();
}
