using System.IO.Compression;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using static Pussel.Domains.PackageDatabase;

namespace Pussel.Domains;

internal record Classification(string[] Values, string Unit, string Aliases);

internal record SeriesSummary(string Id, string SourceId, string Label, string Unit, DateOnly? Snapshot,
    int[] Years, string[] Publications, string Owner, string Field, int Position, Classification? Item);

internal sealed class PackageImport
{
    private readonly Dictionary<string, List<int>> members = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Name, string[] Dimensions)> measures = [];
    private readonly Dictionary<string, (string Name, string Aliases, string Path)> shortcuts = [];

    private void ReadVocabulary(string header)
    {
        using var document = JsonDocument.Parse(header);
        var map = document.RootElement.GetProperty("metadata");
        foreach (var topic in map.GetProperty("topics").EnumerateArray())
        {
            var subject = topic.GetProperty("field").GetString();
            foreach (var group in topic.GetProperty("groups").EnumerateArray())
            {
                measures.Add(group.GetProperty("field").GetString()!,
                    (group.GetProperty("name").GetString()!, group.GetProperty("dimensions").Deserialize<string[]>()!));
            }

            foreach (var headline in topic.GetProperty("headlines").EnumerateArray())
            {
                shortcuts.Add(headline.GetProperty("id").GetString()!,
                    (headline.GetProperty("name").GetString()!, headline.GetProperty("aliases").GetString()!,
                        $"sweden.{subject}.{headline.GetProperty("field").GetString()}"));
            }
        }
    }

    private void Index(SeriesSummary row, int ordinal)
    {
        if (row.Item is not { } item)
        {
            return;
        }

        var (name, dimensions) = measures[row.Field];
        var shortcut = shortcuts.GetValueOrDefault(row.Id);
        var text = string.Join(' ', shortcut.Name ?? name, shortcut.Aliases, shortcut.Path, item.Aliases,
            item.Unit, row.Label, string.Join(' ', item.Values), string.Join(' ', dimensions));
        foreach (var term in Discovery.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!members.TryGetValue(term, out var entries))
            {
                entries = [];
                members.Add(term, entries);
            }

            if (entries.Count == 0 || entries[^1] != ordinal)
            {
                entries.Add(ordinal);
            }
        }
    }

    private void SaveTerms(NpgsqlConnection db, int package)
    {
        using var writer = BeginPackageCopy(db, "COPY pussel_data.term FROM STDIN (FORMAT BINARY)");
        foreach (var (word, entries) in members)
        {
            writer.StartRow();
            writer.Write(package);
            writer.Write(word);
            writer.Write(entries.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Integer);
        }

        writer.Complete();
    }

    internal void Catalogue(NpgsqlConnection db, int package, StreamReader reader, Package expected)
    {
        var header = reader.ReadLine() ?? throw new InvalidDataException("Missing catalogue.");
        ReadVocabulary(header);
        Execute(db, "UPDATE pussel_data.package SET header=$1::json WHERE id=$2", header, package);
        // PostgreSQL checks foreign keys at the end of each COPY. Bound that work
        // while keeping ordinals and discovery postings continuous across batches.
        const int batchSize = 100_000;
        int ordinal = 0, count = 0;
        while (!reader.EndOfStream)
        {
            using var writer = BeginPackageCopy(db, "COPY pussel_data.series FROM STDIN (FORMAT BINARY)");
            var limit = ordinal + batchSize;
            while (ordinal < limit && reader.ReadLine() is { } line)
            {
                var row = JsonSerializer.Deserialize<SeriesSummary>(line, JsonSerializerOptions.Web)!;
                Index(row, ordinal);
                writer.StartRow();
                writer.Write(package);
                writer.Write(ordinal++);
                writer.Write(row.Field);
                writer.Write(row.Owner);
                writer.Write(row.Id);
                writer.Write(line, NpgsqlDbType.Json);
                count += row.Years.Length;
            }

            writer.Complete();
        }

        CheckTotals(expected, ordinal, count);
        SaveTerms(db, package);
    }

    private static void CheckTotals(Package expected, int series, int observations)
    {
        if (expected.Series != series || expected.Observations != observations)
        {
            throw new InvalidDataException("Coverage changed for " + expected.File);
        }
    }

    private static void CopyRows(NpgsqlBinaryImporter writer, StreamReader reader, int package,
        Dictionary<string, MappedSite[]> sites, Package expected)
    {
        int count = 0, series = 0;
        while (reader.ReadLine() is { } line)
        {
            using var document = JsonDocument.Parse(line);
            var row = document.RootElement;
            var id = row.GetProperty("id").GetString()!;
            var points = row.GetProperty("points");
            writer.StartRow();
            writer.Write(package);
            writer.Write(id);
            writer.Write(row.GetProperty("axes").GetRawText(), NpgsqlDbType.Json);
            writer.Write(points.GetRawText(), NpgsqlDbType.Json);
            if (row.TryGetProperty("locations", out var locations))
            {
                sites.Add(id, locations.Deserialize<MappedSite[]>(JsonSerializerOptions.Web)!);
            }

            series++;
            count += points.EnumerateArray().Count(p => p.GetProperty("value").ValueKind == JsonValueKind.Number);
        }

        CheckTotals(expected, series, count);
    }

    internal static void Subject(NpgsqlConnection db, int package, StreamReader reader, Package expected)
    {
        var sites = new Dictionary<string, MappedSite[]>();
        using (var writer = BeginPackageCopy(db, "COPY pussel_data.observations FROM STDIN (FORMAT BINARY)"))
        {
            CopyRows(writer, reader, package, sites, expected);
            writer.Complete();
        }

        using var spatial = BeginPackageCopy(db, """
            COPY pussel_data.site(package, series_id, site_id, name, longitude, latitude)
            FROM STDIN (FORMAT BINARY)
            """);
        foreach (var (id, locations) in sites)
        {
            foreach (var site in locations)
            {
                spatial.StartRow();
                spatial.Write(package);
                spatial.Write(id);
                spatial.Write(site.Id);
                spatial.Write(site.Name, NpgsqlDbType.Text);
                spatial.Write(site.Longitude);
                spatial.Write(site.Latitude);
            }
        }

        spatial.Complete();
    }
}

