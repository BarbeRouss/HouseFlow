using System.Security.Claims;
using HouseFlow.API.Filters;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
[ApiController]
[Authorize]
public class MembersController : MembersControllerBase
{
    private readonly IHouseMemberService _memberService;

    public MembersController(IHouseMemberService memberService)
    {
        _memberService = memberService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Get all collaborators across all owned houses
    /// </summary>
    [ProducesResponseType(typeof(C.AllCollaboratorsResponse), StatusCodes.Status200OK)]
    public override async Task<ActionResult<C.AllCollaboratorsResponse>> GetAllCollaborators(
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _memberService.GetAllCollaboratorsAsync(userId);
        return Ok(result.ToContract());
    }

    /// <summary>
    /// Get members of a house
    /// </summary>
    [ProducesResponseType(typeof(IEnumerable<C.HouseMember>), StatusCodes.Status200OK)]
    public override async Task<ActionResult<IEnumerable<C.HouseMember>>> GetHouseMembers(
        Guid houseId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var members = await _memberService.GetHouseMembersAsync(houseId, userId);
        return Ok(members.Select(member => member.ToContract()).ToList());
    }

    /// <summary>
    /// Update a member's role
    /// </summary>
    [ProducesResponseType(typeof(C.HouseMember), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.HouseMember>> UpdateMemberRole(
        [FromBody] C.UpdateMemberRoleRequest body, Guid memberId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        // IsDefined: TryParse accepts any number ("7"), which would store an unknown HouseRole.
        if (!Enum.TryParse<HouseRole>(body.Role, true, out var role) || !Enum.IsDefined(role))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest, InvitationsController.InvalidRoleMessage);

        var result = await _memberService.UpdateMemberRoleAsync(memberId, role, userId);
        return result == null ? NotFound() : Ok(result.ToContract());
    }

    /// <summary>
    /// Update tenant permissions (canLogInterventions)
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> UpdateMemberPermissions(
        [FromBody] C.UpdateMemberPermissionsRequest body, Guid memberId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _memberService.UpdateMemberPermissionsAsync(memberId, body.CanLogInterventions, body.CanViewCosts, userId);
        return result ? NoContent() : NotFound();
    }

    /// <summary>
    /// Remove a member from a house
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> RemoveMember(Guid memberId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _memberService.RemoveMemberAsync(memberId, userId);
        return result ? NoContent() : NotFound();
    }
}
