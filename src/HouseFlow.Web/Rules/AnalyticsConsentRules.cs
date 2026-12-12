using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HouseFlow.Web.Rules;

/// <summary>The visitor's answer to the analytics banner (#439).</summary>
public enum AnalyticsChoice
{
    /// <summary>No valid answer stored (never asked, expired, unreadable): the banner is shown.</summary>
    None,
    Accepted,
    Refused,
}

/// <summary>
/// Rules of the analytics consent (#439): what is stored, for how long, and which PostHog public key is
/// acceptable. Pure C# (no Blazor), compiled by link in the unit tests.
/// </summary>
public static class AnalyticsConsentRules
{
    /// <summary>localStorage key of the choice. Strictly necessary (it remembers a refusal), so exempt from consent;
    /// it holds the answer and its date, nothing personal, and is never sent to a server.</summary>
    public const string StorageKey = "hf-analytics-consent";

    /// <summary>The choice (accepted or refused) is asked again after 6 months at most (CNIL recommendation).</summary>
    public const int ValidityDays = 183;

    // A PostHog project key is public by nature ("phc_..."); anything else would end up in a script call.
    private static readonly Regex KeyPattern = new(@"\Aphc_[A-Za-z0-9]+\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValidKey(string? key) => key is not null && KeyPattern.IsMatch(key);

    /// <summary>The stored value for a choice made at <paramref name="now"/>.</summary>
    public static string Serialize(AnalyticsChoice choice, DateTimeOffset now) =>
        JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["choice"] = choice == AnalyticsChoice.Accepted ? "accepted" : "refused",
            ["at"] = now.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
        });

    /// <summary>
    /// The choice behind a stored value. Missing, corrupted, unknown, expired (183 days or more) or dated in the
    /// future (tampered) values all mean <see cref="AnalyticsChoice.None"/>: when in doubt, ask again.
    /// </summary>
    public static AnalyticsChoice Read(string? stored, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(stored)) return AnalyticsChoice.None;
        try
        {
            using var doc = JsonDocument.Parse(stored);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("choice", out var c) || c.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("at", out var a) || a.ValueKind != JsonValueKind.String ||
                !DateTimeOffset.TryParse(a.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at))
                return AnalyticsChoice.None;

            var age = now - at;
            if (age < TimeSpan.FromDays(-1) || age >= TimeSpan.FromDays(ValidityDays)) return AnalyticsChoice.None;

            return c.GetString() switch
            {
                "accepted" => AnalyticsChoice.Accepted,
                "refused" => AnalyticsChoice.Refused,
                _ => AnalyticsChoice.None,
            };
        }
        catch (JsonException)
        {
            return AnalyticsChoice.None;
        }
    }
}
