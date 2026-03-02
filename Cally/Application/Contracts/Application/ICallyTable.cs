using System.Linq.Expressions;
using Cally.Domain.DTOs;

namespace Cally.Application.Contracts.Application;

/// <summary>
/// Table interface for performing CRUD operations on entities.
/// Provides a micro-ORM experience over cache storage.
/// Tables must be registered during startup using WithTable&lt;T&gt;().
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
/// <example>
/// // Registration
/// services.AddCally()
///     .WithTable&lt;User&gt;(t => t.IndexOn(u => u.Email));
/// 
/// // Usage
/// var user = await cally.Table&lt;User&gt;().GetAsync(123);
/// await cally.Table&lt;User&gt;().InsertAsync(newUser);
/// </example>
public interface ICallyTable<T> where T : class
{
    #region Configuration (chain available)

    /// <summary>
    /// Overrides the default expiration for operations in this chain.
    /// </summary>
    /// <param name="expiration">Time until entries expire.</param>
    /// <returns>The table interface for chaining.</returns>
    ICallyTable<T> WithExpiration(TimeSpan expiration);

    /// <summary>
    /// Allows queries on non-indexed properties.
    /// Warning: This performs a full scan and may be slow for large datasets.
    /// </summary>
    /// <returns>The table interface for chaining.</returns>
    /// <example>
    /// // This would throw without IgnoreIndexRestriction because Name is not indexed
    /// var users = await cally.Table&lt;User&gt;()
    ///     .IgnoreIndexRestriction()
    ///     .WhereAsync(u => u.Name.Contains("John"));
    /// </example>
    ICallyTable<T> IgnoreIndexRestriction();

    #endregion

    #region Create Operations

    /// <summary>
    /// Inserts a new entity into the table.
    /// Throws if an entity with the same key already exists.
    /// </summary>
    /// <param name="entity">The entity to insert.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <exception cref="InvalidOperationException">Thrown if entity with same key exists.</exception>
    Task InsertAsync(T entity, CancellationToken ct = default);

    /// <summary>
    /// Inserts multiple entities into the table.
    /// Throws if any entity with the same key already exists.
    /// </summary>
    /// <param name="entities">The entities to insert.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <exception cref="InvalidOperationException">Thrown if any entity with same key exists.</exception>
    Task InsertManyAsync(IEnumerable<T> entities, CancellationToken ct = default);

    /// <summary>
    /// Inserts multiple entities into the table.
    /// Throws if any entity with the same key already exists.
    /// </summary>
    /// <param name="entities">The entities to insert.</param>
    Task InsertManyAsync(params T[] entities);

    #endregion

    #region Read Operations

    /// <summary>
    /// Retrieves an entity by its primary key.
    /// </summary>
    /// <param name="id">The primary key value.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The entity, or null if not found.</returns>
    Task<T?> GetAsync(object id, CancellationToken ct = default);

    /// <summary>
    /// Retrieves multiple entities by their primary keys.
    /// </summary>
    /// <param name="ids">The primary key values.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>List of found entities. Missing keys are not included.</returns>
    Task<IReadOnlyList<T>> GetManyAsync(IEnumerable<object> ids, CancellationToken ct = default);

    /// <summary>
    /// Retrieves multiple entities by their primary keys.
    /// </summary>
    /// <param name="ids">The primary key values.</param>
    /// <returns>List of found entities. Missing keys are not included.</returns>
    Task<IReadOnlyList<T>> GetManyAsync(params object[] ids);

    /// <summary>
    /// Retrieves all entities in the table.
    /// Warning: May be slow for large datasets.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>List of all entities.</returns>
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets the total count of entities in the table.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of entities in the table.</returns>
    Task<int> CountAsync(CancellationToken ct = default);

    
    /// <summary>
    /// Retrieves a paginated list of entities from the table.
    /// Results are ordered by primary key.
    /// </summary>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of entities per page.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Paginated result with entities and metadata.</returns>
    /// <example>
    /// var result = await cally.Table&lt;User&gt;().GetPaginatedAsync(page: 1, pageSize: 20);
    /// // result.Items - the entities
    /// // result.TotalCount - total entities in table
    /// // result.TotalPages - calculated total pages
    /// // result.HasNextPage / HasPreviousPage
    /// </example>
    Task<CallyPaginatedResult<T>> GetPaginatedAsync(int page, int pageSize, CancellationToken ct = default);
    
    /// <summary>
    /// Retrieves a paginated list of entities matching the predicate.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="page">Page number (1-based).</param>
    /// <param name="pageSize">Number of entities per page.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Paginated result with matching entities and metadata.</returns>
    /// <example>
    /// var result = await cally.Table&lt;User&gt;()
    ///     .GetPaginatedAsync(u => u.IsActive, page: 1, pageSize: 20);
    /// </example>
    Task<CallyPaginatedResult<T>> GetPaginatedAsync(Expression<Func<T, bool>> predicate, int page, int pageSize, CancellationToken ct = default);

