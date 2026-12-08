namespace HouseFlow.Web.Rules;

/// <summary>Order of the maintenances of a device (P10).</summary>
public static class MaintenanceOrder
{
    /// <summary>
    /// Those with a due date first (soonest first, then by name); then the « Sans période » ones — most recently done
    /// first, never recorded last, ties by name.
    /// </summary>
    public static List<T> Sort<T>(
        IEnumerable<T> items, Func<T, string?> periodicity, Func<T, string?> nextDueDate, Func<T, string?> lastDone, Func<T, string> name) => items
        .OrderBy(i => PeriodicityRules.HasPeriod(periodicity(i)) ? 0 : 1)
        .ThenBy(i => PeriodicityRules.HasPeriod(periodicity(i)) ? DateFormatter.ParseDate(nextDueDate(i)) ?? DateOnly.MaxValue : DateOnly.MinValue)
        .ThenByDescending(i => PeriodicityRules.HasPeriod(periodicity(i)) ? DateOnly.MinValue : DateFormatter.ParseDate(lastDone(i)) ?? DateOnly.MinValue)
        .ThenBy(i => name(i), StringComparer.CurrentCultureIgnoreCase)
        .ToList();
}
