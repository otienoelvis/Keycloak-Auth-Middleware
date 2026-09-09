using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AuthMan.Contract.Common;
using AuthMan.Domain.Interfaces;
using AuthMan.Domain.Interfaces.Utility;

namespace AuthMan.API.Controllers;

[Authorize]
[Route("api/orgs")]
public class OrganizationsController(
    IKeycloakAdminService keycloakAdmin,
    IOrganizationService orgService,
    ICurrentUserService currentUser)
    : BaseController
{
    /// <summary>
    /// Returns true when the caller's tenant_id claim matches the org being modified.
    /// Members can only manage the organization they belong to.
    /// </summary>
    private bool CallerOwnsOrg(Guid orgId)
    {
        var callerTenant = User.FindFirstValue(ClaimTypes.GroupSid);
        return callerTenant is not null && callerTenant == orgId.ToString();
    }

    /// <summary>Maps a Keycloak organization to the API response shape.</summary>
    private static OrganizationResponse ToResponse(KeycloakOrganization org, int memberCount) =>
        new(org.Id, org.Name, org.Slug(), org.Enabled, memberCount, null);

    /// <summary>Create a new organization. The creator becomes the first member.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<OrganizationResponse>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateOrganizationRequest request)
    {
        try
        {
            var org = await orgService.CreateAsync(request.Name, request.Slug);

            // Add the creator as the first member (dual-write: Keycloak + mirror + tenant attribute)
            await orgService.AddMemberAsync(org.KeycloakOrgId!, currentUser.UserId);

            var response = new OrganizationResponse(
                org.KeycloakOrgId!, org.Name, org.Slug, org.IsEnabled,
                MemberCount: 1, org.DateCreated);

            return CreatedAtAction(nameof(GetById), new { id = org.KeycloakOrgId },
                ApiResponse<OrganizationResponse>.Successful(response, "Organization created."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
    }

    /// <summary>List all Keycloak organizations — the current user's orgs first.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<OrganizationResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        var userOrgs = await keycloakAdmin.GetUserOrganizationsAsync(currentUser.KeycloakSub);
        var allOrgs = await keycloakAdmin.GetAllOrganizationsAsync();

        // The signed-in user's orgs first, then the rest (deduped by id).
        var userOrgIds = userOrgs.Select(o => o.Id).ToHashSet(StringComparer.Ordinal);
        var ordered = userOrgs
            .Concat(allOrgs.Where(o => !userOrgIds.Contains(o.Id)))
            .ToList();

        var result = new List<OrganizationResponse>();
        foreach (var org in ordered)
        {
            var memberCount = await keycloakAdmin.GetOrganizationMemberCountAsync(org.Id);
            result.Add(ToResponse(org, memberCount));
        }

        return Ok(ApiResponse<List<OrganizationResponse>>.Successful(result));
    }

    /// <summary>Get an organization by ID (Keycloak org UUID).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<OrganizationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var org = await keycloakAdmin.GetOrganizationAsync(id.ToString());
        if (org is null)
            return NotFound(ApiResponse.NotFound("Organization not found."));

        var memberCount = await keycloakAdmin.GetOrganizationMemberCountAsync(org.Id);

        return Ok(ApiResponse<OrganizationResponse>.Successful(ToResponse(org, memberCount)));
    }

    /// <summary>Update an organization's name.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateOrganizationNameRequest request)
    {
        if (!CallerOwnsOrg(id))
            return Forbid();

        try
        {
            await orgService.UpdateAsync(id.ToString(), request.Name);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(ApiResponse.NotFound(ex.Message));
        }
    }

    /// <summary>Disable an organization (soft-delete locally, hard delete in Keycloak).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Disable(Guid id)
    {
        if (!CallerOwnsOrg(id))
            return Forbid();

        try
        {
            await orgService.DisableAsync(id.ToString());
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(ApiResponse.NotFound(ex.Message));
        }
    }

    /// <summary>List members of an organization (from Keycloak).</summary>
    [HttpGet("{id:guid}/members")]
    [ProducesResponseType(typeof(ApiResponse<List<OrganizationMemberResponse>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMembers(Guid id)
    {
        var members = await keycloakAdmin.GetOrganizationMembersAsync(id.ToString());

        var result = members.Select(m => new OrganizationMemberResponse(
            m.Id, m.Email, m.FirstName, m.LastName)).ToList();

        return Ok(ApiResponse<List<OrganizationMemberResponse>>.Successful(result));
    }

    /// <summary>Add a member (Keycloak sub or email) to an organization.</summary>
    [HttpPost("{id:guid}/members")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddMember(Guid id, [FromBody] AddMemberRequest request)
    {
        if (!CallerOwnsOrg(id))
            return Forbid();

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

    /// <summary>Remove a member from an organization.</summary>
    [HttpDelete("{id:guid}/members/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid userId)
    {
        if (!CallerOwnsOrg(id))
            return Forbid();

        try
        {
            await orgService.RemoveMemberAsync(id.ToString(), userId.ToString());
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse.BadRequest(ex.Message));
        }
    }
}

/// <summary>Simple DTO for updating an organization's name.</summary>
public record UpdateOrganizationNameRequest(string Name);
