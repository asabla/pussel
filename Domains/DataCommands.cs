using static Pussel.Domains.PackageDatabase;

namespace Pussel.Domains;

internal static class DataCommands
{
    internal static async Task Run(string[] args, CancellationToken token)
    {
        var manifest = PackageManifest.Read();
        using var client = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        var cache = new PackageCache(manifest, client);
        var installer = new DataInstaller(manifest, cache);
        switch (args)
        {
            case ["sync"]:
                var configured = Environment.GetEnvironmentVariable("PUSSEL_SUBJECTS") ?? "all";
                var selection = configured.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (selection.Length == 0)
                {
                    throw new ArgumentException("Choose all, minimal or a comma-separated subject list.");
                }

                await installer.Install(selection, false, token);
                break;
            case ["list"]:
                foreach (var (subject, package) in manifest.Subjects)
                {
                    Console.WriteLine($"{subject}\t{package.Series}\t{package.Bytes}");
                }

                break;
            case ["fetch", .. var subjects]:
                await cache.Fetch(manifest.Catalogue, token);
                foreach (var package in manifest.Select(subjects).Values)
                {
                    await cache.Fetch(package, token);
                }

                break;
            case ["install", .. var selected]:
                await installer.Install(selected, true, token);
                break;
            case ["update"]:
                await installer.Install(["minimal"], true, token);
                break;
            case ["prune", "--retired"]:
                using (var db = Open())
                {
                    Prune(db);
                }

                break;
            case ["spatial"]:
                using (var db = Open())
                {
                    EnableSpatial(db);
                }

                break;
            case ["status"]:
                PrintStatus();
                break;
            default:
                throw new ArgumentException("Expected data list, fetch, sync, install [minimal|all|subjects...], update, prune --retired, spatial or status.");
        }
    }

    private static void PrintStatus()
    {
        using var db = Open();
        using var command = Command(db, """
            SELECT subject,digest,installed,checked FROM pussel_data.active a
            JOIN pussel_data.package p ON p.id=a.catalogue OR a.subjects->>p.subject=p.id::text
            ORDER BY subject
            """);
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            Console.WriteLine($"{rows[0]}\t{rows[1]}\t{rows[2]:O}\t{rows[3]:O}");
        }
    }
}
