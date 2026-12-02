using System.Security.Cryptography;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Identity;
using DocFlowAI.Domain.Entities.SaaS;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Identity;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class TenantManagementService : ITenantManagementService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;

    public TenantManagementService(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        UserManager<ApplicationUser> userManager,
        IAuditService auditService,
        IEmailService emailService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _userManager = userManager;
        _auditService = auditService;
        _emailService = emailService;
    }

    public async Task<TenantDetailDto?> GetCurrentTenantAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var tenant = await _db.Tenants
            .Include(t => t.Settings)
            .FirstOrDefaultAsync(t => t.Id == tenantId, ct);

        if (tenant == null)
        {
            return null;
        }

        var settings = tenant.Settings ?? new TenantSetting { TenantId = tenant.Id };
        return new TenantDetailDto(
            tenant.Id, tenant.Code, tenant.Name, tenant.TaxCode, tenant.Address,
            tenant.ContactEmail, tenant.ContactPhone, tenant.DefaultCurrency, tenant.CountryCode, tenant.Status,
            settings.RoundingTolerance, settings.MatchingQuantityTolerancePercent,
            settings.MatchingPriceTolerancePercent, settings.AllowMismatchAutoApproval,
            settings.MaxUploadFileSizeMb, settings.MaxFilesPerBatch, settings.RetentionDays,
            settings.EnableEmailNotifications, settings.EnableDuplicateDetection);
    }

    public async Task<Result> UpdateCurrentTenantAsync(UpdateTenantProfileRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var tenant = await _db.Tenants
            .Include(t => t.Settings)
            .FirstOrDefaultAsync(t => t.Id == tenantId, ct);

        if (tenant == null)
        {
            return Result.Failure("Không tìm thấy thông tin doanh nghiệp.");
        }

        tenant.Name = request.Name.Trim();
        tenant.TaxCode = request.TaxCode?.Trim();
        tenant.Address = request.Address?.Trim();
        tenant.ContactEmail = request.ContactEmail?.Trim();
        tenant.ContactPhone = request.ContactPhone?.Trim();
        tenant.DefaultCurrency = string.IsNullOrWhiteSpace(request.DefaultCurrency) ? "VND" : request.DefaultCurrency.Trim().ToUpperInvariant();

        if (tenant.Settings == null)
        {
            tenant.Settings = new TenantSetting { TenantId = tenant.Id };
            _db.TenantSettings.Add(tenant.Settings);
        }

        tenant.Settings.RoundingTolerance = request.RoundingTolerance;
        tenant.Settings.MatchingQuantityTolerancePercent = request.MatchingQuantityTolerancePercent;
        tenant.Settings.MatchingPriceTolerancePercent = request.MatchingPriceTolerancePercent;
        tenant.Settings.AllowMismatchAutoApproval = request.AllowMismatchAutoApproval;
        tenant.Settings.MaxUploadFileSizeMb = Math.Clamp(request.MaxUploadFileSizeMb, 1, 100);
        tenant.Settings.MaxFilesPerBatch = Math.Clamp(request.MaxFilesPerBatch, 1, 50);
        tenant.Settings.EnableEmailNotifications = request.EnableEmailNotifications;
        tenant.Settings.EnableDuplicateDetection = request.EnableDuplicateDetection;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("TenantUpdated", "Tenant", tenant.Id.ToString(), new { tenant.Name, tenant.TaxCode }, ct: ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<TenantSummaryDto>> GetUserTenantsAsync(Guid userId, CancellationToken ct = default)
    {
        var tenantIds = await _db.TenantUsers
            .IgnoreQueryFilters()
            .Where(tu => tu.UserId == userId && tu.Status == TenantUserStatus.Active)
            .Select(tu => tu.TenantId)
            .ToListAsync(ct);

        return await BuildTenantSummariesAsync(t => tenantIds.Contains(t.Id), ct);
    }

    public async Task<IReadOnlyList<TenantSummaryDto>> GetAllTenantsForAdminAsync(CancellationToken ct = default)
    {
        if (!_tenantContext.IsSystemAdmin && !_tenantContext.HasPermission(Permissions.SystemAdminAccess))
        {
            throw new UnauthorizedAccessException("Chỉ quản trị viên hệ thống mới có quyền xem toàn bộ danh sách Tenant.");
        }

        return await BuildTenantSummariesAsync(_ => true, ct);
    }

    public async Task<Result> UpdateTenantStatusByAdminAsync(Guid tenantId, TenantStatus status, CancellationToken ct = default)
    {
        if (!_tenantContext.IsSystemAdmin && !_tenantContext.HasPermission(Permissions.SystemAdminAccess))
        {
            return Result.Failure("Không có quyền quản trị hệ thống.");
        }

        var tenant = await _db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        if (tenant == null)
        {
            return Result.Failure("Không tìm thấy Tenant.");
        }

        var oldStatus = tenant.Status;
        tenant.Status = status;
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("AdminTenantStatusChanged", "Tenant", tenantId.ToString(), new { oldStatus, newStatus = status }, tenantId, ct: ct);
        return Result.Success();
    }

    private async Task<IReadOnlyList<TenantSummaryDto>> BuildTenantSummariesAsync(
        System.Linq.Expressions.Expression<Func<Tenant, bool>> predicate,
        CancellationToken ct)
    {
        var tenants = await _db.Tenants.Where(predicate).OrderBy(t => t.Name).ToListAsync(ct);
        var result = new List<TenantSummaryDto>(tenants.Count);

        foreach (var t in tenants)
        {
            var userCount = await _db.TenantUsers.IgnoreQueryFilters().CountAsync(u => u.TenantId == t.Id, ct);
            var docCount = await _db.Documents.IgnoreQueryFilters().CountAsync(d => d.TenantId == t.Id && !d.IsDeleted, ct);
            var sub = await _db.TenantSubscriptions.IgnoreQueryFilters()
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.TenantId == t.Id)
                .OrderByDescending(s => s.CreatedAtUtc)
                .FirstOrDefaultAsync(ct);

            result.Add(new TenantSummaryDto(
                t.Id, t.Code, t.Name, t.TaxCode, t.DefaultCurrency, t.Status,
                sub?.SubscriptionPlan.Name ?? "Chưa đăng ký", userCount, docCount, t.CreatedAtUtc));
        }

        return result;
    }

    public async Task<IReadOnlyList<TenantUserDto>> GetTenantUsersAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var tenantUsers = await _db.TenantUsers
            .Include(tu => tu.UserRoles)
                .ThenInclude(ur => ur.Role)
            .Where(tu => tu.TenantId == tenantId)
            .ToListAsync(ct);

        var userIds = tenantUsers.Select(tu => tu.UserId).ToList();
        var appUsers = await _db.Users
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        return tenantUsers.Select(tu =>
        {
            appUsers.TryGetValue(tu.UserId, out var u);
            return new TenantUserDto(
                tu.Id,
                tu.UserId,
                u?.FullName ?? "(Unknown)",
                u?.Email ?? "",
                tu.Department,
                tu.JobTitle,
                tu.Status,
                tu.UserRoles.Select(ur => ur.Role.Name).ToList(),
                tu.JoinedAtUtc);
        }).OrderBy(x => x.FullName).ToList();
    }

    public async Task<IReadOnlyList<UserInvitationDto>> GetPendingInvitationsAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        return await _db.UserInvitations
            .Include(i => i.Role)
            .Where(i => i.TenantId == tenantId && !i.IsAccepted)
            .OrderByDescending(i => i.CreatedAtUtc)
            .Select(i => new UserInvitationDto(i.Id, i.Email, i.FullName, i.Role.DisplayName, i.Department, i.Token, i.ExpiresAtUtc, i.IsAccepted))
            .ToListAsync(ct);
    }

    public async Task<Result<UserInvitationDto>> InviteUserAsync(string email, string fullName, Guid roleId, string? department, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var normalizedEmail = email.Trim().ToLowerInvariant();

        // Check subscription user limit
        var activeSub = await _db.TenantSubscriptions
            .Include(s => s.SubscriptionPlan)
            .Where(s => s.TenantId == tenantId && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing))
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (activeSub != null)
        {
            var currentUserCount = await _db.TenantUsers.CountAsync(tu => tu.TenantId == tenantId && tu.Status == TenantUserStatus.Active, ct);
            if (currentUserCount >= activeSub.SubscriptionPlan.MaxUsers)
            {
                return Result<UserInvitationDto>.Failure(
                    $"Gói '{activeSub.SubscriptionPlan.Name}' chỉ hỗ trợ tối đa {activeSub.SubscriptionPlan.MaxUsers} người dùng. Vui lòng nâng cấp gói.");
            }
        }

        var role = await _db.AppRoles.FirstOrDefaultAsync(r => r.Id == roleId && (r.TenantId == null || r.TenantId == tenantId), ct);
        if (role == null || role.Name == RoleNames.SystemAdmin)
        {
            return Result<UserInvitationDto>.Failure("Vai trò được chọn không hợp lệ.");
        }

        // If user already exists in Tenant, reject duplicate
        var existingUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser != null)
        {
            var alreadyMember = await _db.TenantUsers.AnyAsync(tu => tu.TenantId == tenantId && tu.UserId == existingUser.Id, ct);
            if (alreadyMember)
            {
                return Result<UserInvitationDto>.Failure("Người dùng này đã là thành viên của doanh nghiệp.");
            }
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var invitation = new UserInvitation
        {
            TenantId = tenantId,
            Email = normalizedEmail,
            FullName = fullName.Trim(),
            RoleId = role.Id,
            Department = department?.Trim(),
            Token = token,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(7),
            IsAccepted = false
        };

        _db.UserInvitations.Add(invitation);
        await _db.SaveChangesAsync(ct);

        await _emailService.SendAsync(
            normalizedEmail,
            "Lời mời tham gia DocFlow AI",
            $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(fullName)},</p><p>Bạn được mời tham gia DocFlow AI với vai trò <strong>{System.Net.WebUtility.HtmlEncode(role.DisplayName)}</strong>. Mã lời mời: <code>{token}</code></p>",
            ct);

        await _auditService.LogAsync("UserInvited", "UserInvitation", invitation.Id.ToString(), new { normalizedEmail, role = role.Name }, ct: ct);

        return Result<UserInvitationDto>.Success(new UserInvitationDto(
            invitation.Id, invitation.Email, invitation.FullName, role.DisplayName, invitation.Department,
            invitation.Token, invitation.ExpiresAtUtc, invitation.IsAccepted));
    }

    public async Task<Result> AcceptInvitationAsync(string token, string password, string? fullNameOverride = null, CancellationToken ct = default)
    {
        var invitation = await _db.UserInvitations
            .IgnoreQueryFilters()
            .Include(i => i.Role)
            .FirstOrDefaultAsync(i => i.Token == token.Trim(), ct);

        if (invitation == null || invitation.IsAccepted || invitation.ExpiresAtUtc < DateTime.UtcNow)
        {
            return Result.Failure("Lời mời không tồn tại, đã được sử dụng hoặc đã hết hạn.");
        }

        var user = await _userManager.FindByEmailAsync(invitation.Email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = invitation.Email,
                Email = invitation.Email,
                FullName = string.IsNullOrWhiteSpace(fullNameOverride) ? invitation.FullName : fullNameOverride.Trim(),
                EmailConfirmed = true,
                IsActive = true,
                PreferredLanguage = "vi-VN"
            };
            var res = await _userManager.CreateAsync(user, password);
            if (!res.Succeeded)
            {
                return Result.Failure(string.Join("; ", res.Errors.Select(e => e.Description)));
            }
        }

        var existsMember = await _db.TenantUsers.IgnoreQueryFilters()
            .AnyAsync(tu => tu.TenantId == invitation.TenantId && tu.UserId == user.Id, ct);

        if (!existsMember)
        {
            var tenantUser = new TenantUser
            {
                TenantId = invitation.TenantId,
                UserId = user.Id,
                Department = invitation.Department,
                Status = TenantUserStatus.Active,
                IsDefaultTenant = true
            };
            _db.TenantUsers.Add(tenantUser);
            _db.TenantUserRoles.Add(new TenantUserRole
            {
                TenantId = invitation.TenantId,
                TenantUserId = tenantUser.Id,
                RoleId = invitation.RoleId
            });
        }

        invitation.IsAccepted = true;
        invitation.AcceptedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("InvitationAccepted", "UserInvitation", invitation.Id.ToString(), new { invitation.Email }, invitation.TenantId, user.Id, user.Email, ct);
        return Result.Success();
    }

    public async Task<Result> UpdateUserRolesAndStatusAsync(Guid tenantUserId, IReadOnlyList<Guid> roleIds, TenantUserStatus status, string? department, string? jobTitle, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var tenantUser = await _db.TenantUsers
            .Include(tu => tu.UserRoles)
            .FirstOrDefaultAsync(tu => tu.Id == tenantUserId && tu.TenantId == tenantId, ct);

        if (tenantUser == null)
        {
            return Result.Failure("Không tìm thấy thành viên trong doanh nghiệp.");
        }

        tenantUser.Status = status;
        tenantUser.Department = department?.Trim();
        tenantUser.JobTitle = jobTitle?.Trim();

        if (roleIds.Count > 0)
        {
            var validRoleIds = await _db.AppRoles
                .Where(r => roleIds.Contains(r.Id) && (r.TenantId == null || r.TenantId == tenantId) && r.Name != RoleNames.SystemAdmin)
                .Select(r => r.Id)
                .ToListAsync(ct);

            _db.TenantUserRoles.RemoveRange(tenantUser.UserRoles);
            foreach (var rId in validRoleIds)
            {
                _db.TenantUserRoles.Add(new TenantUserRole
                {
                    TenantId = tenantId,
                    TenantUserId = tenantUser.Id,
                    RoleId = rId
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("UserRolesUpdated", "TenantUser", tenantUserId.ToString(), new { status, roleIds }, ct: ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.CurrentTenantId;
        return await _db.AppRoles
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .Where(r => (r.TenantId == null || r.TenantId == tenantId) && r.Name != RoleNames.SystemAdmin)
            .OrderBy(r => r.DisplayName)
            .Select(r => new RoleDto(
                r.Id, r.Name, r.DisplayName, r.Description, r.IsSystemRole,
                r.RolePermissions.Select(rp => rp.Permission.Code).ToList()))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<(Guid Id, string Code, string Module, string Description)>> GetAllPermissionsAsync(CancellationToken ct = default)
    {
        var items = await _db.Permissions
            .Where(p => p.Code != Permissions.SystemAdminAccess)
            .OrderBy(p => p.Module)
            .ThenBy(p => p.Code)
            .ToListAsync(ct);

        return items.Select(p => (p.Id, p.Code, p.Module, p.Description)).ToList();
    }

    public async Task<Result> UpdateRolePermissionsAsync(Guid roleId, IReadOnlyList<string> permissionCodes, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var role = await _db.AppRoles
            .Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.Id == roleId && (r.TenantId == null || r.TenantId == tenantId), ct);

        if (role == null || role.Name == RoleNames.SystemAdmin || role.Name == RoleNames.TenantOwner)
        {
            return Result.Failure("Không thể chỉnh sửa quyền của vai trò hệ thống cố định này.");
        }

        var validPerms = await _db.Permissions
            .Where(p => permissionCodes.Contains(p.Code) && p.Code != Permissions.SystemAdminAccess)
            .ToListAsync(ct);

        _db.RolePermissions.RemoveRange(role.RolePermissions);
        foreach (var perm in validPerms)
        {
            _db.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = perm.Id
            });
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("RolePermissionsUpdated", "AppRole", roleId.ToString(), new { role.Name, permissionCodes }, ct: ct);
        return Result.Success();
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(PaginationRequest request, string? actionFilter = null, string? entityType = null, bool allTenants = false, CancellationToken ct = default)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!allTenants || !_tenantContext.IsSystemAdmin)
        {
            var tenantId = _tenantContext.RequireTenantId();
            query = query.Where(a => a.TenantId == tenantId);
        }

        if (!string.IsNullOrWhiteSpace(actionFilter))
        {
            query = query.Where(a => a.Action.Contains(actionFilter.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            query = query.Where(a => a.EntityType == entityType.Trim());
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(a =>
                (a.UserEmail != null && a.UserEmail.Contains(term)) ||
                a.Action.Contains(term) ||
                a.EntityId.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.OccurredAtUtc)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(a => new AuditLogDto(
                a.Id, a.TenantId, a.UserEmail, a.Action, a.EntityType, a.EntityId, a.IpAddress, a.DetailsJson, a.OccurredAtUtc))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>
        {
            Items = items,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }
}
