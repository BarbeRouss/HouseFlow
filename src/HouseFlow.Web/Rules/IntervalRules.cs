using HouseFlow.Web.Api;

namespace HouseFlow.Web.Rules;

/// <summary>
/// Maintenance interval (M4, P10 subtitles, R2 next due date): the number of calendar months between two due dates, as the
/// API carries it (<c>intervalMonths</c>; null = « Sans période », no due date nor status). The frequencies of the UI
/// (1 mois, 3 mois, 6 mois, 1 an, 2 ans, Autre, Aucune) are only a presentation of that number. Mirrors the backend
/// <c>MaintenanceSchedule</c> (same unit cases).
/// </summary>
public static class IntervalRules
{
    /// <summary>Upper bound of the interval accepted by the API (10 years).</summary>
    public const int MaxMonths = 120;

    /// <summary>False for « Sans période »: nothing is due, nothing is overdue.</summary>
    public static bool HasPeriod(int? intervalMonths) => intervalMonths is not null;

    /// <summary>True for the intervals of the frequency select (1 mois, 3 mois, 6 mois, 1 an, 2 ans); any other is « Autre ».</summary>
    public static bool IsPreset(int? intervalMonths) => intervalMonths is 1 or 3 or 6 or 12 or 24;

    public static bool IsFixedDate(string? scheduleMode) => scheduleMode == ScheduleModes.FixedDate;

    /// <summary>
    /// True when the « À date fixe » grid needs the year of its first occurrence (2 ans, 7 mois…): the month alone does
    /// not place occurrences that are not a divisor of 12 months apart. Mirrors <c>MaintenanceSchedule.UsesAnchorYear</c>.
    /// </summary>
    public static bool UsesAnchorYear(int intervalMonths) => 12 % intervalMonths != 0;

    /// <summary>
    /// R2: next due date after a record made on <paramref name="done"/>. « Après la dernière fois » (default): the
    /// date + the interval. « À date fixe »: the occurrence after the one the record covers — the occurrence nearest to
    /// its date, the upcoming one on a tie. Mirrors <c>MaintenanceSchedule.NextDue</c> on the backend (same unit cases).
    /// </summary>
    public static DateOnly NextDue(
        DateOnly done, int? intervalMonths, string? scheduleMode = null,
        int? anchorDay = null, int? anchorMonth = null, int? anchorYear = null)
    {
        if (intervalMonths is not { } step)
            throw new InvalidOperationException("A maintenance without period has no due date.");
        if (!IsFixedDate(scheduleMode)) return done.AddMonths(step);
        var previous = LastOccurrenceOnOrBefore(done, step, anchorDay, anchorMonth, anchorYear);
        var next = OccurrenceAfter(done, step, anchorDay, anchorMonth, anchorYear);
        var covered = done.DayNumber - previous.DayNumber < next.DayNumber - done.DayNumber ? previous : next;
        return OccurrenceAfter(covered, step, anchorDay, anchorMonth, anchorYear);
    }

    /// <summary>First grid occurrence on or after <paramref name="date"/> (« Je ne sais pas »: from creation + 30 days).</summary>
    public static DateOnly FirstOccurrenceOnOrAfter(
        DateOnly date, int intervalMonths, int? anchorDay, int? anchorMonth, int? anchorYear = null) =>
        OccurrenceAfter(date.AddDays(-1), intervalMonths, anchorDay, anchorMonth, anchorYear);

    /// <summary>Earliest reference date of the « À date fixe » picker: the API takes an anchor year from 2000.</summary>
    public static readonly DateOnly MinAnchorDate = new(2000, 1, 1);

    /// <summary>Latest reference date of the picker: ten years ahead (the API takes an anchor year up to 2100).</summary>
    public static DateOnly MaxAnchorDate(DateOnly today) => today.AddYears(10);

    /// <summary>
    /// The « À date fixe » anchor (day, month, year) a reference date stands for, for an interval picked with the date picker
    /// (everything but 1 mois, which asks the day alone): 3 / 6 / 12 months only keep the day and the month (the year does not
    /// change the grid); 2 ans and Autre also keep the year when it sets the phase (« every 2 years from 2027 »).
    /// </summary>
    public static (int Day, int Month, int? Year) ToAnchor(DateOnly date, int intervalMonths) =>
        (date.Day, date.Month, UsesAnchorYear(intervalMonths) ? date.Year : null);

    /// <summary>
    /// The reference date shown when an existing type is edited. 3 / 6 / 12 months: the next grid occurrence from
    /// <paramref name="today"/> (the stored anchor has no year). 2 ans / Autre: the stored first occurrence, its day brought back
    /// to the last day of a shorter month (29 February of a non-leap year → 28 February).
    /// </summary>
    public static DateOnly ToDate(int day, int month, int? year, int intervalMonths, DateOnly today) =>
        UsesAnchorYear(intervalMonths) && year is { } y
            ? new DateOnly(y, month, Math.Min(day, DateTime.DaysInMonth(y, month)))
            : FirstOccurrenceOnOrAfter(today, intervalMonths, day, month, year);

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
        int intervalMonths, int? anchorDay, int? anchorMonth, string? locale, Func<string, object?, string> t,
        int? anchorYear = null)
    {
        var day = OrdinalDay(anchorDay ?? 1, locale);
        var month = anchorMonth is >= 1 and <= 12
            ? new DateOnly(2001, anchorMonth.Value, 1).ToString("MMMM", DateFormatter.Culture(locale))
            : "";
        if (UsesAnchorYear(intervalMonths) && anchorYear is { } year)
        {
            var (key, count) = Words(intervalMonths);
            return t("maintenance.fixedEveryFrom", new { period = t(key, new { count }), day, month, year = year.ToString() });
        }
        return intervalMonths switch
        {
            1 => t("maintenance.fixedMonthly", new { day }),
            12 => t("maintenance.fixedYearly", new { day, month }),
            _ => t("maintenance.fixedEvery", new { count = intervalMonths, day, month }),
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
    /// Keys: <c>maintenance.everyYears</c>, <c>maintenance.everyMonths</c>.
    /// </summary>
    public static (string Key, int Count) Words(int intervalMonths) =>
        intervalMonths % 12 == 0 ? ("maintenance.everyYears", intervalMonths / 12) : ("maintenance.everyMonths", intervalMonths);
}
