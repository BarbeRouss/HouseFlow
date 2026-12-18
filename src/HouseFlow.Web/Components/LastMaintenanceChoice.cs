using HouseFlow.Web.Api;

namespace HouseFlow.Web.Components;

/// <summary>
/// « Dernière intervention » value edited by <see cref="LastMaintenancePicker"/> (P06, M2, M4 — R2, #459).
/// Two choices: « Je ne sais pas » (<see cref="Unknown"/>, the default) and « Date précise »
/// (<see cref="OnDate"/>), which maps to the API <c>lastMaintenance {kind: Date, date}</c>. « Date précise »
/// starts empty (no date) and is incomplete (<see cref="IsComplete"/> false) until a valid date is entered:
/// the form must stay disabled.
/// </summary>
public sealed record LastMaintenanceChoice(string Kind, DateOnly? Date = null)
{
    /// <summary>Earliest accepted date (same bound as the API).</summary>
    public static readonly DateOnly MinDate = new(1900, 1, 1);

    /// <summary>« Je ne sais pas » — the default.</summary>
    public static LastMaintenanceChoice Unknown { get; } = new(LastMaintenance.KindUnknown);

    /// <summary>« Date précise »; without argument, the empty (incomplete) state right after choosing it.</summary>
    public static LastMaintenanceChoice OnDate(DateOnly? date = null) => new(LastMaintenance.KindDate, date);

    public bool IsDate => Kind == LastMaintenance.KindDate;

    /// <summary>
    /// i18n key of the problem with « Date précise » (empty, future, before 1900), null when the choice is valid.
    /// <paramref name="today"/> is the Paris calendar day, as the API compares it.
    /// </summary>
    public string? ErrorKey(DateOnly today) => !IsDate ? null : Date switch
    {
        null => "lastMaintenance.chooseDate",
        { } d when d > today => "lastMaintenance.dateFuture",
        { } d when d < MinDate => "lastMaintenance.dateTooOld",
        _ => null,
    };

    /// <summary>False while « Date précise » has no valid date.</summary>
    public bool IsComplete(DateOnly today) => ErrorKey(today) is null;

    /// <summary>Request payload; only call when <see cref="IsComplete"/>.</summary>
    public LastMaintenance ToRequest() => IsDate && Date is { } d ? LastMaintenance.OnDate(d) : LastMaintenance.Unknown();
}
