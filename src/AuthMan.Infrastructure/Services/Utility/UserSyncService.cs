using System.Security.Claims;
using AuthMan.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces;

namespace AuthMan.Infrastructure.Services.Utility;

public class UserSyncService(
    UserManager<ApplicationUser> userManager,
    ILogger<UserSyncService> logger) : IUserSyncService
{
    public async Task<ApplicationUser> SyncAsync(ClaimsPrincipal principal)
    {
        // Try raw "sub" first (MapInboundClaims = false), then mapped fallback
        var sub = principal.FindFirstValue("sub")
                  ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("JWT is missing 'sub' claim.");

        var user = await userManager.FindByLoginAsync("Keycloak", sub);

        if (user is not null)
            return user;

        // First login — create the local mirror record
        var email = principal.FindFirstValue("email")
                    ?? principal.FindFirstValue(ClaimTypes.Email)
                    ?? string.Empty;

        var tenantIdRaw = principal.FindFirstValue("tenant_id")
                          ?? principal.FindFirstValue(ClaimTypes.GroupSid);
        Guid? tenantId = Guid.TryParse(tenantIdRaw, out var tid) ? tid : null;

        var emailVerified = bool.TryParse(
            principal.FindFirstValue("email_verified"), out var ev) && ev;
        
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            // Only auto-link if Keycloak asserts the email is verified.
            // Otherwise this is a takeover vector: anyone who can set an
            // arbitrary unverified email at the IdP could hijack the account.
            if (!emailVerified)
            {
                throw new AccountLinkingRequiredException(existing.Id, email, sub);
            }

            // Guard against an existing external login already occupying
            // this account under a *different* sub (stale/conflicting link).
            var existingLogins = await userManager.GetLoginsAsync(existing);
            var conflicting = existingLogins.FirstOrDefault(l =>
                l.LoginProvider == "Keycloak" && l.ProviderKey != sub);
            if (conflicting is not null)
            {
                // Safe: email_verified guard above prevents unverified-email hijacking.
                // This is cleanup from a previous incomplete sign-in, not an attack.
                logger.LogWarning(
                    "Replacing stale Keycloak login for user {UserId}: old sub {OldSub} -> new sub {NewSub}",
                    existing.Id, conflicting.ProviderKey, sub);
                await userManager.RemoveLoginAsync(existing, conflicting.LoginProvider, conflicting.ProviderKey);
            }

            var addExistingLoginResult = await userManager.AddLoginAsync(
                existing, new UserLoginInfo("Keycloak", sub, "Keycloak"));

            if (!addExistingLoginResult.Succeeded)
                throw new InvalidOperationException(
                    $"Failed to link Keycloak login to existing user: " +
                    $"{string.Join(", ", addExistingLoginResult.Errors.Select(e => e.Description))}");

            return existing;
        }
        
        user = new ApplicationUser
        {
            // Reuse the Keycloak UUID as the local id — lookups can then use the
            // sub directly and no id mapping is ever needed.
            Id = Guid.TryParse(sub, out var subId) ? subId : Guid.NewGuid(),
            UserName = email.Length > 0 ? email : sub,
            Email = email.Length > 0 ? email : null,
            EmailConfirmed = true,
            FirstName = principal.FindFirstValue("given_name")
                        ?? principal.FindFirstValue(ClaimTypes.GivenName),
            LastName = principal.FindFirstValue("family_name")
                       ?? principal.FindFirstValue(ClaimTypes.Surname),
            TenantId = tenantId
        };

        var createResult = await userManager.CreateAsync(user);
        if (!createResult.Succeeded)
            throw new InvalidOperationException(
                $"Failed to create local user: {string.Join(", ", createResult.Errors.Select(e => e.Description))}");

        await userManager.AddLoginAsync(user, new UserLoginInfo("Keycloak", sub, "Keycloak"));

        return user;
    }
}
