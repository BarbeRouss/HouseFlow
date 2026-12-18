namespace HouseFlow.Core.Entities;

public class Intervention
{
    public Guid Id { get; set; }
    public DateTime Date { get; set; }
    public decimal? Cost { get; set; }
    public string? Provider { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public Guid MaintenanceId { get; set; }
    public Maintenance? Maintenance { get; set; }
}
