using System.ComponentModel.DataAnnotations;
using HouseFlow.Application.Common;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.DTOs;

public record CreateMaintenanceTypeRequestDto(
    [Required(ErrorMessage = "Maintenance type name is required")]
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 200 characters")]
    string Name,

    [Required(ErrorMessage = "Periodicity is required")]
    [EnumDataType(typeof(Periodicity), ErrorMessage = "Invalid periodicity")]
    Periodicity Periodicity,

    [Range(1, 3650, ErrorMessage = "Custom days must be between 1 and 3650 (10 years)")]
    int? CustomDays,

    [Range(1, 120, ErrorMessage = "Custom months must be between 1 and 120 (10 years)")]
    int? CustomMonths = null,

    /// <summary>R2 « Dernière intervention » choice; null = Unknown.</summary>
    LastMaintenanceDto? LastMaintenance = null,

    /// <summary>« Après la dernière fois » (default) or « À date fixe »; null = AfterLastTime.</summary>
    [EnumDataType(typeof(ScheduleMode), ErrorMessage = "Invalid schedule mode")]
    ScheduleMode? ScheduleMode = null,

    [Range(1, 31, ErrorMessage = "Anchor day must be between 1 and 31")]
    int? AnchorDay = null,

    [Range(1, 12, ErrorMessage = "Anchor month must be between 1 and 12")]
    int? AnchorMonth = null,

    [Range(2000, 2100, ErrorMessage = "Anchor year must be between 2000 and 2100")]
    int? AnchorYear = null,

    /// <summary>Memo for the next occurrence (not the intervention notes); trimmed, blank = none.</summary>
    [StringLength(2000, ErrorMessage = "Notes cannot exceed 2000 characters")]
    string? Notes = null
);

public record UpdateMaintenanceTypeRequestDto(
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 200 characters")]
    string? Name,

    [EnumDataType(typeof(Periodicity), ErrorMessage = "Invalid periodicity")]
    Periodicity? Periodicity,

    [Range(1, 3650, ErrorMessage = "Custom days must be between 1 and 3650 (10 years)")]
    int? CustomDays,

    [Range(1, 120, ErrorMessage = "Custom months must be between 1 and 120 (10 years)")]
    int? CustomMonths = null,

    [EnumDataType(typeof(ScheduleMode), ErrorMessage = "Invalid schedule mode")]
    ScheduleMode? ScheduleMode = null,

    [Range(1, 31, ErrorMessage = "Anchor day must be between 1 and 31")]
    int? AnchorDay = null,

    [Range(1, 12, ErrorMessage = "Anchor month must be between 1 and 12")]
    int? AnchorMonth = null,

    [Range(2000, 2100, ErrorMessage = "Anchor year must be between 2000 and 2100")]
    int? AnchorYear = null,

    /// <summary>Memo for the next occurrence: null = unchanged, empty or blank = cleared, otherwise trimmed and stored.</summary>
    [StringLength(2000, ErrorMessage = "Notes cannot exceed 2000 characters")]
    string? Notes = null,

    /// <summary>
    /// R2 « Dernière intervention » choice, only taken into account when the merged periodicity has a period and the
    /// type has no record yet (400 otherwise); null = not provided.
    /// </summary>
    LastMaintenanceDto? LastMaintenance = null
);

public record MaintenanceTypeDto(
    Guid Id,
    string Name,
    Periodicity Periodicity,
    int? CustomDays,
    int? CustomMonths,
    ScheduleMode ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    Guid DeviceId,
    DateTime CreatedAt,
    // Memo for the next occurrence, not the intervention notes.
    string? Notes = null
);

public record MaintenanceTypeWithStatusDto(
    Guid Id,
    string Name,
    Periodicity Periodicity,
    int? CustomDays,
    int? CustomMonths,
    ScheduleMode ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    Guid DeviceId,
    DateTime CreatedAt,
    string Status, // up_to_date, pending, overdue (R1); none for a « Sans période » type
    DateTime? LastMaintenanceDate,
    DateTime? NextDueDate, // R2 — null only for a « Sans période » type (Periodicity.None)
    // Memo for the next occurrence, not the intervention notes.
    string? Notes = null
);

// LogMaintenanceRequestDto → generated as HouseFlow.Contracts.LogMaintenanceRequest (see ContractAliases.cs)

public record MaintenanceInstanceDto(
    Guid Id,
    DateTime Date,
    decimal? Cost,
    string? Provider,
    string? Notes,
    Guid MaintenanceTypeId,
    string MaintenanceTypeName,
    DateTime CreatedAt
);

public record MaintenanceHistoryResponseDto(
    IEnumerable<MaintenanceInstanceDto> Instances,
    decimal TotalSpent,
    int Count
);

public record UpdateMaintenanceInstanceRequestDto(
    [NotInFuture(ErrorMessage = "Intervention date cannot be in the future")]
    DateTime? Date,

    [Range(0, 1000000, ErrorMessage = "Cost must be between 0 and 1,000,000")]
    decimal? Cost,

    [StringLength(200, ErrorMessage = "Provider name cannot exceed 200 characters")]
    string? Provider,

    [StringLength(2000, ErrorMessage = "Notes cannot exceed 2000 characters")]
    string? Notes
);

public record UpcomingTaskDto(
    Guid MaintenanceTypeId,
    string MaintenanceTypeName,
    Guid DeviceId,
    string DeviceName,
    string DeviceType,
    Guid HouseId,
    string HouseName,
    string Status, // pending, overdue (up_to_date only for DashboardDto.NextTask)
    DateTime NextDueDate,
    DateTime? LastMaintenanceDate,
    string Periodicity,
    string ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    int? CustomDays = null,
    int? CustomMonths = null,
    bool CanLogMaintenance = false,
    // The caller's R5 rights on the task's house (e.g. CanViewCosts for M3 opened from P07).
    CapabilitiesDto? Capabilities = null,
    // Memo of the maintenance type for the next occurrence, not the intervention notes.
    string? Notes = null
);

public record UpcomingTasksResponseDto(
    IEnumerable<UpcomingTaskDto> Tasks,
    int OverdueCount,
    int PendingCount
);

/// <summary>Home page (P07): every task to handle + R3 counters + the next up-to-date task.</summary>
public record DashboardDto(
    IEnumerable<UpcomingTaskDto> Tasks,
    int ToHandleCount,
    int OverdueCount,
    int PendingCount,
    int UpToDateCount,
    int TotalCount,
    UpcomingTaskDto? NextTask
);
