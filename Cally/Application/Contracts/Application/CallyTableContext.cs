namespace Cally.Application.Contracts.Application;

/// <summary>
/// Context providing data access for CallyQuery.
/// Implemented by CallyTable.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
internal interface CallyTableContext<T> where T : class
{
    bool IsPropertyIndexed(string propertyName);
    Task<IReadOnlyList<T>> GetAllEntitiesAsync(CancellationToken ct);
    Task<IReadOnlyList<string>> GetEntityKeysByIndexAsync(string propertyName, object? value, CancellationToken ct);
    Task<IReadOnlyList<T>> GetEntitiesByKeysAsync(IEnumerable<string> keys, CancellationToken ct);
}