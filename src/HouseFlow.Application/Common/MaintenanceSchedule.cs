using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Common;

/// <summary>
/// How a maintenance type's due dates are laid out: its period and, for « À date fixe », the calendar grid.
/// Pure value object — the single place that turns « last record » into « next due date » (R2) and that knows the
/// length of the period after a due date (R1 window), for both schedule modes.
/// </summary>
/// <remarks>
/// <b>AfterLastTime</b> (default): due = last record + period (calendar months, or legacy days).<br/>
/// <b>FixedDate</b>: due dates are the grid occurrences — the <see cref="AnchorDay"/> of every month (monthly) or of
/// every 3 / 6 / 12 months starting from <see cref="AnchorMonth"/>, or — for biennial and custom types — every 24 /
/// <see cref="CustomMonths"/> months starting from the first occurrence (<see cref="AnchorDay"/> / <see cref="AnchorMonth"/> /
/// <see cref="AnchorYear"/>). A record covers the occurrence <i>nearest</i> to its
/// date (the upcoming one on a tie) and the due date is the occurrence after it: it never depends on how early or late
/// the record was made, beyond which occurrence it falls closest to. The day is recomputed for each occurrence
/// (<c>min(anchorDay, days in month)</c>), never chained with AddMonths, so an anchor on the 31st does not drift.
/// Mirrored client-side by <c>HouseFlow.Web.Rules.PeriodicityRules</c> (same cases in both unit test suites).<br/>
/// <b>Periodicity.None</b> (« Sans période »): no period, so no due date and no status — <see cref="NextDue"/>,
/// <see cref="PeriodDaysAfter"/> and <see cref="NoHistoryDue"/> throw; callers check <see cref="HasPeriod"/> first.
/// </remarks>
public readonly record struct MaintenanceSchedule(
    Periodicity Periodicity,
    int? CustomDays,
    int? CustomMonths,
    ScheduleMode Mode = ScheduleMode.AfterLastTime,
    int? AnchorDay = null,
    int? AnchorMonth = null,
    int? AnchorYear = null)
{
    public bool IsFixedDate => Mode == ScheduleMode.FixedDate;

    /// <summary>False for « Sans période » (<see cref="Periodicity.None"/>): such a type has no due date nor status.</summary>
    public bool HasPeriod => Periodicity != Periodicity.None;

    /// <summary>
    /// Months between two occurrences of the fixed-date grid (1, 3, 6, 12, 24, or <paramref name="customMonths"/> for
    /// Custom); null if the periodicity has no grid (None, or the legacy Custom interval in days).
    /// </summary>
    public static int? GridMonths(Periodicity periodicity, int? customMonths = null) => periodicity switch
    {
        Periodicity.Monthly => 1,
        Periodicity.Quarterly => 3,
        Periodicity.Semestrial => 6,
        Periodicity.Annual => 12,
        Periodicity.Biennial => 24,
        Periodicity.Custom when customMonths is >= 1 => customMonths,
        _ => null
    };

    /// <summary>
    /// True for the periodicities whose fixed-date grid needs the year of its first occurrence (the period is not a
    /// divisor of 12, so the month alone does not place the occurrences): Biennial and Custom.
    /// </summary>
    public static bool UsesAnchorYear(Periodicity periodicity) => periodicity is Periodicity.Biennial or Periodicity.Custom;

    /// <summary>R2: the next due date after a record made on <paramref name="lastDate"/>.</summary>
    public DateTime NextDue(DateTime lastDate)
    {
        EnsureHasPeriod();
        var date = ParisClock.AsDate(lastDate);
        return IsFixedDate ? NextDueOnGrid(date) : AfterPeriod(date);
    }

    /// <summary>Length in days of the period that follows a due date: the R1 « à venir » window is a share of it.</summary>
    public double PeriodDaysAfter(DateTime due)
    {
        EnsureHasPeriod();
        var day = due.Date;
        var next = IsFixedDate ? OccurrenceAfter(day) : AfterPeriod(day);
        return (next - day).TotalDays;
    }

    /// <summary>
    /// R2 without history, fixed-date mode: the first grid occurrence on or after the stored baseline — except a baseline
    /// that is the creation day itself (« Plus ancien »), which stays as is: already overdue.
    /// </summary>
    public DateTime NoHistoryDue(DateTime baseline, DateTime createdOn)
    {
        EnsureHasPeriod();
        var day = ParisClock.AsDate(baseline);
        return !IsFixedDate || day <= createdOn ? day : FirstOccurrenceOnOrAfter(day);
    }

    /// <summary>
    /// Validates the schedule as it will be stored (for an update: after merging with the existing values).
    /// « À date fixe » needs a periodicity with a grid (monthly to biennial, or Custom in months), an anchor day, an
    /// anchor month except for monthly, and an anchor year for biennial and Custom; « Après la dernière fois » carries
    /// no anchor. Throws <see cref="InvalidOperationException"/> (400).
    /// </summary>
    public static void Validate(
        Periodicity periodicity, int? customDays, int? customMonths, ScheduleMode mode, int? anchorDay, int? anchorMonth,
        int? anchorYear = null)
    {
        if (periodicity == Periodicity.None)
        {
            // « Sans période » carries nothing that belongs to a period: no interval, no calendar grid.
            if (customDays is not null || customMonths is not null)
                throw new InvalidOperationException("customDays and customMonths are not allowed when periodicity is None.");
            if (mode == ScheduleMode.FixedDate)
                throw new InvalidOperationException("scheduleMode FixedDate is not allowed when periodicity is None.");
            if (anchorDay is not null || anchorMonth is not null || anchorYear is not null)
                throw new InvalidOperationException("anchorDay, anchorMonth and anchorYear are not allowed when periodicity is None.");
            return;
        }

        if (mode == ScheduleMode.AfterLastTime)
        {
            if (anchorDay is not null || anchorMonth is not null || anchorYear is not null)
                throw new InvalidOperationException("anchorDay, anchorMonth and anchorYear are only allowed when scheduleMode is FixedDate.");
            return;
        }

        if (customDays is not null)
            throw new InvalidOperationException("customDays is not allowed when scheduleMode is FixedDate.");
        if (periodicity == Periodicity.Custom)
        {
            if (customMonths is null or < 1)
                throw new InvalidOperationException("customMonths (>= 1) is required for a Custom FixedDate type.");
        }
        else if (customMonths is not null)
            throw new InvalidOperationException("customMonths is only allowed for a Custom periodicity.");
        if (GridMonths(periodicity, customMonths) is null)
            throw new InvalidOperationException("scheduleMode FixedDate requires a periodicity with a calendar grid.");
        if (anchorDay is null or < 1 or > 31)
            throw new InvalidOperationException("anchorDay (1-31) is required when scheduleMode is FixedDate.");

        if (UsesAnchorYear(periodicity))
        {
            if (anchorYear is null or < 2000 or > 2100)
                throw new InvalidOperationException("anchorYear (2000-2100) is required for a Biennial or Custom FixedDate type.");
        }
        else if (anchorYear is not null)
            throw new InvalidOperationException("anchorYear is only allowed for a Biennial or Custom FixedDate type.");

        if (periodicity == Periodicity.Monthly)
        {
            if (anchorMonth is not null)
                throw new InvalidOperationException("anchorMonth is not allowed for a Monthly FixedDate type.");
            return;
        }

        if (anchorMonth is null or < 1 or > 12)
            throw new InvalidOperationException("anchorMonth (1-12) is required for every FixedDate type but Monthly.");
        // 29 February is accepted (brought back to the 28th in non-leap years); 30 and 31 February are not.
        if (anchorDay > DateTime.DaysInMonth(2024, anchorMonth.Value))
            throw new InvalidOperationException($"anchorDay {anchorDay} does not exist in month {anchorMonth}.");
    }

    private void EnsureHasPeriod()
    {
        if (!HasPeriod)
            throw new InvalidOperationException("A maintenance type without period (Periodicity.None) has no due date.");
    }

    private DateTime AfterPeriod(DateTime date) => Periodicity switch
    {
        Periodicity.Annual => date.AddYears(1),
        Periodicity.Biennial => date.AddYears(2),
        Periodicity.Semestrial => date.AddMonths(6),
        Periodicity.Quarterly => date.AddMonths(3),
        Periodicity.Monthly => date.AddMonths(1),
        Periodicity.Custom when CustomMonths.HasValue => date.AddMonths(CustomMonths.Value),
        Periodicity.Custom when CustomDays.HasValue => date.AddDays(CustomDays.Value),
        Periodicity.Custom => throw new ArgumentException(
            "customMonths or customDays is required when periodicity is Custom.", "customDays"),
        Periodicity.None => throw new InvalidOperationException(
            "A maintenance type without period (Periodicity.None) has no due date."),
        _ => date.AddYears(1) // unknown stored value (legacy): one year, as before — never reached by None
    };

    private DateTime NextDueOnGrid(DateTime date)
    {
        var previous = LastOccurrenceOnOrBefore(date);
        var next = OccurrenceAfter(date);
        // Nearest occurrence is covered; on a tie (strictly not closer), the upcoming one.
        var covered = (date - previous) < (next - date) ? previous : next;
        return OccurrenceAfter(covered);
    }

    // --- grid -------------------------------------------------------------------------------------------------

    private int Step => GridMonths(Periodicity, CustomMonths)
        ?? throw new InvalidOperationException($"No fixed-date grid for periodicity {Periodicity}.");

    // Occurrences sit on month indexes (year * 12 + month - 1) congruent to the anchor modulo the step. With an anchor
    // year the first occurrence itself is the reference (any step); without one the month alone places the grid, which
    // is exact for a step that divides 12 (an index gap is then a multiple of the step whatever the year).
    private int Phase => Periodicity == Periodicity.Monthly ? 0
        : AnchorYear is { } year ? (year * 12 + (AnchorMonth ?? 1) - 1) % Step
        : ((AnchorMonth ?? 1) - 1) % Step;

    private DateTime Occurrence(int monthIndex)
    {
        var year = monthIndex / 12;
        var month = monthIndex % 12 + 1;
        var day = Math.Min(AnchorDay ?? 1, DateTime.DaysInMonth(year, month));
        return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
    }

    private int MonthIndexOnOrBefore(DateTime date)
    {
        var index = date.Year * 12 + date.Month - 1;
        var gap = ((index - Phase) % Step + Step) % Step;
        return index - gap;
    }

    private DateTime LastOccurrenceOnOrBefore(DateTime date)
    {
        var occurrence = Occurrence(MonthIndexOnOrBefore(date));
        // The occurrence of the current grid month may fall after the date (e.g. the 15th when the date is the 10th).
        return occurrence <= date ? occurrence : Occurrence(MonthIndexOnOrBefore(date) - Step);
    }

    private DateTime OccurrenceAfter(DateTime date)
    {
        var occurrence = Occurrence(MonthIndexOnOrBefore(date));
        return occurrence > date ? occurrence : Occurrence(MonthIndexOnOrBefore(date) + Step);
    }

    private DateTime FirstOccurrenceOnOrAfter(DateTime date) => OccurrenceAfter(date.AddDays(-1));
}
