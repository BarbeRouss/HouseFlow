using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;

namespace HouseFlow.Application.Interfaces;


/// <summary>A user's resolved access to a house: role (null = no access) and whether they are allowed to
/// see cost data. Fetched in a single query by <see cref="IHouseMemberService.GetAccessInfoAsync"/> instead
/// of the role and the cost-visibility flag each running their own round trip.</summary>
public sealed record HouseAccessInfo(HouseRole? Role, bool CanViewCosts, bool CanLogInterventions = false);

public interface IHouseMemberService
{
    // Member management
    Task<IEnumerable<HouseMemberDto>> GetHouseMembersAsync(Guid houseId, Guid userId);
    Task<HouseMemberDto?> UpdateMemberRoleAsync(Guid memberId, HouseRole newRole, Guid userId);
    Task<bool> UpdateMemberPermissionsAsync(Guid memberId, bool? canLogInterventions, bool? canViewCosts, Guid userId);
    Task<bool> RemoveMemberAsync(Guid memberId, Guid userId);

    // Collaborator overview (all houses for an owner)
    Task<AllCollaboratorsResponseDto> GetAllCollaboratorsAsync(Guid userId);

    // Invitations
    Task<InvitationDto> CreateInvitationAsync(Guid houseId, HouseRole role, string email, Guid userId);
    Task<IEnumerable<InvitationDto>> GetHouseInvitationsAsync(Guid houseId, Guid userId);

    /// <summary>Public view of an invitation; <paramref name="userId"/> (optional) fills <c>IsAlreadyMember</c>.</summary>
    Task<InvitationInfoDto?> GetInvitationInfoAsync(string token, Guid? userId = null);
    Task<AcceptInvitationResponseDto> AcceptInvitationAsync(string token, Guid userId);

    /// <summary>The invitee refuses the invitation (P04 « Refuser »). False if the token is unknown.</summary>
    Task<bool> DeclineInvitationAsync(string token, Guid userId);

    /// <summary>Re-issues a pending invitation (owner; RW for a tenant invitation): new token, expiry reset. Null if unknown.</summary>
    Task<InvitationDto?> ResendInvitationAsync(Guid invitationId, Guid userId);
    Task<bool> RevokeInvitationAsync(Guid invitationId, Guid userId);

    // Access checks
    Task<HouseRole?> GetUserRoleAsync(Guid houseId, Guid userId);

    /// <summary>Throws (404 unknown house / 403) unless the caller holds one of <paramref name="allowedRoles"/>; returns that role.</summary>
    Task<HouseRole> EnsureAccessAsync(Guid houseId, Guid userId, params HouseRole[] allowedRoles);

    /// <summary>
    /// Single-query equivalent of calling <see cref="GetUserRoleAsync"/> then <see cref="ShouldHideCosts"/>:
    /// both need the same role/membership row, so callers that need both should fetch it once here instead.
    /// </summary>
    Task<HouseAccessInfo> GetAccessInfoAsync(Guid houseId, Guid userId);

    /// <summary>Pure check on an already-fetched <see cref="HouseAccessInfo"/> — throws the same
    /// <see cref="UnauthorizedAccessException"/> as <see cref="EnsureAccessAsync"/> without a DB round trip.</summary>
    void EnsureAccess(HouseAccessInfo access, params HouseRole[] allowedRoles);

    /// <summary>Pure derivation of the cost visibility from an already-fetched
    /// <see cref="HouseAccessInfo"/>, without a DB round trip.</summary>
    bool ShouldHideCosts(HouseAccessInfo access);
}
