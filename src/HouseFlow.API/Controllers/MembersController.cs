using System.Security.Claims;
using HouseFlow.API.Filters;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseFlow.API.Controllers;

[ApiController]
[Authorize]
public class MembersController : ControllerBase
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
    [HttpGet("api/v1/collaborators")]
    [ProducesResponseType(typeof(AllCollaboratorsResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllCollaborators()
    {
        var userId = GetUserId();
        var result = await _memberService.GetAllCollaboratorsAsync(userId);
        return Ok(result);
    }

    /// <summary>
    /// Get members of a house
    /// </summary>
    [HttpGet("api/v1/houses/{houseId}/members")]
    [ProducesResponseType(typeof(IEnumerable<HouseMemberDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHouseMembers(Guid houseId)
    {
        var userId = GetUserId();
        var members = await _memberService.GetHouseMembersAsync(houseId, userId);
        return Ok(members);
    }

    /// <summary>
    /// Update a member's role
    /// </summary>
    [HttpPut("api/v1/members/{memberId}/role")]
    [ProducesResponseType(typeof(HouseMemberDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMemberRole(Guid memberId, [FromBody] UpdateMemberRoleRequestDto request)
    {
        var userId = GetUserId();
        // IsDefined: TryParse accepts any number ("7"), which would store an unknown HouseRole.
        if (!Enum.TryParse<HouseRole>(request.Role, true, out var role) || !Enum.IsDefined(role))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest, InvitationsController.InvalidRoleMessage);

        var result = await _memberService.UpdateMemberRoleAsync(memberId, role, userId);
        return result == null ? NotFound() : Ok(result);
    }

    /// <summary>
    /// Update tenant permissions (canLogInterventions)
    /// </summary>
    [HttpPut("api/v1/members/{memberId}/permissions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMemberPermissions(Guid memberId, [FromBody] UpdateMemberPermissionsRequestDto request)
    {
        var userId = GetUserId();
        var result = await _memberService.UpdateMemberPermissionsAsync(memberId, request.CanLogInterventions, request.CanViewCosts, userId);
        return result ? NoContent() : NotFound();
    }

    /// <summary>
    /// Remove a member from a house
    /// </summary>
    [HttpDelete("api/v1/members/{memberId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(Guid memberId)
    {
        var userId = GetUserId();
        var result = await _memberService.RemoveMemberAsync(memberId, userId);
        return result ? NoContent() : NotFound();
    }
}