internal sealed class DataInstaller(PackageManifest manifest, PackageCache cache, string? connectionString = null)
{
    internal async Task Install(string[] subjects, bool additive, CancellationToken token)
    {
        var selected = manifest.Select(subjects);
        using var db = Open(connectionString);
        using var transaction = db.BeginTransaction();
        Execute(db, "SELECT pg_advisory_xact_lock(529731221)");
        Migrate(db);
        var existing = Installed(db);
        var catalogue = await Ensure(db, existing, "catalogue", manifest.Catalogue, token);
        if (additive)
        {
            foreach (var name in Active(db))
            {
                selected.TryAdd(name, manifest.Subjects[name]);
            }
        }

        var installed = new Dictionary<string, int>();
        foreach (var (subject, package) in selected)
        {
            token.ThrowIfCancellationRequested();
            installed.Add(subject, await Ensure(db, existing, subject, package, token));
        }

        token.ThrowIfCancellationRequested();
        // Build once after the initial COPY. Broad raw dimension filters must
        // not deserialize the entire panel inside the GraphQL request deadline.
        Execute(db, """
            CREATE INDEX IF NOT EXISTS observation_axes ON pussel_data.observations
            USING gin ((axes::jsonb) jsonb_path_ops)
            """);
        Execute(db, """
            INSERT INTO pussel_data.active(catalogue,subjects) VALUES ($1,$2::jsonb)
            ON CONFLICT(singleton) DO UPDATE SET catalogue=excluded.catalogue,
                subjects=excluded.subjects, checked=now()
            """, catalogue, JsonSerializer.Serialize(installed));
        transaction.Commit();
        Console.WriteLine($"{manifest.Release} active with {installed.Count} subjects.");
    }

    private static string[] Active(NpgsqlConnection db)
    {
        using var command = Command(db, "SELECT subjects::text FROM pussel_data.active");
        var json = (string?)command.ExecuteScalar() ?? "{}";
        return JsonSerializer.Deserialize<Dictionary<string, int>>(json)!.Keys.ToArray();
    }

    private static Dictionary<string, int> Installed(NpgsqlConnection db)
    {
        using var command = Command(db, "SELECT digest,id FROM pussel_data.package");
        using var rows = command.ExecuteReader();
        var result = new Dictionary<string, int>();
        while (rows.Read())
        {
            result.Add(rows.GetString(0), rows.GetInt32(1));
        }

        return result;
    }

    private async Task<int> Ensure(NpgsqlConnection db, Dictionary<string, int> existing, string subject,
        Package package, CancellationToken token)
    {
        if (existing.TryGetValue(package.Sha256, out var installed))
        {
            return installed;
        }

        var path = await cache.Fetch(package, token);
        Console.WriteLine($"Importing {subject} ({package.Series} series)");
        using var insert = Command(db, "INSERT INTO pussel_data.package(digest,subject) VALUES ($1,$2) RETURNING id",
            package.Sha256, subject);
        int id = (int)insert.ExecuteScalar()!;
        using var file = File.OpenRead(path);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        if (subject == "catalogue")
        {
            new PackageImport().Catalogue(db, id, reader, package);
        }
        else
        {
            PackageImport.Subject(db, id, reader, package);
        }

        return id;
    }
}
