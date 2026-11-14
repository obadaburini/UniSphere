using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Models.Maintenance;

namespace UniSphere.Services;

public sealed class NavigationReviewFilter(ApplicationDbContext db) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ViewResult view)
        {
            var user = context.HttpContext.User;
            var token = context.HttpContext.RequestAborted;
            view.ViewData["LostFoundNeedsReview"] = RoleNames.CanLostFound(user) &&
                await db.LostAndFoundItems.AsNoTracking().AnyAsync(item => item.Status == LostAndFoundStatus.Available, token);
            view.ViewData["MaintenanceNeedsReview"] = RoleNames.CanMaintenance(user) &&
                await db.MaintenanceReports.AsNoTracking().AnyAsync(report => report.Status == MaintenanceStatus.Pending, token);
        }

        await next();
    }
}
