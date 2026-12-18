using System.Globalization;

namespace HouseFlow.Web.Rules;

/// <summary>
/// « Today » for every status, relative-date and « not in the future » computation (R1, R4): the calendar date of the
/// user's own clock, in the browser's time zone. Dates are calendar days without time zone, so nothing is converted: the
/// day changes at midnight where the user is. The API has no business clock; <see cref="ApiService"/> sends this date
/// as the <c>today</c> parameter of every request that computes a status or checks a date.
/// </summary>
public static class ClientDate
{
    /// <summary>Test seam: replaces the browser's date (null = the system clock).</summary>
    public static Func<DateOnly>? TodayOverride { get; set; }

    /// <summary>The user's local date, read at each call so a page left open across midnight follows the day.</summary>
    public static DateOnly Today => TodayOverride?.Invoke() ?? DateOnly.FromDateTime(DateTime.Now);

    /// <summary><c>yyyy-MM-dd</c>, the wire format of a calendar day.</summary>
    public static string Format(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Adds the <c>today</c> query parameter to <paramref name="url"/>.</summary>
    public static string WithToday(string url) =>
        $"{url}{(url.Contains('?') ? '&' : '?')}today={Format(Today)}";
}
