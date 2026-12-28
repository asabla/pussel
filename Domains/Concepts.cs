using System.Text.Json;

namespace Pussel.Domains;

public record Concept(string Key, string Name, string Description, Subject Owner, Measure[] Measures, string[] Paths)
{
    public Concept[] Related { get; internal set; } = [];
}

public record ClassificationEdge(string Cursor, Category Node);

public record ClassificationConnection(int TotalCount, ClassificationEdge[] Edges, PageInfo PageInfo);

public sealed partial class Discovery
{
    private record Definition(string Owner, string Key, string Name, string Description, string[] Measures, string[] Related, string[] Paths);

    private readonly Dictionary<string, Concept> concepts = [];
    private readonly Dictionary<string, Concept> conceptByPath = [];
    private readonly Dictionary<string, Measure> measures = [];
    private readonly Dictionary<string, StatisticalSeries> shortcuts = [];
    private readonly Dictionary<string, Dictionary<string, Measure>> subjectViews = [];

    internal int ModelLinkCount
    {
        get; private set;
    }

    private void BuildModel()
    {
        var definitions = JsonSerializer.Deserialize<Definition[]>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Data", "domain-model.json")), JsonSerializerOptions.Web)!;

        IndexMeasures();
        BindConcepts(definitions);
        ModelLinkCount = concepts.Values.Sum(c => c.Related.Length + c.Measures.Length);
        BuildSubjectViews();
        BindFacts();
    }

    private void IndexMeasures()
    {
        foreach (var area in Areas)
        {
            foreach (var pair in area.Groups)
            {
                measures.Add(pair.Key, pair.Value);
            }

            foreach (var pair in area.Headlines)
            {
                shortcuts.Add(area.Subject.Field + "." + pair.Key, pair.Value);
            }
        }
    }

    private void BindConcepts(Definition[] definitions)
    {
        foreach (var d in definitions)
        {
            var owner = Topics.Single(t => t.Field == d.Owner);
            var groups = d.Measures.Select(m => measures[m]).ToArray();
            var concept = new Concept(d.Key, d.Name, d.Description, owner, groups, d.Paths);
            concepts.Add(d.Key, concept);
            foreach (var group in groups)
            {
                conceptByPath.Add(group.Path, concept);
            }
        }

        if (conceptByPath.Count != measures.Count)
        {
            throw new InvalidDataException("A measure has no concept.");
        }

        foreach (var d in definitions)
        {
            var keys = d.Related.Concat(definitions.Where(other => other.Related.Contains(d.Key)).Select(other => other.Key));
            concepts[d.Key].Related = keys.Distinct().Select(k => concepts[k]).ToArray();
        }
    }

    private void BuildSubjectViews()
    {
        // Every subject shortcut must be discoverable under that subject, including cross-domain references.
        foreach (var area in Areas)
        {
            var view = area.Groups.Values.ToDictionary(g => g.Path);

            // A measure can keep its original query path in another subject.
            // Its canonical owner still exposes every series, even without a shortcut.
            var owned = concepts.Values.Where(c => c.Owner == area.Subject);
            foreach (var measure in owned.SelectMany(c => c.Measures))
            {
                view.TryAdd(measure.Path, measure);
            }

            foreach (var aliases in area.Headlines.Values.GroupBy(s => bySource[s.Data.SourceId].Path))
            {
                if (view.ContainsKey(aliases.Key))
                {
                    continue;
                }

                var group = bySource[aliases.First().Data.SourceId];
                view.Add(group.Path, group with
                {
                    Items = aliases.ToArray(),
                    Scope = group.Scope + area.Subject.Field + "|"
                });
            }

            subjectViews.Add(area.Subject.Field, view);
        }
    }

    public Concept? ByKey(string key) => concepts.GetValueOrDefault(key);

    public Concept For(Measure group) => conceptByPath[group.Path];

    public Concept For(StatisticalSeries series) => For(bySource[series.Data.SourceId]);

    public Concept[] For(PortalRecord record) => Linked(record).Select(For).DistinctBy(c => c.Key).ToArray();

    public Concept[] For(Subject subject) => concepts.Values.Where(c => c.Owner == subject ||
        c.Measures.Any(g => subjectViews[subject.Field].ContainsKey(g.Path))).ToArray();

    public Concept[] Concepts(string? topic, string? search)
    {
        var words = Words(search);
        var matches = topic == null ? concepts.Values.AsEnumerable() : Topics.Where(s => IsTopic(s, topic))
            .SelectMany(s => For(s));
        return matches.Where(c =>
        {
            var text = Normalize(string.Join(" ", c.Name, c.Description, c.Owner.Name, string.Join(" ", c.Measures.Select(g => g.Name))));
            return words.All(w => MatchesWord(text, w));
        }).ToArray();
    }

    private static bool IsTopic(Subject s, string topic) => s.Name.Equals(topic, StringComparison.OrdinalIgnoreCase)
        || s.Field.Equals(topic, StringComparison.OrdinalIgnoreCase)
        || s.Field == "work" && topic.Equals("labourMarket", StringComparison.OrdinalIgnoreCase);

    public static ClassificationConnection Classifications(Measure group, string? dimension, string? search, int first, string? after)
    {
        var words = Words(search);
        var axes = group.Breakdowns;
        if (dimension != null && !axes.Any(b => b.Dimension.Equals(dimension, StringComparison.OrdinalIgnoreCase)))
        {
            throw Errors.Field("INVALID_FILTER", "Choose a dimension from this measure’s breakdowns.");
        }

        var rows = axes.Where(b => dimension == null || b.Dimension.Equals(dimension, StringComparison.OrdinalIgnoreCase))
            .SelectMany(b => b.Options.Select(v => new Category(b.Dimension, v)))
            .Where(c => words.All(w => MatchesWord(Normalize(c.Value), w)))
            .OrderBy(c => c.Dimension, StringComparer.Ordinal).ThenBy(c => c.Value, StringComparer.Ordinal).ToArray();
        var page = Paging.Page(rows, first, after, group.Scope + "classifications|" + JsonSerializer.Serialize(new
        {
            dimension,
            search
        }),
            (c, cursor) => new ClassificationEdge(cursor, c), indexed: true);
        return new(rows.Length, page.Edges, page.PageInfo);
    }
}
