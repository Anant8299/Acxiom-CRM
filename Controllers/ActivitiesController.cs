using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class ActivitiesController : CrmControllerBase
{
    private readonly ActivityService _activities;
    private readonly CustomerService _customers;
    private readonly ScopeService _scope;

    public ActivitiesController(ActivityService activities, CustomerService customers, ScopeService scope)
    {
        _activities = activities;
        _customers = customers;
        _scope = scope;
    }

    public async Task<IActionResult> Index([FromQuery] ActivityListQuery query)
    {
        var vm = new ActivityIndexViewModel
        {
            Query = query,
            Result = await _activities.GetListAsync(query),
            Users = await _scope.GetVisibleUsersAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _activities.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(r.Value);
    }

    public async Task<IActionResult> Create(int? customerId, int? leadId)
    {
        var vm = new ActivityFormViewModel
        {
            CustomerId = customerId, LeadId = leadId, ActivityDate = DateHelper.Today, AssignedTo = _scope.CurrentUserId
        };
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ActivityFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _activities.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"Activity \"{r.Value!.Subject}\" logged.");
                if (r.Value.CustomerId.HasValue)
                    return RedirectToAction("Details", "Customers", new { id = r.Value.CustomerId });
                if (r.Value.LeadId.HasValue)
                    return RedirectToAction("Details", "Leads", new { id = r.Value.LeadId });
                return RedirectToAction(nameof(Index));
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        await FillListsAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _activities.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        var vm = ActivityFormViewModel.From(r.Value!);
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ActivityFormViewModel vm)
    {
        vm.ActivityId = id;
        if (ModelState.IsValid)
        {
            var r = await _activities.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("Activity updated.");
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _activities.DeleteAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? RedirectToAction(nameof(Index));
        Success($"Activity \"{r.Value!.Subject}\" deleted.");
        return RedirectToAction(nameof(Index));
    }

    private async Task FillListsAsync(ActivityFormViewModel vm)
    {
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        vm.Customers = await _customers.GetOptionsAsync();
        vm.Leads = await _activities.GetLeadOptionsAsync();
    }
}
