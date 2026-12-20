using System.Globalization;
using HouseFlow.Web.Api;

namespace HouseFlow.Web.Rules;

/// <summary>
/// State of a maintenance, a device, a house or the dashboard, as the API sends it (<c>MaintenanceStatus</c>): the backend alone
/// decides it (ADR-004), the front end only maps it to a label and a colour.
/// </summary>
public enum DueStatus
{
    /// <summary>En retard (<c>overdue</c>).</summary>
    Overdue = 0,

    /// <summary>À faire (<c>pending</c>).</summary>
    Due = 1,

    /// <summary>À jour (<c>up_to_date</c>).</summary>
    Ok = 2,

    /// <summary>À renseigner (<c>to_fill</c>): a period, no intervention yet, so no due date.</summary>
    ToFill = 3,

    /// <summary>Sans période (<c>no_period</c>): no interval, so no due date.</summary>
    NoPeriod = 4,

    /// <summary>Aucun entretien (<c>none</c>): aggregated states only (device, house, dashboard without any maintenance).</summary>
    None = 5,
}

/// <summary>
/// The API status read for display (<c>overdue</c>, <c>pending</c>, <c>up_to_date</c>, <c>to_fill</c>, <c>no_period</c>, <c>none</c>):
/// the front end never computes a status, an order or a number of days (ADR-004), it only picks the label. One label per state.
/// </summary>
public static class StatusRules
{
    /// <summary>Maps the API status strings; an unknown value is never interpreted (null: no badge).</summary>
    public static DueStatus? FromApi(string? status) => status switch
    {
        MaintenanceStatus.Overdue => DueStatus.Overdue,
        MaintenanceStatus.Pending => DueStatus.Due,
        MaintenanceStatus.UpToDate => DueStatus.Ok,
        MaintenanceStatus.ToFill => DueStatus.ToFill,
        MaintenanceStatus.NoPeriod => DueStatus.NoPeriod,
        MaintenanceStatus.None => DueStatus.None,
        _ => null,
    };

    /// <summary>
    /// True for the states that carry a due date and count in « x/y à jour »; false for « À renseigner », « Sans période » and
    /// « Aucun entretien », which have a neutral label instead.
    /// </summary>
    public static bool HasDueDate(DueStatus status) => status is DueStatus.Overdue or DueStatus.Due or DueStatus.Ok;

    /// <summary>i18n key of the label of the state: one label per state.</summary>
    public static string LabelKey(DueStatus status) => status switch
    {
        DueStatus.Overdue => "status.overdue",
        DueStatus.Due => "status.due",
        DueStatus.Ok => "status.ok",
        DueStatus.ToFill => "status.toFill",
        DueStatus.NoPeriod => "status.noPeriod",
        _ => "status.none",
    };
}

/// <summary>
/// R4 date formatting. Absolute dates use the app locale ("8 oct. 2026" / "Oct 8, 2026"),
/// never InvariantCulture. Relative labels apply within 60 days ("en retard de 24 j",
/// "aujourd'hui", "dans 12 j"); beyond, full month + year ("mars 2027", "octobre 2026") — except overdue dates, which
/// always stay relative ("en retard de 90 j", decision 21).
/// Pure functions: the translator is passed in so this stays unit-testable.
/// </summary>
public static class DateFormatter
{
    /// <summary>Relative wording is used when |due − today| ≤ this many days.</summary>
    public const int RelativeWindowDays = 60;

    public static CultureInfo Culture(string? locale) =>
        locale == "en" ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("fr-FR");

    private static string AbsolutePattern(string? locale) => locale == "en" ? "MMM d, yyyy" : "d MMM yyyy";

    /// <summary>"8 oct. 2026" (fr) / "Oct 8, 2026" (en).</summary>
    public static string Absolute(DateOnly date, string? locale) =>
        date.ToString(AbsolutePattern(locale), Culture(locale));

    /// <summary>Full month + year: "octobre 2026" (fr) / "October 2026" (en).</summary>
    public static string MonthYear(DateOnly date, string? locale) =>
        date.ToString("MMMM yyyy", Culture(locale));

    /// <summary>
    /// Capital initial when a label opens a cell or a sentence (specs/ux C3: « En retard de 8 j »,
    /// « Dans 12 j », « Octobre 2026 »): the French culture gives lower-case month names.
    /// </summary>
    public static string Capitalize(string text, string? locale) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0], Culture(locale)) + text[1..];

    /// <summary>
    /// R4 relative label of a due date, from the number of days the API sends (<c>daysUntilDue</c>: negative when late, 0 on the day):
    /// the front end subtracts no date. <paramref name="t"/> resolves the keys <c>dates.today</c>, <c>dates.overdueBy</c> and
    /// <c>dates.inDays</c> (arg <c>count</c>). Beyond the window the month and year of <paramref name="due"/> (the API's
    /// <c>nextDueDate</c>) are used.
    /// </summary>
    public static string Relative(int daysUntilDue, DateOnly? due, string? locale, Func<string, object?, string> t)
    {
        if (daysUntilDue == 0) return t("dates.today", null);
        // Decision 21: an overdue item is always "en retard de N j", however old.
        if (daysUntilDue > RelativeWindowDays && due is { } date) return MonthYear(date, locale);
        return daysUntilDue < 0
            ? t("dates.overdueBy", new { count = -daysUntilDue })
            : t("dates.inDays", new { count = daysUntilDue });
    }

    /// <summary>
    /// Parses an API calendar day ("2026-10-08"). A date is a day without time zone: a value carrying a time
    /// ("2026-10-08T00:00:00Z") is read by its date part, never converted. Machine format → invariant parsing
    /// (display formatting is what R4 localizes). Null when missing or unreadable.
    /// </summary>
    public static DateOnly? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var s = value.Trim();

        return s.Length >= 10 && DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;
    }
}

/// <summary>Localized amounts (R4 spirit: never InvariantCulture for display).</summary>
public static class MoneyFormatter
{
    /// <summary>"1 250,5 €" (fr) / "1,250.5 €" (en): up to two decimals, euro sign after.</summary>
    public static string Euros(decimal amount, string? locale) =>
        amount.ToString("#,0.##", DateFormatter.Culture(locale)) + " €";
}
