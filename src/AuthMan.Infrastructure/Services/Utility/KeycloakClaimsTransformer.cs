using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;

namespace AuthMan.Infrastructure.Services.Utility;

/// <summary>
/// Maps the Keycloak custom <c>tenant_id</c> claim to <see cref="ClaimTypes.GroupSid"/>
/// so that <see cref="CurrentUserService.TenantId"/> works without any changes.
/// </summary>
public class KeycloakClaimsTransformer : IClaimsTransformation
{
    private const string KeycloakTenantClaim = "tenant_id";

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity)
            return Task.FromResult(principal);

        var tenantClaim = identity.FindFirst(KeycloakTenantClaim);
        if (tenantClaim is null)
            return Task.FromResult(principal);

        // Only add if not already present to avoid duplicates on repeated calls
        if (!identity.HasClaim(ClaimTypes.GroupSid, tenantClaim.Value))
            identity.AddClaim(new Claim(ClaimTypes.GroupSid, tenantClaim.Value));

        return Task.FromResult(principal);
    }
}
