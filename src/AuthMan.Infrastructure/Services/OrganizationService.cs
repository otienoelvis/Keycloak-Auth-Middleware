using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces;
using AuthMan.Infrastructure.Persistence;

namespace AuthMan.Infrastructure.Services;

public class OrganizationService(
    ApplicationDbContext db,
    IKeycloakAdminService keycloakAdmin,
    UserManager<ApplicationUser> userManager)
    : IOrganizationService
{
    public async Task<Organization> CreateAsync(string name, string slug)
    {
        // Normalize slug to lowercase
        slug = slug.ToLowerInvariant();

        // Check uniqueness locally first
        if (await db.Organizations.AnyAsync(o => o.Slug == slug))
            throw new InvalidOperationException($"An organization with slug '{slug}' already exists.");

        // Create in Keycloak (domain derived from slug — required by Keycloak API)
        var keycloakOrgId = await keycloakAdmin.CreateOrganizationAsync(name, $"{slug}.local");

        // Mirror locally
        var org = new Organization
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            KeycloakOrgId = keycloakOrgId,
            IsEnabled = true,
            DateCreated = DateTime.UtcNow
        };

        db.Organizations.Add(org);
        await db.SaveChangesAsync();

        return org;
    }

    public async Task<Organization?> GetByIdAsync(Guid id)
    {
        return await db.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == id && o.IsEnabled);
    }

    public async Task<Organization?> GetBySlugAsync(string slug)
    {
        return await db.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Slug == slug.ToLowerInvariant() && o.IsEnabled);
    }

    public async Task<List<Organization>> GetUserOrganizationsAsync(Guid userId)
    {
        return await db.Organizations
            .AsNoTracking()
            .Where(o => o.Members.Any(u => u.Id == userId) && o.IsEnabled)
            .ToListAsync();
    }

    public async Task UpdateAsync(string keycloakOrgId, string name)
    {
        var org = await db.Organizations
            .FirstOrDefaultAsync(o => o.KeycloakOrgId == keycloakOrgId);

        if (org is not null)
        {
            org.Name = name;
            org.UpdatedAt = DateTime.UtcNow;
        }

        await keycloakAdmin.UpdateOrganizationAsync(keycloakOrgId, name);

        if (org is not null)
            await db.SaveChangesAsync();
    }

    public async Task DisableAsync(string keycloakOrgId)
    {
        var org = await db.Organizations
            .FirstOrDefaultAsync(o => o.KeycloakOrgId == keycloakOrgId);

        if (org is not null)
        {
            org.IsEnabled = false;
            org.UpdatedAt = DateTime.UtcNow;
        }

        await keycloakAdmin.DeleteOrganizationAsync(keycloakOrgId);

        if (org is not null)
            await db.SaveChangesAsync();
    }

    public async Task AddMemberAsync(string keycloakOrgId, string userIdOrEmail)
    {
        var user = await ResolveUserAsync(userIdOrEmail)
                   ?? throw new InvalidOperationException("User not found.");

        // Resolve the Keycloak user ID from the local user's logins
        var keycloakLogin = (await userManager.GetLoginsAsync(user))
            .FirstOrDefault(l => l.LoginProvider == "Keycloak")
            ?? throw new InvalidOperationException("User has no Keycloak login.");

        // Add to the Keycloak organization
        await keycloakAdmin.AddMemberToOrganizationAsync(keycloakOrgId, keycloakLogin.ProviderKey);

        // Keep the JWT tenant_id attribute in sync with Keycloak membership
        await keycloakAdmin.SetUserTenantAttributeAsync(keycloakLogin.ProviderKey, keycloakOrgId);

        // Mirror locally — the FK requires the local org row's id
        var org = await db.Organizations
            .FirstOrDefaultAsync(o => o.KeycloakOrgId == keycloakOrgId);

        if (org is not null)
        {
            user.TenantId = org.Id;
            await userManager.UpdateAsync(user);
        }
    }

    public async Task RemoveMemberAsync(string keycloakOrgId, string userIdOrEmail)
    {
        var user = await ResolveUserAsync(userIdOrEmail)
                   ?? throw new InvalidOperationException("User not found.");

        var keycloakLogin = (await userManager.GetLoginsAsync(user))
            .FirstOrDefault(l => l.LoginProvider == "Keycloak");

        if (keycloakLogin is not null)
        {
            await keycloakAdmin.RemoveMemberFromOrganizationAsync(keycloakOrgId, keycloakLogin.ProviderKey);

            // Clear the JWT tenant_id attribute — membership is gone
            await keycloakAdmin.SetUserTenantAttributeAsync(keycloakLogin.ProviderKey, null);
        }

        // Clear the local mirror if the user is currently in this org
        var org = await db.Organizations
            .FirstOrDefaultAsync(o => o.KeycloakOrgId == keycloakOrgId);

        if (org is not null && user.TenantId == org.Id)
        {
            user.TenantId = null;
            await userManager.UpdateAsync(user);
        }
    }

    /// <summary>
    /// Resolves a user by local id first, then Keycloak sub (login ProviderKey),
    /// then email — members are identified by their Keycloak UUID on the frontend.
    /// </summary>
    private async Task<ApplicationUser?> ResolveUserAsync(string userIdOrEmail)
    {
        if (Guid.TryParse(userIdOrEmail, out var id))
        {
            var byId = await userManager.FindByIdAsync(id.ToString());
            if (byId is not null)
                return byId;

            var byLogin = await userManager.FindByLoginAsync("Keycloak", userIdOrEmail);
            if (byLogin is not null)
                return byLogin;
        }

        if (userIdOrEmail.Contains('@'))
            return await userManager.FindByEmailAsync(userIdOrEmail);

        return null;
    }

    public async Task<List<ApplicationUser>> GetMembersAsync(Guid orgId)
    {
        return await userManager.Users
            .Where(u => u.TenantId == orgId && !u.IsDeleted)
            .ToListAsync();
    }
}
