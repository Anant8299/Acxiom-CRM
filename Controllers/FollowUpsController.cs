using AcxiomCRM.Common;
using AcxiomCRM.Models;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class FollowUpsController : CrmControllerBase
{
    private readonly FollowUpService _followUps;
    private readonly CustomerService _customers;
    private readonly ScopeService _scope;

    public FollowUpsController(FollowUpService followUps, CustomerService customers, ScopeService scope)
    {
        _followUps = followUps;
        _customers = customers;
        _scope = scope;
    }

    public async Task<IActionResult> Index([FromQuery] FollowUpListQuery query)
    {
        query.Tab = string.IsNullOrWhiteSpace(query.Tab) ? "all" : query.Tab.ToLower();
        var vm = new FollowUpIndexViewModel
        {
            Query = query,
            Result = await _followUps.GetListAsync(query),
            Users = await _scope.GetVisibleUsersAsync(),
            Customers = await _customers.GetOptionsAsync(),
            Leads = await _followUps.GetLeadOptionsAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Create(int? customerId, int? leadId, int? opportunityId)
    {
        var vm = new FollowUpFormViewModel
        {
            CustomerId = customerId, LeadId = leadId, OpportunityId = opportunityId,
            FollowUpDate = DateHelper.Today, AssignedTo = _scope.CurrentUserId
        };
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FollowUpFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _followUps.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"Follow-up \"{r.Value!.Subject}\" scheduled.");
                return RedirectToAction(nameof(Index), new { tab = "pending" });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        await FillListsAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _followUps.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        var vm = FollowUpFormViewModel.From(r.Value!);
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, FollowUpFormViewModel vm)
    {
        vm.FollowUpId = id;
        if (ModelState.IsValid)
        {
            var r = await _followUps.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("Follow-up updated.");
                return RedirectToAction(nameof(Index));
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        var current = await _followUps.GetAsync(id);
        if (current.Succeeded) vm.Status = current.Value!.Status;
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Complete(int id, string? returnUrl) => ChangeStatus(id, FollowUpStatus.Completed, "Follow-up marked as completed.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Missed(int id, string? returnUrl) => ChangeStatus(id, FollowUpStatus.Missed, "Follow-up marked as missed.", returnUrl);

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Cancel(int id, string? returnUrl) => ChangeStatus(id, FollowUpStatus.Cancelled, "Follow-up cancelled.", returnUrl);

    private async Task<IActionResult> ChangeStatus(int id, FollowUpStatus status, string message, string? returnUrl)
    {
        var r = await _followUps.ChangeStatusAsync(id, status);
        if (r.ErrorType is ServiceErrorType.NotFound) return NotFound();
        if (r.ErrorType is ServiceErrorType.Forbidden) return Forbid();
        if (r.Succeeded) Success(message);
        else Error(r.FirstError);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(Index));
    }

    private async Task FillListsAsync(FollowUpFormViewModel vm)
    {
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        vm.Customers = await _customers.GetOptionsAsync();
        vm.Leads = await _followUps.GetLeadOptionsAsync();
        vm.Opportunities = await _followUps.GetOpportunityOptionsAsync();
    }
}
