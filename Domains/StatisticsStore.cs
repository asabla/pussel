using System.Collections;
using System.Data;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using static Pussel.Domains.PackageDatabase;

namespace Pussel.Domains;

internal record Observations(AxisValue[] Axes, AnnualValue[] Points);

internal interface IStatisticsStore
{
    JsonDocument Header();

    IEnumerable<SeriesSummary> Summaries();

    Observations Read(Indicator indicator);

    void Prefetch(IEnumerable<Indicator> page);

    BitArray Matches(string pattern);

    HashSet<string> SelectAxes((string Dimension, string Code)[] filters, Indicator[] candidates);

    IEnumerable<MappedSite> Sites(Indicator indicator, MapBounds? within);
}

// Pin immutable package IDs for the life of this graph, including in-flight requests
// during activation. Never use the mutable active pointer in a resolver.
internal sealed class PostgresStatistics : IStatisticsStore
{
    private readonly string? connectionString;
    private readonly int catalogue;
    private readonly int count;
    private readonly Dictionary<string, int> subjects;
    private readonly bool spatial;
    private readonly MemoryCache observations = new(new MemoryCacheOptions { SizeLimit = 5000 });
    private readonly MemoryCache terms = new(new MemoryCacheOptions { SizeLimit = 128 });

    internal PostgresStatistics(PackageManifest manifest, string? connectionString = null)
    {
        this.connectionString = connectionString;
        using var db = Open(connectionString);
        using var command = Command(db, """
            SELECT a.catalogue, p.digest, a.subjects::text,
                   EXISTS (SELECT FROM pg_attribute WHERE attrelid='pussel_data.site'::regclass
                           AND attname='location' AND NOT attisdropped)
            FROM pussel_data.active a JOIN pussel_data.package p ON p.id=a.catalogue
            """);
        using var row = command.ExecuteReader();
        if (!row.Read() || row.GetString(1) != manifest.Catalogue.Sha256)
        {
            throw new InvalidDataException("Install the reviewed catalogue with data install first.");
        }

        catalogue = row.GetInt32(0);
        count = manifest.Catalogue.Series;
        subjects = JsonSerializer.Deserialize<Dictionary<string, int>>(row.GetString(2))!;
        spatial = row.GetBoolean(3);
        row.Close();
        using var packages = Command(db, "SELECT id,subject,digest FROM pussel_data.package WHERE id=ANY($1)",
            subjects.Values.ToArray());
        using var installed = packages.ExecuteReader();
        int verified = 0;
        while (installed.Read())
        {
            string key = installed.GetString(1);
            if (subjects.GetValueOrDefault(key) != installed.GetInt32(0)
                || manifest.Subjects[key].Sha256 != installed.GetString(2))
            {
                throw new InvalidDataException("Incompatible package " + key);
            }

            verified++;
        }

        if (verified != subjects.Count)
        {
            throw new InvalidDataException("Incomplete activation.");
        }
    }

    public JsonDocument Header()
    {
        using var db = Open(connectionString);
        using var command = Command(db, "SELECT convert_to(header::text,'UTF8') FROM pussel_data.package WHERE id=$1", catalogue);
        using var row = command.ExecuteReader(CommandBehavior.SequentialAccess);
        row.Read();
        using var stream = row.GetStream(0);
        return JsonDocument.Parse(stream);
    }

    public IEnumerable<SeriesSummary> Summaries()
    {
        using var db = Open(connectionString);
        using var command = Command(db, """
            SELECT ordinal,summary::text FROM pussel_data.series WHERE catalogue=$1 ORDER BY ordinal
            """, catalogue);
        using var rows = command.ExecuteReader(CommandBehavior.SequentialAccess);
        int ordinal = 0;
        while (rows.Read())
        {
            if (rows.GetInt32(0) != ordinal++)
            {
                throw new InvalidDataException("Incomplete series index.");
            }

            yield return JsonSerializer.Deserialize<SeriesSummary>(rows.GetString(1), JsonSerializerOptions.Web)!;
        }

        if (ordinal != count)
        {
            throw new InvalidDataException("Incomplete catalogue.");
        }
    }

    private int Require(string subject) => subjects.TryGetValue(subject, out var id) ? id :
        throw Errors.Field("SUBJECT_NOT_INSTALLED", $"Install the {subject} subject to read observations.");

    public Observations Read(Indicator indicator)
    {
        if (observations.TryGetValue(indicator.Id, out Observations? cached))
        {
            return cached!;
        }

        return Load(Require(indicator.Owner), [indicator]).Single();
    }

