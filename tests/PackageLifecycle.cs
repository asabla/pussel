using System.IO.Compression;
using Pussel.Domains;
using Xunit;

namespace Pussel.Tests;

public sealed partial class Pilot
{
    [Fact]
    public async Task ActivatingASubjectPreservesReadersAndRollsBackInvalidReplacements()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await ExerciseActivation(folder);
        }
        finally
        {
            folder.Delete(true);
        }
    }

    private async Task ExerciseActivation(DirectoryInfo folder)
    {
        var release = folder.CreateSubdirectory("fixture");
        var catalogue = Archive(release, "catalogue", """
            {"metadata":{"topics":[{"field":"water","headlines":[],"groups":[{"field":"use","name":"Water use","dimensions":[]}]}]}}
            {"id":"a","owner":"water","sourceId":"s","label":"Vatten","unit":"m³","years":[2020],"publications":[],"field":"use","position":0,"item":{"values":[],"unit":"m³","aliases":"förbrukning"}}
            """);
        var subject = Archive(release, "water", """
            {"id":"a","axes":[],"points":[{"year":2020,"value":7}],"locations":[{"id":"one","longitude":15,"latitude":60}]}
            """);
        var manifest = new PackageManifest(1, "fixture", "", "", "", "", catalogue, new()
        {
            ["water"] = subject
        });
        using var client = new HttpClient(new Fake());
        // Coverage is checked after COPY completes. A retry with the same digest
        // must rebuild the catalogue and its search terms from scratch.
        var invalid = manifest with
        {
            Catalogue = catalogue with
            {
                Series = 2
            }
        };
        var failed = new DataInstaller(invalid, new PackageCache(invalid, client, folder.FullName), database);
        await Assert.ThrowsAsync<InvalidDataException>(() => failed.Install(["minimal"], false, default));

        var installer = new DataInstaller(manifest, new PackageCache(manifest, client, folder.FullName), database);
        await installer.Install(["minimal"], false, default);
        var original = new PostgresStatistics(manifest, database);
        Assert.True(original.Matches(" forbru")[0]);
        Assert.False(original.Matches(" forbru ")[0]);
        var old = ExampleSeries(original);

        await installer.Install(["water"], true, default);
        var property = typeof(Indicator).GetProperty(nameof(Indicator.Points))!;
        var missing = Assert.Throws<HotChocolate.GraphQLException>(() => Graph.ReadProperty(property, old));
        Assert.Equal("SUBJECT_NOT_INSTALLED", Assert.Single(missing.Errors).Code);
        var active = ExampleSeries(new PostgresStatistics(manifest, database));
        Assert.Equal(7, Assert.Single(active.Points).Value);
        Assert.Equal("one", Assert.Single(active.Store.Sites(active, new(15, 60, 15, 60))).Id);

        manifest.Subjects["water"] = Archive(release, "water", """
            {"id":"a","axes":[],"points":[{"year":2020,"value":null}]}
            """);
        await Assert.ThrowsAsync<InvalidDataException>(() => installer.Install(["water"], true, default));
        manifest.Subjects["water"] = subject;
        // An unchanged update must not reopen the now-invalid archive.
        await installer.Install(["minimal"], true, default);
        var recovered = ExampleSeries(new PostgresStatistics(manifest, database));
        Assert.Equal(7, Assert.Single(recovered.Points).Value);
        await installer.Install(["minimal"], false, default);
        using var db = PackageDatabase.Open(database);
        PackageDatabase.Prune(db);
        using var command = PackageDatabase.Command(db, "SELECT subject FROM pussel_data.package");
        Assert.Equal("catalogue", command.ExecuteScalar());
        using var remaining = PackageDatabase.Command(db, "SELECT count(*) FROM pussel_data.package");
        Assert.Equal(1L, remaining.ExecuteScalar());
    }

    private static Indicator ExampleSeries(IStatisticsStore storage)
    {
        var source = new AnnualSource("s", "Supply", "Water", "Agency", "feed", null, "", "", null, "", "", []);
        return new Indicator(storage.Summaries().Single(), 0, source, storage);
    }

    private static Package Archive(DirectoryInfo folder, string name, string content)
    {
        var path = Path.Combine(folder.FullName, name + ".jsonl.gz");
        using (var file = File.Create(path))
        using (var gzip = new GZipStream(file, CompressionMode.Compress))
        using (var writer = new StreamWriter(gzip))
        {
            writer.WriteLine(content);
        }

        return new(Path.GetFileName(path), new FileInfo(path).Length, PackageManifest.Hash(path), 1, 1);
    }
}
