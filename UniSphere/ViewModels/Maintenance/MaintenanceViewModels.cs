using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using UniSphere.Models.Maintenance;

namespace UniSphere.ViewModels.Maintenance;

public class MaintenanceCreateViewModel
{
    [StringLength(60), Display(Name = "Floor")] public string? Floor { get; set; }
    [EnumDataType(typeof(MaintenanceLocationType)), Display(Name = "Location type")] public MaintenanceLocationType? LocationType { get; set; }
    public Guid? SubmissionId { get; set; }
    public bool ConfirmSimilar { get; set; }
    // Files are optional and are validated by MaintenancePhotoStorage before saving.
    [Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever]
    public List<IFormFile> Photos { get; set; } = [];
    [BindNever] public bool HasSimilar { get; set; }
    [Required, EnumDataType(typeof(MaintenanceCategory)), Display(Name = "Issue Type")]
    public MaintenanceCategory? Category { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Select a valid building."), Display(Name = "Building")]
    public int BuildingId { get; set; }
    [StringLength(100), Display(Name = "Room / Location")]
    public string? RoomNumber { get; set; }
    [Required(ErrorMessage = "Describe the maintenance issue."), StringLength(2000), Display(Name = "Issue description")]
    public string Description { get; set; } = "";
    [BindNever] public List<SelectListItem> Buildings { get; set; } = [];
}

public class MaintenanceEditViewModel
{
    public int Id { get; set; }
    [Required, MinLength(8), MaxLength(8)] public byte[] RowVersion { get; set; } = [];
    [Required, EnumDataType(typeof(MaintenanceCategory)), Display(Name = "Issue Type")]
    public MaintenanceCategory? Category { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Select a valid building."), Display(Name = "Building")]
    public int BuildingId { get; set; }
    [StringLength(60), Display(Name = "Floor")] public string? Floor { get; set; }
    [EnumDataType(typeof(MaintenanceLocationType)), Display(Name = "Location type")] public MaintenanceLocationType? LocationType { get; set; }
    [StringLength(100), Display(Name = "Room / Location")] public string? RoomNumber { get; set; }
    [Required(ErrorMessage = "Describe the maintenance issue."), StringLength(2000), Display(Name = "Issue description")]
    public string Description { get; set; } = "";
    [BindNever] public List<SelectListItem> Buildings { get; set; } = [];
}

public class MaintenanceStatusViewModel
{
    [Required, EnumDataType(typeof(MaintenanceStatus)), Display(Name = "Status")]
    public MaintenanceStatus? Status { get; set; }
    [Required, MinLength(8), MaxLength(8)] public byte[]? RowVersion { get; set; }
}

public class MaintenanceDetailsViewModel
{
    public string? Floor { get; set; }
    public MaintenanceLocationType? LocationType { get; set; }
    public List<int> PhotoIds { get; set; } = [];
    public List<MaintenanceTimelineEntry> Timeline { get; set; } = [];
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    public string? RoomNumber { get; set; }
    public MaintenanceCategory Category { get; set; }
    public string Description { get; set; } = "";
    public MaintenanceStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public string? ReporterName { get; set; }
    public string? ReporterEmail { get; set; }
}

public class MaintenanceAdminDetailsViewModel : MaintenanceStatusViewModel
{
    public MaintenanceDetailsViewModel Report { get; set; } = new();
    public MaintenanceNoteViewModel Note { get; set; } = new() { RequestId = Guid.NewGuid() };
}

public class MaintenanceNoteViewModel
{
    [Required(ErrorMessage = "Enter a maintenance note."), StringLength(2000), Display(Name = "Note")]
    public string Content { get; set; } = "";
    public bool IsPublic { get; set; }
    [Required] public Guid? RequestId { get; set; }
    [Required, MinLength(8), MaxLength(8)] public byte[]? RowVersion { get; set; }
}

public record MaintenanceTimelineEntry(DateTime AtUtc, string Kind, string? Content, bool IsPublic,
    MaintenanceStatus? PreviousStatus, MaintenanceStatus? NewStatus, string? Author);

public record MaintenanceNotificationViewModel(long Id, int ReportId, string BuildingName, MaintenanceNotificationKind Kind,
    MaintenanceStatus? Status, DateTime CreatedAtUtc, bool IsRead);

public class MaintenanceListViewModel
{
    public List<MaintenanceDetailsViewModel> Reports { get; set; } = [];
    public int Page { get; set; } = 1;
    public bool HasNextPage { get; set; }
    public bool ShowReporter { get; set; }
    public MaintenanceStatus? StatusFilter { get; set; }
    public MaintenanceCategory? CategoryFilter { get; set; }
    public string? Search { get; set; }
}

public static class MaintenanceLabels
{
    public static string Category(MaintenanceCategory category) => category switch
    {
        MaintenanceCategory.AirConditioning => "Air Conditioning",
        MaintenanceCategory.ElectricityLighting => "Electricity / Lighting",
        MaintenanceCategory.ClassroomEquipment => "Classroom Equipment",
        MaintenanceCategory.Plumbing => "Plumbing",
        MaintenanceCategory.InternetNetwork => "Internet / Network",
        _ => "Other"
    };
    public static string Status(MaintenanceStatus status) => status == MaintenanceStatus.InProgress ? "In progress" : status.ToString();
}
