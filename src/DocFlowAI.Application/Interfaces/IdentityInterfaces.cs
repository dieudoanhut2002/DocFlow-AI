using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record RegisterCompanyRequest(
    string FullName,
    string Email,
    string Password,
    string CompanyName,
    string? TaxCode = null,
    string? ContactPhone = null,
    string? Address = null);

public sealed record RegisterResult(
    Guid UserId,
    Guid TenantId,
    string Email,
    string? EmailConfirmationToken);

public sealed record LoginResultDto(
    Guid UserId,
    Guid TenantId,
    string TenantName,
    string Email,
    string FullName,
    bool IsSystemAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record TenantSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string? TaxCode,
    string DefaultCurrency,
    TenantStatus Status,
    string SubscriptionPlanName,
    int UserCount,
    int DocumentCount,
    DateTime CreatedAtUtc);

public sealed record TenantDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? TaxCode,
    string? Address,
    string? ContactEmail,
    string? ContactPhone,
    string DefaultCurrency,
    string CountryCode,
    TenantStatus Status,
    decimal RoundingTolerance,
    decimal MatchingQuantityTolerancePercent,
    decimal MatchingPriceTolerancePercent,
    bool AllowMismatchAutoApproval,
    int MaxUploadFileSizeMb,
    int MaxFilesPerBatch,
    int RetentionDays,
    bool EnableEmailNotifications,
    bool EnableDuplicateDetection);

public sealed record UpdateTenantProfileRequest(
    string Name,
    string? TaxCode,
    string? Address,
    string? ContactEmail,
    string? ContactPhone,
    string DefaultCurrency,
    decimal RoundingTolerance,
    decimal MatchingQuantityTolerancePercent,
    decimal MatchingPriceTolerancePercent,
    bool AllowMismatchAutoApproval,
    int MaxUploadFileSizeMb,
    int MaxFilesPerBatch,
    bool EnableEmailNotifications,
    bool EnableDuplicateDetection);

public sealed record TenantUserDto(
    Guid TenantUserId,
    Guid UserId,
    string FullName,
    string Email,
    string? Department,
    string? JobTitle,
    TenantUserStatus Status,
    IReadOnlyList<string> Roles,
    DateTime JoinedAtUtc);

public sealed record UserInvitationDto(
    Guid Id,
    string Email,
    string FullName,
    string RoleName,
    string? Department,
    string Token,
    DateTime ExpiresAtUtc,
    bool IsAccepted);

public sealed record RoleDto(
    Guid Id,
    string Name,
    string DisplayName,
    string Description,
    bool IsSystemRole,
    IReadOnlyList<string> PermissionCodes);

public sealed record AuditLogDto(
    Guid Id,
    Guid? TenantId,
    string? UserEmail,
    string Action,
    string EntityType,
    string EntityId,
    string? IpAddress,
    string? DetailsJson,
    DateTime OccurredAtUtc);

public interface ITenantManagementService
{
    Task<TenantDetailDto?> GetCurrentTenantAsync(CancellationToken ct = default);
    Task<Result> UpdateCurrentTenantAsync(UpdateTenantProfileRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<TenantSummaryDto>> GetUserTenantsAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<TenantSummaryDto>> GetAllTenantsForAdminAsync(CancellationToken ct = default);
    Task<Result> UpdateTenantStatusByAdminAsync(Guid tenantId, TenantStatus status, CancellationToken ct = default);
    Task<IReadOnlyList<TenantUserDto>> GetTenantUsersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<UserInvitationDto>> GetPendingInvitationsAsync(CancellationToken ct = default);
    Task<Result<UserInvitationDto>> InviteUserAsync(string email, string fullName, Guid roleId, string? department, CancellationToken ct = default);
    Task<Result> AcceptInvitationAsync(string token, string password, string? fullNameOverride = null, CancellationToken ct = default);
    Task<Result> UpdateUserRolesAndStatusAsync(Guid tenantUserId, IReadOnlyList<Guid> roleIds, TenantUserStatus status, string? department, string? jobTitle, CancellationToken ct = default);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<(Guid Id, string Code, string Module, string Description)>> GetAllPermissionsAsync(CancellationToken ct = default);
    Task<Result> UpdateRolePermissionsAsync(Guid roleId, IReadOnlyList<string> permissionCodes, CancellationToken ct = default);
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(PaginationRequest request, string? actionFilter = null, string? entityType = null, bool allTenants = false, CancellationToken ct = default);
}