    #endregion

    #region Update Operations

    /// <summary>
    /// Updates an existing entity in the table.
    /// Throws if the entity doesn't exist.
    /// </summary>
    /// <param name="entity">The entity with updated values.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <exception cref="KeyNotFoundException">Thrown if entity doesn't exist.</exception>
    Task UpdateAsync(T entity, CancellationToken ct = default);

    /// <summary>
    /// Updates multiple entities in the table.
    /// Throws if any entity doesn't exist.
    /// </summary>
    /// <param name="entities">The entities with updated values.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <exception cref="KeyNotFoundException">Thrown if any entity doesn't exist.</exception>
    Task UpdateManyAsync(IEnumerable<T> entities, CancellationToken ct = default);

    /// <summary>
    /// Updates multiple entities in the table.
    /// Throws if any entity doesn't exist.
    /// </summary>
    /// <param name="entities">The entities with updated values.</param>
    Task UpdateManyAsync(params T[] entities);

    /// <summary>
    /// Inserts or updates an entity.
    /// If entity exists, it's updated. If not, it's inserted.
    /// </summary>
    /// <param name="entity">The entity to upsert.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task UpsertAsync(T entity, CancellationToken ct = default);

    /// <summary>
    /// Inserts or updates multiple entities.
    /// </summary>
    /// <param name="entities">The entities to upsert.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    Task UpsertManyAsync(IEnumerable<T> entities, CancellationToken ct = default);

    /// <summary>
    /// Inserts or updates multiple entities.
    /// </summary>
    /// <param name="entities">The entities to upsert.</param>
    Task UpsertManyAsync(params T[] entities);

    #endregion

    #region Delete Operations

    /// <summary>
    /// Deletes an entity by its primary key.
    /// </summary>
    /// <param name="id">The primary key value.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if entity was deleted, false if it didn't exist.</returns>
    Task<bool> DeleteAsync(object id, CancellationToken ct = default);

    /// <summary>
    /// Deletes an entity.
    /// </summary>
    /// <param name="entity">The entity to delete.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if entity was deleted, false if it didn't exist.</returns>
    Task<bool> DeleteAsync(T entity, CancellationToken ct = default);

    /// <summary>
    /// Deletes multiple entities by their primary keys.
    /// </summary>
    /// <param name="ids">The primary key values.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of entities that were deleted.</returns>
    Task<int> DeleteManyAsync(IEnumerable<object> ids, CancellationToken ct = default);

    /// <summary>
    /// Deletes multiple entities by their primary keys.
    /// </summary>
    /// <param name="ids">The primary key values.</param>
    /// <returns>Number of entities that were deleted.</returns>
    Task<int> DeleteManyAsync(params object[] ids);

    /// <summary>
    /// Deletes all entities matching the predicate.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of entities that were deleted.</returns>
    Task<int> DeleteWhereAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Deletes all entities from the table.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of entities that were deleted.</returns>
    Task<int> TruncateAsync(CancellationToken ct = default);

    #endregion

    #region Query Operations

    /// <summary>
    /// Starts a fluent query builder for complex queries.
    /// </summary>
    /// <returns>A query builder for chaining operations.</returns>
    /// <example>
    /// var users = await cally.Table&lt;User&gt;()
    ///     .Query()
    ///     .Where(u => u.IsActive)
    ///     .OrderByDescending(u => u.CreatedAt)
    ///     .Take(10)
    ///     .ToListAsync();
    /// </example>
    ICallyQuery<T> Query();

    /// <summary>
    /// Retrieves entities matching the predicate.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>List of matching entities.</returns>
    Task<IReadOnlyList<T>> WhereAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the first entity matching the predicate, or null if none found.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>The first matching entity, or null.</returns>
    Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Checks if any entity matches the predicate.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if at least one entity matches.</returns>
    Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Checks if any entities exist in the table.
    /// </summary>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if table has at least one entity.</returns>
    Task<bool> AnyAsync(CancellationToken ct = default);

    /// <summary>
    /// Counts entities matching the predicate.
    /// Requires indexed property or IgnoreIndexRestriction().
    /// </summary>
    /// <param name="predicate">Filter condition.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>Number of matching entities.</returns>
    Task<int> CountAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);

    #endregion

    #region Existence Check

    /// <summary>
    /// Checks if an entity with the specified key exists.
    /// </summary>
    /// <param name="id">The primary key value.</param>
    /// <param name="ct">Cancellation token for async operation.</param>
    /// <returns>True if entity exists.</returns>
    Task<bool> ExistsAsync(object id, CancellationToken ct = default);

    #endregion
}