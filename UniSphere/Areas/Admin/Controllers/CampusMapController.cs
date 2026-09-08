using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.Admin), AutoValidateAntiforgeryToken]
public class CampusMapController(ApplicationDbContext context, CampusPlanService plans) : Controller
{
    public async Task<IActionResult> Index(int floorId)
    {
        var floor = await LoadFloor(floorId);
        if (floor == null) return NotFound();
        return View(new FloorDetailsViewModel
        {
            Floor = floor, Plan = await plans.LoadAsync(floor, includeInactiveRooms: true),
            Edges = await context.NavigationEdges.AsNoTracking().Include(e => e.FromNode).Include(e => e.ToNode)
                .Where(e => e.FromNode.FloorId == floorId && e.ToNode.FloorId == floorId).OrderBy(e => e.FromNode.Name).ThenBy(e => e.ToNode.Name).ToListAsync()
        });
    }

    public async Task<IActionResult> CreatePoint(int floorId)
    {
        var model = new NavigationPointFormViewModel { FloorId = floorId };
        return await PopulatePoint(model) ? View("PointForm", model) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> CreatePoint(NavigationPointFormViewModel model)
    {
        if (!await PopulatePoint(model)) return NotFound();
        await ValidatePoint(model);
        if (!ModelState.IsValid) return View("PointForm", model);
        var point = new NavigationNode { FloorId = model.FloorId };
        Apply(model, point);
        context.NavigationNodes.Add(point);
        if (!await Save()) return View("PointForm", model);
        return RedirectToAction(nameof(Index), new { floorId = model.FloorId });
    }

    public async Task<IActionResult> EditPoint(int id)
    {
        var point = await context.NavigationNodes.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id);
        if (point == null) return NotFound();
        var model = new NavigationPointFormViewModel { Id = id, FloorId = point.FloorId, Name = point.Name, X = point.X, Y = point.Y, NodeType = point.NodeType, RoomId = point.RoomId };
        await PopulatePoint(model);
        return View("PointForm", model);
    }

    [HttpPost]
    public async Task<IActionResult> EditPoint(int id, NavigationPointFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var point = await context.NavigationNodes.FindAsync(id);
        if (point == null) return NotFound();
        if (model.FloorId != point.FloorId) return BadRequest();
        if (!await PopulatePoint(model)) return NotFound();
        await ValidatePoint(model);
        if (!ModelState.IsValid) return View("PointForm", model);
        Apply(model, point);
        if (!await Save()) return View("PointForm", model);
        return RedirectToAction(nameof(Index), new { floorId = model.FloorId });
    }

