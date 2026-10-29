using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Maintenance;

public enum MaintenanceLocationType { Classroom = 1, Laboratory, Corridor, Restroom, Office, Other }
public enum MaintenanceNotificationKind { NewReport, StatusChanged, PublicNote }

// Unattached rows reserve generated blob keys before upload. They also persist compensation work.
public class MaintenanceReportPhoto
{
    public int Id { get; set; }
    public int? ReportId { get; set; }
    public MaintenanceReport? Report { get; set; }
    [MaxLength(100)] public string StorageKey { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool UploadCompleted { get; set; }
    public bool CleanupClaimed { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public class MaintenanceReportNote
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public MaintenanceReport Report { get; set; } = null!;
    [MaxLength(450)] public string AuthorUserId { get; set; } = "";
    public ApplicationUser Author { get; set; } = null!;
    [MaxLength(2000)] public string Content { get; set; } = "";
    public bool IsPublic { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid RequestId { get; set; }
}

public class MaintenanceStatusHistory
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public MaintenanceReport Report { get; set; } = null!;
    public MaintenanceStatus PreviousStatus { get; set; }
    public MaintenanceStatus NewStatus { get; set; }
    [MaxLength(450)] public string ChangedByUserId { get; set; } = "";
    public ApplicationUser ChangedBy { get; set; } = null!;
    public DateTime ChangedAtUtc { get; set; }
}

public class MaintenanceNotification
{
    public long Id { get; set; }
    [MaxLength(450)] public string RecipientUserId { get; set; } = "";
    public ApplicationUser Recipient { get; set; } = null!;
    public int ReportId { get; set; }
    public MaintenanceReport Report { get; set; } = null!;
    public MaintenanceNotificationKind Kind { get; set; }
    public MaintenanceStatus? Status { get; set; }
    public Guid EventId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}
