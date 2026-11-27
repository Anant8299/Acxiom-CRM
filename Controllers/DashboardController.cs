using AcxiomCRM.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class DashboardController : CrmControllerBase
{
    public IActionResult Index() => View();
}
