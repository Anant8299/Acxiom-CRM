using AcxiomCRM.Common;
using AcxiomCRM.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.Admin)]
public class RolesController : CrmControllerBase
{
    private readonly UserAdminService _svc;
    public RolesController(UserAdminService svc) => _svc = svc;

    public async Task<IActionResult> Index() => View(await _svc.GetRoleSummariesAsync());
}
