using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Transportation;

public class AddStationViewModel
{
    [Range(1, int.MaxValue)]
    public int RouteId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a station.")]
    [Display(Name = "Station")]
    public int StationId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Stop order must be 1 or greater.")]
    [Display(Name = "Stop order")]
    public int StopOrder { get; set; } = 1;
}
