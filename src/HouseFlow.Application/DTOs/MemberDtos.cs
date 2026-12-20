namespace HouseFlow.Application.DTOs;

// UpdateMemberRoleRequestDto, UpdateMemberPermissionsRequestDto, CreateInvitationRequestDto → generated as
// HouseFlow.Contracts.* (see ContractAliases.cs)

public record HouseMemberDto(
    Guid Id,
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    string Role,
    bool CanLogInterventions,
    bool CanViewCosts,
    DateTime CreatedAt // date the member joined the house
);

public record InvitationDto(
    Guid Id,
    string Token,
    string Role,
    string Status,
    Guid HouseId,
    string HouseName,
    string CreatedByName,
    DateTime ExpiresAt,
    DateTime CreatedAt,
    string? Email = null,
    bool IsExpired = false
);

/// <summary>Public view of an invitation (P04). <see cref="IsAlreadyMember"/> is null for anonymous callers.</summary>
public record InvitationInfoDto(
    Guid Id,
    string HouseName,
    string Role,
    string InvitedByName,
    DateTime ExpiresAt,
    bool IsExpired,
    Guid HouseId = default,
    string? Email = null,
    string Status = "Pending",
    bool? IsAlreadyMember = null,
    string HouseColorKey = HouseFlow.Core.HouseColors.Indigo, // P04 banner
    // P04 banner chips: one Device.Type per device while the invitation is usable, empty otherwise.
    IReadOnlyList<string>? HouseDeviceTypes = null
);

public record AcceptInvitationResponseDto(
    Guid HouseId,
    string HouseName,
    string Role
);

public record HouseCollaboratorsDto(
    Guid HouseId,
    string HouseName,
    IEnumerable<HouseMemberDto> Members,
    IEnumerable<InvitationDto> PendingInvitations
);

public record AllCollaboratorsResponseDto(
    IEnumerable<HouseCollaboratorsDto> Houses
);
