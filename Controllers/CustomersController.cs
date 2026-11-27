using AcxiomCRM.Common;
using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

[Authorize(Roles = Roles.All)]
public class CustomersController : CrmControllerBase
{
    private readonly CustomerService _customers;
    private readonly ScopeService _scope;

    public CustomersController(CustomerService customers, ScopeService scope)
    {
        _customers = customers;
        _scope = scope;
    }

    public async Task<IActionResult> Index([FromQuery] CustomerListQuery query)
    {
        var vm = new CustomerIndexViewModel
        {
            Query = query,
            Result = await _customers.GetListAsync(query),
            Users = await _scope.GetVisibleUsersAsync()
        };
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var includeHistory = User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Manager);
        var r = await _customers.GetDetailsAsync(id, includeHistory);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        return View(r.Value);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new CustomerFormViewModel { AssignedTo = _scope.CurrentUserId };
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _customers.CreateAsync(vm);
            if (r.Succeeded)
            {
                Success($"Customer {r.Value!.CustomerName} created.");
                return RedirectToAction(nameof(Details), new { id = r.Value.CustomerId });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _customers.GetAsync(id);
        if (!r.Succeeded) return HandleFailure(r) ?? NotFound();
        var vm = CustomerFormViewModel.From(r.Value!);
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CustomerFormViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var r = await _customers.UpdateAsync(id, vm);
            if (r.Succeeded)
            {
                Success("Customer updated.");
                return RedirectToAction(nameof(Details), new { id });
            }
            var fail = HandleFailure(r);
            if (fail != null) return fail;
        }
        vm.CustomerId = id;
        vm.AssignableUsers = await _scope.GetAssignableUsersAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _customers.DeleteAsync(id);
        if (r.ErrorType == ServiceErrorType.Conflict)
        {
            Error(r.FirstError);
            return RedirectToAction(nameof(Details), new { id });
        }
        if (!r.Succeeded) return HandleFailure(r) ?? RedirectToAction(nameof(Index));
        Success($"Customer {r.Value!.CustomerName} deleted.");
        return RedirectToAction(nameof(Index));
    }
}
