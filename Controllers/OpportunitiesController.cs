using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class OpportunitiesController : CrmControllerBase
{
    private readonly OpportunityService _opportunities;
    private readonly CustomerService _customers;
    private readonly ScopeService _scope;

    public OpportunitiesController(OpportunityService opportunities, CustomerService customers, ScopeService scope)
    {
        _opportunities = opportunities;
        _customers = customers;
        _scope = scope;
    }

    public async Task<IActionResult> Index([FromQuery] OpportunityListQuery query)
    {
        var vm = new OpportunityIndexViewModel
        {
            Query = query,
            Result = await _opportunities.GetListAsync(query),
            Users = await _scope.GetVisibleUsersAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Pipeline() => View(await _opportunities.GetPipelineAsync());

    public async Task<IActionResult> Details(int id)
    {
        var includeHistory = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Manager);
        var r = await _opportunities.GetDetailsAsync(id, includeHistory);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(r.Value);
    }

    public async Task<IActionResult> Create(int? customerId)
    {
        var vm = new OpportunityFormViewModel
        {
            AssignedTo = _scope.CurrentUserId,
            CustomerId = customerId,
            Probability = 10,
            ExpectedCloseDate = DateHelper.Today.AddDays(30)
        };
        await FillOptionsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OpportunityFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _opportunities.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"Opportunity {r.Value!.OpportunityName} created.");
                return RedirectToAction(nameof(Details), new { id = r.Value.OpportunityId });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        else MergeErrors(await _opportunities.ValidateFormAsync(vm));
        await FillOptionsAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _opportunities.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        var vm = OpportunityFormViewModel.From(r.Value!);
        await FillOptionsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, OpportunityFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _opportunities.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("Opportunity updated.");
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        else MergeErrors(await _opportunities.ValidateFormAsync(vm));
        vm.OpportunityId = id;
        await FillOptionsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _opportunities.DeleteAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? RedirectToAction(nameof(Index));
        Success($"Opportunity {r.Value!.OpportunityName} deleted.");
        return RedirectToAction(nameof(Index));
    }

    private async Task FillOptionsAsync(OpportunityFormViewModel vm)
    {
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        vm.Customers = await _customers.GetOptionsAsync();
        vm.Leads = await _opportunities.GetLeadOptionsAsync();
    }
}
