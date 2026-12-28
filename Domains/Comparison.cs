using System.Text.Json;
using Input = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace Pussel.Domains;

public record Comparison(ComparisonColumn[] Columns, ComparisonYear[] Rows, int[] CommonYears)
{
    public int? LatestCommonYear => CommonYears.Length == 0 ? null : CommonYears[^1];
}

public record ComparisonYear(int Year, Reading[] Readings);

public record ComparisonColumn(StatisticalSeries Series, SeriesChange Change, int[] MissingYears, int[] FlaggedYears);

public record SeriesChange(Reading Start, Reading End, string Status, double? Difference, string Unit,
    double? PercentChange, string? Note)
{
    public static SeriesChange Between(Reading[] years)
    {
        var start = years[0];
        var end = years[^1];
        var unit = start.Unit;
        var percentage = unit is "%" or "% of GDP" || unit.Contains("percentage change", StringComparison.OrdinalIgnoreCase);
        var deltaUnit = percentage ? "percentage points" : unit;
        if (start.Value is not double a || end.Value is not double b)
        {
            return new(start, end, "MISSING_ENDPOINT", null, deltaUnit, null, "Both selected years need numeric observations.");
        }

        var boundary = years.Skip(1).FirstOrDefault(y => y.Flag is "b" or "be");
        if (boundary != null)
        {
            return new(start, end, "BREAK_IN_SERIES", null, deltaUnit, null, $"The publisher marked a break in {boundary.Year}.");
        }

        var notes = new List<string>();
        if (years.Any(y => y.Value == null))
        {
            notes.Add("Years are missing inside this interval.");
        }

        if (years.Any(y => y.Flag != null))
        {
            notes.Add("Check the flagged readings in this interval.");
        }

        double? relative = null;
        if (percentage)
        {
            notes.Add("The difference is in percentage points.");
        }
        else if (unit is "°C" or "percentage points")
        {
            notes.Add("Relative growth is not meaningful for this unit.");
        }
        else if (a <= 0)
        {
            notes.Add("Relative growth requires a positive starting value.");
        }
        else
        {
            relative = (b - a) / a * 100;
        }

        return new(start, end, "AVAILABLE", (double)((decimal)b - (decimal)a), deltaUnit, relative, notes.Count == 0 ? null : string.Join(" ", notes));
    }
}

public sealed partial class Discovery
{
    private record Axis(string Dimension, Dictionary<string, string> Options);

    private record Bindings(Dictionary<string, string> Named, Dictionary<string, Dictionary<string, Axis>> Filters);

    // A measure can contain thousands of industry or demographic combinations.
    // Index classified values once so a comparison can start with the narrowest choice.
    private readonly Dictionary<string, Dictionary<Category, StatisticalSeries[]>> classified = [];
    private readonly Dictionary<string, StatisticalSeries> named = [];
    private readonly Dictionary<string, Dictionary<string, Axis>> filters;

    private void BindSelections(Bindings bindings, Dictionary<string, StatisticalSeries> typed)
    {
        foreach (var (key, id) in bindings.Named)
        {
            named.Add(key, typed[id]);
            typed[id].Selector = "{named: " + key + "}";
        }

        var unique = new HashSet<string>();
        foreach (var area in Areas)
        {
            foreach (var (field, group) in area.Groups)
            {
                var categories = group.Items.SelectMany(series =>
                    series.Categories.Select(category => (Category: category, Series: series)));
                var index = categories.GroupBy(pair => pair.Category, pair => pair.Series)
                    .ToDictionary(grouping => grouping.Key, grouping => grouping.ToArray());
                classified.Add(field, index);

                var lookup = SelectionTerms(field, group);
                foreach (var item in group.Items)
                {
                    if (item.Selector.Length == 0)
                    {
                        if (item.Categories.Length == 0)
                        {
                            throw new InvalidDataException("Missing named series.");
                        }

                        var terms = item.Categories.Select(c => lookup[c]);
                        item.Selector = "{" + area.Subject.Field + ": {" + field + ": {" + string.Join(", ", terms) + "}}}";
                    }

                    if (!unique.Add(item.Selector))
                    {
                        throw new InvalidDataException("Duplicate selection.");
                    }
                }
            }
        }
    }

    private Dictionary<Category, string> SelectionTerms(string field, Measure group)
    {
        var terms = new Dictionary<Category, string>();
        if (!filters.TryGetValue(field, out var axes))
        {
            return terms;
        }

        foreach (var (key, axis) in axes)
        {
            if (axis.Options.Count is 0 or > 12)
            {
                var prefix = key + (axis.Options.Count == 0 ? ": " : "Label: ");
                var labels = group.Items.SelectMany(item => item.Categories)
                    .Where(category => category.Dimension == axis.Dimension).Distinct();
                foreach (var label in labels)
                {
                    terms.Add(label, prefix + JsonSerializer.Serialize(label.Value));
                }

                continue;
            }

            foreach (var (option, label) in axis.Options)
            {
                terms.Add(new(axis.Dimension, label), key + ": " + option);
            }
        }

        return terms;
    }

