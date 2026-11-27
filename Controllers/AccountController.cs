using AcxiomCRM.Services;
using AcxiomCRM.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AcxiomCRM.Controllers;

public class AccountController : CrmControllerBase
{
    private readonly AuthService _auth;
    public AccountController(AuthService auth) => _auth = auth;

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _auth.LoginAsync(model.Email, model.Password, model.RememberMe);
        switch (result.Outcome)
        {
            case LoginOutcome.Success:
                if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl)) return LocalRedirect(model.ReturnUrl);
                return RedirectToAction("Index", "Dashboard");
            case LoginOutcome.LockedOut:
                ModelState.AddModelError(string.Empty, AuthService.LockedMessage);
                break;
            default:
                ModelState.AddModelError(string.Empty, AuthService.InvalidMessage);
                break;
        }
        model.Password = string.Empty;
        return View(model);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new RegisterViewModel());
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var (result, _) = await _auth.RegisterAsync(model.FullName, model.Email, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
            {
                var key = e.Code.StartsWith("Password") ? nameof(model.Password)
                    : e.Code.Contains("Email") || e.Code.Contains("UserName") ? nameof(model.Email) : string.Empty;
                ModelState.AddModelError(key, e.Description);
            }
            return View(model);
        }
        Success("Welcome to AcxiomCRM! Your account has been created.");
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _auth.LogoutAsync();
        TempData["Success"] = "You have been logged out.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();
}
