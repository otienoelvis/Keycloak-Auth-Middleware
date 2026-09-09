using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces.Utility;

namespace AuthMan.Infrastructure.Services.Utility;

public class CurrentUserService(
    IHttpContextAccessor httpContextAccessor,
    UserManager<ApplicationUser> userManager,
    ITenantProvider tenantProvider)
    : ICurrentUserService
{
    private string? _cachedUserId;
    private bool _userIdResolved;

    public string KeycloakSub
    {
        get
        {
            var claims = httpContextAccessor.HttpContext?.User?.Claims;
            if (claims is null) return "System";

            // "sub" stays as-is when MapInboundClaims = false (Keycloak.AuthServices default)
            return claims.FirstOrDefault(c => c.Type == "sub")?.Value
                ?? claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value
                ?? "System";
        }
    }

    public string UserId
    {
        get
        {
            if (_userIdResolved) return _cachedUserId ?? "System";

            _userIdResolved = true;
            var sub = KeycloakSub;
            if (sub == "System") { _cachedUserId = null; return "System"; }

            // Resolve local ApplicationUser.Id from the Keycloak external login
            var user = userManager.FindByLoginAsync("Keycloak", sub)
                .ConfigureAwait(false).GetAwaiter().GetResult();

            _cachedUserId = user?.Id.ToString();
            return _cachedUserId ?? "System";
        }
    }

    public Guid? TenantId => tenantProvider.TenantId;
}
