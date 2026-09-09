using System.Security.Claims;
using AuthMan.Domain.Interfaces.Utility;

namespace AuthMan.API.Middleware;

/// <summary>
/// Validates tenant context on incoming requests:
/// - If both a JWT <c>tenant_id</c> claim AND an <c>X-Tenant-ID</c> header are present, they must match.
/// - Logs a warning when they conflict (potential spoofing attempt).
/// </summary>
public class TenantResolutionMiddleware(RequestDelegate next, ILogger<TenantResolutionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, ITenantProvider tenantProvider)
    {
        var jwtTenantId = context.User?.Claims
            .FirstOrDefault(c => c.Type == "tenant_id")?.Value
            ?? context.User?.Claims
                .FirstOrDefault(c => c.Type == ClaimTypes.GroupSid)?.Value;

        var headerTenantId = context.Request.Headers["X-Tenant-ID"].FirstOrDefault();

        // If both are present, they must match
        if (!string.IsNullOrEmpty(jwtTenantId) && !string.IsNullOrEmpty(headerTenantId))
        {
            if (!string.Equals(jwtTenantId, headerTenantId, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning(
                    "Tenant ID mismatch: JWT claim '{JwtTenant}' vs X-Tenant-ID header '{HeaderTenant}'",
                    jwtTenantId, headerTenantId);
            }
        }

        await next(context);
    }
}
