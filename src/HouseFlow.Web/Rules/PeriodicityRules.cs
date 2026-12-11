namespace HouseFlow.Web.Rules;

/// <summary>
/// Maintenance periodicity (M4, P10 subtitles, R2 next due date). Mirrors the API values
/// (Annual | Semestrial | Quarterly | Monthly | Biennial | Custom with customMonths, legacy
/// customDays | None = « Sans période », no due date nor status) and the backend <c>MaintenanceCalculatorService.CalculateNextDueDate</c>.
/// </summary>
public static class PeriodicityRules
{
    public const string Annual = "Annual";
    public const string Semestrial = "Semestrial";
    public const string Quarterly = "Quarterly";
    public const string Monthly = "Monthly";
    public const string Biennial = "Biennial";
    public const string Custom = "Custom";

    /// <summary>« Sans période »: a one-off intervention, no rhythm, hence no due date and no status.</summary>
    public const string None = "None";

    /// <summary>False for « Sans période »: nothing is due, nothing is overdue.</summary>
    public static bool HasPeriod(string? periodicity) => periodicity != None;

    /// <summary>Period length in months; null for a legacy day-based custom period.</summary>
    public static int? Months(string? periodicity, int? customMonths) => periodicity switch
    {
        Annual => 12,
        Biennial => 24,
        Semestrial => 6,
        Quarterly => 3,
        Monthly => 1,
        Custom => customMonths,
        None => null,
        _ => 12,
    };

    public const string AfterLastTime = "AfterLastTime";
    public const string FixedDate = "FixedDate";

    public static bool IsFixedDate(string? scheduleMode) => scheduleMode == FixedDate;

    /// <summary>
    /// Months between two occurrences of the « À date fixe » grid (1, 3, 6, 12, 24, or <paramref name="customMonths"/> for
    /// Custom); null when the periodicity has none (« Sans période », or a legacy Custom interval in days).
    /// </summary>
    public static int? GridMonths(string? periodicity, int? customMonths = null) => periodicity switch
    {
        Monthly => 1,
        Quarterly => 3,
        Semestrial => 6,
        Annual => 12,
        Biennial => 24,
        Custom when customMonths is >= 1 => customMonths,
        _ => null,
    };

    /// <summary>
    /// True when the « À date fixe » grid needs the year of its first occurrence (2 ans, Autre): the month alone does
    /// not place occurrences that are not a divisor of 12 months apart. Mirrors <c>MaintenanceSchedule.UsesAnchorYear</c>.
    /// </summary>
    public static bool UsesAnchorYear(string? periodicity) => periodicity is Biennial or Custom;

    /// <summary>
    /// R2: next due date after a record made on <paramref name="done"/>. « Après la dernière fois » (default): the
    /// date + the period. « À date fixe »: the occurrence after the one the record covers — the occurrence nearest to
    /// its date, the upcoming one on a tie. Mirrors <c>MaintenanceSchedule.NextDue</c> on the backend (same unit cases).
    /// </summary>
    public static DateOnly NextDue(
        DateOnly done, string? periodicity, int? customMonths, int? customDays,
        string? scheduleMode = null, int? anchorDay = null, int? anchorMonth = null, int? anchorYear = null)
    {
        if (!HasPeriod(periodicity))
            throw new InvalidOperationException("A maintenance without period has no due date.");
        if (IsFixedDate(scheduleMode) && GridMonths(periodicity, customMonths) is { } step)
        {
            var previous = LastOccurrenceOnOrBefore(done, step, anchorDay, anchorMonth, anchorYear);
            var next = OccurrenceAfter(done, step, anchorDay, anchorMonth, anchorYear);
            var covered = done.DayNumber - previous.DayNumber < next.DayNumber - done.DayNumber ? previous : next;
            return OccurrenceAfter(covered, step, anchorDay, anchorMonth, anchorYear);
        }
        if (Months(periodicity, customMonths) is { } m) return done.AddMonths(m);
        return done.AddDays(customDays is > 0 ? customDays.Value : 365);
    }

    /// <summary>First grid occurrence on or after <paramref name="date"/> (« Je ne sais pas »: from creation + 30 days).</summary>
    public static DateOnly FirstOccurrenceOnOrAfter(
        DateOnly date, string? periodicity, int? anchorDay, int? anchorMonth, int? anchorYear = null, int? customMonths = null) =>
        GridMonths(periodicity, customMonths) is { } step ? OccurrenceAfter(date.AddDays(-1), step, anchorDay, anchorMonth, anchorYear) : date;

    /// <summary>
    /// Year of the next occurrence of the day and month (today included): the default of the « Année » field of a
    /// 2 ans / Autre fixed-date grid, so that the first due date is the next one on the calendar.
    /// </summary>
    public static int NextOccurrenceYear(int day, int month, DateOnly today)
    {
        var thisYear = new DateOnly(today.Year, month, Math.Min(day, DateTime.DaysInMonth(today.Year, month)));
        return thisYear >= today ? today.Year : today.Year + 1;
    }

