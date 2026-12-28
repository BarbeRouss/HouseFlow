namespace HouseFlow.Core.Entities;

public class Device
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public required string Type { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    /// <summary>Calendar day: no time, no time zone (column of type <c>date</c>).</summary>
    public DateOnly? InstallDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// When the device was archived (UTC); null = active. An archived device keeps its history but leaves the lists, the
    /// statuses, the counters and the score, and refuses every write (409) until it is unarchived or deleted.
    /// </summary>
    public DateTime? ArchivedAt { get; set; }

    public bool IsArchived => ArchivedAt != null;

    // Navigation properties
    public Guid HouseId { get; set; }
    public House? House { get; set; }
    public ICollection<Maintenance> Maintenances { get; set; } = new List<Maintenance>();
}
