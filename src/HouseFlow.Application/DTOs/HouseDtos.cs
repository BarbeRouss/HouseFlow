namespace HouseFlow.Application.DTOs;

// CreateHouseRequestDto → generated as HouseFlow.Contracts.CreateHouseRequest (see ContractAliases.cs)
// UpdateHouseRequestDto → generated as HouseFlow.Contracts.UpdateHouseRequest (see ContractAliases.cs)

public record HouseDto(
    Guid Id,
    string Name,
    string? Address,
    string? ZipCode,
    string? City,
    DateTime CreatedAt,
    string ColorKey
);

public record HouseSummaryDto(
    Guid Id,
    string Name,
    string? Address,
    string? ZipCode,
    string? City,
    DateTime CreatedAt,
    string ColorKey,
    int DevicesCount,
    int PendingCount,
    int OverdueCount,
    string? UserRole = null,
    string Status = "none", // overdue, pending, to_fill, up_to_date, no_period, none (aggregate, see MaintenanceStatuses)
    int UpToDateCount = 0,
    int MaintenancesCount = 0,
    // One Device.Type per device, in device creation order (C4 card chips).
    IReadOnlyList<string>? DeviceTypes = null,
    // Owner + accepted members (pending invitations excluded) — "Partagée" badge when > 1.
    int MembersCount = 1,
    // « À renseigner » types (a period, no intervention yet): no status, counted in MaintenancesCount.
    int ToFillCount = 0,
    // « Sans période » types: no status, counted in MaintenancesCount.
    int NoPeriodCount = 0
);

public record HousesListResponseDto(
    IEnumerable<HouseSummaryDto> Houses,
    string NextColorKey // HouseColorKey the caller's next house gets without an explicit colorKey (P05 tile)
);

public record HouseDetailDto(
    Guid Id,
    string Name,
    string? Address,
    string? ZipCode,
    string? City,
    DateTime CreatedAt,
    string ColorKey,
    int DevicesCount,
    int PendingCount,
    int OverdueCount,
    IEnumerable<DeviceSummaryDto> Devices,
    string? UserRole,
    string Status,
    int UpToDateCount,
    int MaintenancesCount,
    CapabilitiesDto Capabilities,
    IReadOnlyList<string> DeviceTypes,
    int MembersCount,
    int ToFillCount = 0,
    int NoPeriodCount = 0,
    // Archived devices (status none, no counter), most recently archived first; null unless asked for (includeArchived).
    IReadOnlyList<DeviceSummaryDto>? ArchivedDevices = null
);

/// <summary>
/// The caller's rights on a house (rule R5), so the UI can hide — never disable — what it may not do.
/// </summary>
public record CapabilitiesDto(
    bool CanLogInterventions,
    bool CanEditDevices,
    bool CanDelete,
    bool CanManageHouse,
    bool CanManageMembers,
    bool CanInviteTenants,
    bool CanViewCosts
);
