using System.Linq.Expressions;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.Paging;

/// <summary>
/// Whitelist of sortable fields for one query. Parses a client sort string like "name,-createdAt"
/// ('-' = descending) and applies it to an <see cref="IQueryable{T}"/> (works with EF Core).
/// Unknown fields are rejected with SK.Sort.UnknownField — clients can never sort by arbitrary columns.
/// </summary>
public sealed class SortMap<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, bool, IQueryable<T>>> _fields =
        new(StringComparer.OrdinalIgnoreCase);

    private string? _defaultSort;

    public IReadOnlyCollection<string> Fields => _fields.Keys;

    public SortMap<T> Add<TKey>(string name, Expression<Func<T, TKey>> key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(key);

        _fields[name] = (query, descending, isFirst) => (isFirst, descending) switch
        {
            (true, false) => query.OrderBy(key),
            (true, true) => query.OrderByDescending(key),
            (false, false) => ((IOrderedQueryable<T>)query).ThenBy(key),
            (false, true) => ((IOrderedQueryable<T>)query).ThenByDescending(key),
        };

        return this;
    }

    /// <summary>Sort used when the client sends none (recommended: always set one for stable paging).</summary>
    public SortMap<T> WithDefault(string sort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sort);
        _defaultSort = sort;
        return this;
    }

    public Result<IQueryable<T>> Apply(IQueryable<T> query, string? sort)
    {
        ArgumentNullException.ThrowIfNull(query);

        var expression = string.IsNullOrWhiteSpace(sort) ? _defaultSort : sort;
        if (string.IsNullOrWhiteSpace(expression))
        {
            return Result.Success(query);
        }

        var isFirst = true;
        foreach (var part in expression.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var descending = part.StartsWith('-');
            var name = descending ? part[1..] : part;

            if (!_fields.TryGetValue(name, out var apply))
            {
                return Result.Failure<IQueryable<T>>(SortErrors.UnknownField(name));
            }

            query = apply(query, descending, isFirst);
            isFirst = false;
        }

        return Result.Success(query);
    }
}

public static class SortErrors
{
    public static Error UnknownField(string field) =>
        new(SharedKernelErrorCodes.Sort.UnknownField, ("field", field));
}
