namespace Pussel.Domains;

public record Observation(int Count, Dataset Source, string Revision, DateTimeOffset RetrievedAt);

public record Candidate(Observation Value, bool Authoritative = false, bool Derived = false, bool Forecast = false,
    string? Organisation = null, string? Subject = null);

public record Access(string? Organisation = null, string? Subject = null)
{
    public bool Permits(Candidate item) =>
        (item.Organisation == null || item.Organisation == Organisation) &&
        (item.Subject == null || item.Subject == Subject);
}

public abstract record Decision(string Status)
{
    public sealed record Available(Observation Selected, string Reason, Observation[] Evidence) : Decision("AVAILABLE");

    public sealed record Conflict(Observation[] Evidence) : Decision("CONFLICT");

    public sealed record Gap(string Kind) : Decision(Kind);

    // Input candidates must already match the exact entity, date, boundary,
    // unit and group. Remove inaccessible evidence before any comparison.
    public static Decision Select(IEnumerable<Candidate> candidates, Access caller)
    {
        var eligible = candidates.Where(c => caller.Permits(c) && !c.Forecast && !c.Derived)
            .GroupBy(c => c.Value.Source.Id)
            .Select(g => g.OrderByDescending(c => c.Value.Revision, StringComparer.Ordinal).First())
            .OrderBy(c => c.Value.Source.Id, StringComparer.Ordinal).ToArray();
        if (eligible.Length == 0)
        {
            return new Gap("NO_OBSERVATION");
        }

        var evidence = eligible.Select(c => c.Value).ToArray();
        var priority = eligible.Where(c => c.Authoritative).ToArray();
        var best = priority.Length > 0 ? priority : eligible;
        if (best.Any(c => c.Value.Count != best[0].Value.Count))
        {
            return new Conflict(evidence);
        }

        var reason = priority.Length > 0 ? "AUTHORITATIVE_SOURCE" :
            eligible.Length > 1 ? "AGREEMENT" : "ONLY_OBSERVATION";
        return new Available(best[0].Value, reason, evidence);
    }
}

public record Population(string Entity, DateOnly ReferenceDate, string Group, Decision Result, DateTimeOffset Now)
{
    public string Status => Result.Status;
    public string RuleVersion => Group != "TOTAL" && ReferenceDate.Year < 2025 ? "single-age-bands-v1" : "registered-residents-v1";
    public string? Method => Count is null ? null : Group != "TOTAL" && ReferenceDate.Year < 2025 ? "SUM_OF_SINGLE_AGES" : "PUBLISHED";
    private Decision.Available? Selected => Result as Decision.Available;
    public int? Count => Selected?.Selected.Count;
    public Dataset? Source => Selected?.Selected.Source;
    public string? SelectionReason => Selected?.Reason;
    public bool? IsStale => Selected is null ? null : Now - Selected.Selected.RetrievedAt > Scb.RefreshAfter;

    public Connection<ObservationEdge> Observations(int first, string? after)
    {
        Observation[] rows = Result switch
        {
            Decision.Available a => a.Evidence,
            Decision.Conflict c => c.Evidence,
            _ => []
        };
        var snapshot = string.Join('|', rows.Select(v => $"{v.Source.Id}:{v.Revision}:{v.RetrievedAt:O}:{v.Count}"));
        return Paging.Page(rows, first, after, $"{Entity}|{ReferenceDate:yyyy-MM-dd}|{Group}|{RuleVersion}|{snapshot}",
            (r, cursor) => new ObservationEdge(cursor, r, ReferenceEquals(Selected?.Selected, r)));
    }
}

// One lazy read per requested slice, shared across every resolver in the operation.
// No outbound requests, even for an entire page of municipalities.
public sealed class ReadSession(Store db)
{
    private readonly DateTimeOffset now = db.Now;
    private readonly Dictionary<string, object> pinned = [];

    private Snapshot<T> Get<T>(Import<T> source)
    {
        lock (pinned)
        {
            if (!pinned.TryGetValue(source.Id, out var value))
            {
                pinned[source.Id] = value = new Lazy<Snapshot<T>>(() =>
                {
                    if (db.Read<T>(source.Id, Scb.MaxAge) is { } item)
                    {
                        return item;
                    }

                    var state = db.Status(source.Id, Scb.MaxAge).State;
                    throw state == "pending" ? Errors.Field("DATA_PENDING", "This import is pending.") :
                        Errors.Field("SOURCE_UNAVAILABLE", "No usable snapshot is available.");
                });
            }

            return ((Lazy<Snapshot<T>>)value).Value;
        }
    }

    private int reserved;

