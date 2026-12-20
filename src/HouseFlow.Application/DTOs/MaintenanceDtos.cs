using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HouseFlow.Application.Common;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.DTOs;

public record CreateMaintenanceRequestDto(
    [Required(ErrorMessage = "Maintenance type name is required")]
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 200 characters")]
    string Name,

    /// <summary>Calendar months between two due dates (1..120); null = « Sans période ».</summary>
    [Range(1, Maintenance.MaxIntervalMonths, ErrorMessage = "Interval months must be between 1 and 120 (10 years)")]
    int? IntervalMonths,

    /// <summary>Date of the last known intervention (a record is created at that day); null = no record.</summary>
    DateOnly? LastInterventionDate = null,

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

public record UpdateMaintenanceRequestDto(
    [StringLength(200, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 200 characters")]
    string? Name,

    /// <summary>
    /// Calendar months between two due dates (1..120). Absent = unchanged; an explicit <c>null</c> = « Sans période »
    /// (range checked by <see cref="MaintenanceSchedule.Validate"/>, a data annotation cannot see through
    /// <see cref="Optional{T}"/>).
    /// </summary>
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    Optional<int?> IntervalMonths = default,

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
    string? Notes = null
);

public record MaintenanceDto(
    Guid Id,
    string Name,
    int? IntervalMonths,
    ScheduleMode ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    Guid DeviceId,
    DateTime CreatedAt,
    // Memo for the next occurrence, not the intervention notes.
    string? Notes = null
);

public record MaintenanceWithStatusDto(
    Guid Id,
    string Name,
    int? IntervalMonths,
    ScheduleMode ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    Guid DeviceId,
    DateTime CreatedAt,
    string Status, // up_to_date, pending, overdue (R1); to_fill (« À renseigner »), no_period (« Sans période »)
    DateOnly? LastInterventionDate,
    DateOnly? NextDueDate, // R2 — null for a « Sans période » or « À renseigner » type
    // Memo for the next occurrence, not the intervention notes.
    string? Notes = null,
    // Days from the caller's today to NextDueDate: negative when late, 0 on the day; null without due date.
    int? DaysUntilDue = null
);

// CreateInterventionRequestDto → generated as HouseFlow.Contracts.CreateInterventionRequest (see ContractAliases.cs)

public record InterventionDto(
    Guid Id,
    DateOnly Date,
    decimal? Cost,
    string? Provider,
    string? Notes,
    Guid MaintenanceId,
    string MaintenanceName,
    DateTime CreatedAt
);

/// <summary>
/// Due date, days left and R1 status (<c>overdue</c> | <c>pending</c> | <c>up_to_date</c>, or <c>to_fill</c> without due
/// date) a previewed maintenance would have.
/// </summary>
public record MaintenancePreviewResultDto(DateOnly? NextDueDate, string Status, int? DaysUntilDue = null);

/// <summary>Answer of <c>POST /maintenances/preview</c>: one result per item, in the order of the request.</summary>
public record MaintenancePreviewResponseDto(IEnumerable<MaintenancePreviewResultDto> Items);

/// <summary>An intervention just recorded, with the next due date of its maintenance (« Prochain : … » toast).</summary>
public record InterventionCreatedDto(
    Guid Id,
    DateOnly Date,
    decimal? Cost,
    string? Provider,
    string? Notes,
    Guid MaintenanceId,
    string MaintenanceName,
    DateTime CreatedAt,
    /// <summary>Calendar day of the next due date (R2) after this record; null for a « Sans période » maintenance.</summary>
    DateOnly? MaintenanceNextDueDate
) : InterventionDto(Id, Date, Cost, Provider, Notes, MaintenanceId, MaintenanceName, CreatedAt);

public record InterventionsResponseDto(
    IEnumerable<InterventionDto> Interventions,
    decimal TotalSpent,
    int Count
);

public record UpdateInterventionRequestDto(
    /// <summary>Calendar day; not after the caller's today (checked by the service, which knows it).</summary>
    DateOnly? Date,

    [Range(0, 1000000, ErrorMessage = "Cost must be between 0 and 1,000,000")]
    decimal? Cost,

    [StringLength(200, ErrorMessage = "Provider name cannot exceed 200 characters")]
    string? Provider,

    [StringLength(2000, ErrorMessage = "Notes cannot exceed 2000 characters")]
    string? Notes
);

public record DueDateDto(
    Guid MaintenanceId,
    string MaintenanceName,
    Guid DeviceId,
    string DeviceName,
    string DeviceType,
    Guid HouseId,
    string HouseName,
    string Status, // pending, overdue (up_to_date only for DashboardDto.NextTask, to_fill only in DashboardDto.ToFill)
    DateOnly? NextDueDate, // null only in DashboardDto.ToFill (« À renseigner »)
    DateOnly? LastInterventionDate,
    int? IntervalMonths,
    string ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    bool CanLogInterventions = false,
    // The caller's R5 rights on the task's house (e.g. CanViewCosts for M3 opened from P07).
    CapabilitiesDto? Capabilities = null,
    // Memo of the maintenance type for the next occurrence, not the intervention notes.
    string? Notes = null,
    // Days from the caller's today to NextDueDate: negative when late, 0 on the day; null in DashboardDto.ToFill.
    int? DaysUntilDue = null
);

public record DueDatesResponseDto(
    IEnumerable<DueDateDto> DueDates,
    int OverdueCount,
    int PendingCount
);

/// <summary>Home page (P07): every task to handle + R3 counters + the next up-to-date task.</summary>
public record DashboardDto(
    IEnumerable<DueDateDto> Tasks,
    int ToHandleCount,
    int OverdueCount,
    int PendingCount,
    int UpToDateCount,
    // Every visible maintenance, whatever its status (including to fill and without period).
    int TotalCount,
    DueDateDto? NextTask,
    // « À renseigner »: a period, no intervention. No due date, outside the status counters; house, device, name order.
    IEnumerable<DueDateDto> ToFill,
    // Aggregate status of every visible maintenance: overdue, pending, up_to_date, to_fill, no_period or none.
    string Status = MaintenanceStatuses.None,
    int ToFillCount = 0,
    int NoPeriodCount = 0
);
