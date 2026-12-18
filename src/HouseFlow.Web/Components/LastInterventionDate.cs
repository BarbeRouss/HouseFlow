namespace HouseFlow.Web.Components;

/// <summary>
/// « Date de la dernière intervention » (P06): an optional day. Empty = no intervention (the application never guesses a
/// date: the maintenance stays « À renseigner » until its first one). The bounds are the API's, which has the final word.
/// </summary>
public static class LastInterventionDate
{
    /// <summary>Earliest accepted date (same bound as the API).</summary>
    public static readonly DateOnly MinDate = new(1900, 1, 1);

    /// <summary>
    /// i18n key of the problem with a date (in the future, before 1900), null when it is valid or empty.
    /// <paramref name="today"/> is the user's calendar day, which the API receives as <c>today</c> and compares with.
    /// </summary>
    public static string? ErrorKey(DateOnly? date, DateOnly today) => date switch
    {
        { } d when d > today => "lastIntervention.dateFuture",
        { } d when d < MinDate => "lastIntervention.dateTooOld",
        _ => null,
    };

    /// <summary>False when the date is set and refused by <see cref="ErrorKey"/>; an empty date is valid.</summary>
    public static bool IsValid(DateOnly? date, DateOnly today) => ErrorKey(date, today) is null;

    /// <summary>Request payload (<c>yyyy-MM-dd</c>), null when there is no date.</summary>
    public static string? ToRequest(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
