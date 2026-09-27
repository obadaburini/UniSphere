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

public class CampusManagementViewModel
{
    public IReadOnlyList<Building> Buildings { get; set; } = Array.Empty<Building>();
}

public class BuildingDetailsViewModel
{
    public CampusMapViewModel Map => CampusMapViewModel.FromBuildings(new[] { Building });
    public Building Building { get; set; } = null!;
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
