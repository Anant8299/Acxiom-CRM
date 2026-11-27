using AcxiomCRM.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcxiomCRM.Controllers.Api;

[ApiController]
[Authorize]
[IgnoreAntiforgeryToken]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Map a failed ServiceResult to the documented status codes.</summary>
    protected ActionResult Failure<T>(ServiceResult<T> result)
    {
        switch (result.ErrorType)
        {
            case ServiceErrorType.NotFound:
                return Problem(title: "Record not found.", statusCode: StatusCodes.Status404NotFound);
            case ServiceErrorType.Forbidden:
                return Problem(title: "You do not have access to this record.", statusCode: StatusCodes.Status403Forbidden);
            case ServiceErrorType.Conflict:
                return Problem(title: result.FirstError, statusCode: StatusCodes.Status409Conflict);
            default:
                foreach (var e in result.Errors)
                    ModelState.AddModelError(string.IsNullOrEmpty(e.Key) ? "General" : e.Key, e.Value);
                return ValidationProblem(ModelState);
        }
    }
}