    public Connection<MunicipalityEdge> Members(Geography geo, County? county, DateOnly on, int first, string? after)
    {
        if (first is >= 0 and <= 100 && Interlocked.Add(ref reserved, first) > 1000)
        {
            throw Errors.Field("PAGE_BUDGET_EXCEEDED", "Request fewer municipality pages in one operation.");
        }

        return geo.List(county, on, first, after);
    }

    public Codes Codes => Get(Scb.Geography).Data;

    public Population Population(INode region, DateOnly on, string group)
    {
        Population Result(Decision d) => new(region.Id, on, group, d, now);
        if (region is Municipality m && !Geography.Exists(m, on))
        {
            return Result(new Decision.Gap("OUTSIDE_MUNICIPALITY_LIFETIME"));
        }

        if (on.Month != 12 || on.Day != 31 || on.Year is < 1999 or > 2025)
        {
            return Result(new Decision.Gap("NO_OBSERVATION"));
        }

        var code = Key(region);
        // TAB638 uses 1 January of the next year. Do not silently substitute
        // a post-split Uppsala or post-transfer county for the requested area.
        if ((on.Year == 2002 && code == "0380") || (on.Year == 2006 && code is "03" or "19"))
        {
            return Result(new Decision.Gap("NO_OBSERVATION"));
        }

        var snapshot = Get(Scb.ForYear(on.Year));
        var index = group switch
        {
            "TOTAL" => 0,
            "AGE_0_17" => 1,
            "AGE_18_64" => 2,
            "AGE_65_PLUS" => 3,
            _ => throw Errors.Field("UNSUPPORTED_GROUP", "Unsupported age group.")
        };
        var count = snapshot.Data.Values[code][(on.Year - snapshot.Data.FirstYear) * 4 + index];
        var observation = new Observation(count, on.Year == 2025 ? Catalogue.Recent : Catalogue.Annual,
            snapshot.Release, snapshot.Retrieved);
        // A computed band is its own measure. It is never compared to a
        // published total or substituted for a reported 2025 group.
        return Result(Decision.Select([new(observation, Authoritative: index == 0 || on.Year == 2025)], new()));
    }

    private static string Key(INode node) => node switch
    {
        County c => c.RegistryKey,
        Municipality m => m.RegistryKey,
        _ => throw new ArgumentException("Expected a region.")
    };

    public PopulationChange? Change(INode region, int year)
    {
        if (year is < 2000 or > 2025 || region is Municipality m && !Geography.Exists(m, new(year, 1, 1)))
        {
            return null;
        }

        var snapshot = Get(year == 2025 ? Scb.RecentChanges : Scb.Changes);
        var row = snapshot.Data.Values[Key(region)];
        int At(int i) => row[(year - snapshot.Data.FirstYear) * 11 + i]!.Value;
        return new(year, At(0), At(1), At(2), At(3), At(4), At(5), At(6), At(7), At(8), At(9), At(10),
            year == 2025 ? Catalogue.RecentChanges : Catalogue.Changes, snapshot.Release, snapshot.Retrieved, now - snapshot.Retrieved > Scb.RefreshAfter);
    }

    public TaxRates? Tax(Municipality place, int year)
    {
        if (year is < 2003 or > 2026)
        {
            return null;
        }

        var snapshot = Get(Kolada.Sources[(year - 2003) / 4]);
        var values = snapshot.Data.Values[place.RegistryKey];
        int i = (year - snapshot.Data.FirstYear) * 3;
        return new(year, values[i], values[i + 1], values[i + 2], Catalogue.Taxes, "Källa: Kolada", snapshot.Retrieved,
            now - snapshot.Retrieved > Scb.RefreshAfter);
    }

    public AnnualStatistics[] Series(Municipality place, int from, int to)
    {
        if (from < 1999 || to > 2026 || from > to)
        {
            throw Errors.Field("INVALID_YEAR_RANGE", "Choose an ascending interval within 1999–2026.");
        }

        int length = to - from + 1;
        if (Interlocked.Add(ref annualRows, length) > 3000)
        {
            throw Errors.Field("SERIES_LIMIT", "Reduce the number of requested years or municipalities.");
        }

        return Enumerable.Range(from, length).Select(y => new AnnualStatistics(place, y)).ToArray();
    }

    private int annualRows;
}

public record AnnualStatistics(Municipality Place, int Year);

public record PopulationChange(int Year, int Growth, int Births, int Deaths, int NaturalChange, int InMigration,
    int OutMigration, int Immigration, int Emigration, int NetMigration, int NetInternationalMigration, int Adjustment,
    Dataset Source, string Revision, DateTimeOffset RetrievedAt, bool IsStale);

public record TaxRates(int Year, double? Total, double? Municipal, double? Regional,
    Dataset[] Sources, string Attribution, DateTimeOffset RetrievedAt, bool IsStale);
