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

    /// <summary>R2 "Je ne sais pas": a type without history is due this many days after its creation.</summary>
    const int UnknownHistoryDelayDays = 30;

    /// <summary>« Today » of the current request: the date the caller sent, else the UTC date (<see cref="IBusinessDate"/>).</summary>
    DateOnly Today { get; }

    /// <summary>
    /// R2 next due date of a type with a period: from the last record when there is one, else the stored
    /// no-history baseline, else (legacy rows) creation date + 30 days. Throws for a « Sans période » type
    /// (<see cref="MaintenanceSnapshot.HasPeriod"/> is false): it has no due date.
    /// </summary>
    DateOnly CalculateNextDueDate(MaintenanceSnapshot snapshot);

    /// <summary>R1 status of a due date: overdue / pending / up_to_date. The "pending" window is 10 % of the type's period.</summary>
    string CalculateStatus(DateOnly nextDueDate, DateOnly today, MaintenanceSchedule schedule);

    /// <summary>
    /// Counts and most urgent status of a set of types (device, house, dashboard). « Sans période » types are
    /// ignored: a set made only of them has no status (<c>none</c>).
    /// </summary>
    MaintenanceStatusSummary Summarize(IEnumerable<MaintenanceSnapshot> maintenances);

    /// <summary>Maintenance type with its R1 status and R2 dates.</summary>
    MaintenanceWithStatusDto CalculateMaintenanceWithStatus(MaintenanceSnapshot snapshot);

    /// <summary>The most urgent type of a set (earliest next due date), or null when no type of the set has a period.</summary>
    MaintenanceWithStatusDto? MostUrgent(IEnumerable<MaintenanceSnapshot> maintenances);

    /// <summary>Baseline due date stored at creation for a type without history (R2); <paramref name="createdOn"/> is the creation day.</summary>
    DateOnly NoHistoryBaseline(DateOnly createdOn, bool olderThanKnown);
}
