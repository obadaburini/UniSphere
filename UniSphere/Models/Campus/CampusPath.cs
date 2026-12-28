namespace UniSphere.Models.Campus;

public class CampusNode
{
    public int Id { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CampusEdge
{
    public int Id { get; set; }
    public int StartNodeId { get; set; }
    public int EndNodeId { get; set; }
    public CampusNode StartNode { get; set; } = null!;
    public CampusNode EndNode { get; set; } = null!;
    public bool IsStairs { get; set; } = false;
    public double DistanceMeters { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// Entrance coordinates come from its explicit walking-graph node.
public class CampusEntrance
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building Building { get; set; } = null!;
    [System.ComponentModel.DataAnnotations.StringLength(150)]
    public string? Name { get; set; }
    public int CampusNodeId { get; set; }
    public CampusNode CampusNode { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public ICollection<CampusEntranceSection> Sections { get; set; } = new List<CampusEntranceSection>();
}

// An entrance can serve several explicit building codes. Empty means unverified/general.
public class CampusEntranceSection
{
    public int CampusEntranceId { get; set; }
    public CampusEntrance CampusEntrance { get; set; } = null!;
    [System.ComponentModel.DataAnnotations.StringLength(30)]
    public string Code { get; set; } = "";
}