    public async Task<IActionResult> CreateEdge(int floorId)
    {
        var model = new NavigationEdgeFormViewModel { FloorId = floorId };
        return await PopulateEdge(model) ? View("EdgeForm", model) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> CreateEdge(NavigationEdgeFormViewModel model)
    {
        if (!await PopulateEdge(model)) return NotFound();
        await ValidateEdge(model);
        if (!ModelState.IsValid) return View("EdgeForm", model);
        var edge = new NavigationEdge();
        Apply(model, edge);
        context.NavigationEdges.Add(edge);
        if (!await Save()) return View("EdgeForm", model);
        return RedirectToAction(nameof(Index), new { floorId = model.FloorId });
    }

    public async Task<IActionResult> EditEdge(int id)
    {
        var edge = await context.NavigationEdges.AsNoTracking().Include(e => e.FromNode).Include(e => e.ToNode).SingleOrDefaultAsync(e => e.Id == id);
        if (edge == null) return NotFound();
        if (edge.FromNode.FloorId != edge.ToNode.FloorId) return BadRequest("Cross-floor connections cannot be edited in this floor editor.");
        var model = new NavigationEdgeFormViewModel { Id = id, FloorId = edge.FromNode.FloorId, FromNodeId = edge.FromNodeId, ToNodeId = edge.ToNodeId, Distance = edge.Distance, IsAccessible = edge.IsAccessible };
        await PopulateEdge(model);
        return View("EdgeForm", model);
    }

    [HttpPost]
    public async Task<IActionResult> EditEdge(int id, NavigationEdgeFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var edge = await context.NavigationEdges.Include(e => e.FromNode).Include(e => e.ToNode).SingleOrDefaultAsync(e => e.Id == id);
        if (edge == null) return NotFound();
        if (edge.FromNode.FloorId != model.FloorId || edge.ToNode.FloorId != model.FloorId) return BadRequest();
        if (!await PopulateEdge(model)) return NotFound();
        await ValidateEdge(model);
        if (!ModelState.IsValid) return View("EdgeForm", model);
        Apply(model, edge);
        if (!await Save()) return View("EdgeForm", model);
        return RedirectToAction(nameof(Index), new { floorId = model.FloorId });
    }

    private Task<Floor?> LoadFloor(int id) => context.Floors.AsNoTracking().Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == id);
    private async Task<bool> PopulatePoint(NavigationPointFormViewModel model)
    {
        model.Floor = await LoadFloor(model.FloorId);
        if (model.Floor == null) return false;
        var rooms = await context.Rooms.AsNoTracking().Where(r => r.FloorId == model.FloorId).OrderBy(r => r.RoomNumber)
            .Select(r => new { r.Id, r.RoomNumber, r.Name, r.IsActive }).ToListAsync();
        // Format display labels after querying; the existing code/name columns have different SQL collations.
        model.Rooms = rooms.Select(r => new SelectListItem { Value = r.Id.ToString(), Text = r.RoomNumber + " - " + r.Name + (r.IsActive ? "" : " (inactive)") }).ToList();
        return true;
    }
    private async Task ValidatePoint(NavigationPointFormViewModel model)
    {
        if (model.RoomId.HasValue && !await context.Rooms.AnyAsync(r => r.Id == model.RoomId && r.FloorId == model.FloorId))
            ModelState.AddModelError(nameof(model.RoomId), "Select a room on this floor.");
        if (model.X is double x && !double.IsFinite(x) || model.Y is double y && !double.IsFinite(y))
            ModelState.AddModelError("", "Choose valid coordinates between 0 and 1.");
        if (string.IsNullOrWhiteSpace(model.Name)) ModelState.AddModelError(nameof(model.Name), "Enter a name for this point.");
    }
    private async Task<bool> PopulateEdge(NavigationEdgeFormViewModel model)
    {
        model.Floor = await LoadFloor(model.FloorId);
        if (model.Floor == null) return false;
        model.Nodes = await context.NavigationNodes.AsNoTracking().Where(n => n.FloorId == model.FloorId).OrderBy(n => n.Name)
            .Select(n => new SelectListItem { Value = n.Id.ToString(), Text = n.Name }).ToListAsync();
        return true;
    }
    private async Task ValidateEdge(NavigationEdgeFormViewModel model)
    {
        var ids = await context.NavigationNodes.Where(n => n.FloorId == model.FloorId && (n.Id == model.FromNodeId || n.Id == model.ToNodeId)).Select(n => n.Id).ToListAsync();
        if (ids.Count != 2) ModelState.AddModelError("", "Select two different points on this floor.");
        if (!double.IsFinite(model.Distance) || model.Distance <= 0) ModelState.AddModelError(nameof(model.Distance), "Distance must be positive.");
        if (await context.NavigationEdges.AnyAsync(e => e.Id != model.Id && e.FromNodeId == model.FromNodeId && e.ToNodeId == model.ToNodeId))
            ModelState.AddModelError("", "This directed connection already exists. Edit it instead.");
    }
    private async Task<bool> Save()
    {
        try { await context.SaveChangesAsync(); return true; }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            ModelState.AddModelError("", "The map data changed or this connection already exists. Review your selections and try again.");
            return false;
        }
    }
    private static void Apply(NavigationPointFormViewModel m, NavigationNode n)
    { n.Name = m.Name.Trim(); n.X = m.X!.Value; n.Y = m.Y!.Value; n.NodeType = m.NodeType; n.RoomId = m.RoomId; }
    private static void Apply(NavigationEdgeFormViewModel m, NavigationEdge e)
    { e.FromNodeId = m.FromNodeId; e.ToNodeId = m.ToNodeId; e.Distance = m.Distance; e.IsAccessible = m.IsAccessible; }
}
