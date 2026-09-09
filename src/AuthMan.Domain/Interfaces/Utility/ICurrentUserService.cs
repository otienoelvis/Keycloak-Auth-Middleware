namespace AuthMan.Domain.Interfaces.Utility;

public interface ICurrentUserService
{
    /// <summary>Local ApplicationUser.Id (resolved from Keycloak sub via UserLogin table).</summary>
    string UserId { get; }

    /// <summary>Raw Keycloak JWT "sub" claim.</summary>
    string KeycloakSub { get; }

    /// <summary>The current user's active organization ID, resolved from the JWT tenant_id claim or X-Tenant-ID header.</summary>
    Guid? TenantId { get; }
}
