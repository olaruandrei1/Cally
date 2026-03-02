using System.Linq.Expressions;
using Cally.Application.Contracts.Application;
using Cally.Domain.DTOs;
using Cally.Domain.Exceptions;

namespace Cally.Application.Implementations;

/// <summary>
/// Implementation of fluent query builder for table queries.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
internal sealed class CallyQuery<T> : ICallyQuery<T> where T : class
{
    private readonly CallyTableContext<T> _context;
    private readonly List<Expression<Func<T, bool>>> _wherePredicates = [];
    private readonly List<SortExpression<T>> _sortExpressions = [];
    
    private int? _skip;
    private int? _take;
    private bool _ignoreIndexRestriction;

    internal CallyQuery(CallyTableContext<T> context, bool ignoreIndexRestriction = false)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _ignoreIndexRestriction = ignoreIndexRestriction;
    }

    #region Filtering

    /// <inheritdoc />
    public ICallyQuery<T> Where(Expression<Func<T, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        if (!_ignoreIndexRestriction)
        {
            ValidatePredicateUsesIndex(predicate);
        }

        _wherePredicates.Add(predicate);
        
        return this;
    }

    #endregion

    #region Ordering

    /// <inheritdoc />
    public ICallyQuery<T> OrderBy<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        _sortExpressions.Add(new SortExpression<T>(keySelector, ascending: true, isSecondary: false));
        
        return this;
    }

    /// <inheritdoc />
    public ICallyQuery<T> OrderByDescending<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        _sortExpressions.Add(new SortExpression<T>(keySelector, ascending: false, isSecondary: false));

        return this;
    }

    /// <inheritdoc />
    public ICallyQuery<T> ThenBy<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        if (_sortExpressions.Count.Equals(0))
            throw new InvalidOperationException("ThenBy must be called after OrderBy or OrderByDescending.");

        _sortExpressions.Add(new SortExpression<T>(keySelector, ascending: true, isSecondary: true));
        
        return this;
    }

    /// <inheritdoc />
    public ICallyQuery<T> ThenByDescending<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        ArgumentNullException.ThrowIfNull(keySelector);

        if (_sortExpressions.Count == 0)
            throw new InvalidOperationException("ThenByDescending must be called after OrderBy or OrderByDescending.");

        _sortExpressions.Add(new SortExpression<T>(keySelector, ascending: false, isSecondary: true));
        
        return this;
    }

    #endregion

    #region Pagination

    /// <inheritdoc />
    public ICallyQuery<T> Skip(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), "Skip count must be non-negative.");

        _skip = count;
        
        return this;
    }

    /// <inheritdoc />
    public ICallyQuery<T> Take(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), "Take count must be non-negative.");

        _take = count;
        
        return this;
    }

    #endregion

    #region Terminal Operations - Multiple Results

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> ToListAsync(CancellationToken ct = default)
    {
        var entities = await ExecuteQueryAsync(ct);
        
        return entities;
    }

    /// <inheritdoc />
    public async Task<T[]> ToArrayAsync(CancellationToken ct = default)
    {
        var entities = await ExecuteQueryAsync(ct);
        
        return entities.ToArray();
    }

    /// <inheritdoc />
    public async Task<CallyPaginatedResult<T>> ToPaginatedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");

        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "PageSize must be at least 1.");

        var allEntities = await ExecuteQueryCoreAsync(applyPaging: false, ct);
        var totalCount = allEntities.Count;

        var pagedEntities = allEntities
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new CallyPaginatedResult<T>
        {
            Items = pagedEntities,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    #endregion

    #region Terminal Operations - Single Result

    /// <inheritdoc />
    public async Task<T?> FirstOrDefaultAsync(CancellationToken ct = default)
    {
        _take = 1;
        
        var entities = await ExecuteQueryAsync(ct);
        
        return entities.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<T> FirstAsync(CancellationToken ct = default)
    {
        var result = await FirstOrDefaultAsync(ct);

        return result ?? throw new InvalidOperationException("Sequence contains no elements.");
    }

    /// <inheritdoc />
    public async Task<T?> SingleOrDefaultAsync(CancellationToken ct = default)
    {
        _take = 2;
        
        var entities = await ExecuteQueryAsync(ct);

        return entities.Count > 1 ? throw new InvalidOperationException("Sequence contains more than one element.") : entities.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<T> SingleAsync(CancellationToken ct = default)
    {
        var result = await SingleOrDefaultAsync(ct);

        return result ?? throw new InvalidOperationException("Sequence contains no elements.");
    }

    /// <inheritdoc />
    public async Task<T?> LastOrDefaultAsync(CancellationToken ct = default)
    {
        if (_sortExpressions.Count == 0)
            throw new InvalidOperationException("LastOrDefaultAsync requires an OrderBy clause.");

        var entities = await ExecuteQueryAsync(ct);
        
        return entities.LastOrDefault();
    }

    /// <inheritdoc />
    public async Task<T> LastAsync(CancellationToken ct = default)
    {
        var result = await LastOrDefaultAsync(ct);

        return result ?? throw new InvalidOperationException("Sequence contains no elements.");
    }

    #endregion

    #region Terminal Operations - Aggregates

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        var entities = await ExecuteQueryCoreAsync(applyPaging: false, ct);
        
        return entities.Count;
    }

    /// <inheritdoc />
    public async Task<long> LongCountAsync(CancellationToken ct = default)
    {
        var entities = await ExecuteQueryCoreAsync(applyPaging: false, ct);
        
        return entities.Count;
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(CancellationToken ct = default)
    {
        _take = 1;
        
        var entities = await ExecuteQueryAsync(ct);
        
        return entities.Count > 0;
    }

    /// <inheritdoc />
    public async Task<bool> AllAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var entities = await ExecuteQueryCoreAsync(applyPaging: false, ct);
        
        var compiledPredicate = predicate.Compile();

        return entities.All(compiledPredicate);
    }

    #endregion

    #region Private Methods

    private async Task<IReadOnlyList<T>> ExecuteQueryAsync(CancellationToken ct)
    => await ExecuteQueryCoreAsync(applyPaging: true, ct);

    private async Task<List<T>> ExecuteQueryCoreAsync(bool applyPaging, CancellationToken ct)
    {
        List<T> entities;

        if (_wherePredicates.Count == 0)
        {
            entities = (await _context.GetAllEntitiesAsync(ct)).ToList();
        }
        else
        {
            entities = await GetFilteredEntitiesAsync(ct);
        }

        if (_sortExpressions.Count > 0)
        {
            entities = ApplySorting(entities);
        }

        if (!applyPaging)
            return entities;
        
        if (_skip.HasValue)
            entities = entities.Skip(_skip.Value).ToList();

        if (_take.HasValue)
            entities = entities.Take(_take.Value).ToList();

        return entities;
    }

    private async Task<List<T>> GetFilteredEntitiesAsync(CancellationToken ct)
    {
        var compiledPredicates = _wherePredicates
            .Select(p => p.Compile())
            .ToList();

        var candidateEntities = await GetCandidateEntitiesFromIndexAsync(ct);

        return candidateEntities
            .Where(entity => compiledPredicates.All(predicate => predicate(entity)))
            .ToList();
    }

    private async Task<IEnumerable<T>> GetCandidateEntitiesFromIndexAsync(CancellationToken ct)
    {
        if (_wherePredicates.Count <= 0 || _ignoreIndexRestriction) 
            return await _context.GetAllEntitiesAsync(ct);
        
        var firstPredicate = _wherePredicates[0];
        var indexInfo = TryExtractIndexInfo(firstPredicate);

        if (!indexInfo.HasValue) 
            return await _context.GetAllEntitiesAsync(ct);
        
        var (propertyName, propertyValue) = indexInfo.Value;
        
        var entityKeys = await _context.GetEntityKeysByIndexAsync(propertyName, propertyValue, ct);

        if (entityKeys.Count > 0)
        {
            return await _context.GetEntitiesByKeysAsync(entityKeys, ct);
        }

        return Enumerable.Empty<T>();
    }

    private List<T> ApplySorting(List<T> entities)
    {
        if (_sortExpressions.Count == 0)
            return entities;

        IOrderedEnumerable<T>? ordered = null;

        foreach (var sort in _sortExpressions)
        {
            if (ordered is null)
            {
                ordered = sort.Ascending
                    ? entities.OrderBy(sort.GetCompiledSelector<object>())
                    : entities.OrderByDescending(sort.GetCompiledSelector<object>());
            }
            else
            {
                ordered = sort.Ascending
                    ? ordered.ThenBy(sort.GetCompiledSelector<object>())
                    : ordered.ThenByDescending(sort.GetCompiledSelector<object>());
            }
        }

        return ordered?.ToList() ?? entities;
    }

    private void ValidatePredicateUsesIndex(Expression<Func<T, bool>> predicate)
    {
        var propertyName = TryExtractPropertyName(predicate);

        if (propertyName is not null && !_context.IsPropertyIndexed(propertyName))
        {
            throw new IndexRequiredException(typeof(T), propertyName);
        }
    }

    private static string? TryExtractPropertyName(Expression<Func<T, bool>> predicate)
    => predicate.Body switch
    {
        BinaryExpression binary when binary.Left is MemberExpression leftMember => leftMember.Member.Name,
        BinaryExpression binary when binary.Right is MemberExpression rightMember => rightMember.Member.Name,
        MethodCallExpression methodCall when methodCall.Object is MemberExpression member => member.Member.Name,
        _ => null
    };

    private static (string PropertyName, object? Value)? TryExtractIndexInfo(Expression<Func<T, bool>> predicate)
    {
        if (predicate.Body is not BinaryExpression binary || binary.NodeType != ExpressionType.Equal)
            return null;
        
        string? propertyName = null;
        object? value = null;

        if (binary.Left is MemberExpression leftMember)
        {
            propertyName = leftMember.Member.Name;
            value = GetExpressionValue(binary.Right);
        }
        else if (binary.Right is MemberExpression rightMember)
        {
            propertyName = rightMember.Member.Name;
            value = GetExpressionValue(binary.Left);
        }

        if (propertyName is not null)
        {
            return (propertyName, value);
        }

        return null;
    }

    private static object? GetExpressionValue(Expression expression)
    => expression switch
    {
        ConstantExpression constant => constant.Value,
        MemberExpression member => Expression.Lambda(member).Compile().DynamicInvoke(),
        UnaryExpression unary when unary.NodeType == ExpressionType.Convert => GetExpressionValue(unary.Operand),
        _ => null
    };

    #endregion
}

/// <summary>
/// Represents a sort expression with direction.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
internal sealed class SortExpression<T>(LambdaExpression expression, bool ascending, bool isSecondary)
{
    private Delegate? _compiledSelector;

    public bool Ascending { get; } = ascending;
    public bool IsSecondary { get; } = isSecondary;

    public Func<T, TKey> GetCompiledSelector<TKey>()
    {
        _compiledSelector ??= expression.Compile();
        
        return (Func<T, TKey>)_compiledSelector;
    }
}
