using System.ComponentModel.DataAnnotations;
using AcxiomCRM.DTOs;
using AcxiomCRM.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcxiomCRM.Controllers.Api;

public class LoginRequest
{
    [Required(ErrorMessage = "Email is required."), EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = "";
}

public record LoginResponse(string UserId, string Email, string FullName, string Role);

[Route("api/auth")]
public class AuthApiController : ApiControllerBase
{
    private readonly AuthService _auth;
    public AuthApiController(AuthService auth) => _auth = auth;

    /// <summary>Sign in and receive the auth cookie. Rate limited to 5 requests per minute per IP.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var r = await _auth.LoginAsync(request.Email, request.Password, rememberMe: false);
        return r.Outcome switch
        {
            LoginOutcome.Success => Ok(new LoginResponse(r.User!.Id, r.User.Email!, r.User.FullName, r.Role!)),
            LoginOutcome.LockedOut => Problem(title: AuthService.LockedMessage, statusCode: StatusCodes.Status403Forbidden),
            _ => Problem(title: AuthService.InvalidMessage, statusCode: StatusCodes.Status401Unauthorized)
        };
    }

    [HttpPost("logout")]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MessageDto>> Logout()
    {
        await _auth.LogoutAsync();
        return Ok(new MessageDto("Logged out."));
    }
}
