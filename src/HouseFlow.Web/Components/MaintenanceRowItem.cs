using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Api;
using HouseFlow.Web.Rules;

namespace HouseFlow.Web.Components;

/// <summary>Where a C3 row is shown: P07 (no ⋯ menu, click → P10) or P10.</summary>
public enum MaintenanceRowContext
{
    Dashboard,
    Device,
}

/// <summary>
/// One maintenance type as displayed by a C3 row (<see cref="MaintenanceRow"/>) and handled by
/// <see cref="MaintenanceActions"/>. Carries the R5 rights of the current user for its house, so
/// the row hides what the role forbids (never disabled).
/// </summary>
public sealed record MaintenanceRowItem
{
    public required Guid TypeId { get; init; }
    public required string Name { get; init; }
    public required Guid DeviceId { get; init; }
    public required string DeviceName { get; init; }
    /// <summary>Stored Device.Type — the C3 tile tint / icon on P07 (<see cref="DeviceVisuals"/>).</summary>
    public string? DeviceType { get; init; }
    public string? HouseName { get; init; }
    public MaintenanceStatus? Status { get; init; }
    public DateOnly? NextDueDate { get; init; }
    /// <summary>Days to <see cref="NextDueDate"/> as the API computes them (negative when late, 0 on the day); null without due date.</summary>
    public int? DaysUntilDue { get; init; }
    public DateOnly? LastInterventionDate { get; init; }
    /// <summary>Calendar months between two due dates; null = « Sans période ».</summary>
    public int? IntervalMonths { get; init; } = 12;
    /// <summary>AfterLastTime (default) | FixedDate.</summary>
    public ScheduleMode ScheduleMode { get; init; } = ScheduleMode.AfterLastTime;
    public int? AnchorDay { get; init; }
    public int? AnchorMonth { get; init; }
    /// <summary>Year of the first occurrence of a « À date fixe » grid whose interval does not divide 12 months (2 ans, Autre); null otherwise.</summary>
    public int? AnchorYear { get; init; }
    /// <summary>Memo for the next occurrence (not the intervention notes); null = none.</summary>
    public string? Notes { get; init; }

    public bool IsFixedDate => IntervalRules.IsFixedDate(ScheduleMode);

    /// <summary>« Ajouter une intervention », M3 create / edit (owner, RW, tenant with the right).</summary>
    public bool CanLog { get; init; }

    /// <summary>M4 edit (owner, RW).</summary>
    public bool CanEdit { get; init; }

    /// <summary>Delete the type (M6) or a record — also C5 « Annuler » (owner, RW).</summary>
    public bool CanDelete { get; init; }

    /// <summary>Provider and cost fields in M3.</summary>
    public bool CanViewCosts { get; init; } = true;

    /// <summary>The state the API sent (overdue, pending, up_to_date, to_fill, no_period); null for an unknown value: no badge.</summary>
    public DueStatus? DueStatus => Status is { } status ? StatusRules.FromApi(status) : null;

    /// <summary>P07 row: rights from the task's <see cref="DueDate.Capabilities"/> (none → read-only).</summary>
    public static MaintenanceRowItem From(DueDate t) => new()
    {
        TypeId = t.MaintenanceId,
        Name = t.MaintenanceName,
        DeviceId = t.DeviceId,
        DeviceName = t.DeviceName,
        DeviceType = t.DeviceType,
        HouseName = t.HouseName,
        Status = t.Status.ToStatus(),
        NextDueDate = t.NextDueDate,
        DaysUntilDue = t.DaysUntilDue,
        LastInterventionDate = t.LastInterventionDate,
        IntervalMonths = t.IntervalMonths,
        ScheduleMode = t.ScheduleMode.ToMode(),
        AnchorDay = t.AnchorDay,
        AnchorMonth = t.AnchorMonth,
        AnchorYear = t.AnchorYear,
        Notes = t.Notes,
        CanLog = t.CanLogInterventions,
        CanEdit = t.Capabilities?.CanEditDevices ?? false,
        CanDelete = t.Capabilities?.CanDelete ?? false,
        CanViewCosts = t.Capabilities?.CanViewCosts ?? false,
    };

    /// <summary>
    /// P10 row. An archived device is read-only: nothing is logged, edited or deleted in it (the API would answer 409
    /// <c>device_archived</c>), whatever the role — the one place that rule is applied on this page.
    /// </summary>
    public static MaintenanceRowItem From(MaintenanceWithStatus t, DeviceDetail device) => new()
    {
        TypeId = t.Id,
        Name = t.Name,
        DeviceId = device.Id,
        DeviceName = device.Name,
        DeviceType = device.Type,
        HouseName = device.HouseName,
        Status = t.Status.ToStatus(),
        NextDueDate = t.NextDueDate,
        DaysUntilDue = t.DaysUntilDue,
        LastInterventionDate = t.LastInterventionDate,
        IntervalMonths = t.IntervalMonths,
        ScheduleMode = t.ScheduleMode.ToMode(),
        AnchorDay = t.AnchorDay,
        AnchorMonth = t.AnchorMonth,
        AnchorYear = t.AnchorYear,
        Notes = t.Notes,
        CanLog = device.ArchivedAt is null && device.Capabilities.CanLogInterventions,
        CanEdit = device.ArchivedAt is null && device.Capabilities.CanEditDevices,
        CanDelete = device.ArchivedAt is null && device.Capabilities.CanDelete,
        CanViewCosts = device.Capabilities.CanViewCosts,
    };
}
