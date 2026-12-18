using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Common;

/// <summary>
/// How a maintenance type's due dates are laid out: its interval in months and, for « À date fixe », the calendar grid.
/// Pure value object — the single place that turns « last record » into « next due date » (R2) and that knows the
/// length of the period after a due date (R1 window), for both schedule modes.
/// </summary>
/// <remarks>
/// <b>AfterLastTime</b> (default): due = last record + <see cref="IntervalMonths"/> calendar months.<br/>
/// <b>FixedDate</b>: due dates are the grid occurrences — the <see cref="AnchorDay"/> of every month (1 month) or of
/// every <see cref="IntervalMonths"/> months starting from <see cref="AnchorMonth"/>; when 12 is not a multiple of the
/// interval (24, 7…) the grid starts from the first occurrence (<see cref="AnchorDay"/> / <see cref="AnchorMonth"/> /
/// <see cref="AnchorYear"/>). A record covers the occurrence <i>nearest</i> to its
/// date (the upcoming one on a tie) and the due date is the occurrence after it: it never depends on how early or late
/// the record was made, beyond which occurrence it falls closest to. The day is recomputed for each occurrence
/// (<c>min(anchorDay, days in month)</c>), never chained with AddMonths, so an anchor on the 31st does not drift.
/// Mirrored client-side by <c>HouseFlow.Web.Rules.IntervalRules</c> (same cases in both unit test suites).<br/>
/// <b>IntervalMonths = null</b> (« Sans période »): no period, so no due date and no status — <see cref="NextDue"/>,
/// <see cref="PeriodDaysAfter"/> and <see cref="NoHistoryDue"/> throw; callers check <see cref="HasPeriod"/> first.
/// </remarks>
public readonly record struct MaintenanceSchedule(
    int? IntervalMonths,
    ScheduleMode Mode = ScheduleMode.AfterLastTime,
    int? AnchorDay = null,
    int? AnchorMonth = null,
    int? AnchorYear = null)
{
    public bool IsFixedDate => Mode == ScheduleMode.FixedDate;

    /// <summary>False for « Sans période » (<see cref="IntervalMonths"/> is null): such a type has no due date nor status.</summary>
    public bool HasPeriod => IntervalMonths is not null;

    /// <summary>
    /// True when the fixed-date grid of this interval needs the year of its first occurrence: 12 is not a multiple of
    /// the interval (24, 7…), so the month alone does not place the occurrences. Otherwise the year is meaningless.
    /// </summary>
    public static bool UsesAnchorYear(int intervalMonths) => 12 % intervalMonths != 0;

    /// <summary>The fixed-date grid of a monthly interval has no month; every other interval needs one.</summary>
    public static bool UsesAnchorMonth(int intervalMonths) => intervalMonths > 1;

    /// <summary>
    /// The anchor year as it is stored by a « À date fixe » type: dropped (null) when <paramref name="intervalMonths"/> makes
    /// it useless (12 is a multiple of it), so a client that sends one anyway is tolerated. Any other mode keeps the value as
    /// sent, for <see cref="Validate"/> to refuse it (so does an interval below 1: no modulo by zero here).
    /// </summary>
    public static int? NormalizeAnchorYear(int? intervalMonths, ScheduleMode mode, int? anchorYear) =>
        mode == ScheduleMode.FixedDate && intervalMonths is >= 1 and var n && !UsesAnchorYear(n) ? null : anchorYear;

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
    /// The interval is null or within 1..<see cref="Maintenance.MaxIntervalMonths"/>; without one nothing of a period is
    /// accepted. « À date fixe » needs an anchor day, an anchor month unless the interval is one month, and an anchor year
    /// when 12 is not a multiple of the interval (see <see cref="NormalizeAnchorYear"/> for the year dropped otherwise);
    /// « Après la dernière fois » carries no anchor. Throws <see cref="InvalidOperationException"/> (400).
    /// </summary>
    public static void Validate(
        int? intervalMonths, ScheduleMode mode, int? anchorDay, int? anchorMonth, int? anchorYear = null)
    {
        if (intervalMonths is not { } interval)
        {
            // « Sans période » carries nothing that belongs to a period: no calendar grid.
            if (mode == ScheduleMode.FixedDate)
                throw new InvalidOperationException("scheduleMode FixedDate is not allowed when intervalMonths is null.");
            if (anchorDay is not null || anchorMonth is not null || anchorYear is not null)
                throw new InvalidOperationException("anchorDay, anchorMonth and anchorYear are not allowed when intervalMonths is null.");
            return;
        }

        if (interval is < 1 or > Maintenance.MaxIntervalMonths)
            throw new InvalidOperationException($"intervalMonths must be between 1 and {Maintenance.MaxIntervalMonths}.");

        if (mode == ScheduleMode.AfterLastTime)
        {
            if (anchorDay is not null || anchorMonth is not null || anchorYear is not null)
                throw new InvalidOperationException("anchorDay, anchorMonth and anchorYear are only allowed when scheduleMode is FixedDate.");
            return;
        }

        if (anchorDay is null or < 1 or > 31)
            throw new InvalidOperationException("anchorDay (1-31) is required when scheduleMode is FixedDate.");

        if (UsesAnchorYear(interval))
        {
            if (anchorYear is null or < 2000 or > 2100)
                throw new InvalidOperationException("anchorYear (2000-2100) is required for a FixedDate type whose interval does not divide 12 months.");
        }
        else if (anchorYear is not null)
            throw new InvalidOperationException("anchorYear is only allowed for a FixedDate type whose interval does not divide 12 months.");

        if (!UsesAnchorMonth(interval))
        {
            if (anchorMonth is not null)
                throw new InvalidOperationException("anchorMonth is not allowed for a one-month FixedDate type.");
            return;
        }

        if (anchorMonth is null or < 1 or > 12)
            throw new InvalidOperationException("anchorMonth (1-12) is required for a FixedDate type whose interval is longer than one month.");
        // 29 February is accepted (brought back to the 28th in non-leap years); 30 and 31 February are not.
        if (anchorDay > DateTime.DaysInMonth(2024, anchorMonth.Value))
            throw new InvalidOperationException($"anchorDay {anchorDay} does not exist in month {anchorMonth}.");
    }

    private void EnsureHasPeriod()
    {
        if (!HasPeriod)
            throw new InvalidOperationException("A maintenance type without period (IntervalMonths = null) has no due date.");
    }

    private DateTime AfterPeriod(DateTime date) => date.AddMonths(Step);

    private DateTime NextDueOnGrid(DateTime date)
    {
        var previous = LastOccurrenceOnOrBefore(date);
        var next = OccurrenceAfter(date);
        // Nearest occurrence is covered; on a tie (strictly not closer), the upcoming one.
        var covered = (date - previous) < (next - date) ? previous : next;
        return OccurrenceAfter(covered);
    }

    // --- grid -------------------------------------------------------------------------------------------------

    private int Step => IntervalMonths
        ?? throw new InvalidOperationException("No fixed-date grid without an interval (IntervalMonths = null).");

    // Occurrences sit on month indexes (year * 12 + month - 1) congruent to the anchor modulo the step. With an anchor
    // year the first occurrence itself is the reference (any step); without one the month alone places the grid, which
    // is exact for a step that divides 12 (an index gap is then a multiple of the step whatever the year).
    private int Phase => Step == 1 ? 0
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
