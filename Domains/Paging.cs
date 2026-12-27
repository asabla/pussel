using System.Security.Cryptography;
using System.Text;

namespace Pussel.Domains;

public record PageInfo(bool HasNextPage, bool HasPreviousPage, string? StartCursor, string? EndCursor);

public record Connection<T>(T[] Edges, PageInfo PageInfo);

public record MunicipalityEdge(string Cursor, Municipality Node);

public record ObservationEdge(string Cursor, Observation Node, bool IsSelected);

public static class Errors
{
    public static GraphQLException Field(string code, string message) =>
        new(ErrorBuilder.New().SetMessage(message).SetCode(code).Build());
}

public static class Paging
{
    public static Connection<E> Page<T, E>(T[] rows, int first, string? after, string scope, Func<T, string, E> edge, bool indexed = false)
    {
        if (first is < 0 or > 100)
        {
            throw Errors.Field("INVALID_PAGE_SIZE", "first must be between 0 and 100.");
        }

        string Cursor(int i) => (indexed ? $"{i}." : "") + Convert.ToBase64String(SHA256.HashData(
            Encoding.UTF8.GetBytes($"public|{scope}|{i}")));
        int start = 0;
        if (after != null)
        {
            if (indexed)
            {
                int separator = after.IndexOf('.');
                if (separator is < 1 or > 9 || !int.TryParse(after.AsSpan(0, separator), out start)
                    || start < 0 || start >= rows.Length || Cursor(start) != after)
                {
                    throw Errors.Field("INVALID_CURSOR", "Cursor is invalid for this page or has expired.");
                }
            }
            else
            {
                while (start < rows.Length && Cursor(start) != after)
                {
                    start++;
                }
            }

            if (start == rows.Length)
            {
                throw Errors.Field("INVALID_CURSOR", "Cursor is invalid for this page or has expired.");
            }

            start++;
        }

        int end = Math.Min(rows.Length, start + first);
        var edges = Enumerable.Range(start, end - start).Select(i => edge(rows[i], Cursor(i))).ToArray();
        return new(edges, new(end < rows.Length, start > 0, end > start ? Cursor(start) : null, end > start ? Cursor(end - 1) : null));
    }
}
