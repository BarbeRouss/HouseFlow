namespace HouseFlow.Core.Entities;

public class MaintenanceType
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Periodicity Periodicity { get; set; }
    /// <summary>Legacy custom interval in days (Periodicity = Custom). Mutually exclusive with <see cref="CustomMonths"/>.</summary>
    public int? CustomDays { get; set; }

    /// <summary>Custom interval in calendar months (Periodicity = Custom) — « Tous les n mois / ans » (n ans = 12n mois).</summary>
    public int? CustomMonths { get; set; }

    /// <summary>
    /// How the next due date is derived: « Après la dernière fois » (last record + period, the default) or
    /// « À date fixe » (a calendar grid defined by <see cref="AnchorDay"/> / <see cref="AnchorMonth"/> / <see cref="AnchorYear"/>).
    /// </summary>
    public ScheduleMode ScheduleMode { get; set; } = ScheduleMode.AfterLastTime;

    /// <summary>Day of the month (1-31) of the fixed-date grid; null in <see cref="ScheduleMode.AfterLastTime"/>.</summary>
    public int? AnchorDay { get; set; }

    /// <summary>
    /// Month (1-12) of the fixed-date grid for every periodicity but monthly (the grid then repeats every 3, 6, 12 or
    /// 24 months, or every <see cref="CustomMonths"/>, from it); null for monthly and in <see cref="ScheduleMode.AfterLastTime"/>.
    /// </summary>
    public int? AnchorMonth { get; set; }

    /// <summary>
    /// Year (2000-2100) of the first occurrence of the fixed-date grid, for biennial and custom types: it fixes
    /// which years the occurrences fall in (« every 2 years from 2027 » is not « from 2028 »). Null for the other
    /// periodicities and in <see cref="ScheduleMode.AfterLastTime"/>.
    /// </summary>
    public int? AnchorYear { get; set; }

    /// <summary>
    /// R2 — due date applied while the type has no maintenance record: the creation date for
    /// « Plus ancien », creation date + 30 days for « Je ne sais pas ». Stored as the UTC midnight of
    /// the Europe/Paris calendar date. Null for rows created before this column existed: the
    /// « Je ne sais pas » rule (CreatedAt + 30 days) then applies.
    /// </summary>
    public DateTime? BaselineDueDate { get; set; }

    /// <summary>
    /// Free-text memo (max 2000 characters) for the next occurrence of this maintenance — « penser à acheter un
    /// nouveau filtre ». Owned by the type and never cleared when a record is logged; not the intervention
    /// notes (<see cref="MaintenanceInstance.Notes"/>), which document a past occurrence. Null = no memo.
    /// </summary>
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public Guid DeviceId { get; set; }
    public Device? Device { get; set; }
    public ICollection<MaintenanceInstance> MaintenanceInstances { get; set; } = new List<MaintenanceInstance>();
}

public enum Periodicity
{
    Annual,
    Semestrial,
    Quarterly,
    Monthly,
    Custom,
    // Appended (stored as int): 24 months.
    Biennial,
    // Appended (stored as int = 6): « Sans période » — a one-off intervention with no rhythm: no due date, no status
    // (R1/R2 do not apply). Every switch on Periodicity must handle it explicitly, never fall into a default.
    None
}

public enum ScheduleMode
{
    /// <summary>« Après la dernière fois »: due date = last record + period (default, the historical behaviour).</summary>
    AfterLastTime = 0,

    /// <summary>« À date fixe »: due dates sit on a calendar grid (e.g. the 1st of every month), whatever the real date of the last record.</summary>
    FixedDate = 1
}
