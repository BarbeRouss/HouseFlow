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
    string? Notes = null,
    // The device is archived: the type keeps its history but has no due date and no status (<c>none</c>), and counts nowhere.
    bool DeviceArchived = false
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
    public bool HasDueDate => !DeviceArchived && HasPeriod && !NeedsFirstIntervention;

    /// <summary>Period and fixed-date grid of this type, the input of every due-date computation.</summary>
    public MaintenanceSchedule Schedule => new(IntervalMonths, ScheduleMode, AnchorDay, AnchorMonth, AnchorYear);

    /// <summary>Snapshot of an entity whose <see cref="Maintenance.Interventions"/> are loaded.</summary>
    public static MaintenanceSnapshot From(Maintenance type, bool deviceArchived = false) => new(
        type.Id, type.Name, type.IntervalMonths, type.ScheduleMode, type.AnchorDay, type.AnchorMonth, type.AnchorYear,
        type.DeviceId, type.CreatedAt,
        type.Interventions.Count == 0 ? null : type.Interventions.Max(i => i.Date),
        type.Notes, deviceArchived);
}

/// <summary>
/// Status counts of a set of maintenance types (a device, a house, or everything a user can see) — R1/R3.
/// <see cref="Status"/> is the aggregate status: the worst of overdue &gt; pending &gt; up_to_date among the types that have
/// one, else <c>to_fill</c> when there is one « À renseigner », else <c>no_period</c> when there is one « Sans période »,
/// else <c>none</c> (no maintenance at all).
/// </summary>
public sealed record MaintenanceStatusSummary(
    // Types with a status (overdue + pending + up to date): the « x/y à jour » denominator.
    int Total,
    int UpToDate,
    int Pending,
    int Overdue,
    string Status,
    // « À renseigner » types (NeedsFirstIntervention): no status, so kept out of Total; counted apart.
    int ToFill = 0,
    // « Sans période » types: no due date, no status; counted apart.
    int NoPeriod = 0
)
{
    /// <summary>Every maintenance type of the set, whatever its status: <see cref="Total"/> + to fill + no period.</summary>
    public int All => Total + ToFill + NoPeriod;
}

/// <summary>
/// What the calculator decides about one maintenance type: its status, its due date and the number of days left.
/// </summary>
public sealed record MaintenanceClassification(string Status, DateOnly? NextDueDate, int? DaysUntilDue);

/// <summary>R1 status values shared by maintenance types, devices and houses.</summary>
public static class MaintenanceStatuses
{
    public const string Overdue = "overdue";
    public const string Pending = "pending";
    public const string UpToDate = "up_to_date";

    /// <summary>« À renseigner »: a period, « Après la dernière fois », no intervention yet — no due date.</summary>
    public const string ToFill = "to_fill";

    /// <summary>« Sans période »: no interval, hence no due date.</summary>
    public const string NoPeriod = "no_period";

    /// <summary>
    /// No maintenance at all (aggregate of a device, a house, the dashboard), or a maintenance type of an archived
    /// device (no due date, no status, left out of every aggregate).
    /// </summary>
    public const string None = "none";
}
