using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.SaaS;

public sealed class SubscriptionPlan : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public SubscriptionTier Tier { get; set; }
    public decimal MonthlyPriceVnd { get; set; }
    public decimal AnnualPriceVnd { get; set; }
    public int MaxDocumentsPerMonth { get; set; }
    public int MaxStorageMb { get; set; }
    public int MaxUsers { get; set; }
    public int MaxAiExtractionsPerMonth { get; set; }
    public bool IncludesThreeWayMatching { get; set; }
    public bool IncludesApprovalWorkflow { get; set; }
    public bool IncludesReportingExport { get; set; }
    public bool IncludesApiAccess { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class TenantSubscription : TenantBaseEntity
{
    public Guid SubscriptionPlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateTime StartsAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime EndsAtUtc { get; set; }
    public DateTime? GracePeriodEndsAtUtc { get; set; }
    public bool AutoRenew { get; set; } = true;
    public string? Notes { get; set; }

    public SubscriptionPlan SubscriptionPlan { get; set; } = null!;
}

public sealed class UsageRecord : TenantBaseEntity
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int DocumentsUploaded { get; set; }
    public int OcrPagesProcessed { get; set; }
    public int AiExtractionsExecuted { get; set; }
    public long StorageBytesUsed { get; set; }
    public decimal EstimatedProcessingCostUsd { get; set; }
}

public sealed class StorageUsage : TenantBaseEntity
{
    public long TotalBytes { get; set; }
    public int TotalFiles { get; set; }
    public DateTime LastCalculatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class BillingRecord : TenantBaseEntity
{
    public Guid TenantSubscriptionId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal AmountVnd { get; set; }
    public string Currency { get; set; } = "VND";
    public string PaymentMethod { get; set; } = "ManualBankTransfer";
    public string Status { get; set; } = "Paid";
    public string? ExternalTransactionId { get; set; }
    public DateTime BilledAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAtUtc { get; set; }
    public string? Notes { get; set; }
}
