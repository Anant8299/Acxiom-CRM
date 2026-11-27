using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class ReportsController : CrmControllerBase
{
    private readonly ReportService _reports;
    public ReportsController(ReportService reports) => _reports = reports;

    public IActionResult Index() => View();

    public async Task<IActionResult> Customers([FromQuery] ReportFilter f) => View("Table", await _reports.CustomersAsync(f));
    public async Task<IActionResult> Leads([FromQuery] ReportFilter f) => View("Table", await _reports.LeadsAsync(f));
    public async Task<IActionResult> FollowUps([FromQuery] ReportFilter f) => View("Table", await _reports.FollowUpsAsync(f));
    public async Task<IActionResult> Opportunities([FromQuery] ReportFilter f) => View("Table", await _reports.OpportunitiesAsync(f));
    public async Task<IActionResult> Pipeline([FromQuery] ReportFilter f) => View(await _reports.PipelineAsync(f));
    public async Task<IActionResult> Conversion([FromQuery] ReportFilter f) => View(await _reports.ConversionAsync(f));

    [Authorize(Roles = Roles.AdminOrManager)]
    public async Task<IActionResult> UserActivity([FromQuery] ReportFilter f) => View("Table", await _reports.UserActivityAsync(f));

    [Authorize(Roles = Roles.Admin)]
    public IActionResult Audit() => RedirectToAction("Index", "AuditLogs");
}
