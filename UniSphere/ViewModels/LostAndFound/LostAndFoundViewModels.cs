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
    [BindNever] public string StudentUniversityNumber { get; set; } = "";
    [BindNever] public string? UploaderName { get; set; }
    [BindNever] public string? UploaderEmail { get; set; }
    public string? ReviewToken { get; set; }
    [BindNever] public bool ReviewReady { get; set; }
    public bool ConfirmOwner { get; set; }
    [MaxLength(200)] public string? CardOwnerName { get; set; }
    [MaxLength(9)] public string? CardOwnerUniversityNumber { get; set; }
    [MaxLength(200)] public string? CardOwnerMajor { get; set; }
    [MaxLength(200)] public string? CardOwnerFaculty { get; set; }
    [Required(ErrorMessage = "Choose Yes or No.")]
    public bool? IsUniversityCard { get; set; }
    public byte[]? RowVersion { get; set; }
    [BindNever] public int? Id { get; set; }
    [BindNever] public List<SelectListItem> Offices { get; set; } = [];
}

// Student projections exclude both university numbers, private paths, and reporter identity.
public record LostAndFoundSummary(int Id, string? ImageUrl, bool IsUniversityCard, string? Description,
    string FoundLocation, string SecurityOffice, bool IsOwner,
    LostAndFoundStatus Status, DateTime CreatedAt, string? CardOwnerName, string? CardOwnerMajor, string? CardOwnerFaculty);

public class SecurityOfficeForm
{
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [BindNever] public List<SecurityOffice> Offices { get; set; } = [];
}
