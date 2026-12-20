using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Common;

/// <summary>
/// Everything <see cref="HouseFlow.Application.Interfaces.IMaintenanceCalculatorService"/> needs to compute a
/// maintenance type's status, without the full entity graph. Read endpoints project this directly from SQL
/// (interval in months, fixed-date anchor and MAX(date) of the instances) instead of loading every
/// <see cref="Intervention"/> just to keep the latest one — see issue #218. If the calculator ever needs
/// more than the last instance, extend this record explicitly rather than passing entities again: that keeps the
/// coupling between the calculator and its callers visible instead of silent.
/// </summary>
public sealed record MaintenanceSnapshot(
    Guid Id,
    string Name,
    int? IntervalMonths,
    ScheduleMode ScheduleMode,
    int? AnchorDay,
    int? AnchorMonth,
    int? AnchorYear,
    Guid DeviceId,
    DateTime CreatedAt,
    DateOnly? LastInterventionDate,
    // Memo for the next occurrence, not the intervention notes; carried through to the DTOs, unused by the calculator.
    string? Notes = null
)
{
    /// <summary>False for a « Sans période » type: no due date, no status, left out of every aggregate.</summary>
    public bool HasPeriod => IntervalMonths is not null;

    /// <summary>
    /// « À renseigner »: a type with a period, « Après la dernière fois », and no record yet. The application never guesses
    /// a date, so it has no due date until its first record. (A « À date fixe » type without record follows its grid.)
    /// </summary>
    public bool NeedsFirstIntervention => HasPeriod && !Schedule.IsFixedDate && LastInterventionDate is null;

    /// <summary>True when the type has a due date, hence a status: a period, and not « À renseigner ».</summary>
    public bool HasDueDate => HasPeriod && !NeedsFirstIntervention;

    /// <summary>Period and fixed-date grid of this type, the input of every due-date computation.</summary>
    public MaintenanceSchedule Schedule => new(IntervalMonths, ScheduleMode, AnchorDay, AnchorMonth, AnchorYear);

    /// <summary>Snapshot of an entity whose <see cref="Maintenance.Interventions"/> are loaded.</summary>
    public static MaintenanceSnapshot From(Maintenance type) => new(
        type.Id, type.Name, type.IntervalMonths, type.ScheduleMode, type.AnchorDay, type.AnchorMonth, type.AnchorYear,
        type.DeviceId, type.CreatedAt,
        type.Interventions.Count == 0 ? null : type.Interventions.Max(i => i.Date),
        type.Notes);
}

/// <summary>
/// Status counts of a set of maintenance types (a device, a house, or everything a user can see) — R1/R3.
/// <see cref="Status"/> is the most urgent status, or <c>none</c> when there is no type with a due date.
/// </summary>
public sealed record MaintenanceStatusSummary(
    int Total,
    int UpToDate,
    int Pending,
    int Overdue,
    string Status,
    int Score,
    // « À renseigner » types (NeedsFirstIntervention): no status, so kept out of Total/Score/Status; counted apart so the
    // device and house summaries can tell « À renseigner » from « Sans période » when they have no status at all.
    int ToFill = 0
);

/// <summary>R1 status values shared by maintenance types, devices and houses.</summary>
public static class MaintenanceStatuses
{
    public const string Overdue = "overdue";
    public const string Pending = "pending";
    public const string UpToDate = "up_to_date";

    /// <summary>
    /// Device/house with no maintenance type with a due date; also the status of a type without due date itself
    /// (« Sans période » or « À renseigner »: neither overdue nor up to date).
    /// </summary>
    public const string None = "none";
}
