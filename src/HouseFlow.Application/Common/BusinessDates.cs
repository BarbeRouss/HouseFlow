using System.Globalization;

namespace HouseFlow.Application.Common;

/// <summary>
/// Rules of the <c>today</c> parameter. Due dates and intervention dates are calendar days without time zone; « today » is
/// the caller's local date, sent as <c>yyyy-MM-dd</c>. A caller without a browser (API key, MCP, scheduled jobs) omits it
/// and gets the UTC date of the server clock. A value more than <see cref="MaxSkewDays"/> days away from that UTC date
/// cannot come from a real time zone (UTC−12 … UTC+14): it is refused (400).
/// </summary>
public static class BusinessDates
{
    /// <summary>Name of the query parameter (and of the MCP argument).</summary>
    public const string TodayParameter = "today";

    /// <summary>Largest accepted gap between the date sent by the caller and the UTC date of the server.</summary>
    public const int MaxSkewDays = 2;

    public const string Format = "yyyy-MM-dd";

    /// <summary>The UTC calendar day of an instant.</summary>
    public static DateOnly UtcDay(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    /// <summary>Formats a calendar day as <c>yyyy-MM-dd</c>.</summary>
    public static string ToText(DateOnly day) => day.ToString(Format, CultureInfo.InvariantCulture);

    /// <summary>
    /// The business « today »: the date the caller sent, or <paramref name="utcToday"/> when it sent none.
    /// Throws <see cref="InvalidOperationException"/> (400) for an unreadable value or one too far from <paramref name="utcToday"/>.
    /// </summary>
    public static DateOnly Resolve(string? sent, DateOnly utcToday)
    {
        if (string.IsNullOrWhiteSpace(sent)) return utcToday;

        if (!DateOnly.TryParseExact(sent.Trim(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            throw new InvalidOperationException($"'{TodayParameter}' must be a calendar day formatted {Format}.");

        if (Math.Abs(day.DayNumber - utcToday.DayNumber) > MaxSkewDays)
            throw new InvalidOperationException(
                $"'{TodayParameter}' must be within {MaxSkewDays} days of the server's UTC date.");

        return day;
    }
}
