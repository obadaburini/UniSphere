using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Campus;

public class Building
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [StringLength(2000)] public string Description { get; set; } = "";
    [Range(-90.0, 90.0)] public double? Latitude { get; set; }
    [Range(-180.0, 180.0)] public double? Longitude { get; set; }
    [StringLength(500)] public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [StringLength(60)] public string? ReferenceKey { get; set; }
    public bool OfficialNameConfirmed { get; set; } = true;
    [Required, StringLength(40), CampusCategory] public string Category { get; set; } = "Other";
    public ICollection<BuildingCode> AdditionalCodes { get; set; } = new List<BuildingCode>();
    public ICollection<BuildingContent> Contents { get; set; } = new List<BuildingContent>();
    public ICollection<BuildingAlias> Aliases { get; set; } = new List<BuildingAlias>();
    public IEnumerable<string> DisplayCodes => new[] { Code }.Concat(AdditionalCodes.Where(c => c.IsActive).Select(c => c.Value));
}

public class BuildingCode
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    [Required, StringLength(30)] public string Value { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [StringLength(80)] public string? SeedKey { get; set; }
}

public enum BuildingContentType { Faculty, College, Administration, StudentService, Facility, Other }
public class BuildingContent
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public BuildingContentType Type { get; set; }
    public bool IsActive { get; set; } = true;
    [StringLength(80)] public string? SeedKey { get; set; }
}

public class BuildingAlias
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    [StringLength(80)] public string? SeedKey { get; set; }
}

// Retains intentional Admin deletions so startup seeding does not recreate them.
public class CampusSeedExclusion
{
    [Key, StringLength(160)] public string Key { get; set; } = "";
}
