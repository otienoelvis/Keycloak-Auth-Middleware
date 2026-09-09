using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using AuthMan.Contract.Common;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces;

namespace AuthMan.API.Controllers;

[Route("api/auth")]
public class AuthController(
    IKeycloakAdminService keycloakAdmin,
    IUserSyncService userSync,
    UserManager<ApplicationUser> userManager,
    IOrganizationService orgService)
    : BaseController
{
    /// <summary>Register a new user in Keycloak and mirror them locally.</summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterUserRequest request)
    {
        var keycloakId = await keycloakAdmin.CreateUserAsync(
            request.Email, request.FirstName, request.LastName, request.TenantId);

        await keycloakAdmin.SetPasswordAsync(keycloakId, request.Password, temporary: false);

        var claims = new List<Claim>
        {
            new("sub", keycloakId),
            new("email", request.Email),
            new("given_name", request.FirstName),
            new("family_name", request.LastName)
        };

        // NOTE: no synthetic tenant claim here — the local user's TenantId is an FK
        // to the local Organizations table (local ids only). Tenant is resolved
        // from Keycloak org membership below.

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims));
        var user = await userSync.SyncAsync(principal);

        // If a tenant was specified, add the user to the Keycloak organization
        // so org membership is set before first login (no domain matching needed).
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            await orgService.AddMemberAsync(request.TenantId, user.Id.ToString());
        }

        var (tenantId, tenantName) = await ResolveTenantFromKeycloakAsync(keycloakId);

        var profile = new UserProfileResponse(
            user.Id, user.Email, user.FirstName, user.LastName, tenantId, tenantName, keycloakId);

        return CreatedAtAction(nameof(Me),
            ApiResponse<UserProfileResponse>.Successful(profile, "User registered successfully."));
    }

    /// <summary>Returns the profile of the currently authenticated user, syncing on first call.</summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me()
    {
        var user = await userSync.SyncAsync(User);
        var sub = User.FindFirstValue("sub")
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? string.Empty;

        // Tenant comes from Keycloak org membership (Keycloak is the source of truth).
        var (tenantId, tenantName) = await ResolveTenantFromKeycloakAsync(sub);

        return Ok(ApiResponse<UserProfileResponse>.Successful(
            new UserProfileResponse(
                user.Id, user.Email, user.FirstName, user.LastName, tenantId, tenantName, sub)));
    }

    /// <summary>
    /// Resolves the user's tenant from their Keycloak organization memberships.
    /// Returns the first organization, or (null, null) when the user has none.
    /// </summary>
    private async Task<(Guid? TenantId, string? TenantName)> ResolveTenantFromKeycloakAsync(string sub)
    {
        if (string.IsNullOrEmpty(sub))
            return (null, null);

        var orgs = await keycloakAdmin.GetUserOrganizationsAsync(sub);
        var org = orgs.FirstOrDefault();
        if (org is null)
            return (null, null);

        return (Guid.TryParse(org.Id, out var id) ? id : null, org.Name);
    }

    /// <summary>Change the authenticated user's password.</summary>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var sub = User.FindFirstValue("sub")
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("Missing sub claim.");

        await keycloakAdmin.SetPasswordAsync(sub, request.NewPassword, temporary: false);

        return Ok(ApiResponse.Successful("Password changed successfully."));
    }

    /// <summary>
    /// Triggers a Keycloak password-reset email. Always returns 200 regardless of whether
    /// the email is registered — prevents user enumeration.
    /// Requires SMTP configured in Keycloak Realm Settings → Email.
    /// </summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        await keycloakAdmin.SendForgotPasswordEmailAsync(request.Email);
        return Ok(ApiResponse.Successful("If the email is registered, a reset link has been sent."));
    }

    /// <summary>
    /// Lists the identity providers that are visible on the Keycloak login page.
    /// Public — the sign-in page needs this before authentication.
    /// </summary>
    [HttpGet("identity-providers")]
    [ProducesResponseType(typeof(ApiResponse<List<IdentityProviderDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIdentityProviders()
    {
        var providers = await keycloakAdmin.GetIdentityProvidersAsync();
        return Ok(ApiResponse<List<IdentityProviderDto>>.Successful(
            providers, "Identity providers retrieved."));
    }

    /// <summary>
    /// Triggers a Keycloak email-verification email for the authenticated user.
    /// Requires SMTP configured in Keycloak Realm Settings → Email.
    /// </summary>
    [Authorize]
    [HttpPost("verify-email")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyEmail()
    {
        var sub = User.FindFirstValue("sub")
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("Missing sub claim.");

        await keycloakAdmin.SendVerifyEmailAsync(sub);

        return Ok(ApiResponse.Successful("Verification email sent."));
    }

    /// <summary>Update the authenticated user's first and/or last name.</summary>
    [Authorize]
    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApiResponse<UserProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var sub = User.FindFirstValue("sub")
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("Missing sub claim.");

        // Update in Keycloak
        await keycloakAdmin.UpdateUserAsync(sub, request.FirstName, request.LastName);

        // Update local mirror
        var user = await userSync.SyncAsync(User);
        if (request.FirstName is not null) user.FirstName = request.FirstName;
        if (request.LastName is not null) user.LastName = request.LastName;
        await userManager.UpdateAsync(user);

        var (tenantId, tenantName) = await ResolveTenantFromKeycloakAsync(sub);

        return Ok(ApiResponse<UserProfileResponse>.Successful(
            new UserProfileResponse(
                user.Id, user.Email, user.FirstName, user.LastName, tenantId, tenantName, sub),
            "Profile updated."));
    }

    /// <summary>
    /// Soft-deletes the authenticated user's account.
    /// Disables the user in Keycloak (reversible) and marks them deleted locally.
    /// </summary>
    [Authorize]
    [HttpDelete("account")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAccount()
    {
        var sub = User.FindFirstValue("sub")
                  ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? throw new InvalidOperationException("Missing sub claim.");

        // Disable in Keycloak (soft — account remains, just can't log in)
        await keycloakAdmin.DisableUserAsync(sub);

        // Soft-delete local mirror
        var user = await userSync.SyncAsync(User);
        user.IsDeleted = true;
        user.DeletedAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        return Ok(ApiResponse.Successful("Account deleted successfully."));
    }
}
