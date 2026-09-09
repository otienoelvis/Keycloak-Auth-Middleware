using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AuthMan.Contract.Common;
using AuthMan.Domain.Interfaces;

namespace AuthMan.API.Controllers;

/// <summary>
/// Server-to-server organization management.
/// Requires the "ServerOnly" policy — only tokens issued for the
/// myapi-admin-client / service accounts (azp check) are accepted.
/// </summary>
[Authorize(Policy = "ServerOnly")]
[Route("api/admin/orgs")]
public class AdminOrganizationsController(
    IOrganizationService orgService,
    IKeycloakAdminService keycloakAdmin)
    : BaseController
{
    /// <summary>Creates an organization (server-to-server only — no current-user context).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<OrganizationResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateOrganizationRequest request)
    {
        try
        {
            // Dual-write: Keycloak organization + local mirror row.
            var org = await orgService.CreateAsync(request.Name, request.Slug);

            var response = new OrganizationResponse(
                org.KeycloakOrgId!, org.Name, org.Slug, org.IsEnabled,
                MemberCount: 0, org.DateCreated);

            return Created($"/api/admin/orgs/{org.KeycloakOrgId}",
                ApiResponse<OrganizationResponse>.Successful(response, "Organization created."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
    }

    /// <summary>Lists all Keycloak organizations (server-to-server only).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<OrganizationResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var orgs = await keycloakAdmin.GetAllOrganizationsAsync();

        var result = new List<OrganizationResponse>();
        foreach (var org in orgs)
        {
            var memberCount = await keycloakAdmin.GetOrganizationMemberCountAsync(org.Id);
            result.Add(new OrganizationResponse(
                org.Id, org.Name, org.Slug(), org.Enabled, memberCount, null));
        }

        return Ok(ApiResponse<List<OrganizationResponse>>.Successful(result));
    }

    /// <summary>Assign an existing user (Keycloak sub or email) to an organization (server-to-server only).</summary>
    [HttpPost("{id:guid}/members")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AssignMember(Guid id, [FromBody] AddMemberRequest request)
    {
        try
        {
            await orgService.AddMemberAsync(id.ToString(), request.UserId);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
    }
}
