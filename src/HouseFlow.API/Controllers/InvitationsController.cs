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

// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here. The `:guid` constraint of
// cancelInvitation / resendInvitation (a malformed id is a 404, not a binding 400) is added by
// GuidRouteConstraintConvention. No class-level [Authorize]: getInvitationInfo is public (by token).
[ApiController]
public class InvitationsController : InvitationsControllerBase
{
    private readonly IHouseMemberService _memberService;

    public InvitationsController(IHouseMemberService memberService)
    {
        _memberService = memberService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    internal const string InvalidRoleMessage = "Invalid role. Must be CollaboratorRW, CollaboratorRO, or Tenant";

    /// <summary>
    /// Create an invitation for a house (owner: any role; RW collaborator: a tenant only). No email is sent: the inviter shares the link.
    /// </summary>
    [Authorize]
    [ProducesResponseType(typeof(C.Invitation), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public override async Task<ActionResult<C.Invitation>> CreateInvitation(
        [FromBody] C.CreateInvitationRequest body, Guid houseId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (!Enum.TryParse<HouseRole>(body.Role, true, out var role) || !Enum.IsDefined(role))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest, InvalidRoleMessage);

        var invitation = await _memberService.CreateInvitationAsync(houseId, role, body.Email, userId);
        return CreatedAtAction(nameof(GetInvitationInfo), new { token = invitation.Token }, invitation.ToContract());
    }

    /// <summary>
    /// Invitations not answered yet for a house (owner: all; RW collaborator: tenant invitations)
    /// </summary>
    [Authorize]
    [ProducesResponseType(typeof(IEnumerable<C.Invitation>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public override async Task<ActionResult<IEnumerable<C.Invitation>>> GetHouseInvitations(
        Guid houseId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var invitations = await _memberService.GetHouseInvitationsAsync(houseId, userId);
        return Ok(invitations.Select(invitation => invitation.ToContract()).ToList());
    }

    /// <summary>
    /// Get invitation info by token (public - no auth required). With a JWT, also tells whether the
    /// caller is already a member of the house.
    /// </summary>
    [AllowAnonymous]
    [ProducesResponseType(typeof(C.InvitationInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.InvitationInfo>> GetInvitationInfo(
        string token, CancellationToken cancellationToken = default)
    {
        var userIdClaim = User.Identity?.IsAuthenticated == true
            ? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            : null;
        Guid? userId = Guid.TryParse(userIdClaim, out var parsed) ? parsed : null;

        var info = await _memberService.GetInvitationInfoAsync(token, userId);
        return info == null ? NotFound() : Ok(info.ToContract());
    }

    /// <summary>
    /// Accept an invitation
    /// </summary>
    [Authorize]
    [ProducesResponseType(typeof(C.AcceptInvitationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public override async Task<ActionResult<C.AcceptInvitationResponse>> AcceptInvitation(
        string token, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _memberService.AcceptInvitationAsync(token, userId);
        return Ok(result.ToContract());
    }

    /// <summary>
    /// Decline an invitation (the invitee, P04 « Refuser »)
    /// </summary>
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> DeclineInvitation(string token, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var declined = await _memberService.DeclineInvitationAsync(token, userId);
        return declined ? NoContent() : NotFound();
    }

    /// <summary>
    /// Re-send an invitation (owner; RW collaborator for a tenant invitation): new token, expiry reset
    /// </summary>
    [Authorize]
    [ProducesResponseType(typeof(C.Invitation), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Invitation>> ResendInvitation(
        Guid invitationId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var invitation = await _memberService.ResendInvitationAsync(invitationId, userId);
        return invitation == null ? NotFound() : Ok(invitation.ToContract());
    }

    /// <summary>
    /// Cancel a pending invitation (owner; RW collaborator for a tenant invitation)
    /// </summary>
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> CancelInvitation(Guid invitationId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _memberService.RevokeInvitationAsync(invitationId, userId);
        return result ? NoContent() : NotFound();
    }
}
