using System.Linq.Expressions;
using Cally.Domain.DTOs;

namespace Cally.Application.Contracts.Application;

/// <summary>
/// Fluent query builder for complex table queries.
/// Builds the query through chained methods, executes on terminal operations.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
/// <example>
/// var users = await cally.Table&lt;User&gt;()
///     .Query()
///     .Where(u => u.IsActive)
///     .OrderByDescending(u => u.CreatedAt)
///     .Take(10)
///     .ToListAsync();
/// </example>
public interface ICallyQuery<T> where T : class
{
    #region Filtering

    /// <summary>
    /// Filters entities based on a predicate.
    /// Requires indexed property or IgnoreIndexRestriction() on the table.
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> Where(Expression<Func<T, bool>> predicate);

    #endregion

    #region Ordering

    /// <summary>
    /// Orders results by the specified property in ascending order.
    /// </summary>
    /// <typeparam name="TKey">The type of the sort key.</typeparam>
    /// <param name="keySelector">Property to order by.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> OrderBy<TKey>(Expression<Func<T, TKey>> keySelector);

    /// <summary>
    /// Orders results by the specified property in descending order.
    /// </summary>
    /// <typeparam name="TKey">The type of the sort key.</typeparam>
    /// <param name="keySelector">Property to order by.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> OrderByDescending<TKey>(Expression<Func<T, TKey>> keySelector);

    /// <summary>
    /// Adds a secondary ascending sort after OrderBy/OrderByDescending.
    /// </summary>
    /// <typeparam name="TKey">The type of the sort key.</typeparam>
    /// <param name="keySelector">Property to order by.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> ThenBy<TKey>(Expression<Func<T, TKey>> keySelector);

    /// <summary>
    /// Adds a secondary descending sort after OrderBy/OrderByDescending.
    /// </summary>
    /// <typeparam name="TKey">The type of the sort key.</typeparam>
    /// <param name="keySelector">Property to order by.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> ThenByDescending<TKey>(Expression<Func<T, TKey>> keySelector);

    #endregion

    #region Pagination

    /// <summary>
    /// Skips the specified number of entities.
    /// </summary>
    /// <param name="count">Number of entities to skip.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> Skip(int count);

    /// <summary>
    /// Takes only the specified number of entities.
    /// </summary>
    /// <param name="count">Maximum number of entities to return.</param>
    /// <returns>The query builder for chaining.</returns>
    ICallyQuery<T> Take(int count);

    #endregion

    #region Terminal Operations - Multiple Results

    /// <summary>
    /// Executes the query and returns all matching entities as a list.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>List of matching entities.</returns>
    Task<IReadOnlyList<T>> ToListAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns matching entities as an array.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Array of matching entities.</returns>
    Task<T[]> ToArrayAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns a paginated result.
    /// Note: Skip/Take are ignored when using pagination - use page/pageSize instead.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of entities per page.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Paginated result with entities and metadata.</returns>
    Task<CallyPaginatedResult<T>> ToPaginatedAsync(int page, int pageSize, CancellationToken ct = default);

    #endregion

    #region Terminal Operations - Single Result

    /// <summary>
    /// Executes the query and returns the first matching entity, or null if none found.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The first matching entity, or null.</returns>
    Task<T?> FirstOrDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the first matching entity.
    /// Throws if no entity matches.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The first matching entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no entity matches.</exception>
    Task<T> FirstAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the only matching entity, or null if none found.
    /// Throws if more than one entity matches.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The single matching entity, or null.</returns>
    /// <exception cref="InvalidOperationException">Thrown when more than one entity matches.</exception>
    Task<T?> SingleOrDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the only matching entity.
    /// Throws if no entity matches or more than one matches.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The single matching entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when zero or more than one entity matches.</exception>
    Task<T> SingleAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the last matching entity, or null if none found.
    /// Requires an OrderBy clause.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The last matching entity, or null.</returns>
    Task<T?> LastOrDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the last matching entity.
    /// Requires an OrderBy clause. Throws if no entity matches.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The last matching entity.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no entity matches.</exception>
    Task<T> LastAsync(CancellationToken ct = default);

    #endregion

    #region Terminal Operations - Aggregates

    /// <summary>
    /// Executes the query and returns the count of matching entities.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of matching entities.</returns>
    Task<int> CountAsync(CancellationToken ct = default);

    /// <summary>
    /// Executes the query and returns the count as a long.
    /// Use for tables that may exceed int.MaxValue entries.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of matching entities.</returns>
    Task<long> LongCountAsync(CancellationToken ct = default);

    /// <summary>
    /// Checks if any entity matches the query.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if at least one entity matches.</returns>
    Task<bool> AnyAsync(CancellationToken ct = default);

    /// <summary>
    /// Checks if all entities match an additional predicate.
    /// </summary>
    /// <param name="predicate">Condition to check on all matching entities.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if all matching entities satisfy the predicate.</returns>
    Task<bool> AllAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    #endregion
}
