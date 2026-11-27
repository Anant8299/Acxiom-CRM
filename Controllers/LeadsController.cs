using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class LeadsController : CrmControllerBase
{
    private readonly LeadService _leads;
    private readonly ScopeService _scope;

    public LeadsController(LeadService leads, ScopeService scope)
    {
        _leads = leads;
        _scope = scope;
    }

    public async Task<IActionResult> Index([FromQuery] LeadListQuery query)
    {
        var vm = new LeadIndexViewModel
        {
            Query = query,
            Result = await _leads.GetListAsync(query),
            Users = await _scope.GetVisibleUsersAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var includeHistory = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Manager);
        var r = await _leads.GetDetailsAsync(id, includeHistory);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(r.Value);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new LeadFormViewModel { AssignedTo = _scope.CurrentUserId };
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LeadFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _leads.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"Lead {r.Value!.LeadName} created.");
                return RedirectToAction(nameof(Details), new { id = r.Value.LeadId });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        vm.StatusOptions = LeadWorkflow.InitialStatuses;
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _leads.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        if (LeadWorkflow.IsClosed(r.Value!.Status))
        {
            Error(LeadService.ClosedMessage);
            return RedirectToAction(nameof(Details), new { id });
        }
        var vm = LeadFormViewModel.From(r.Value!);
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, LeadFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _leads.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("Lead updated.");
                return RedirectToAction(nameof(Details), new { id });
            }
            if (r.ErrorType == ServiceErrorType.Conflict && r.Errors.Values.Contains(LeadService.ClosedMessage))
            {
                Error(LeadService.ClosedMessage);
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        var current = await _leads.GetAsync(id);
        if (!current.Succeeded) return HandleFailure(current) ?? NotFound();
        vm.LeadId = id;
        vm.LeadCode = current.Value!.LeadCode;
        vm.StatusOptions = LeadWorkflow.EditOptions(current.Value.Status);
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _leads.DeleteAsync(id);
        if (r.ErrorType == ServiceErrorType.Conflict)
        {
            Error(r.FirstError);
            return RedirectToAction(nameof(Details), new { id });
        }
        if (!r.Succeeded) return HandleFailure(r) ?? RedirectToAction(nameof(Index));
        Success($"Lead {r.Value!.LeadName} deleted.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Convert(int id)
    {
        var r = await _leads.GetConvertFormAsync(id);
        if (r.ErrorType == ServiceErrorType.Conflict)
        {
            Error(r.FirstError);
            return RedirectToAction(nameof(Details), new { id });
        }
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(r.Value);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Convert(int id, LeadConvertViewModel vm)
    {
        vm.LeadId = id;
        // Sections the user did not choose must not block the submit.
        var ignored = new List<string>();
        if (vm.CustomerMode == LeadConvertViewModel.ModeExisting)
            ignored.AddRange(new[] { nameof(vm.CustomerName), nameof(vm.CustomerEmail), nameof(vm.CustomerPhone), nameof(vm.CustomerCompany) });
        else
            ignored.Add(nameof(vm.ExistingCustomerId));
        if (!vm.CreateOpportunity)
            ignored.AddRange(new[] { nameof(vm.OpportunityName), nameof(vm.OpportunityAmount), nameof(vm.Probability), nameof(vm.ExpectedCloseDate) });
        foreach (var key in ignored) ModelState.Remove(key);

        if (ModelState.IsValid)
        {
            var r = await _leads.ConvertAsync(id, vm);
            if (r.Succeeded)
            {
                Success($"Lead converted. Customer {r.Value!.CustomerName} is ready.");
                return RedirectToAction("Details", "Customers", new { id = r.Value.CustomerId });
            }
            if (r.ErrorType == ServiceErrorType.Conflict)
            {
                Error(r.FirstError);
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        else MergeErrors(await _leads.ValidateConvertAsync(vm));
        var lead = await _leads.GetAsync(id);
        if (!lead.Succeeded) return HandleFailure(lead) ?? NotFound();
        vm.LeadCode = lead.Value!.LeadCode;
        vm.LeadName = lead.Value.LeadName;
        await _leads.FillConvertOptionsAsync(vm);
        return View(vm);
    }
}
