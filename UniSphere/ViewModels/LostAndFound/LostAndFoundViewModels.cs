using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using UniSphere.Models.LostAndFound;

namespace UniSphere.ViewModels.LostAndFound;

public class LostAndFoundForm
{
    public IFormFile? Image { get; set; }
    [MaxLength(2000)] public string? Description { get; set; }
    [Required, MaxLength(200), Display(Name = "Found location")]
    public string FoundLocation { get; set; } = "";
    [Range(1, int.MaxValue), Display(Name = "Security office")]
    public int SecurityOfficeId { get; set; }
    [Required, RegularExpression(@"^[0-9]{9}$", ErrorMessage = "Enter exactly 9 digits."), Display(Name = "Reporting student university number")]
    public string StudentUniversityNumber { get; set; } = "";
    [Required(ErrorMessage = "Choose Yes or No.")]
    public bool? IsUniversityCard { get; set; }
    public byte[]? RowVersion { get; set; }
    [BindNever] public int? Id { get; set; }
    [BindNever] public List<SelectListItem> Offices { get; set; } = [];
}

// Student projections include only permitted owner details, never the owner number or private paths.
public record LostAndFoundSummary(int Id, string? ImageUrl, bool IsUniversityCard, string? Description,
    string FoundLocation, string SecurityOffice, string StudentUniversityNumber,
    LostAndFoundStatus Status, DateTime CreatedAt, string? CardOwnerName, string? CardOwnerMajor, string? CardOwnerFaculty);

public class SecurityOfficeForm
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [BindNever] public List<SecurityOffice> Offices { get; set; } = [];
}
