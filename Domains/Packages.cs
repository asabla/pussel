using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

namespace Pussel.Domains;

internal record Package(string File, long Bytes, string Sha256, int Series, int Observations);

internal record PackageManifest(int Format, string Release, string Model, string Schema,
    string Revision, string Version, Package Catalogue, Dictionary<string, Package> Subjects)
{
    internal static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Data");

    internal static PackageManifest Read()
    {
        var path = Environment.GetEnvironmentVariable("PUSSEL_MANIFEST") ?? Path.Combine(Root, "packages.json");
        var manifest = JsonSerializer.Deserialize<PackageManifest>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        if (manifest.Format != 1 || manifest.Model != Hash(Path.Combine(Root, "domain-model.json"))
            || manifest.Schema != Hash(Path.Combine(AppContext.BaseDirectory, "schema.graphql")))
        {
            throw new InvalidDataException("Data packages do not match this contract.");
        }

        if (!SafeName(manifest.Release) || manifest.Catalogue.File != "catalogue.jsonl.gz" ||
            manifest.Subjects.Any(pair => !SafeName(pair.Key) || pair.Value.File != pair.Key + ".jsonl.gz") ||
            manifest.Catalogue.Series != manifest.Subjects.Values.Sum(p => p.Series) ||
            manifest.Catalogue.Observations != manifest.Subjects.Values.Sum(p => p.Observations))
        {
            throw new InvalidDataException("Invalid package manifest.");
        }

        return manifest;
    }

    private static bool SafeName(string name) =>
        name.Length > 0 && char.IsAsciiLetterOrDigit(name[0]) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');

    internal static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    internal Dictionary<string, Package> Select(string[] subjects)
    {
        if (subjects is [] or ["all"])
        {
            return new(Subjects);
        }

        if (subjects is ["minimal"])
        {
            return [];
        }

        return subjects.Distinct().ToDictionary(s => s, s => Subjects.TryGetValue(s, out var package)
            ? package : throw new ArgumentException($"Unknown subject {s}. Use data list."));
    }
}

internal sealed class PackageCache(PackageManifest manifest, HttpClient client, string? cacheRoot = null)
{
    private readonly string directory = cacheRoot ?? Environment.GetEnvironmentVariable("PUSSEL_DATA_DIR")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "pussel");

    public async Task<string> Fetch(Package package, CancellationToken cancellation)
    {
        var folder = Path.Combine(directory, manifest.Release);
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, package.File);
        if (File.Exists(file) && Verified(file, package))
        {
            return file;
        }

        if (Environment.GetEnvironmentVariable("PUSSEL_OFFLINE") == "1")
        {
            throw new InvalidDataException($"Missing or invalid offline package {file}.");
        }

        var temp = file + "." + Guid.NewGuid().ToString("N");
        try
        {
            await Download(package, temp, cancellation);
            if (!Verified(temp, package))
            {
                throw new InvalidDataException("Unverified package " + package.File);
            }

            File.Move(temp, file, true);
            return file;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static bool Verified(string file, Package package) =>
        new FileInfo(file).Length == package.Bytes && PackageManifest.Hash(file) == package.Sha256;

    private async Task Download(Package package, string target, CancellationToken cancellation)
    {
        var root = Environment.GetEnvironmentVariable("PUSSEL_PACKAGE_URL")
            ?? "https://github.com/asabla/pussel/releases/download";
        var address = new Uri($"{root.TrimEnd('/')}/{manifest.Release}/{package.File}");
        if (address.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException("Package downloads require HTTPS.");
        }

        using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellation);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(cancellation);
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
        byte[] buffer = new byte[65536];
        int count;
        while ((count = await input.ReadAsync(buffer, cancellation)) > 0)
        {
            if (output.Length + count > package.Bytes)
            {
                throw new InvalidDataException("Unexpected package size.");
            }

            await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
        }
    }
}

internal static class PackageDatabase
{
    private const int CommandTimeoutSeconds = 600;

    internal static NpgsqlConnection Open(string? connectionString = null)
    {
        var connection = new NpgsqlConnection(connectionString ?? Program.ConnectionString());
        connection.Open();
        return connection;
    }

    internal static NpgsqlCommand Command(NpgsqlConnection db, string sql, params object[] values)
    {
        var command = new NpgsqlCommand(sql, db) { CommandTimeout = CommandTimeoutSeconds };
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        }

