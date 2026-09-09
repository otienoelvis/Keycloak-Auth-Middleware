using AuthMan.Contract.Common;

namespace AuthMan.Domain.Interfaces;

public interface IKeycloakAdminService
{
    Task<string> CreateUserAsync(string email, string firstName, string lastName, string? tenantId = null);
    Task SetPasswordAsync(string keycloakUserId, string password, bool temporary = false);
    Task SendForgotPasswordEmailAsync(string email);
    Task SendVerifyEmailAsync(string keycloakUserId);
    Task UpdateUserAsync(string keycloakUserId, string? firstName, string? lastName);
    Task DisableUserAsync(string keycloakUserId);
    Task EnableUserAsync(string keycloakUserId);
    Task AssignRealmRolesAsync(string keycloakUserId, IEnumerable<string> roleNames);
    Task RemoveRealmRolesAsync(string keycloakUserId, IEnumerable<string> roleNames);
    Task ForcePasswordResetAsync(string keycloakUserId);

    // Identity providers
    /// <summary>Gets the identity providers that are visible on the realm login page.</summary>
    Task<List<IdentityProviderDto>> GetIdentityProvidersAsync();

    // Organization management
    /// <summary>Creates an organization in Keycloak and returns its ID.</summary>
    Task<string> CreateOrganizationAsync(string name, string domain);

    /// <summary>Gets a Keycloak organization by its ID, or null when it does not exist.</summary>
    Task<KeycloakOrganization?> GetOrganizationAsync(string keycloakOrgId);

    /// <summary>Gets all Keycloak organizations the given user is a member of.</summary>
    Task<List<KeycloakOrganization>> GetUserOrganizationsAsync(string keycloakUserId);

    /// <summary>Gets all organizations in the realm (paginated, up to 100).</summary>
    Task<List<KeycloakOrganization>> GetAllOrganizationsAsync();

    /// <summary>Gets the number of members in a Keycloak organization.</summary>
    Task<int> GetOrganizationMemberCountAsync(string keycloakOrgId);

    /// <summary>
    /// Sets the <c>tenant_id</c> attribute on a Keycloak user (pass null to clear).
    /// Keeps the JWT tenant claim in sync with Keycloak org membership.
    /// </summary>
    Task SetUserTenantAttributeAsync(string keycloakUserId, string? keycloakOrgId);

    /// <summary>Updates an organization's name in Keycloak.</summary>
    Task UpdateOrganizationAsync(string keycloakOrgId, string name);

    /// <summary>Deletes an organization from Keycloak.</summary>
    Task DeleteOrganizationAsync(string keycloakOrgId);

    /// <summary>Gets all members of a Keycloak organization.</summary>
    Task<List<KeycloakOrgMember>> GetOrganizationMembersAsync(string keycloakOrgId);

    /// <summary>Adds a user to a Keycloak organization.</summary>
    Task AddMemberToOrganizationAsync(string keycloakOrgId, string keycloakUserId);

    /// <summary>Removes a user from a Keycloak organization.</summary>
    Task RemoveMemberFromOrganizationAsync(string keycloakOrgId, string keycloakUserId);
}
