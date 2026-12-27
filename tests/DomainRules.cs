using Pussel.Domains;
using Xunit;

namespace Pussel.Tests;

public sealed class DomainRules
{
    [Fact]
    public void IdentitySurvivesTransferAndNameChange()
    {
        var g = new Geography();
        var old = g.Lookup("1917", new(2006, 12, 31))!;
        var current = g.Lookup("0331", new(2007, 1, 1))!;
        Assert.Same(old, current);
        Assert.Same(old, g.Node(current.Id));
        Assert.Null(g.Lookup("1917", new(2007, 1, 1)));
        Assert.Null(g.Lookup("0330", new(2002, 1, 1)));

        var names = new Providers.Codes(new() { { "2023", "Malung-Sälen" } });
        var place = g.Lookup("2023", new(2008, 1, 1))!;
        Assert.Equal("Malung", g.Profile(place, new(2007, 1, 1), names)!.Name);
        Assert.Equal("Malung-Sälen", g.Profile(place, new(2008, 1, 1), names)!.Name);

        var page = g.List(null, new(2024, 1, 1), 0, null);
        Assert.Empty(page.Edges);
        Assert.True(page.PageInfo.HasNextPage);
        Assert.Null(page.PageInfo.EndCursor);
    }

    private static Candidate Sample(string id, int value, string revision = "1") =>
        new(new(value, new(id, "fixture", "test", "urn:test", "fixture"), revision, DateTimeOffset.UnixEpoch));

    [Fact]
    public void SelectOnlyEligibleComparableEvidence()
    {
        var total = Sample("official", 999239) with
        {
            Authoritative = true
        };
        var sum = Sample("sum", 999234) with
        {
            Derived = true
        };
        var forecast = Sample("forecast", 1020000) with
        {
            Forecast = true
        };
        var decision = Decision.Select([sum, forecast, total, Sample("official", 10, "0")], new());
        var available = Assert.IsType<Decision.Available>(decision);
        Assert.Equal(999239, available.Selected.Count);
        Assert.Single(available.Evidence);
        Assert.Equal("AUTHORITATIVE_SOURCE", available.Reason);

        var zero = Decision.Select([Sample("a", 0), Sample("b", 0)], new());
        Assert.Equal("AGREEMENT", Assert.IsType<Decision.Available>(zero).Reason);

        var conflict = Decision.Select([Sample("b", 2), Sample("a", 0)], new());
        var p = new Population("test", new(2025, 12, 31), "TOTAL", conflict, DateTimeOffset.UtcNow);
        Assert.Equal("CONFLICT", p.Status);
        Assert.Null(p.Count);
        Assert.Null(p.IsStale);

        var page = p.Observations(1, null);
        Assert.False(page.Edges.Single().IsSelected);
        Assert.True(page.PageInfo.HasNextPage);
        Assert.False(p.Observations(1, page.PageInfo.EndCursor).Edges.Single().IsSelected);

        var revised = p with
        {
            Result = zero
        };
        Assert.Throws<HotChocolate.GraphQLException>(() => revised.Observations(1, page.PageInfo.EndCursor));
    }

    [Fact]
    public void RevocationAndIdentityChecksPrecedeComparison()
    {
        Candidate[] data = [Sample("public",0), Sample("A",1) with {Organisation="A",Subject="one"},
            Sample("B",2) with {Organisation="B",Subject="two"}];
        foreach (var access in new[] { new Access("A", "one"), new Access("B", "two") })
        {
            var c = Assert.IsType<Decision.Conflict>(Decision.Select(data, access));
            Assert.Equal(2, c.Evidence.Length);
            Assert.All(c.Evidence, x => Assert.True(x.Source.Id == "public" || x.Source.Id == access.Organisation));
        }

        foreach (var denied in new[] { new Access("A", "two"), new Access("B", "one"), new Access() })
        {
            var d = Assert.IsType<Decision.Available>(Decision.Select(data, denied));
            Assert.Single(d.Evidence);
            Assert.Equal(0, d.Selected.Count);
        }
    }
}
