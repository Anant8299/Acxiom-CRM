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

    /// <summary>Add business-rule errors for fields that do not already have a field-validation error.</summary>
    protected void MergeErrors(Dictionary<string, string> errors)
    {
        foreach (var e in errors)
        {
            if (ModelState.TryGetValue(e.Key, out var entry) && entry.Errors.Count > 0) continue;
            ModelState.AddModelError(e.Key, e.Value);
        }
    }

    protected void Success(string message) => TempData["Success"] = message;
    protected void Error(string message) => TempData["Error"] = message;
}
