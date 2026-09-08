using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

public class CampusPlanService(ApplicationDbContext context)
{
    public async Task<FloorPlanViewModel> LoadAsync(Floor floor, int? selectedNodeId = null, bool includeInactiveRooms = false)
    {
        var nodes = await context.NavigationNodes.AsNoTracking()
            .Where(n => n.FloorId == floor.Id && (includeInactiveRooms || n.Room == null || n.Room.IsActive))
            .OrderBy(n => n.Name)
            .Select(n => new NavigationPointViewModel
            {
                Id = n.Id, Name = n.Name, X = n.X, Y = n.Y, NodeType = n.NodeType, RoomId = n.RoomId,
                RoomNumber = n.Room == null ? null : n.Room.RoomNumber, RoomName = n.Room == null ? null : n.Room.Name
            }).ToListAsync();
        return new FloorPlanViewModel
        {
            FloorId = floor.Id, Title = $"{floor.Building.Name} - {floor.Name}", ImagePath = floor.FloorPlanImagePath,
            Nodes = nodes, SelectedNodeId = nodes.Any(n => n.Id == selectedNodeId) ? selectedNodeId : null
        };
    }
}
