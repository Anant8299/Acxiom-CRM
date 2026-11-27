using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.AdminOrManager)]
public class UsersController : CrmControllerBase
{
    private readonly UserAdminService _svc;
    private readonly ICurrentUser _me;

    public UsersController(UserAdminService svc, ICurrentUser me)
    {
        _svc = svc;
        _me = me;
    }

    public async Task<IActionResult> Index([FromQuery] UserListQuery query)
    {
        var vm = new UserIndexViewModel
        {
            Query = query,
            Result = await _svc.GetListAsync(query),
            CanManage = User.IsInRole(Roles.Admin),
            CurrentUserId = _me.UserId ?? ""
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(string id)
    {
        var r = await _svc.GetDetailsAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        if (!User.IsInRole(Roles.Admin)) r.Value!.History = null;
        return View(r.Value);
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        return View(new UserCreateViewModel { Managers = await _svc.GetManagerOptionsAsync() });
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _svc.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"User {r.Value!.FullName} created.");
                return RedirectToAction(nameof(Index));
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        vm.Managers = await _svc.GetManagerOptionsAsync();
        return View(vm);
    }

    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(string id)
    {
        var r = await _svc.GetEditAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        r.Value!.Managers = await _svc.GetManagerOptionsAsync();
        return View(r.Value);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _svc.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("User updated.");
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        vm.Id = id;
        vm.IsSelf = id == _me.UserId;
        vm.Managers = await _svc.GetManagerOptionsAsync();
        return View(vm);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Activate(string id, string? returnUrl) => SetActive(id, true, returnUrl);

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Deactivate(string id, string? returnUrl) => SetActive(id, false, returnUrl);

    private async Task<IActionResult> SetActive(string id, bool active, string? returnUrl)
    {
        var r = await _svc.SetActiveAsync(id, active);
        if (r.ErrorType == ServiceErrorType.NotFound) return NotFound();
        if (r.Succeeded) Success($"User {r.Value!.FullName} {(active ? "activated" : "deactivated")}.");
        else Error(r.FirstError);
        return BackTo(returnUrl, id);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id, string? returnUrl)
    {
        var r = await _svc.UnlockAsync(id);
        if (r.ErrorType == ServiceErrorType.NotFound) return NotFound();
        if (r.Succeeded) Success($"User {r.Value!.FullName} unlocked.");
        else Error(r.FirstError);
        return BackTo(returnUrl, id);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, [Bind(Prefix = "Reset")] ResetPasswordViewModel reset)
    {
        if (ModelState.IsValid)
        {
            var r = await _svc.ResetPasswordAsync(id, reset);
            if (r.Succeeded)
            {
                Success($"Password reset for {r.Value!.FullName}.");
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        var details = await _svc.GetDetailsAsync(id);
        if (!details.Succeeded) return HandleFailure(details) ?? NotFound();
        ViewData["ShowReset"] = true;
        return View(nameof(Details), details.Value);
    }

    private IActionResult BackTo(string? returnUrl, string id) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Details), new { id });
}
