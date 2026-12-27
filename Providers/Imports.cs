using System.Security.Cryptography;
using System.Text.Json;

namespace Pussel.Providers;

public interface IImport
{
    string Id
    {
        get;
    }

    void Seed(Imports runner, string directory);

    Task<bool> Refresh(Imports runner, bool force, CancellationToken token);
}

public sealed record Import<T>(string Id, string Url, string File, Func<byte[], DateTimeOffset, Snapshot<T>> Parse) : IImport
{
    public void Seed(Imports runner, string directory) => runner.SeedOne(this, directory);

    public Task<bool> Refresh(Imports runner, bool force, CancellationToken token) => runner.Refresh(this, force, token);
}

public sealed class Imports(Store db, HttpClient http)
{
    private sealed record Entry(string Sha256, DateTimeOffset Retrieved);

    private static readonly IImport[] Statistics = [Scb.Recent, Scb.RecentChanges, Scb.Changes, .. Scb.History.Reverse()];
    public static readonly IImport[] All = [Scb.Geography, .. Statistics, .. Kolada.Sources];
    private static readonly Lazy<Dictionary<string, Entry>> Manifest = new(() => JsonSerializer.Deserialize<Dictionary<string, Entry>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "manifest.json")))!);

    public static async Task<byte[]> Fetch(HttpClient client, HttpRequestMessage request, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();

        await response.Content.LoadIntoBufferAsync(512_000, timeout.Token);
        return await response.Content.ReadAsByteArrayAsync(timeout.Token);
    }

    public void Seed(string directory)
    {
        foreach (var job in All)
        {
            job.Seed(this, directory);
        }
    }

    internal void SeedOne<T>(Import<T> job, string directory)
    {
        if (db.Status(job.Id, Scb.MaxAge).Retrieved != null)
        {
            return;
        }

        var path = Path.Combine(directory, job.File);
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var metadata = Manifest.Value[job.File];
            if (db.Now - metadata.Retrieved > Scb.MaxAge || db.Now < metadata.Retrieved)
            {
                return;
            }

            if (new FileInfo(path).Length > 512_000)
            {
                throw new InvalidDataException();
            }

            var bytes = File.ReadAllBytes(path);
            if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != metadata.Sha256)
            {
                throw new InvalidDataException();
            }

            db.Publish(job.Id, job.Parse(bytes, metadata.Retrieved), seed: true);
        }
        catch (Exception e) when (e is not Npgsql.NpgsqlException)
        {
            Console.Error.WriteLine($"Rejected bundled data for {job.Id}. Awaiting refresh.");
        }
    }

    public async Task<bool> Refresh<T>(Import<T> job, bool force, CancellationToken token)
    {
        if (!db.Claim(job.Id, Scb.RefreshAfter, force))
        {
            return db.Status(job.Id, Scb.MaxAge).State is "ready" or "degraded";
        }

        try
        {
            if ((job is Import<Totals> or Import<VitalSeries>) && !db.ReservePxCall())
            {
                throw new HttpRequestException();
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, job.Url);
            var bytes = await Fetch(http, request, token);

            var snapshot = job.Parse(bytes, db.Now);
            db.Publish(job.Id, snapshot);
            return true;
        }
        catch (Exception ex) when (ex is not Npgsql.NpgsqlException)
        {
            db.Fail(job.Id, ex is HttpRequestException or OperationCanceledException ? "unavailable" : "invalid");
            return false;
        }
    }

    // One request at a time per provider. Rate-limited PxWeb calls share the
    // database quota, while a slow Kolada response cannot stall SCB.
    public async Task<bool> RefreshDefaults(bool force, CancellationToken token)
    {
        async Task<bool> Run(IEnumerable<IImport> jobs)
        {
            bool ok = true;
            foreach (var job in jobs)
            {
                token.ThrowIfCancellationRequested();
                ok &= await job.Refresh(this, force, token);
            }

            return ok;
        }

        var results = await Task.WhenAll(Run(Statistics), Run(Kolada.Sources.Reverse()), Refresh(Scb.Geography, force, token));
        return results.All(r => r);
    }
}
