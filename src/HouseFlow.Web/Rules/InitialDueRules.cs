namespace HouseFlow.Web.Rules;

/// <summary>
/// R2 at creation time: first due date of a new maintenance type from its « Dernière intervention »
/// choice, as the backend computes it (P06 live preview). Kinds mirror the API
/// <c>lastIntervention.kind</c> values the UI offers (the API still accepts <c>Older</c> and <c>Month</c>).
/// </summary>
public static class InitialDueRules
{
    public const string KindUnknown = "Unknown";
    public const string KindDate = "Date";

    /// <summary>« Je ne sais pas »: due this many days after creation.</summary>
    public const int UnknownGraceDays = 30;

    /// <summary>
    /// « Date précise » → a record on that exact day, due one period later. « Je ne sais pas » (or a date not
    /// entered yet) → creation day + 30 days.
    /// </summary>
    public static DateOnly FirstDue(string? kind, DateOnly? lastDate, int periodMonths, DateOnly today) =>
        kind == KindDate && lastDate is { } d ? d.AddMonths(periodMonths) : today.AddDays(UnknownGraceDays);

    /// <summary>
    /// Same as <see cref="FirstDue"/> for an « À date fixe » type: a record on the exact day is followed by the next
    /// grid occurrence (<see cref="PeriodicityRules.NextDue"/>; overdue when the date is old enough), and « Je ne sais
    /// pas » is due on the first occurrence on or after today + 30 days.
    /// </summary>
    public static DateOnly FirstDueFixedDate(
        string? kind, DateOnly? lastDate, string periodicity, int? anchorDay, int? anchorMonth, DateOnly today,
        int? anchorYear = null, int? customMonths = null) =>
        kind == KindDate && lastDate is { } d
            ? PeriodicityRules.NextDue(d, periodicity, customMonths, null,
                PeriodicityRules.FixedDate, anchorDay, anchorMonth, anchorYear)
            : PeriodicityRules.FirstOccurrenceOnOrAfter(
                today.AddDays(UnknownGraceDays), periodicity, anchorDay, anchorMonth, anchorYear, customMonths);

    /// <summary>
    /// Preview wording (P06 schedule, M2/M4 « Prochain : … »): R4, like every due date —
    /// "en retard de 8 j", "aujourd'hui", "dans 30 j" within 60 days, "octobre 2026" beyond.
    /// Lower case: the caller capitalises when the label opens a cell (P06).
    /// </summary>
    public static string PreviewLabel(DateOnly due, DateOnly today, string? locale, Func<string, object?, string> t) =>
        DateFormatter.Relative(due, today, locale, t);
}
