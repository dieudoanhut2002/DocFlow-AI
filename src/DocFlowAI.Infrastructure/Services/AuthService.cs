using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Entities.Identity;
using DocFlowAI.Domain.Entities.SaaS;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Identity;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DocFlowAI.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IAuditService auditService,
        IEmailService emailService,
        IOptions<JwtOptions> jwtOptions)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _emailService = emailService;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<Result<RegisterResult>> RegisterCompanyAsync(RegisterCompanyRequest request, CancellationToken ct = default)
    {
        var existingUser = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (existingUser != null)
        {
            return Result<RegisterResult>.Failure("Email này đã được đăng ký trên hệ thống.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            IsActive = true,
            EmailConfirmed = true, // Immediate access for B2B onboarding, email token still generated & logged
            PreferredLanguage = "vi-VN"
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            return Result<RegisterResult>.Failure(string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        var codePrefix = new string(request.CompanyName
            .Where(char.IsLetterOrDigit)
            .Take(6)
            .ToArray())
            .ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(codePrefix))
        {
            codePrefix = "COMP";
        }
        var tenantCode = $"{codePrefix}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        var tenant = new Tenant
        {
            Code = tenantCode,
            Name = request.CompanyName.Trim(),
            TaxCode = request.TaxCode?.Trim(),
            ContactPhone = request.ContactPhone?.Trim(),
            Address = request.Address?.Trim(),
            ContactEmail = user.Email,
            DefaultCurrency = "VND",
            CountryCode = "VN",
            Status = TenantStatus.Active
        };
        _db.Tenants.Add(tenant);
        _db.TenantSettings.Add(new TenantSetting { TenantId = tenant.Id });

        var ownerRole = await _db.AppRoles.FirstAsync(r => r.TenantId == null && r.Name == RoleNames.TenantOwner, ct);
        var tenantUser = new TenantUser
        {
            TenantId = tenant.Id,
            UserId = user.Id,
            Department = "Quản trị",
            JobTitle = "Chủ doanh nghiệp",
            Status = TenantUserStatus.Active,
            IsDefaultTenant = true
        };
        _db.TenantUsers.Add(tenantUser);
        _db.TenantUserRoles.Add(new TenantUserRole
        {
            TenantId = tenant.Id,
            TenantUserId = tenantUser.Id,
            RoleId = ownerRole.Id
        });

        var freeOrStarterPlan = await _db.SubscriptionPlans
            .FirstOrDefaultAsync(p => p.Code == "STARTER", ct)
            ?? await _db.SubscriptionPlans.FirstAsync(ct);

        _db.TenantSubscriptions.Add(new TenantSubscription
        {
            TenantId = tenant.Id,
            SubscriptionPlanId = freeOrStarterPlan.Id,
            Status = SubscriptionStatus.Trialing,
            StartsAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddDays(30),
            Notes = "Gói dùng thử 30 ngày khi đăng ký mới"
        });

        await DatabaseInitializer.SeedDefaultTenantRulesAndWorkflowAsync(_db, tenant.Id, ct);
        await _db.SaveChangesAsync(ct);

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        await _emailService.SendAsync(
            user.Email!,
            "Chào mừng đến với DocFlow AI - Xác thực tài khoản",
            $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(user.FullName)},</p><p>Công ty <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong> đã được khởi tạo trên DocFlow AI.</p>",
            ct);

        await _auditService.LogAsync("CompanyRegistered", "Tenant", tenant.Id.ToString(), new { tenant.Name, user.Email }, tenant.Id, user.Id, user.Email, ct);

        return Result<RegisterResult>.Success(new RegisterResult(user.Id, tenant.Id, user.Email!, token));
    }

    public async Task<Result<LoginResultDto>> PasswordSignInAsync(AuthLoginRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user == null || !user.IsActive)
        {
            await RecordLoginAuditAsync(null, null, request.Email, false, "Tài khoản không tồn tại hoặc đã bị vô hiệu hóa", request.IpAddress, request.UserAgent, ct);
            return Result<LoginResultDto>.Failure("Email hoặc mật khẩu không chính xác.");
        }

        var signInCheck = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signInCheck.IsLockedOut)
        {
            await RecordLoginAuditAsync(null, user.Id, user.Email!, false, "Tài khoản tạm khóa do đăng nhập sai nhiều lần", request.IpAddress, request.UserAgent, ct);
            return Result<LoginResultDto>.Failure("Tài khoản đã bị tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau.");
        }

        if (!signInCheck.Succeeded)
        {
            await RecordLoginAuditAsync(null, user.Id, user.Email!, false, "Sai mật khẩu", request.IpAddress, request.UserAgent, ct);
            return Result<LoginResultDto>.Failure("Email hoặc mật khẩu không chính xác.");
        }

        var membership = await ResolveMembershipAsync(user.Id, null, ct);
        if (membership == null)
        {
            await RecordLoginAuditAsync(null, user.Id, user.Email!, false, "Người dùng chưa thuộc doanh nghiệp đang hoạt động nào", request.IpAddress, request.UserAgent, ct);
            return Result<LoginResultDto>.Failure("Tài khoản chưa được gắn vào doanh nghiệp đang hoạt động.");
        }

        var claims = BuildClaims(user, membership.Value);
        await _signInManager.SignInWithClaimsAsync(user, request.RememberMe, claims);

        user.LastLoginAtUtc = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        await RecordLoginAuditAsync(membership.Value.TenantId, user.Id, user.Email!, true, null, request.IpAddress, request.UserAgent, ct);
        await _auditService.LogAsync("UserLoggedIn", "User", user.Id.ToString(), new { membership.Value.TenantName }, membership.Value.TenantId, user.Id, user.Email, ct);

        return Result<LoginResultDto>.Success(new LoginResultDto(
            user.Id,
            membership.Value.TenantId,
            membership.Value.TenantName,
            user.Email!,
            user.FullName,
            user.IsSystemAdmin,
            membership.Value.Roles,
            membership.Value.Permissions));
    }

    public async Task<Result<AuthApiTokenResult>> IssueApiTokenAsync(AuthLoginRequest request, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user == null || !user.IsActive)
        {
            return Result<AuthApiTokenResult>.Failure("Thông tin đăng nhập không hợp lệ.");
        }

        var check = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!check.Succeeded)
        {
            return Result<AuthApiTokenResult>.Failure("Thông tin đăng nhập không hợp lệ.");
        }

        var membership = await ResolveMembershipAsync(user.Id, null, ct);
        if (membership == null)
        {
            return Result<AuthApiTokenResult>.Failure("Không tìm thấy tư cách thành viên doanh nghiệp hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(_jwtOptions.SigningKey) || _jwtOptions.SigningKey.Length < 32)
        {
            return Result<AuthApiTokenResult>.Failure("JWT SigningKey chưa được cấu hình hợp lệ.");
        }

        var claims = BuildClaims(user, membership.Value);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpirationMinutes);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        var dto = new LoginResultDto(
            user.Id,
            membership.Value.TenantId,
            membership.Value.TenantName,
            user.Email!,
            user.FullName,
            user.IsSystemAdmin,
            membership.Value.Roles,
            membership.Value.Permissions);

        return Result<AuthApiTokenResult>.Success(new AuthApiTokenResult(jwt, expires, dto));
    }

    public async Task SignOutAsync(CancellationToken ct = default)
    {
        if (_tenantContext.CurrentUserId.HasValue)
        {
            await _auditService.LogAsync("UserLoggedOut", "User", _tenantContext.CurrentUserId.Value.ToString(), null, ct: ct);
        }
        await _signInManager.SignOutAsync();
    }

    public async Task<Result> SwitchTenantAsync(Guid targetTenantId, CancellationToken ct = default)
    {
        var userId = _tenantContext.RequireUserId();
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null || !user.IsActive)
        {
            return Result.Failure("Người dùng không hợp lệ.");
        }

        var membership = await ResolveMembershipAsync(userId, targetTenantId, ct);
        if (membership == null)
        {
            return Result.Failure("Bạn không có quyền truy cập vào doanh nghiệp này.");
        }

        var claims = BuildClaims(user, membership.Value);
        await _signInManager.SignOutAsync();
        await _signInManager.SignInWithClaimsAsync(user, isPersistent: true, claims);
        await _auditService.LogAsync("TenantSwitched", "Tenant", targetTenantId.ToString(), new { membership.Value.TenantName }, targetTenantId, userId, user.Email, ct);
        return Result.Success();
    }

    public async Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return Result.Failure("Không tìm thấy người dùng.");
        }

        var result = await _userManager.ConfirmEmailAsync(user, token);
        return result.Succeeded
            ? Result.Success()
            : Result.Failure(string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    public async Task<Result<string?>> GeneratePasswordResetTokenAsync(string email, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user == null)
        {
            // Do not leak whether email exists
            return Result<string?>.Success(null);
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        await _emailService.SendAsync(
            user.Email!,
            "Đặt lại mật khẩu DocFlow AI",
            $"<p>Mã đặt lại mật khẩu của bạn là: <code>{System.Net.WebUtility.HtmlEncode(token)}</code></p>",
            ct);

        return Result<string?>.Success(token);
    }

    public async Task<Result> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(email.Trim());
        if (user == null)
        {
            return Result.Failure("Yêu cầu đặt lại mật khẩu không hợp lệ.");
        }

        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            return Result.Failure(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        await _auditService.LogAsync("PasswordReset", "User", user.Id.ToString(), null, null, user.Id, user.Email, ct);
        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user == null)
        {
            return Result.Failure("Không tìm thấy tài khoản.");
        }

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return Result.Failure(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        await _auditService.LogAsync("PasswordChanged", "User", user.Id.ToString(), null, _tenantContext.CurrentTenantId, user.Id, user.Email, ct);
        return Result.Success();
    }

    private async Task<(Guid TenantId, string TenantCode, string TenantName, List<string> Roles, List<string> Permissions)?> ResolveMembershipAsync(
        Guid userId,
        Guid? preferredTenantId,
        CancellationToken ct)
    {
        var memberships = await _db.TenantUsers
            .IgnoreQueryFilters()
            .Include(tu => tu.Tenant)
            .Include(tu => tu.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Where(tu => tu.UserId == userId
                         && tu.Status == TenantUserStatus.Active
                         && (tu.Tenant.Status == TenantStatus.Active || tu.Tenant.Status == TenantStatus.Trial))
            .ToListAsync(ct);

        if (memberships.Count == 0)
        {
            return null;
        }

        var selected = preferredTenantId.HasValue
            ? memberships.FirstOrDefault(m => m.TenantId == preferredTenantId.Value)
            : memberships.OrderByDescending(m => m.IsDefaultTenant).First();

        if (selected == null)
        {
            return null;
        }

        var roles = selected.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
        var permissions = selected.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Code)
            .Distinct()
            .ToList();

        return (selected.TenantId, selected.Tenant.Code, selected.Tenant.Name, roles, permissions);
    }

    private static List<Claim> BuildClaims(
        ApplicationUser user,
        (Guid TenantId, string TenantCode, string TenantName, List<string> Roles, List<string> Permissions) membership)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.FullName),
            new(SystemConstants.TenantIdClaimType, membership.TenantId.ToString()),
            new(SystemConstants.TenantCodeClaimType, membership.TenantCode),
            new("tenant_name", membership.TenantName),
            new(SystemConstants.IsSystemAdminClaimType, user.IsSystemAdmin.ToString().ToLowerInvariant())
        };

        foreach (var role in membership.Roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var permission in membership.Permissions)
        {
            claims.Add(new Claim(SystemConstants.PermissionClaimType, permission));
        }

        return claims;
    }

    private async Task RecordLoginAuditAsync(
        Guid? tenantId,
        Guid? userId,
        string email,
        bool succeeded,
        string? failureReason,
        string? ipAddress,
        string? userAgent,
        CancellationToken ct)
    {
        _db.LoginAudits.Add(new LoginAudit
        {
            TenantId = tenantId,
            UserId = userId,
            Email = email,
            Succeeded = succeeded,
            FailureReason = failureReason,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            AttemptedAtUtc = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);
    }
}
