namespace Cally.Domain.DTOs;

/// <summary>
/// Represents a paginated result from a table query.
/// </summary>
public sealed class CallyPaginatedResult<T>
{
    /// <summary>
    /// The entities for the current page.
    /// </summary>
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>
    /// Current page number (1-based).
    /// </summary>
    public required int Page { get; init; }

    /// <summary>
    /// Number of items per page.
    /// </summary>
    public required int PageSize { get; init; }

    /// <summary>
    /// Total number of entities matching the query.
    /// </summary>
    public required int TotalCount { get; init; }

    /// <summary>
    /// Total number of pages available.
    /// </summary>
    public int TotalPages => PageSize.Equals(0) ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);

    /// <summary>
    /// Whether there is a next page available.
    /// </summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>
    /// Whether there is a previous page available.
    /// </summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>
    /// Whether this is the first page.
    /// </summary>
    public bool IsFirstPage => Page == 1;

    /// <summary>
    /// Whether this is the last page.
    /// </summary>
    public bool IsLastPage => Page >= TotalPages;

    /// <summary>
    /// Number of items on the current page.
    /// </summary>
    public int CurrentPageCount => Items.Count;

    /// <summary>
    /// Creates an empty paginated result.
    /// </summary>
    public static CallyPaginatedResult<T> Empty(int page, int pageSize) => new()
    {
        Items = Array.Empty<T>(),
        Page = page,
        PageSize = pageSize,
        TotalCount = 0
    };
}