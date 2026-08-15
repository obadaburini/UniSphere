using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace UniSphere.ViewModels.Transportation;
public class TripFormViewModel
{
    public int Id { get; set; }
    [Range(1,int.MaxValue), Display(Name="Bus")] public int BusId { get; set; }
    [Range(1,int.MaxValue), Display(Name="Route")] public int BusRouteId { get; set; }
    [Range(1,int.MaxValue), Display(Name="Driver")] public int DriverProfileId { get; set; }
    [Required, Display(Name="Departure date and time")] public DateTime DepartureDateTime { get; set; }
    [Required, Display(Name="Expected arrival date and time")] public DateTime ExpectedArrivalDateTime { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public IReadOnlyList<SelectListItem> Buses { get; set; }=[];
    public IReadOnlyList<SelectListItem> Routes { get; set; }=[];
    public IReadOnlyList<SelectListItem> Drivers { get; set; }=[];
}
