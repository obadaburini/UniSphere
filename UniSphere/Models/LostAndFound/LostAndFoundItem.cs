using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.LostAndFound;

public enum LostAndFoundStatus { Available, Delivered }

public class LostAndFoundItem
{
    public int Id { get; set; }
    [Required, MaxLength(160)] public string ImagePath { get; set; } = "";
    [MaxLength(2000)] public string? Description { get; set; }
    [Required, MaxLength(200)] public string FoundLocation { get; set; } = "";
    public int? SecurityOfficeId { get; set; }
    public SecurityOffice? SecurityOffice { get; set; }
    [Required] public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
    [Required, MaxLength(254)] public string StudentUniversityNumber { get; set; } = "";
    public LostAndFoundStatus Status { get; set; }
    public bool IsUniversityCard { get; set; }
    [MaxLength(200)] public string? CardOwnerName { get; set; }
    [MaxLength(9)] public string? CardOwnerUniversityNumber { get; set; }
    [MaxLength(200)] public string? CardOwnerMajor { get; set; }
    [MaxLength(200)] public string? CardOwnerFaculty { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public class SecurityOffice
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    // Existing offices retain their identity; an administrator must locate them before activation.
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    [MaxLength(60)] public string? RoomCode { get; set; }
    [MaxLength(150)] public string? Faculty { get; set; }
    public bool IsActive { get; set; }
    public ICollection<LostAndFoundItem> Items { get; set; } = new List<LostAndFoundItem>();
}
