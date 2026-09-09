namespace AuthMan.Domain.Interfaces.Utility;

/// <summary>
/// Resolves the current tenant (organization) ID from the request context.
/// Decoupled from ICurrentUserService to avoid circular DI dependencies (DbContext → TenantProvider → HttpContext).
/// </summary>
public interface ITenantProvider
{
    /// <summary>The current user's active organization ID, or null if no tenant context.</summary>
    Guid? TenantId { get; }
}
