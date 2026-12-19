using HouseFlow.Web.Api;

namespace HouseFlow.Web.Rules;

/// <summary>
/// Maintenance interval (M4, P10 subtitles): the number of calendar months between two due dates, as the API carries it
/// (<c>intervalMonths</c>; null = « Sans période », no due date nor status). The frequencies of the UI (1 mois, 3 mois,
/// 6 mois, 1 an, 2 ans, Autre, Aucune) are only a presentation of that number. Input and wording only: the due dates, the
/// statuses and the grid are computed by the backend alone (<c>MaintenanceSchedule</c>, ADR-004).
/// </summary>
public static class IntervalRules
{
    /// <summary>Upper bound of the interval accepted by the API (10 years).</summary>
    public const int MaxMonths = 120;

    /// <summary>False for « Sans période »: nothing is due, nothing is overdue.</summary>
    public static bool HasPeriod(int? intervalMonths) => intervalMonths is not null;

    /// <summary>True for the intervals of the frequency select (1 mois, 3 mois, 6 mois, 1 an, 2 ans); any other is « Autre ».</summary>
    public static bool IsPreset(int? intervalMonths) => intervalMonths is 1 or 3 or 6 or 12 or 24;

    /// <summary>
    /// True when a « À date fixe » anchor is the day of the month alone: an interval of exactly 1 month, whichever entry of the
    /// frequency list gave it (« Tous les 1 mois » or « Autre » = 1 mois). Any other interval takes a reference date. The API
    /// decides on the interval too (it refuses a month for a one-month grid), so the form must not decide on the list entry.
    /// </summary>
    public static bool AsksDayOnly(int? intervalMonths) => intervalMonths == 1;

    public static bool IsFixedDate(string? scheduleMode) => scheduleMode == ScheduleModes.FixedDate;

    /// <summary>Earliest reference date of the « À date fixe » picker: the API takes an anchor year from 2000.</summary>
    public static readonly DateOnly MinAnchorDate = new(2000, 1, 1);

    /// <summary>Latest reference date of the picker: ten years ahead (the API takes an anchor year up to 2100).</summary>
    public static DateOnly MaxAnchorDate(DateOnly today) => today.AddYears(10);

    /// <summary>
    /// The « À date fixe » anchor (day, month, year) a reference date stands for, for an interval picked with the date picker
    /// (everything but 1 mois, which asks the day alone). The year is always sent: the backend keeps it when it places the grid
    /// (2 ans, Autre: « every 2 years from 2027 ») and drops it otherwise (3 / 6 / 12 months), so the front end needs no rule
    /// to tell which.
    /// </summary>
    public static (int Day, int Month, int Year) ToAnchor(DateOnly date) => (date.Day, date.Month, date.Year);

    /// <summary>
    /// The reference date shown when an existing type is edited: the stored anchor, its year being the stored one or, when the
    /// API has none (3 / 6 / 12 months), the current year. The day is brought back to the last day of a shorter month
    /// (29 February of a non-leap year → 28 February).
    /// </summary>
    public static DateOnly ToDate(int day, int month, int? year, DateOnly today)
    {
        var y = year ?? today.Year;
        return new DateOnly(y, month, Math.Min(day, DateTime.DaysInMonth(y, month)));
    }

    /// <summary>
    /// « Le 1er de chaque mois » / « Chaque année le 1er octobre » / « Tous les 3 mois, à partir du 1er janvier »
    /// (keys <c>maintenance.fixedMonthly</c>, <c>fixedYearly</c>, <c>fixedEvery</c>; day and month are pre-formatted
    /// for the locale: « 1er » / « 1st », « octobre » / « October »). 2 ans / Autre carry the year of their first
    /// occurrence, when the API sends one: « Tous les 2 ans, à partir du 1er octobre 2027 » (key <c>fixedEveryFrom</c>).
    /// </summary>
    public static string FixedDateLabel(
        int intervalMonths, int? anchorDay, int? anchorMonth, string? locale, Func<string, object?, string> t,
        int? anchorYear = null)
    {
        var day = OrdinalDay(anchorDay ?? 1, locale);
        var month = anchorMonth is >= 1 and <= 12
            ? new DateOnly(2001, anchorMonth.Value, 1).ToString("MMMM", DateFormatter.Culture(locale))
            : "";
        if (anchorYear is { } year)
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
