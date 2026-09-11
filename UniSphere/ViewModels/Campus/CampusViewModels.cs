using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using UniSphere.Models.Campus;

namespace UniSphere.ViewModels.Campus;

public class BuildingFormViewModel : IValidatableObject
{
    public bool OfficialNameConfirmed { get; set; } = true;
    [Required, RegularExpression("^(Academic|Administration|Student Services|Health|Sports|Food|Transportation|Other)$")]
    public string Category { get; set; } = "Other";
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [StringLength(2000)] public string? Description { get; set; }
    [Range(-90.0, 90.0)] public double? Latitude { get; set; }
    [Range(-180.0, 180.0)] public double? Longitude { get; set; }
    [Display(Name = "Building image path"), StringLength(500), RegularExpression(@"^/(?!/)[^\s\\]*$", ErrorMessage = "Use a local image path beginning with /.")]
    public string? ImagePath { get; set; }
    [Display(Name = "Building image")] public IFormFile? ImageUpload { get; set; }
    public bool IsActive { get; set; } = true;
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Code ?? "").IndexOfAny([',', '/', '،', '·', ';']) >= 0)
            yield return new ValidationResult("Enter one primary code. Manage additional codes separately.", new[] { nameof(Code) });
        if (Latitude.HasValue != Longitude.HasValue)
            yield return new ValidationResult("Provide both latitude and longitude, or leave both empty.", new[] { nameof(Latitude), nameof(Longitude) });
    }
}

public class FloorFormViewModel
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    [Display(Name = "Floor number")] public int FloorNumber { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Display(Name = "Floor plan image path"), StringLength(500), RegularExpression(@"^/(?!/)[^\s\\]*$", ErrorMessage = "Use a local image path beginning with /.")]
    public string? FloorPlanImagePath { get; set; }
    [Display(Name = "Floor plan image")] public IFormFile? ImageUpload { get; set; }
    public bool IsActive { get; set; } = true;
}

public class RoomFormViewModel
{
    public int Id { get; set; }
    public int FloorId { get; set; }
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    public string FloorName { get; set; } = "";
    [Required, StringLength(30), Display(Name = "Room number")] public string RoomNumber { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [EnumDataType(typeof(RoomType)), Display(Name = "Room type")] public RoomType RoomType { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class CampusSearchViewModel
{
    public CampusMapViewModel Map => CampusMapViewModel.FromBuildings(Buildings);
    public string? SearchMessage { get; set; }
    public IReadOnlyList<Building> MatchingBuildings { get; set; } = Array.Empty<Building>();
    public string? Search { get; set; }
    public int? BuildingId { get; set; }
    public IReadOnlyList<Building> Buildings { get; set; } = Array.Empty<Building>();
    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();
    public int Page { get; set; } = 1;
    public bool HasMore { get; set; }
}

public class CampusManagementViewModel
{
    public IReadOnlyList<Building> Buildings { get; set; } = Array.Empty<Building>();
}

public class BuildingDetailsViewModel
{
    public CampusMapViewModel Map => CampusMapViewModel.FromBuildings(new[] { Building });
    public Building Building { get; set; } = null!;
    public int ActiveRoomCount { get; set; }
    public IReadOnlyList<RoomType> AvailableFacilities { get; set; } = Array.Empty<RoomType>();
}

public class FloorDetailsViewModel
{
    public Floor Floor { get; set; } = null!;
    public string? Search { get; set; }
    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();
    public FloorPlanViewModel Plan { get; set; } = new();
    public IReadOnlyList<NavigationEdge> Edges { get; set; } = Array.Empty<NavigationEdge>();
}

public class RoomDetailsViewModel
{
    public CampusMapViewModel Map => CampusMapViewModel.FromBuildings(new[] { Room.Floor.Building });
    public Room Room { get; set; } = null!;
    public int? NavigationNodeId { get; set; }
}

public class FloorPlanViewModel
{
    public int FloorId { get; set; }
    public string Title { get; set; } = "";
    public string? ImagePath { get; set; }
    public int? SelectedNodeId { get; set; }
    public IReadOnlyList<NavigationPointViewModel> Nodes { get; set; } = Array.Empty<NavigationPointViewModel>();
    public IEnumerable<NavigationPointViewModel> StartingPoints => Nodes.Where(n => n.NodeType is not (NodeType.Hallway or NodeType.Exit));
    public IEnumerable<NavigationPointViewModel> Destinations => Nodes.Where(n => n.NodeType == NodeType.Room);
}

public class CampusMapViewModel
{
    public IReadOnlyList<BuildingMarkerViewModel> Markers { get; init; } = Array.Empty<BuildingMarkerViewModel>();
    public static CampusMapViewModel FromBuildings(IEnumerable<Building> buildings) => new()
    {
        Markers = buildings.Where(b => b.IsActive && b.Latitude is >= -90 and <= 90 && b.Longitude is >= -180 and <= 180)
            .Select(b => new BuildingMarkerViewModel(b.Id, b.Name, b.Code, b.Description.Length > 180 ? b.Description[..180] + "..." : b.Description, b.Latitude!.Value, b.Longitude!.Value)).ToList()
    };
}

public record BuildingMarkerViewModel(int Id, string Name, string Code, string Description, double Latitude, double Longitude);

public class NavigationPointViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public NodeType NodeType { get; set; }
    public int? RoomId { get; set; }
    public string? RoomNumber { get; set; }
    public string? RoomName { get; set; }
    public string Label => RoomNumber == null ? Name : $"{RoomNumber} - {RoomName}";
}

public class NavigationPointFormViewModel
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int FloorId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, Range(0.0, 1.0)] public double? X { get; set; }
    [Required, Range(0.0, 1.0)] public double? Y { get; set; }
    [EnumDataType(typeof(NodeType)), Display(Name = "Point type")] public NodeType NodeType { get; set; }
    [Display(Name = "Associated room")] public int? RoomId { get; set; }
    [BindNever] public Floor? Floor { get; set; }
    [BindNever] public IReadOnlyList<SelectListItem> Rooms { get; set; } = Array.Empty<SelectListItem>();
}

public class NavigationEdgeFormViewModel : IValidatableObject
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int FloorId { get; set; }
    [Range(1, int.MaxValue), Display(Name = "From point")] public int FromNodeId { get; set; }
    [Range(1, int.MaxValue), Display(Name = "To point")] public int ToNodeId { get; set; }
    [Range(0.001, 1000000), Display(Name = "Distance (meters)")] public double Distance { get; set; } = 1;
    [Display(Name = "Accessible connection")] public bool IsAccessible { get; set; } = true;
    [BindNever] public Floor? Floor { get; set; }
    [BindNever] public IReadOnlyList<SelectListItem> Nodes { get; set; } = Array.Empty<SelectListItem>();
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FromNodeId == ToNodeId) yield return new ValidationResult("Choose two different points.", new[] { nameof(ToNodeId) });
        if (!double.IsFinite(Distance)) yield return new ValidationResult("Enter a finite positive distance.", new[] { nameof(Distance) });
    }
}

public class FloorRouteRequest
{
    [Range(1, int.MaxValue)] public int FloorId { get; set; }
    [Range(1, int.MaxValue)] public int StartNodeId { get; set; }
    [Range(1, int.MaxValue)] public int DestinationNodeId { get; set; }
    public bool Accessible { get; set; }
}

public static class CampusLabels
{
    public static string RoomTypeName(RoomType type) => System.Text.RegularExpressions.Regex.Replace(type.ToString(), "([a-z])([A-Z])", "$1 $2");
}
