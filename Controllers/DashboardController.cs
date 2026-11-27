using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class DashboardController : CrmControllerBase
{
    private readonly DashboardService _dashboard;
    public DashboardController(DashboardService dashboard) => _dashboard = dashboard;

    public async Task<IActionResult> Index([FromQuery] DashboardFilter filter)
    {
        if (filter.Range == "custom" && (filter.From == null || filter.To == null || filter.From > filter.To))
        {
            Error("Choose a valid custom date range (From must be on or before To).");
            filter.Range = "all";
        }
        return View(await _dashboard.GetAsync(filter));
    }
}
