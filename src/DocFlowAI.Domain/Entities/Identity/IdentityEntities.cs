using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.Identity;

public sealed class Tenant : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string DefaultCurrency { get; set; } = "VND";
    public string CountryCode { get; set; } = "VN";
    public string TimeZoneId { get; set; } = "SE Asia Standard Time";
    public TenantStatus Status { get; set; } = TenantStatus.Active;

    public TenantSetting? Settings { get; set; }
    public ICollection<TenantUser> Users { get; set; } = [];
}

public sealed class TenantSetting : TenantBaseEntity
{
    public decimal RoundingTolerance { get; set; } = 1.00m;
    public decimal MatchingQuantityTolerancePercent { get; set; } = 0m;
    public decimal MatchingPriceTolerancePercent { get; set; } = 0m;
    public bool AllowMismatchAutoApproval { get; set; } = false;
    public int MaxUploadFileSizeMb { get; set; } = 25;
    public int MaxFilesPerBatch { get; set; } = 20;
    public int RetentionDays { get; set; } = 2555;
    public bool EnableEmailNotifications { get; set; } = true;
    public bool EnableDuplicateDetection { get; set; } = true;

    public Tenant Tenant { get; set; } = null!;
}

public sealed class AppRole : BaseEntity
{
    public Guid? TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSystemRole { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
    public ICollection<TenantUserRole> UserRoles { get; set; } = [];
}

public sealed class Permission : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed class RolePermission : BaseEntity
{
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }

    public AppRole Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}

public sealed class TenantUser : TenantBaseEntity
{
    public Guid UserId { get; set; }
    public string? Department { get; set; }
    public string? JobTitle { get; set; }
    public TenantUserStatus Status { get; set; } = TenantUserStatus.Active;
    public DateTime JoinedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsDefaultTenant { get; set; }

    public Tenant Tenant { get; set; } = null!;
    public ICollection<TenantUserRole> UserRoles { get; set; } = [];
}

public sealed class TenantUserRole : TenantBaseEntity
{
    public Guid TenantUserId { get; set; }
    public Guid RoleId { get; set; }

    public TenantUser TenantUser { get; set; } = null!;
    public AppRole Role { get; set; } = null!;
}

public sealed class UserInvitation : TenantBaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public Guid RoleId { get; set; }
    public string? Department { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsAccepted { get; set; }
    public DateTime? AcceptedAtUtc { get; set; }

    public Tenant Tenant { get; set; } = null!;
    public AppRole Role { get; set; } = null!;
}

public sealed class LoginAudit : BaseEntity
{
    public Guid? TenantId { get; set; }
    public Guid? UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public string? FailureReason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime AttemptedAtUtc { get; set; } = DateTime.UtcNow;
}
