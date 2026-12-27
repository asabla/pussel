using Npgsql;
using System.Text.Json;

var mode = args.FirstOrDefault() ?? "serve";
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
var store = new Store(Environment.GetEnvironmentVariable("PUSSEL_DATABASE") ?? connection.ToString(), TimeProvider.System);
store.Migrate();
using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
var imports = new Imports(store, client);
if (mode != "status") imports.Seed(Path.Combine(AppContext.BaseDirectory, "Data"));
switch (mode)
{
    case "serve":
        await Graph.Build(args.Skip(1).ToArray(), store).RunAsync();
        break;
    case "status":
        Console.WriteLine(JsonSerializer.Serialize(store.Status(Trafikverket.Id, Trafikverket.MaxAge)));
        foreach (var id in Imports.All.Select(source => source.Id))
            Console.WriteLine(JsonSerializer.Serialize(store.Status(id, Scb.MaxAge)));
        break;
    case "refresh":
        if (!await imports.RefreshDefaults(true, default)) return 1;
        break;
    case "catalogue" when args.Length == 2:
        var inventory = Inventory.Import(store, args[1], "state/catalogue");
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            inventory.Checksum,
            inventory.Profiles,
            Datasets = inventory.Resources.Count(x => x.Kind == "Dataset"),
            Services = inventory.Resources.Count(x => x.Kind == "DataService"),
            Endpoints = inventory.Resources.SelectMany(x => x.Endpoints).Distinct().Count()
        }));
        break;
    case "bulk":
        // Compatibility task for the years that used to require a manual import.
        foreach (var job in Scb.History.Where(h => h == Scb.ForYear(2008) || h == Scb.ForYear(2011)))
            if (!await imports.Refresh(job, false, default)) return 1;
        break;
    case "worker":
        using (var stop = new CancellationTokenSource())
        {
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
            try
            {
                var traffic = new Trafikverket(store, client, Environment.GetEnvironmentVariable("PUSSEL_CONFIG") ?? Directory.GetCurrentDirectory());
                async Task Poll(Func<Task> action, TimeSpan delay)
                {
                    while (!stop.IsCancellationRequested)
                    {
                        try { await action(); }
                        catch (NpgsqlException) { Console.Error.WriteLine("Storage unavailable. Retrying on next cycle."); }
                        await Task.Delay(delay, stop.Token);
                    }
                }
                await Task.WhenAll(
                    Poll(() => imports.RefreshDefaults(false, stop.Token), TimeSpan.FromMinutes(10)),
                    Poll(() => traffic.Tick(stop.Token), TimeSpan.FromMinutes(1)));
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        }
        break;
    default:
        Console.Error.WriteLine("Expected serve, worker, refresh, bulk, catalogue <file.rdf> or status.");
        return 2;
}
return 0;
