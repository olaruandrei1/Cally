using System.Linq.Expressions;

namespace Cally.Configuration.Options;

/// <summary>
/// Configuration options for a registered table.
/// </summary>
/// <typeparam name="T">The entity type.</typeparam>
public sealed class TableOptions<T> where T : class
{
    internal string? TableName { get; private set; }
    internal Expression<Func<T, object>>? KeyPropertyExpression { get; private set; }
    internal List<Expression<Func<T, object>>> IndexExpressions { get; } = [];
    internal TimeSpan? DefaultExpiration { get; private set; }

    /// <summary>
    /// Sets a custom table name (defaults to type name).
    /// </summary>
    public TableOptions<T> WithName(string name)
    {
        TableName = name;
        
        return this;
    }

    /// <summary>
    /// Sets the key property (defaults to [CallyKey] attribute or "Id" property).
    /// </summary>
    public TableOptions<T> KeyProperty(Expression<Func<T, object>> keySelector)
    {
        KeyPropertyExpression = keySelector;
        
        return this;
    }

    /// <summary>
    /// Adds an index on a property for fast querying.
    /// </summary>
    public TableOptions<T> IndexOn(Expression<Func<T, object>> propertySelector)
    {
        IndexExpressions.Add(propertySelector);
        
        return this;
    }

    /// <summary>
    /// Sets the default expiration for entities in this table.
    /// </summary>
    public TableOptions<T> WithExpiration(TimeSpan expiration)
    {
        DefaultExpiration = expiration;
        
        return this;
    }
}