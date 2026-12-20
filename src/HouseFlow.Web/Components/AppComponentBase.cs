using Microsoft.AspNetCore.Components;
using HouseFlow.Web.Localization;
using HouseFlow.Web.Rules;

namespace HouseFlow.Web.Components;

/// <summary>
/// Base component that re-renders when the active locale changes and exposes a
/// terse <c>T(...)</c> translation helper plus the R4 date / amount formatters.
/// Components that display localized text should inherit this.
/// </summary>
public abstract class AppComponentBase : ComponentBase, IDisposable
{
    [Inject] protected LocalizationState Loc { get; set; } = default!;

    protected string Locale => Loc.Locale;

    protected string T(string key, object? args = null) => Loc.T(key, args);

    // ---- R4 formatting (localized, never InvariantCulture) ----

    /// <summary>Absolute date "8 oct. 2026" / "Oct 8, 2026". Unparseable input is returned as-is.</summary>
    protected string FormatDate(string? iso) =>
        DateFormatter.ParseDate(iso) is { } d ? DateFormatter.Absolute(d, Loc.Locale) : iso ?? "";

    protected string FormatDate(DateOnly date) => DateFormatter.Absolute(date, Loc.Locale);

    /// <summary>Absolute date of an instant sent by the API (UTC date-time): its UTC calendar day, as the ISO text gave it.</summary>
    protected string FormatDate(DateTime instant) => FormatDate(DateOnly.FromDateTime(instant));

    /// <summary>Month + year "mars 2027" / "March 2027".</summary>
    protected string FormatMonthYear(string? iso) =>
        DateFormatter.ParseDate(iso) is { } d ? DateFormatter.MonthYear(d, Loc.Locale) : iso ?? "";

    /// <summary>
    /// R4 relative label from the API's <c>daysUntilDue</c>: "en retard de 24 j", "aujourd'hui", "dans 12 j", and "mars 2027" beyond
    /// 60 days (from <paramref name="nextDueDate"/>). The front end subtracts no date; without days (nothing from the API) the
    /// absolute date is shown.
    /// </summary>
    protected string RelativeDate(int? daysUntilDue, string? nextDueDate) =>
        daysUntilDue is { } days
            ? DateFormatter.Relative(days, DateFormatter.ParseDate(nextDueDate), Loc.Locale, (k, a) => Loc.T(k, a))
            : FormatDate(nextDueDate);

    /// <summary>
    /// <see cref="RelativeDate(int?, string?)"/> with a capital initial, for a due date opening its cell
    /// (specs/ux C3): « En retard de 8 j », « Dans 12 j », « Octobre 2026 ».
    /// </summary>
    protected string DueLabel(int? daysUntilDue, string? nextDueDate) => Capitalize(RelativeDate(daysUntilDue, nextDueDate));

    /// <summary>Capital initial in the app locale (« octobre 2026 » → « Octobre 2026 »).</summary>
    protected string Capitalize(string text) => DateFormatter.Capitalize(text, Loc.Locale);

    /// <summary>"250 €", "1 250,5 €".</summary>
    protected string FormatMoney(decimal amount) => MoneyFormatter.Euros(amount, Loc.Locale);

    private bool _subscribed;

    protected override void OnInitialized()
    {
        if (_subscribed) return;
        Loc.OnChange += OnLocaleChanged;
        _subscribed = true;
    }

    private void OnLocaleChanged() => InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        if (_subscribed) Loc.OnChange -= OnLocaleChanged;
    }
}
