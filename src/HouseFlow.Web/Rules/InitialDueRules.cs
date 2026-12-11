namespace HouseFlow.Web.Rules;

/// <summary>
/// R2 at creation time: first due date of a new maintenance type from its « Dernier entretien »
/// choice, as the backend computes it (P06 live preview). Kinds mirror the API
/// <c>lastMaintenance.kind</c> values.
/// </summary>
public static class InitialDueRules
{
    public const string KindUnknown = "Unknown";
    public const string KindOlder = "Older";
    public const string KindMonth = "Month";

    /// <summary>« Je ne sais pas »: due this many days after creation.</summary>
    public const int UnknownGraceDays = 30;

    /// <summary>
    /// Month + year → a record on the 1st of that month, due one period later.
    /// « Plus ancien » → due on the creation day. « Je ne sais pas » (or an incomplete month) →
    /// creation day + 30 days.
    /// </summary>
    public static DateOnly FirstDue(string? kind, int? year, int? month, int periodMonths, DateOnly today) =>
        kind switch
        {
            KindMonth when year is { } y && month is >= 1 and <= 12 => new DateOnly(y, month.Value, 1).AddMonths(periodMonths),
            KindOlder => today,
            _ => today.AddDays(UnknownGraceDays),
        };

    /// <summary>
    /// Same as <see cref="FirstDue"/> for an « À date fixe » type: a month + year record is followed by the next grid
    /// occurrence (<see cref="PeriodicityRules.NextDue"/>), « Plus ancien » stays due today, and « Je ne sais pas » is
    /// due on the first occurrence on or after today + 30 days.
    /// </summary>
    public static DateOnly FirstDueFixedDate(
        string? kind, int? year, int? month, string periodicity, int? anchorDay, int? anchorMonth, DateOnly today,
        int? anchorYear = null, int? customMonths = null) =>
        kind switch
        {
            KindMonth when year is { } y && month is >= 1 and <= 12 =>
                PeriodicityRules.NextDue(new DateOnly(y, month.Value, 1), periodicity, customMonths, null,
                    PeriodicityRules.FixedDate, anchorDay, anchorMonth, anchorYear),
            KindOlder => today,
            _ => PeriodicityRules.FirstOccurrenceOnOrAfter(
                today.AddDays(UnknownGraceDays), periodicity, anchorDay, anchorMonth, anchorYear, customMonths),
        };

    /// <summary>
    /// Preview wording (P06 schedule, M2/M4 « Prochain : … »): R4, like every due date —
    /// "en retard de 8 j", "aujourd'hui", "dans 30 j" within 60 days, "octobre 2026" beyond.
    /// Lower case: the caller capitalises when the label opens a cell (P06).
    /// </summary>
    public static string PreviewLabel(DateOnly due, DateOnly today, string? locale, Func<string, object?, string> t) =>
        DateFormatter.Relative(due, today, locale, t);
}
