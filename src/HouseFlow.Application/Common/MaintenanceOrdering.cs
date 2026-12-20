using HouseFlow.Application.DTOs;

namespace HouseFlow.Application.Common;

/// <summary>
/// The display orders of the API (#513): the backend sorts, the clients show the lists as received. Pure functions on
/// already-classified items (see <see cref="Interfaces.IMaintenanceCalculatorService.Classify"/>). Names are compared
/// with <see cref="StringComparer.OrdinalIgnoreCase"/> (independent of the server's culture), then the id, so the order is
/// total and stable.
/// </summary>
public static class MaintenanceOrdering
{
    /// <summary>
    /// Maintenance types of a device: those with a due date first (the nearest first, then name), then « À renseigner »
    /// (name), then « Sans période » (latest intervention first, never recorded last, then name).
    /// </summary>
    public static List<MaintenanceWithStatusDto> ForDevice(IEnumerable<MaintenanceWithStatusDto> maintenances) =>
        maintenances
            .OrderBy(m => m.NextDueDate is not null ? 0 : m.Status == MaintenanceStatuses.ToFill ? 1 : 2)
            .ThenBy(m => m.NextDueDate ?? DateOnly.MaxValue)
            // « Sans période » only: the latest intervention first, never recorded last.
            .ThenByDescending(m => m.NextDueDate is null && m.Status == MaintenanceStatuses.NoPeriod
                ? m.LastInterventionDate?.DayNumber ?? int.MinValue
                : 0)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Id)
            .ToList();

    /// <summary>
    /// Devices of a house, houses of a user: by aggregate status (overdue, pending, to_fill, up_to_date, no_period,
    /// none), then name, then id.
    /// </summary>
    public static List<T> ByAggregateStatus<T>(
        IEnumerable<T> items, Func<T, string> status, Func<T, string> name, Func<T, Guid> id) =>
        items
            .OrderBy(i => AggregateRank(status(i)))
            .ThenBy(i => name(i), StringComparer.OrdinalIgnoreCase)
            .ThenBy(id)
            .ToList();

    private static int AggregateRank(string status) => status switch
    {
        MaintenanceStatuses.Overdue => 0,
        MaintenanceStatuses.Pending => 1,
        MaintenanceStatuses.ToFill => 2,
        MaintenanceStatuses.UpToDate => 3,
        MaintenanceStatuses.NoPeriod => 4,
        _ => 5, // none
    };
}
