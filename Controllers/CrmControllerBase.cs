using AcxiomCRM.Services;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers;

/// <summary>Shared helpers for MVC controllers.</summary>
public abstract class CrmControllerBase : Controller
{
    /// <summary>
    /// NotFound → 404, Forbidden → AccessDenied. For validation/conflict errors copies them into ModelState
    /// and returns null so the caller re-renders its view.
    /// </summary>
    protected IActionResult? HandleFailure<T>(ServiceResult<T> result)
    {
        switch (result.ErrorType)
        {
            case ServiceErrorType.NotFound: return NotFound();
            case ServiceErrorType.Forbidden: return Forbid();
        }
        foreach (var e in result.Errors) ModelState.AddModelError(e.Key, e.Value);
        if (result.Errors.Count == 0) ModelState.AddModelError(string.Empty, "The request could not be completed.");
        return null;
    }

    protected void Success(string message) => TempData["Success"] = message;
    protected void Error(string message) => TempData["Error"] = message;
}
