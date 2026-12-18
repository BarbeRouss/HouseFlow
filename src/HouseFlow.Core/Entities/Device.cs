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

    // Navigation properties
    public Guid HouseId { get; set; }
    public House? House { get; set; }
    public ICollection<Maintenance> Maintenances { get; set; } = new List<Maintenance>();
}