        return command;
    }

    internal static NpgsqlBinaryImporter BeginPackageCopy(NpgsqlConnection db, string sql)
    {
        // Binary COPY bypasses NpgsqlCommand, including its timeout for the server response.
        var writer = db.BeginBinaryImport(sql);
        writer.Timeout = TimeSpan.FromSeconds(CommandTimeoutSeconds);
        return writer;
    }

    internal static void Execute(NpgsqlConnection db, string sql, params object[] values)
    {
        using var command = Command(db, sql, values);
        command.ExecuteNonQuery();
    }

    internal static void Migrate(NpgsqlConnection db)
    {
        Execute(db, """
            CREATE SCHEMA IF NOT EXISTS pussel_data;
            CREATE TABLE IF NOT EXISTS pussel_data.package (
                id serial PRIMARY KEY, digest text UNIQUE NOT NULL, subject text NOT NULL,
                installed timestamptz NOT NULL DEFAULT now(), header json
            );
            CREATE TABLE IF NOT EXISTS pussel_data.series (
                catalogue integer REFERENCES pussel_data.package, ordinal integer NOT NULL,
                field text NOT NULL, subject text NOT NULL, series_id text NOT NULL, summary json NOT NULL,
                PRIMARY KEY (catalogue, ordinal), UNIQUE (catalogue,series_id)
            );
            CREATE INDEX IF NOT EXISTS subject_field ON pussel_data.series(catalogue, subject, field);
            CREATE TABLE IF NOT EXISTS pussel_data.term (
                catalogue integer REFERENCES pussel_data.package, token text COLLATE "C",
                members integer[] NOT NULL, PRIMARY KEY (catalogue,token)
            );
            CREATE TABLE IF NOT EXISTS pussel_data.observations (
                package integer REFERENCES pussel_data.package, series_id text,
                axes json NOT NULL, points json NOT NULL, PRIMARY KEY (package,series_id)
            );
            CREATE TABLE IF NOT EXISTS pussel_data.site (
                package integer NOT NULL, series_id text NOT NULL, site_id text NOT NULL,
                name text, longitude double precision NOT NULL, latitude double precision NOT NULL,
                PRIMARY KEY (package,series_id,site_id),
                FOREIGN KEY(package,series_id) REFERENCES pussel_data.observations
            );
            CREATE TABLE IF NOT EXISTS pussel_data.active (
                singleton boolean PRIMARY KEY DEFAULT true CHECK (singleton),
                catalogue integer NOT NULL REFERENCES pussel_data.package,
                subjects jsonb NOT NULL, checked timestamptz NOT NULL DEFAULT now()
            );
            """);
    }

    // Run only after retiring readers of previous releases. An installer cannot
    // change the active set between identifying old packages and deleting them.
    internal static void Prune(NpgsqlConnection db)
    {
        using var transaction = db.BeginTransaction();
        Execute(db, "SELECT pg_advisory_xact_lock(529731221)");
        Execute(db, """
            CREATE TEMP TABLE retired ON COMMIT DROP AS
                SELECT p.id FROM pussel_data.package p CROSS JOIN pussel_data.active a
                WHERE p.id <> a.catalogue AND NOT EXISTS (
                    SELECT FROM jsonb_each_text(a.subjects) s WHERE s.value=p.id::text
                );
            DELETE FROM pussel_data.site WHERE package IN (SELECT id FROM retired);
            DELETE FROM pussel_data.observations WHERE package IN (SELECT id FROM retired);
            DELETE FROM pussel_data.term WHERE catalogue IN (SELECT id FROM retired);
            DELETE FROM pussel_data.series WHERE catalogue IN (SELECT id FROM retired);
            DELETE FROM pussel_data.package WHERE id IN (SELECT id FROM retired);
            """);
        transaction.Commit();
    }

    internal static void EnableSpatial(NpgsqlConnection db)
    {
        Execute(db, """
            CREATE EXTENSION IF NOT EXISTS postgis;
            ALTER TABLE pussel_data.site ADD COLUMN IF NOT EXISTS location geometry(Point,4326)
              GENERATED ALWAYS AS (ST_SetSRID(ST_MakePoint(longitude,latitude),4326)) STORED;
            CREATE INDEX IF NOT EXISTS site_map ON pussel_data.site USING gist(location);
            """);
    }
}
