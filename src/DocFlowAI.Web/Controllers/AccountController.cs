using DocFlowAI.Application.Interfaces;
using DocFlowAI.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DocFlowAI.Web.Controllers;

public sealed class AccountController(
    IAuthService authService,
    ITenantManagementService tenantService,
    ITenantContext tenantContext) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await authService.PasswordSignInAsync(new AuthLoginRequest(
            model.Email,
            model.Password,
            model.RememberMe,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString()), ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Đăng nhập thất bại.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        var res = await authService.RegisterCompanyAsync(new RegisterCompanyRequest(
            model.FullName, model.Email, model.Password, model.CompanyName,
            model.TaxCode, model.ContactPhone, model.Address), ct);

        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Error ?? "Đăng ký thất bại.");
            return View(model);
        }

        // Auto sign-in after registration
        await authService.PasswordSignInAsync(new AuthLoginRequest(
            model.Email, model.Password, false,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString()), ct);

        TempData["Success"] = "Đăng ký doanh nghiệp thành công! Chào mừng bạn đến với DocFlow AI.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await authService.SignOutAsync(ct);
        return RedirectToAction("Login");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var res = await authService.GeneratePasswordResetTokenAsync(model.Email, ct);
        TempData["Success"] = "Nếu email tồn tại trong hệ thống, hướng dẫn đặt lại mật khẩu đã được gửi.";
        if (HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment() && !string.IsNullOrEmpty(res.Value))
        {
            model.GeneratedDevToken = res.Value;
        }
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(string? email = null, string? token = null)
        => View(new ResetPasswordViewModel { Email = email ?? "", Token = token ?? "" });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var res = await authService.ResetPasswordAsync(model.Email, model.Token, model.NewPassword, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Error ?? "Đặt lại mật khẩu thất bại.");
            return View(model);
        }

        TempData["Success"] = "Đặt lại mật khẩu thành công. Vui lòng đăng nhập.";
        return RedirectToAction("Login");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AcceptInvitation(string? token = null)
        => View(new AcceptInvitationViewModel { Token = token ?? "" });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptInvitation(AcceptInvitationViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var res = await tenantService.AcceptInvitationAsync(model.Token, model.Password, model.FullName, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Error ?? "Chấp nhận lời mời thất bại.");
            return View(model);
        }

        TempData["Success"] = "Đã kích hoạt tài khoản thành viên. Vui lòng đăng nhập.";
        return RedirectToAction("Login");
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var userId = tenantContext.RequireUserId();
        var tenants = await tenantService.GetUserTenantsAsync(userId, ct);
        ViewBag.UserTenants = tenants;
        return View();
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, CancellationToken ct)
    {
        var userId = tenantContext.RequireUserId();
        var res = await authService.ChangePasswordAsync(userId, currentPassword, newPassword, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đổi mật khẩu thành công." : res.Error;
        return RedirectToAction("Profile");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchTenant(Guid tenantId, CancellationToken ct)
    {
        var res = await authService.SwitchTenantAsync(tenantId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã chuyển đổi doanh nghiệp làm việc." : res.Error;
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string culture, string returnUrl = "/")
    {
        var validCulture = culture == "en-US" ? "en-US" : "vi-VN";
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(validCulture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true, SameSite = SameSiteMode.Lax });

        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
