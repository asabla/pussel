using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Pussel.Providers;

public sealed record Departure(DateTimeOffset Scheduled, bool Canceled);

public sealed record TrafficSettings(bool Enabled = false, string? CredentialRef = null);

// A single registered worker operation. No caller-supplied host, XML or station.
// There is intentionally no traffic coordinate in revision 3 of the public SDL.
public sealed class Trafikverket(Store db, HttpClient http, string directory)
{
    public const string Id = "trafikverket-stockholm-departures";
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(2);
    private const string Endpoint = "https://api.trafikinfo.trafikverket.se/v2/data.xml";
    private bool active;

    private string? Credential()
    {
        var config = Path.Combine(directory, "providers.local.json");
        if (!File.Exists(config))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(File.ReadAllBytes(config));
        var settings = doc.RootElement.GetProperty("providers").GetProperty("trafikverketTraffic")
            .Deserialize<TrafficSettings>(JsonSerializerOptions.Web);
        if (settings is not { Enabled: true })
        {
            return null;
        }

        if (settings.CredentialRef is not { } path || !Regex.IsMatch(path, @"\Asecrets/traffic/[a-zA-Z0-9_-]{1,64}\z"))
        {
            throw new InvalidDataException();
        }

        var key = File.ReadAllText(Path.Combine(directory, path)).Trim();
        if (key.Length is < 1 or > 512)
        {
            throw new InvalidDataException();
        }

        return key;
    }

    private async Task<Departure[]> Read(string key, int count, CancellationToken token)
    {
        var when = db.Now.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
        var body = new XElement("REQUEST", new XElement("LOGIN", new XAttribute("authenticationkey", key)),
            new XElement("QUERY", new XAttribute("objecttype", "TrainAnnouncement"),
                new XAttribute("namespace", "rail.trafficinfo"), new XAttribute("schemaversion", "2.0"),
                new XAttribute("limit", count), new XAttribute("orderby", "AdvertisedTimeAtLocation asc"),
                new XElement("INCLUDE", "AdvertisedTimeAtLocation"), new XElement("INCLUDE", "Canceled"),
                new XElement("FILTER",
                    new XElement("EQ", new XAttribute("name", "ActivityType"), new XAttribute("value", "Avgang")),
                    new XElement("EQ", new XAttribute("name", "LocationSignature"), new XAttribute("value", "Cst")),
                    new XElement("GTE", new XAttribute("name", "AdvertisedTimeAtLocation"), new XAttribute("value", when)))));

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(body.ToString(), Encoding.UTF8, "text/xml")
        };
        var bytes = await Imports.Fetch(http, request, token);
        return ParseDepartures(bytes, count);
    }

    private static Departure[] ParseDepartures(byte[] bytes, int count)
    {
        using var reader = XmlReader.Create(new MemoryStream(bytes),
            new()
            {
                DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 512_000
            });
        var result = XDocument.Load(reader).Element("RESPONSE")?.Element("RESULT") ?? throw new InvalidDataException();
        if (result.Element("ERROR") != null)
        {
            throw new InvalidDataException();
        }

        var rows = result.Elements("TrainAnnouncement").Select(x => new Departure(
            (DateTimeOffset)x.Element("AdvertisedTimeAtLocation")!, (bool)x.Element("Canceled")!)).ToArray();
        if (rows.Length > count)
        {
            throw new InvalidDataException();
        }

        return rows;
    }

    public async Task Tick(CancellationToken token)
    {
        string? key;
        void Disable(string state)
        {
            active = false;
            validatedKey = null;
            db.Fail(Id, state, discard: true);
        }

        try
        {
            key = Credential();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or
            InvalidDataException or System.Collections.Generic.KeyNotFoundException or InvalidOperationException)
        {
            Disable("configuration-error");
            return;
        }

        if (key == null)
        {
            if (active || db.Status(Id, MaxAge).State != "disabled")
            {
                Disable("disabled");
            }

            return;
        }

        if (!db.Claim(Id, TimeSpan.FromSeconds(50), force: !active || key != validatedKey))
        {
            return;
        }

        try
        {
            // Validate one approved read before polling. Recheck on credential rotation.
            var rows = await Read(key, active && key == validatedKey ? 5 : 1, token);
            db.Publish(Id, new Snapshot<Departure[]>(rows, "TrainAnnouncement/2.0", db.Now));
            active = true;
            validatedKey = key;
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            Disable("credential-rejected");
        }
        catch (Exception e) when (e is not Npgsql.NpgsqlException)
        {
            Disable("unavailable");
        }
        finally
        {
            if (!active)
            {
                validatedKey = null;
            }
        }
    }

    private string? validatedKey;
}
