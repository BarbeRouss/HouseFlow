namespace HouseFlow.Application.DTOs;

// CreateDeviceRequestDto → generated as HouseFlow.Contracts.CreateDeviceRequest (see ContractAliases.cs)
// UpdateDeviceRequestDto → generated as HouseFlow.Contracts.UpdateDeviceRequest (see ContractAliases.cs)

public record DeviceDto(
    Guid Id,
    string Name,
    string Type,
    string? Brand,
    string? Model,
    DateOnly? InstallDate,
    Guid HouseId,
    DateTime CreatedAt,
    DateTime? ArchivedAt = null
);

public record DeviceSummaryDto(
    Guid Id,
    string Name,
    string Type,
    string? Brand,
    string? Model,
    DateOnly? InstallDate,
    Guid HouseId,
    DateTime CreatedAt,
    string Status, // overdue, pending, to_fill, up_to_date, no_period, none (aggregate, see MaintenanceStatuses)
    int PendingCount, // due within the 10 % window, overdue excluded
    int MaintenancesCount,
    int OverdueCount = 0,
    int UpToDateCount = 0,
    // Most urgent maintenance (earliest next due date) — P09 C4 row: relative date + its name as subtitle
    // when overdue / due. Null when the device has no maintenance type.
    DateOnly? NextDueDate = null,
    string? NextMaintenanceName = null,
    // « À renseigner » types (a period, no intervention yet); included in MaintenancesCount, no status.
    int ToFillCount = 0,
    // « Sans période » types; included in MaintenancesCount, no status.
    int NoPeriodCount = 0,
    // Archived device: status none, no counter, no due date (the list of archived devices only).
    DateTime? ArchivedAt = null
);

public record DeviceDetailDto(
    Guid Id,
    string Name,
    string Type,
    string? Brand,
    string? Model,
    DateOnly? InstallDate,
    Guid HouseId,
    DateTime CreatedAt,
    string Status,
    int PendingCount,
    int MaintenancesCount,
    IEnumerable<MaintenanceWithStatusDto> Maintenances,
    decimal TotalSpent,
    int MaintenanceCount,
    int OverdueCount,
    int UpToDateCount,
    string HouseName,
    string UserRole,
    CapabilitiesDto Capabilities,
    int ToFillCount = 0,
    int NoPeriodCount = 0,
    DateTime? ArchivedAt = null
);