    private static KeyValuePair<string, object?> One(Input input)
    {
        var fields = input.Where(e => e.Value != null).ToArray();
        if (fields.Length != 1)
        {
            throw Errors.Field("INVALID_SELECTION", "Choose exactly one named series or subject, and one measure within a subject.");
        }

        return fields[0];
    }

    // Selections may combine reviewed enums and exact labels. Partial choices are
    // valid for browsing. Comparison checks uniqueness before considering year coverage.
    private IEnumerable<StatisticalSeries> SelectSeries(Input? selection, string[] words)
    {
        if (selection == null)
        {
            return Matching(words, null).SelectMany(g => g.Items);
        }

        var (subject, choice) = One(selection);
        if (subject == "named")
        {
            var item = named[(string)choice!];
            var group = bySource[item.Data.SourceId];
            return MatchItems(group, words).Contains(item) ? [item] : [];
        }

        var (field, options) = One((Input)choice!);
        var measure = Areas.Single(a => a.Subject.Field == subject).Groups[field];
        var axes = filters[field];
        var pairs = new List<Category>();
        var candidates = measure.Items;
        var index = classified[field];
        foreach (var (key, value) in (Input)options!)
        {
            if (value == null)
            {
                continue;
            }

            bool label = key.EndsWith("Label", StringComparison.Ordinal);
            var axis = axes[label ? key[..^5] : key];
            label |= axis.Options.Count == 0;
            if (pairs.Any(c => c.Dimension == axis.Dimension))
            {
                throw Errors.Field("INVALID_FILTER", "Choose one value per classification.");
            }

            var category = new Category(axis.Dimension, label ? (string)value : axis.Options[(string)value]);
            if (!index.TryGetValue(category, out var matching))
            {
                if (label)
                {
                    throw Errors.Field("INVALID_FILTER", "Unknown label. Use classifications on this measure.");
                }

                candidates = [];
            }
            else if (matching.Length < candidates.Length)
            {
                candidates = matching;
            }

            pairs.Add(category);
        }

        if (candidates.Length == 0)
        {
            return [];
        }

        var narrowed = words.Length == 0 ? candidates : MatchItems(measure with
        {
            Items = candidates
        }, words);
        return narrowed.Where(s => pairs.All(s.Categories.Contains));
    }

    public StatisticalSeriesConnection FindSeries(string? search, Input? selection, int? year, int first, string? after)
    {
        if (year is < 1950 or > 2026)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Select a year within 1950–2026.");
        }

        var words = Words(search);
        var title = string.Join(' ', words);
        var rows = SelectSeries(selection, words)
            .Where(s => year == null || s.Data.Points.Any(p => p.Year == year && p.Value.HasValue))
            .OrderByDescending(s => words.Count(w => MatchesWord(s.Search, w)))
            .ThenByDescending(s => s.Path != null)
            // A new series can match every word through its aliases or source labels.
            .ThenByDescending(s => s.Path != null && title.Length > 0 && Normalize(s.Name).Trim() == title)
            .ThenBy(s => s.Categories.Any(c => c.Value.Contains("margin of error") || c.Value.Contains("confidence limit")))
            .ToArray();
        var scope = version + "|findSeries|" + JsonSerializer.Serialize(new
        {
            search,
            selection,
            year
        });
        var page = Paging.Page(rows, first, after, scope, (s, c) => new StatisticalSeriesEdge(c, s), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo, Measure.Options(rows));
    }

    public Comparison Compare(IEnumerable<object> choices, int from, int to)
    {
        var years = SwedenYear.Range(from, to).ToArray();
        var inputs = choices.Take(21).ToArray();
        if (inputs.Length is < 1 or > 20)
        {
            throw Errors.Field("INVALID_SELECTION", "Select between 1 and 20 series.");
        }

        var used = new HashSet<string>();
        var columns = new List<ComparisonColumn>();
        var rows = years.Select(y => new ComparisonYear(y, new Reading[inputs.Length])).ToArray();
        for (int i = 0; i < inputs.Length; i++)
        {
            var matches = SelectSeries((Input)inputs[i], []).Take(2).ToArray();
            if (matches.Length != 1)
            {
                throw Errors.Field(matches.Length == 0 ? "NO_MATCH" : "AMBIGUOUS_SELECTION",
                    $"Selection {i + 1} matches {(matches.Length == 0 ? "no" : "multiple")} series. Use sweden.findSeries with this selection and copy a selector.");
            }

            var series = matches[0];
            if (!used.Add(series.Data.Id))
            {
                throw Errors.Field("DUPLICATE_SERIES", $"Selection {i + 1} repeats a series.");
            }

            var values = series.Observations(from, to);
            for (int j = 0; j < rows.Length; j++)
            {
                rows[j].Readings[i] = values[j];
            }

            columns.Add(new(series, SeriesChange.Between(values),
                values.Where(v => !v.Value.HasValue).Select(v => v.Year).ToArray(),
                values.Where(v => v.Flag != null).Select(v => v.Year).ToArray()));
        }

        return new(columns.ToArray(), rows, rows.Where(r => r.Readings.All(v => v.Value.HasValue)).Select(r => r.Year).ToArray());
    }
}
