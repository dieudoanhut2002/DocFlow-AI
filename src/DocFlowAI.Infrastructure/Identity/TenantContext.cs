using System.Security.Claims;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Http;

namespace DocFlowAI.Infrastructure.Identity;

public sealed class TenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private static readonly AsyncLocal<ScopedContext?> BackgroundScope = new();

    private sealed record ScopedContext(
        Guid TenantId,
        Guid? UserId,
        string? UserEmail,
        bool IsSystemAdmin);

    public TenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? CurrentTenantId
    {
        get
        {
            if (BackgroundScope.Value != null)
            {
                return BackgroundScope.Value.TenantId;
            }

            var claim = _httpContextAccessor.HttpContext?.User?.FindFirstValue(SystemConstants.TenantIdClaimType);
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public Guid? CurrentUserId
    {
        get
        {
            if (BackgroundScope.Value != null)
            {
                return BackgroundScope.Value.UserId;
            }

            var claim = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public string? CurrentUserEmail
    {
        get
        {
            if (BackgroundScope.Value != null)
            {
                return BackgroundScope.Value.UserEmail;
            }

            return _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);
        }
    }

    public bool IsSystemAdmin
    {
        get
        {
            if (BackgroundScope.Value != null)
            {
                return BackgroundScope.Value.IsSystemAdmin;
            }

            var claim = _httpContextAccessor.HttpContext?.User?.FindFirstValue(SystemConstants.IsSystemAdminClaimType);
            return bool.TryParse(claim, out var val) && val;
        }
    }

    public bool IsAuthenticated =>
        BackgroundScope.Value != null ||
        (_httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false);

    public IReadOnlyCollection<string> Permissions =>
        _httpContextAccessor.HttpContext?.User?
            .FindAll(SystemConstants.PermissionClaimType)
            .Select(c => c.Value)
            .ToArray() ?? [];

    public bool HasPermission(string permission)
    {
        if (BackgroundScope.Value != null)
        {
            return true;
        }

        if (IsSystemAdmin)
        {
            return true;
        }

        return _httpContextAccessor.HttpContext?.User?
            .HasClaim(SystemConstants.PermissionClaimType, permission) ?? false;
    }

    public Guid RequireTenantId()
    {
        return CurrentTenantId ?? throw new UnauthorizedAccessException("Chưa xác định doanh nghiệp (Tenant) hiện tại.");
    }

    public Guid RequireUserId()
    {
        return CurrentUserId ?? throw new UnauthorizedAccessException("Chưa xác định người dùng hiện tại.");
    }

    public IDisposable BeginScope(Guid tenantId, Guid? userId = null, string? userEmail = null, bool isSystemAdmin = false)
    {
        var previous = BackgroundScope.Value;
        BackgroundScope.Value = new ScopedContext(tenantId, userId, userEmail, isSystemAdmin);
        return new ScopeHandle(previous);
    }

    private sealed class ScopeHandle(ScopedContext? previous) : IDisposable
    {
        public void Dispose() => BackgroundScope.Value = previous;
    }
}
