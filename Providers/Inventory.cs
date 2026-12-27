using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace Pussel.Providers;

public record Resource(string Uri, string Kind, Dictionary<string, string> Titles,
    string[] Publishers, string[] Endpoints, Dictionary<string, string[]> Links);

public record Inventory(string Checksum, string[] Profiles, Resource[] Resources)
{
    public const string Id = "dcat-inventory";
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace Dcat = "http://www.w3.org/ns/dcat#";
    private static readonly XNamespace Dct = "http://purl.org/dc/terms/";
    private static readonly string[] Kinds = ["Dataset", "DatasetSeries", "Distribution", "DataService"];
    private static readonly string[] Relations = ["distribution", "accessService", "servesDataset", "inSeries"];
    private static readonly TimeSpan Retention = TimeSpan.FromDays(36500);

    // Explicit, local DCAT subset only. No links from the catalogue can register
    // an adapter, change the approved public projection or make outbound calls.
    public static Inventory Import(Store store, string path, string archive)
    {
        const int limit = 32 * 1024 * 1024;
        using var file = File.OpenRead(path);
        if (file.Length > limit)
        {
            throw new InvalidDataException("Catalogue exceeds the 32 MiB pilot limit.");
        }

        var digest = Convert.ToHexStringLower(SHA256.HashData(file));
        file.Position = 0;
        var previous = store.Read<Inventory>(Id, Retention)?.Data;
        if (previous?.Checksum == digest)
        {
            return previous;
        }

        Directory.CreateDirectory(archive);
        var saved = Path.Combine(archive, $"{store.Now:yyyyMMdd}-{digest}.rdf");
        using (var copy = File.Create(saved))
        {
            file.CopyTo(copy);
        }

        var inventory = Parse(saved, digest);
        ValidateReplacement(inventory, previous);

        store.Publish(Id, new Snapshot<Inventory>(inventory, store.Now.UtcDateTime.ToString("O"), store.Now));
        return inventory;
    }

    private static void ValidateReplacement(Inventory inventory, Inventory? previous)
    {
        var rows = inventory.Resources;
        var ids = rows.Select(r => r.Uri).ToHashSet();
        if (rows.Length == 0 || ids.Count != rows.Length ||
            rows.Any(r => r.Links.Values.SelectMany(x => x).Any(uri => !ids.Contains(uri))))
        {
            throw new InvalidDataException("Missing, duplicate or unlinked resources. Active catalogue retained.");
        }

        if (previous != null)
        {
            var publishers = rows.SelectMany(r => r.Publishers).ToHashSet();
            if (previous.Resources.SelectMany(r => r.Publishers).Except(publishers).Any() ||
                Math.Abs(rows.Length - previous.Resources.Length) > previous.Resources.Length * 0.25)
            {
                throw new InvalidDataException("Publisher or count change requires review. Active catalogue retained.");
            }
        }
    }

    private static Inventory Parse(string path, string digest)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings
        {
            XmlResolver = null,
            DtdProcessing = DtdProcessing.Prohibit,
            MaxCharactersInDocument = 32 * 1024 * 1024
        });
        var doc = XDocument.Load(reader);

        var rows = new List<Resource>();
        foreach (var element in doc.Descendants())
        {
            string? kind = element.Name.Namespace == Dcat ? element.Name.LocalName :
                Kinds.FirstOrDefault(k => Links(element, Rdf + "type").Contains(Dcat.NamespaceName + k));
            if (kind == null || !Kinds.Contains(kind))
            {
                continue;
            }

            var uri = (string?)element.Attribute(Rdf + "about") ?? throw new InvalidDataException("Missing resource URI.");
            var titles = element.Elements(Dct + "title").GroupBy(t => (string?)t.Attribute(XNamespace.Xml + "lang") ?? "und")
                .ToDictionary(g => g.Key, g => g.First().Value);
            rows.Add(new(uri, kind, titles, Links(element, Dct + "publisher"), Links(element, Dcat + "endpointURL"),
                Relations.ToDictionary(k => k, k => Links(element, Dcat + k))));
        }

        return new(digest, doc.Descendants(Dct + "conformsTo").Attributes(Rdf + "resource")
            .Select(x => x.Value).Distinct().ToArray(), rows.ToArray());
    }

    private static string[] Links(XElement node, XName name) => node.Elements(name)
        .Select(x => (string?)x.Attribute(Rdf + "resource") ?? (string?)x.Elements().FirstOrDefault()?.Attribute(Rdf + "about"))
        .OfType<string>().Distinct().Order().ToArray();
}
