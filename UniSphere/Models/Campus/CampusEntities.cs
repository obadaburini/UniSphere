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
    public ICollection<Floor> Floors { get; set; } = new List<Floor>();
    [StringLength(60)] public string? ReferenceKey { get; set; }
    public bool OfficialNameConfirmed { get; set; } = true;
    [Required, StringLength(40)] public string Category { get; set; } = "Other";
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

public class Floor
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    public int FloorNumber { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(500)] public string? FloorPlanImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<NavigationNode> NavigationNodes { get; set; } = new List<NavigationNode>();
}

public enum RoomType
{
    [Display(Name = "Lecture Hall")] LectureHall,
    Classroom, Laboratory,
    [Display(Name = "Professor Office")] ProfessorOffice,
    [Display(Name = "Administration Office")] AdministrationOffice,
    Library, Cafeteria, Clinic, Restroom,
    [Display(Name = "Prayer Room")] PrayerRoom, Other
}

public class Room
{
    public int Id { get; set; }
    public int FloorId { get; set; }
    public Floor Floor { get; set; } = null!;
    [Required, StringLength(30)] public string RoomNumber { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [EnumDataType(typeof(RoomType))] public RoomType RoomType { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public enum NodeType { Entrance, Hallway, Junction, Room, Stairs, Elevator, Exit }

public class NavigationNode
{
    public int Id { get; set; }
    public int FloorId { get; set; }
    public Floor Floor { get; set; } = null!;
    [Required, StringLength(150)] public string Name { get; set; } = "";
    // Normalized coordinates: (0,0) is top-left; (1,1) is bottom-right.
    [Range(0.0, 1.0)] public double X { get; set; }
    [Range(0.0, 1.0)] public double Y { get; set; }
    public NodeType NodeType { get; set; }
    public int? RoomId { get; set; }
    public Room? Room { get; set; }
}

public class NavigationEdge
{
    public int Id { get; set; }
    public int FromNodeId { get; set; }
    public NavigationNode FromNode { get; set; } = null!;
    public int ToNodeId { get; set; }
    public NavigationNode ToNode { get; set; } = null!;
    [Range(0, double.MaxValue)] public double Distance { get; set; }
    public bool IsAccessible { get; set; } = true;
}
