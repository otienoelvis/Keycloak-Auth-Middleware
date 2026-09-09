using AuthMan.Domain.Entities;

namespace AuthMan.Domain.Interfaces;

public interface IOrganizationService
{
    /// <summary>Creates an organization in both Keycloak and the local database.</summary>
    Task<Organization> CreateAsync(string name, string slug);

    /// <summary>Gets an organization by its local ID.</summary>
    Task<Organization?> GetByIdAsync(Guid id);

    /// <summary>Gets an organization by its unique slug.</summary>
    Task<Organization?> GetBySlugAsync(string slug);

    /// <summary>Gets all organizations a user belongs to (via TenantId).</summary>
    Task<List<Organization>> GetUserOrganizationsAsync(Guid userId);

    /// <summary>Updates an organization's display name (Keycloak org UUID).</summary>
    Task UpdateAsync(string keycloakOrgId, string name);

    /// <summary>Soft-disables an organization (Keycloak org UUID).</summary>
    Task DisableAsync(string keycloakOrgId);

    /// <summary>
    /// Adds a user (Keycloak sub or email) to an organization (Keycloak org UUID).
    /// Dual-write: Keycloak membership + tenant_id attribute + local mirror.
    /// </summary>
    Task AddMemberAsync(string keycloakOrgId, string userIdOrEmail);

    /// <summary>Removes a user (Keycloak sub or email) from an organization (dual-write).</summary>
    Task RemoveMemberAsync(string keycloakOrgId, string userIdOrEmail);

    /// <summary>Gets all members of an organization.</summary>
    Task<List<ApplicationUser>> GetMembersAsync(Guid orgId);
}