    // Occurrences sit on month indexes (year * 12 + month - 1) congruent to the anchor modulo the step. With an anchor
    // year the first occurrence itself is the reference (any step); without one the month alone places the grid, which
    // is exact for a step that divides 12. The day is recomputed for each occurrence (min(anchorDay, days in month))
    // so an anchor on the 31st never drifts.
    private static int Phase(int step, int? anchorMonth, int? anchorYear) =>
        step == 1 ? 0
        : anchorYear is { } year ? (year * 12 + (anchorMonth ?? 1) - 1) % step
        : ((anchorMonth ?? 1) - 1) % step;

    private static DateOnly Occurrence(int monthIndex, int? anchorDay)
    {
        var year = monthIndex / 12;
        var month = monthIndex % 12 + 1;
        return new DateOnly(year, month, Math.Min(anchorDay ?? 1, DateTime.DaysInMonth(year, month)));
    }

    private static int MonthIndexOnOrBefore(DateOnly date, int step, int? anchorMonth, int? anchorYear)
    {
        var index = date.Year * 12 + date.Month - 1;
        return index - ((index - Phase(step, anchorMonth, anchorYear)) % step + step) % step;
    }

    private static DateOnly LastOccurrenceOnOrBefore(DateOnly date, int step, int? anchorDay, int? anchorMonth, int? anchorYear)
    {
        var index = MonthIndexOnOrBefore(date, step, anchorMonth, anchorYear);
        var occurrence = Occurrence(index, anchorDay);
        return occurrence <= date ? occurrence : Occurrence(index - step, anchorDay);
    }

    private static DateOnly OccurrenceAfter(DateOnly date, int step, int? anchorDay, int? anchorMonth, int? anchorYear)
    {
        var index = MonthIndexOnOrBefore(date, step, anchorMonth, anchorYear);
        var occurrence = Occurrence(index, anchorDay);
        return occurrence > date ? occurrence : Occurrence(index + step, anchorDay);
    }

    /// <summary>
    /// « Le 1er de chaque mois » / « Chaque année le 1er octobre » / « Tous les 3 mois, à partir du 1er janvier »
    /// (keys <c>maintenance.fixedMonthly</c>, <c>fixedYearly</c>, <c>fixedEvery</c>; day and month are pre-formatted
    /// for the locale: « 1er » / « 1st », « octobre » / « October »). 2 ans / Autre carry the year of their first
    /// occurrence: « Tous les 2 ans, à partir du 1er octobre 2027 » (key <c>fixedEveryFrom</c>).
    /// </summary>
    public static string FixedDateLabel(
        string? periodicity, int? anchorDay, int? anchorMonth, string? locale, Func<string, object?, string> t,
        int? anchorYear = null, int? customMonths = null)
    {
        var day = OrdinalDay(anchorDay ?? 1, locale);
        var month = anchorMonth is >= 1 and <= 12
            ? new DateOnly(2001, anchorMonth.Value, 1).ToString("MMMM", DateFormatter.Culture(locale))
            : "";
        if (UsesAnchorYear(periodicity) && anchorYear is { } year)
        {
            var (key, count) = Words(periodicity, customMonths, null);
            return t("maintenance.fixedEveryFrom", new { period = t(key, new { count }), day, month, year = year.ToString() });
        }
        return periodicity switch
        {
            Monthly => t("maintenance.fixedMonthly", new { day }),
            Annual => t("maintenance.fixedYearly", new { day, month }),
            _ => t("maintenance.fixedEvery", new { count = GridMonths(periodicity, customMonths) ?? 0, day, month }),
        };
    }

    /// <summary>« 1er » then « 2 », « 15 » in French; « 1st », « 2nd », « 3rd », « 4th »… in English.</summary>
    public static string OrdinalDay(int day, string? locale)
    {
        if (locale != "en") return day == 1 ? "1er" : day.ToString();
        var suffix = day % 100 is >= 11 and <= 13 ? "th" : (day % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return day + suffix;
    }

    /// <summary>
    /// "Tous les ans" / "Tous les 6 mois" / "Tous les 2 ans": translation key + count.
    /// Whole years are said in years (24 months → "Tous les 2 ans").
    /// Keys: <c>maintenance.everyYears</c>, <c>maintenance.everyMonths</c>, <c>maintenance.everyDays</c>.
    /// </summary>
    public static (string Key, int Count) Words(string? periodicity, int? customMonths, int? customDays)
    {
        if (Months(periodicity, customMonths) is { } m)
            return m % 12 == 0 ? ("maintenance.everyYears", m / 12) : ("maintenance.everyMonths", m);
        return ("maintenance.everyDays", customDays ?? 0);
    }
}
