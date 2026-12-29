using Npgsql;
using System.Text.Json;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var mode = args.FirstOrDefault() ?? "serve";
        if (mode == "data")
        {
            await DataCommands.Run(args[1..], CancellationToken.None);
            return 0;
        }

        var store = CreateStore();
        store.Migrate();

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        var imports = new Imports(store, client);

        if (mode != "status")
        {
            imports.Seed(Path.Combine(AppContext.BaseDirectory, "Data"));
        }

        switch (mode)
        {
            case "serve":
                await Graph.Build(args.Skip(1).ToArray(), store).RunAsync();
                break;
            case "status":
                PrintStatus(store);
                break;
            case "refresh":
                if (!await imports.RefreshDefaults(true, default))
                {
                    return 1;
                }

                break;
            case "catalogue" when args.Length == 2:
                PrintCatalogue(store, args[1]);
                break;
            case "bulk":
                // Compatibility task for the years that used to require a manual import.
                foreach (var job in Scb.History.Where(h => h == Scb.ForYear(2008) || h == Scb.ForYear(2011)))
                {
                    if (!await imports.Refresh(job, false, default))
                    {
                        return 1;
                    }
                }

                break;
            case "worker":
                await RunWorkerAsync(store, imports, client);
                break;
            default:
                Console.Error.WriteLine("Expected serve, worker, refresh, bulk, catalogue <file.rdf> or status.");
                return 2;
        }

        return 0;
    }

    private static Store CreateStore() => new(ConnectionString(), TimeProvider.System);

    internal static string ConnectionString()
    {
        var host = Environment.GetEnvironmentVariable("PUSSEL_DB_HOST");
        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = host ?? "127.0.0.1",
            Port = host == null ? 55432 : 5432,
            Database = "pussel",
            // The local Compose database uses password authentication. A supplied
            // PUSSEL_DATABASE connection string retains its own negotiation settings.
            GssEncryptionMode = GssEncryptionMode.Disable,
            Username = "pussel",
            Password = Environment.GetEnvironmentVariable("PUSSEL_DB_PASSWORD") ?? "pussel-local"
        };

        return Environment.GetEnvironmentVariable("PUSSEL_DATABASE") ?? connection.ToString();
    }

    private static void PrintStatus(Store store)
    {
        Console.WriteLine(JsonSerializer.Serialize(store.Status(Trafikverket.Id, Trafikverket.MaxAge)));
        foreach (var id in Imports.All.Select(source => source.Id))
        {
            Console.WriteLine(JsonSerializer.Serialize(store.Status(id, Scb.MaxAge)));
        }
    }

    private static void PrintCatalogue(Store store, string path)
    {
        var inventory = Inventory.Import(store, path, "state/catalogue");
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            inventory.Checksum,
            inventory.Profiles,
            Datasets = inventory.Resources.Count(x => x.Kind == "Dataset"),
            Services = inventory.Resources.Count(x => x.Kind == "DataService"),
            Endpoints = inventory.Resources.SelectMany(x => x.Endpoints).Distinct().Count()
        }));
    }

    private static async Task RunWorkerAsync(Store store, Imports imports, HttpClient client)
    {
        using var stop = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            stop.Cancel();
        }

        Console.CancelKeyPress += Cancel;
        try
        {
            var config = Environment.GetEnvironmentVariable("PUSSEL_CONFIG") ?? Directory.GetCurrentDirectory();
            var traffic = new Trafikverket(store, client, config);

            await Task.WhenAll(
                PollAsync(() => UpdatePackagesAsync(stop.Token), TimeSpan.FromHours(6), stop.Token),
                PollAsync(() => imports.RefreshDefaults(false, stop.Token), TimeSpan.FromMinutes(10), stop.Token),
                PollAsync(() => traffic.Tick(stop.Token), TimeSpan.FromMinutes(1), stop.Token));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Ctrl+C cancels all polling loops during normal shutdown.
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
        }
    }

    private static async Task UpdatePackagesAsync(CancellationToken cancellation)
    {
        try
        {
            await DataCommands.Run(["update"], cancellation);
        }
        catch (Exception error) when (!cancellation.IsCancellationRequested)
        {
            // A failed download must not interrupt refreshes of independent providers.
            Console.Error.WriteLine($"Data update failed ({error.GetType().Name}). Retrying on next cycle.");
        }
    }

    private static async Task PollAsync(Func<Task> action, TimeSpan delay, CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await action();
            }
            catch (NpgsqlException)
            {
                Console.Error.WriteLine("Storage unavailable. Retrying on next cycle.");
            }

            await Task.Delay(delay, cancellation);
        }
    }
}
