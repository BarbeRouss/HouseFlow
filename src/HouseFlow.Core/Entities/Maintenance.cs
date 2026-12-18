namespace HouseFlow.Core.Entities;

public class Maintenance
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Upper bound of <see cref="IntervalMonths"/> (10 years).</summary>
    public const int MaxIntervalMonths = 120;

    /// <summary>
    /// Number of calendar months between two due dates (1, 3, 6, 12, 24 or any n up to <see cref="MaxIntervalMonths"/>).
    /// Null = « Sans période »: a one-off intervention with no rhythm — no due date, no status (R1/R2 do not apply).
    /// The labels of the UI (« 1 an », « Autre : 7 mois »…) are only a presentation of this number.
    /// </summary>
    public int? IntervalMonths { get; set; }

    /// <summary>
    /// How the next due date is derived: « Après la dernière fois » (last record + period, the default) or
    /// « À date fixe » (a calendar grid defined by <see cref="AnchorDay"/> / <see cref="AnchorMonth"/> / <see cref="AnchorYear"/>).
    /// </summary>
    public ScheduleMode ScheduleMode { get; set; } = ScheduleMode.AfterLastTime;

    /// <summary>Day of the month (1-31) of the fixed-date grid; null in <see cref="ScheduleMode.AfterLastTime"/>.</summary>
    public int? AnchorDay { get; set; }

    /// <summary>
    /// Month (1-12) of the fixed-date grid for every interval but one month (the grid then repeats every
    /// <see cref="IntervalMonths"/> months from it); null for a monthly interval and in <see cref="ScheduleMode.AfterLastTime"/>.
    /// </summary>
    public int? AnchorMonth { get; set; }

    /// <summary>
    /// Year (2000-2100) of the first occurrence of the fixed-date grid, only when 12 is not a multiple of
    /// <see cref="IntervalMonths"/> (24, 7…): it fixes which years the occurrences fall in (« every 2 years from 2027 »
    /// is not « from 2028 »). Null for the other intervals (the month alone places the grid) and in
    /// <see cref="ScheduleMode.AfterLastTime"/>.
    /// </summary>
    public int? AnchorYear { get; set; }

    /// <summary>
    /// R2 — due date applied while the type has no maintenance record: the creation date for
    /// « Plus ancien », creation date + 30 days for « Je ne sais pas ». A calendar day: no time, no time
    /// zone (column of type <c>date</c>). Null for rows created before this column existed: the
    /// « Je ne sais pas » rule (CreatedAt + 30 days) then applies.
    /// </summary>
    public DateOnly? BaselineDueDate { get; set; }

    /// <summary>
    /// Free-text memo (max 2000 characters) for the next occurrence of this maintenance — « penser à acheter un
    /// nouveau filtre ». Owned by the type and never cleared when a record is logged; not the intervention
    /// notes (<see cref="Intervention.Notes"/>), which document a past occurrence. Null = no memo.
    /// </summary>
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public Guid DeviceId { get; set; }
    public Device? Device { get; set; }
    public ICollection<Intervention> Interventions { get; set; } = new List<Intervention>();
}

public enum ScheduleMode
{
    /// <summary>« Après la dernière fois »: due date = last record + period (default, the historical behaviour).</summary>
    AfterLastTime = 0,

    /// <summary>« À date fixe »: due dates sit on a calendar grid (e.g. the 1st of every month), whatever the real date of the last record.</summary>
    FixedDate = 1
}
