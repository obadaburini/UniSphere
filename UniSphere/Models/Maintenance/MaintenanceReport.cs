using System.ComponentModel.DataAnnotations;
using UniSphere.Models.Campus;

namespace UniSphere.Models.Maintenance;

public enum MaintenanceCategory
{
    AirConditioning = 1, ElectricityLighting, ClassroomEquipment, Plumbing, InternetNetwork, Other
}

public enum MaintenanceStatus { Pending, InProgress, Resolved }

public class MaintenanceReport
{
    public int Id { get; set; }
    [Required, MaxLength(450)] public string ReporterUserId { get; set; } = "";
    public ApplicationUser ReporterUser { get; set; } = null!;
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    [MaxLength(30)] public string? Section { get; set; }
    [MaxLength(60)] public string? Floor { get; set; }
    public MaintenanceLocationType? LocationType { get; set; }
    [MaxLength(250)] public string? LocationKey { get; set; }
    public Guid? SubmissionId { get; set; }
    public ICollection<MaintenanceReportPhoto> Photos { get; set; } = new List<MaintenanceReportPhoto>();
    public ICollection<MaintenanceReportNote> Notes { get; set; } = new List<MaintenanceReportNote>();
    public ICollection<MaintenanceStatusHistory> History { get; set; } = new List<MaintenanceStatusHistory>();
    [MaxLength(100)] public string? RoomNumber { get; set; }
    public MaintenanceCategory Category { get; set; }
    [Required, MaxLength(2000)] public string Description { get; set; } = "";
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