    public void Prefetch(IEnumerable<Indicator> page)
    {
        var missing = page.Where(i => subjects.ContainsKey(i.Owner) && !observations.TryGetValue(i.Id, out _));
        foreach (var group in missing.GroupBy(i => subjects[i.Owner]))
        {
            Load(group.Key, group);
        }
    }

    private List<Observations> Load(int package, IEnumerable<Indicator> page)
    {
        var selected = page.ToDictionary(i => i.Id);
        using var db = Open(connectionString);
        using var command = Command(db, """
            SELECT series_id,axes::text,points::text FROM pussel_data.observations
            WHERE package=$1 AND series_id=ANY($2)
            """, package, selected.Keys.ToArray());
        using var rows = command.ExecuteReader();
        var result = new List<Observations>();
        while (rows.Read())
        {
            var id = rows.GetString(0);
            var axes = JsonSerializer.Deserialize<AxisValue[]>(rows.GetString(1), JsonSerializerOptions.Web)!;
            var points = JsonSerializer.Deserialize<AnnualValue[]>(rows.GetString(2), JsonSerializerOptions.Web)!;
            selected[id].Attribute(points);
            var data = new Observations(axes, points);
            observations.Set(id, data, new MemoryCacheEntryOptions { Size = 1 });
            result.Add(data);
        }

        if (result.Count != selected.Count)
        {
            throw new InvalidDataException("Incomplete observation package.");
        }

        return result;
    }

    public BitArray Matches(string pattern)
    {
        if (terms.TryGetValue(pattern, out BitArray? cached))
        {
            return cached!;
        }

        var token = pattern.Trim().Replace("%", "!%") + (pattern.EndsWith(' ') ? "" : "%");
        using var db = Open(connectionString);
        using var command = Command(db, """
            SELECT members FROM pussel_data.term WHERE catalogue=$1 AND token LIKE $2 ESCAPE '!'
            """, catalogue, token);
        using var rows = command.ExecuteReader();
        var matches = new BitArray(count);
        while (rows.Read())
        {
            foreach (var ordinal in rows.GetFieldValue<int[]>(0))
            {
                matches[ordinal] = true;
            }
        }

        return terms.Set(pattern, matches, new MemoryCacheEntryOptions { Size = 1 });
    }

    public HashSet<string> SelectAxes((string Dimension, string Code)[] filters, Indicator[] candidates)
    {
        var values = filters.Select(pair => new { dimension = pair.Dimension, code = pair.Code });
        // Source and portal filters often leave just a handful of matching series.
        // Probe those keys instead of parsing every published axis in the release.
        var packages = candidates.Select(i => i.Owner).Distinct().Where(subjects.ContainsKey)
            .Select(owner => subjects[owner]).ToArray();
        const string query = """
            SELECT series_id FROM pussel_data.observations WHERE package=ANY($1) AND axes::jsonb @> $2::jsonb
            """;
        using var db = Open(connectionString);
        var axes = JsonSerializer.Serialize(values);
        using var command = candidates.Length <= 1000
            ? Command(db, query + " AND series_id=ANY($3)", packages, axes, candidates.Select(i => i.Id).ToArray())
            : Command(db, query, packages, axes);
        using var rows = command.ExecuteReader();
        var matches = new HashSet<string>();
        while (rows.Read())
        {
            matches.Add(rows.GetString(0));
        }

        return matches;
    }

    public IEnumerable<MappedSite> Sites(Indicator indicator, MapBounds? within)
    {
        var package = Require(indicator.Owner);
        var bounds = within ?? new MapBounds(-180, -90, 180, 90);
        const string query = """
            SELECT site_id,name,longitude,latitude FROM pussel_data.site
            WHERE package=$1 AND series_id=$2 AND
            """;
        var predicate = spatial ? " location && ST_MakeEnvelope($3,$4,$5,$6,4326)" :
            " longitude BETWEEN $3 AND $5 AND latitude BETWEEN $4 AND $6";
        using var db = Open(connectionString);
        using var command = Command(db, query + predicate + " ORDER BY site_id COLLATE \"C\"",
            package, indicator.Id, bounds.West, bounds.South, bounds.East, bounds.North);
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            yield return new(rows.GetString(0), rows.IsDBNull(1) ? null : rows.GetString(1),
                rows.GetDouble(2), rows.GetDouble(3));
        }
    }
}
