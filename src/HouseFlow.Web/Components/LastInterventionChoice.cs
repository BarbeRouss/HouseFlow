using HouseFlow.Web.Api;

namespace HouseFlow.Web.Components;

/// <summary>
/// « Dernière intervention » value edited by <see cref="LastInterventionPicker"/> (P06, M2, M4 — R2, #459).
/// Two choices: « Je ne sais pas » (<see cref="Unknown"/>, the default) and « Date précise »
/// (<see cref="OnDate"/>), which maps to the API <c>lastIntervention {kind: Date, date}</c>. « Date précise »
/// starts empty (no date) and is incomplete (<see cref="IsComplete"/> false) until a valid date is entered:
/// the form must stay disabled.
/// </summary>
public sealed record LastInterventionChoice(string Kind, DateOnly? Date = null)
{
    /// <summary>Earliest accepted date (same bound as the API).</summary>
    public static readonly DateOnly MinDate = new(1900, 1, 1);

    /// <summary>« Je ne sais pas » — the default.</summary>
    public static LastInterventionChoice Unknown { get; } = new(LastIntervention.KindUnknown);

    /// <summary>« Date précise »; without argument, the empty (incomplete) state right after choosing it.</summary>
    public static LastInterventionChoice OnDate(DateOnly? date = null) => new(LastIntervention.KindDate, date);

    public bool IsDate => Kind == LastIntervention.KindDate;

    /// <summary>
    /// i18n key of the problem with « Date précise » (empty, future, before 1900), null when the choice is valid.
    /// <paramref name="today"/> is the user's calendar day, which the API receives as <c>today</c> and compares with.
    /// </summary>
    public string? ErrorKey(DateOnly today) => !IsDate ? null : Date switch
    {
        null => "lastIntervention.chooseDate",
        { } d when d > today => "lastIntervention.dateFuture",
        { } d when d < MinDate => "lastIntervention.dateTooOld",
        _ => null,
    };

    /// <summary>False while « Date précise » has no valid date.</summary>
    public bool IsComplete(DateOnly today) => ErrorKey(today) is null;

    /// <summary>Request payload; only call when <see cref="IsComplete"/>.</summary>
    public LastIntervention ToRequest() => IsDate && Date is { } d ? LastIntervention.OnDate(d) : LastIntervention.Unknown();
}
