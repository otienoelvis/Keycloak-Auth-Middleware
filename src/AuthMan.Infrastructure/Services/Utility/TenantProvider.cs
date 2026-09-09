using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using AuthMan.Domain.Interfaces.Utility;

namespace AuthMan.Infrastructure.Services.Utility;

/// <summary>
/// Resolves the tenant ID from the JWT <c>tenant_id</c> claim (mapped to GroupSid by KeycloakClaimsTransformer)
/// with a fallback to the <c>X-Tenant-ID</c> HTTP header.
/// </summary>
public class TenantProvider(IHttpContextAccessor httpContextAccessor) : ITenantProvider
{
    public Guid? TenantId
    {
        get
        {
            var tenantId = httpContextAccessor.HttpContext?.User?.Claims
                .FirstOrDefault(c => c.Type == ClaimTypes.GroupSid)?.Value;

            if (!string.IsNullOrEmpty(tenantId) && Guid.TryParse(tenantId, out var tid))
                return tid;

            if (httpContextAccessor.HttpContext?.Request.Headers
                    .TryGetValue("X-Tenant-ID", out var tenantIdHeader) == true
                && Guid.TryParse(tenantIdHeader.ToString(), out var headerTid))
                return headerTid;

            return null;
        }
    }
}
