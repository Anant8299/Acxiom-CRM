using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

/// <summary>Read-only audit trail viewer. Audit rows are never edited or deleted.</summary>
[Authorize(Roles = Roles.Admin)]
public class AuditLogsController : CrmControllerBase
{
    private readonly UserAdminService _svc;
    public AuditLogsController(UserAdminService svc) => _svc = svc;

    public async Task<IActionResult> Index([FromQuery] AuditLogListQuery query)
    {
        var vm = new AuditLogIndexViewModel
        {
            Query = query,
            Result = await _svc.GetAuditLogsAsync(query),
            Users = await _svc.GetAllUserOptionsAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(long id)
    {
        var r = await _svc.GetAuditLogAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(new AuditLogDetailsViewModel { Log = r.Value! });
    }
}
