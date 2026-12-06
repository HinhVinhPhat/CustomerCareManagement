using System.Security.Claims;
using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;
using CcmWeb.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CcmWeb.Controllers;

/// <summary>
/// Sign in, sign out (design.md 6.1). One form serves both sides: an employee name is checked
/// against <c>ACCOUNT</c>, and when that yields nothing the same name is tried on
/// <c>CUSTOMER_ACCOUNT</c> so a portal customer signs in here too and lands on <c>/portal</c>.
/// </summary>
public class AccountController(
    IAccountService accounts,
    ICustomerPortalService portal,
    ISettingService settings,
    ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl, User.IsInRole(WorkConstants.Roles.Customer));
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [EnableRateLimiting(WorkConstants.LoginRateLimitPolicy)]
    [HttpPost("/login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var outcome = await accounts.AuthenticateAsync(model.Username, model.Password);

        if (outcome.Result == LoginResult.Success)
        {
            return await SignInEmployeeAsync(outcome.User!, model.ReturnUrl);
        }

        // The employee table has no such name, or the password did not match: try the portal. A
        // locked or unapproved portal account is reported only after its password matched.
        var customer = await portal.AuthenticateAsync(model.Username, model.Password);

        switch (customer.Result)
        {
            case CustomerLoginResult.Success:
                return await SignInCustomerAsync(customer.Customer!, model.ReturnUrl);

            case CustomerLoginResult.Locked:
                ModelState.AddModelError(string.Empty, "Error_AccountLocked");
                return View(model);

            case CustomerLoginResult.NotApproved:
                ModelState.AddModelError(string.Empty, "Error_CustomerAccountNotApproved");
                return View(model);

            default:
                ModelState.AddModelError(string.Empty, outcome.Result == LoginResult.Locked
                    ? "Error_AccountLocked"
                    : "Error_InvalidCredentials");
                return View(model);
        }
    }

    private async Task<IActionResult> SignInEmployeeAsync(AuthenticatedUser user, string? returnUrl)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.AccountID.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim(Utils.EmployeeIdClaim, user.EmployeeID.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        logger.LogInformation("Employee {EmployeeID} signed in with role {Role}", user.EmployeeID, user.Role);

        await ApplyChosenSettingsAsync(user.EmployeeID);

        return RedirectToLocal(returnUrl, isCustomer: false);
    }

    private async Task<IActionResult> SignInCustomerAsync(AuthenticatedCustomer user, string? returnUrl)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.CustomerAccountId.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Role, WorkConstants.Roles.Customer),
            new Claim(Utils.CustomerIdClaim, user.CustomerId.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        logger.LogInformation("Customer {CustomerAccountID} signed in to the portal.", user.CustomerAccountId);

        return RedirectToLocal(returnUrl, isCustomer: true);
    }

    /// <summary>Sign out is a POST, never a link, so it cannot be triggered by a crafted image tag.</summary>
    [Authorize(Policy = WorkConstants.AuthPolicies.SignedIn)]
    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>Only a local return URL is honoured, so the login cannot be used as an open redirect.</summary>
    private IActionResult RedirectToLocal(string? returnUrl, bool isCustomer) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : isCustomer
                ? Redirect("/portal")
                : RedirectToAction(nameof(HomeController.Index), "Home");

    /// <summary>
    /// The language and the theme follow the account, not the browser: right after signing in the
    /// two cookies are filled from <c>vw_EffectiveSettings</c>, so the next page is already
    /// rendered the way this employee chose. A new system default set by a Manager reaches
    /// everyone who never overrode it, because the view reports the default as their value.
    /// </summary>
    private async Task ApplyChosenSettingsAsync(int employeeID)
    {
        var language = await settings.GetEffectiveValueAsync(employeeID, WorkConstants.Settings.Language)
            ?? WorkConstants.DefaultLanguage;
        var theme = await settings.GetEffectiveValueAsync(employeeID, WorkConstants.Settings.Theme)
            ?? WorkConstants.DefaultTheme;

        Utils.SetCultureCookie(Response, language);
        Response.Cookies.Append(WorkConstants.ThemeCookieName, theme, Utils.PreferenceCookieOptions);
    }
}
