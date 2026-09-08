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
