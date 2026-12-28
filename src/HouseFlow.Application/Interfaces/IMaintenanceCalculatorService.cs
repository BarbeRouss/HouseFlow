using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;

namespace HouseFlow.Application.Interfaces;

/// <summary>
/// Single source of the product rules R1 (status, window, "today" = the caller's calendar date) and R2 (next due date).
/// </summary>
public interface IMaintenanceCalculatorService
{
    /// <summary>R1 window: a type is "pending" (À faire) when due within this share of its period (min. 1 day).</summary>
    const double DueSoonWindowRatio = 0.10;

    /// <summary>« Today » of the current request: the date the caller sent, else the UTC date (<see cref="IBusinessDate"/>).</summary>
    DateOnly Today { get; }

    /// <summary>
    /// R2 next due date: from the last record when there is one (last + period, or the next grid date). Without any record,
    /// « À date fixe » follows its grid from today (today included); the application never guesses a date, so « Après la
    /// dernière fois » has none. Null for « Sans période » and for « À renseigner »
    /// (<see cref="MaintenanceSnapshot.HasDueDate"/> is false).
    /// </summary>
    DateOnly? CalculateNextDueDate(MaintenanceSnapshot snapshot);

    /// <summary>R1 status of a due date: overdue / pending / up_to_date. The "pending" window is 10 % of the type's period.</summary>
    string CalculateStatus(DateOnly nextDueDate, DateOnly today, MaintenanceSchedule schedule);

    /// <summary>
    /// R1 classification of one type: <c>overdue</c> / <c>pending</c> / <c>up_to_date</c> with its due date and the days
    /// left (negative when late, 0 on the day), <c>to_fill</c> (« À renseigner ») or <c>no_period</c> (« Sans période »),
    /// both without due date, or <c>none</c> for a type of an archived device. The only place where a type gets its status.
    /// </summary>
    MaintenanceClassification Classify(MaintenanceSnapshot snapshot);

    /// <summary>
    /// Counts and aggregate status of a set of types (device, house, dashboard): the worst of overdue &gt; pending &gt;
    /// up_to_date, else <c>to_fill</c>, else <c>no_period</c>, else <c>none</c>. « À renseigner » and « Sans période »
    /// types are counted apart and stay out of the total used for « x/y à jour ».
    /// </summary>
    MaintenanceStatusSummary Summarize(IEnumerable<MaintenanceSnapshot> maintenances);

    /// <summary>Maintenance type with its R1 status and R2 dates.</summary>
    MaintenanceWithStatusDto CalculateMaintenanceWithStatus(MaintenanceSnapshot snapshot);

    /// <summary>The most urgent type of a set (earliest next due date), or null when no type of the set has a due date.</summary>
    MaintenanceWithStatusDto? MostUrgent(IEnumerable<MaintenanceSnapshot> maintenances);
}
