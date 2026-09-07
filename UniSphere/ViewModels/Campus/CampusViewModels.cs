using System.ComponentModel.DataAnnotations;
using UniSphere.Models.Campus;

namespace UniSphere.ViewModels.Campus;

public class BuildingFormViewModel : IValidatableObject
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [StringLength(2000)] public string? Description { get; set; }
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
    [Display(Name = "Building image path"), StringLength(500), RegularExpression(@"^/(?!/)[^\s\\]*$", ErrorMessage = "Use a local image path beginning with /.")]
    public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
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
    public Building Building { get; set; } = null!;
}

public class FloorDetailsViewModel
{
    public Floor Floor { get; set; } = null!;
    public string? Search { get; set; }
    public IReadOnlyList<Room> Rooms { get; set; } = Array.Empty<Room>();
}

public class RoomDetailsViewModel
{
    public Room Room { get; set; } = null!;
}

public static class CampusLabels
{
    public static string RoomTypeName(RoomType type) => System.Text.RegularExpressions.Regex.Replace(type.ToString(), "([a-z])([A-Z])", "$1 $2");
}
