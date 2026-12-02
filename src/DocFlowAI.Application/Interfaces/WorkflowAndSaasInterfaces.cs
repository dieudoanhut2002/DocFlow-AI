using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record WorkflowStepInput(
    int StepOrder,
    string StepName,
    string ApproverRoleName,
    Guid? SpecificApproverUserId,
    int SlaHours);

public sealed record WorkflowDefinitionDto(
    Guid Id,
    string Name,
    string? Description,
    DocumentCategory? DocumentCategory,
    decimal? MinAmountThreshold,
    decimal? MaxAmountThreshold,
    string? DepartmentFilter,
    bool RequireCleanValidation,
    bool RequireMatchedStatus,
    bool IsDefault,
    bool IsActive,
    IReadOnlyList<WorkflowStepInput> Steps);

public sealed record SaveWorkflowDefinitionRequest(
    string Name,
    string? Description,
    DocumentCategory? DocumentCategory,
    decimal? MinAmountThreshold,
    decimal? MaxAmountThreshold,
    string? DepartmentFilter,
    bool RequireCleanValidation,
    bool RequireMatchedStatus,
    bool IsDefault,
    bool IsActive,
    IReadOnlyList<WorkflowStepInput> Steps);

public sealed record ApprovalRequestDto(
    Guid Id,
    Guid WorkflowInstanceId,
    Guid DocumentId,
    string? DocumentNumber,
    string? SupplierName,
    decimal? TotalAmount,
    string Currency,
    int StepOrder,
    string StepName,
    string AssignedRoleName,
    Guid? AssignedToUserId,
    Guid? DelegatedToUserId,
    ApprovalStatus Status,
    DateTime DueAtUtc,
    DateTime CreatedAtUtc);

public sealed record ApprovalHistoryItemDto(
    Guid ActionId,
    int StepOrder,
    string StepName,
    ApprovalActionType ActionType,
    string ActorEmail,
    string? Comment,
    DateTime ActionedAtUtc);

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    string? LinkUrl,
    bool IsRead,
    DateTime CreatedAtUtc);

public sealed record SubscriptionPlanDto(
    Guid Id,
    string Code,
    string Name,
    SubscriptionTier Tier,
    decimal MonthlyPriceVnd,
    decimal AnnualPriceVnd,
    int MaxDocumentsPerMonth,
    int MaxStorageMb,
    int MaxUsers,
    int MaxAiExtractionsPerMonth,
    bool IncludesThreeWayMatching,
    bool IncludesApprovalWorkflow,
    bool IncludesReportingExport,
    bool IncludesApiAccess);

public sealed record TenantSubscriptionInfoDto(
    Guid SubscriptionId,
    SubscriptionPlanDto Plan,
    SubscriptionStatus Status,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    DateTime? GracePeriodEndsAtUtc,
    int DocumentsUsedThisMonth,
    int AiExtractionsUsedThisMonth,
    long StorageBytesUsed,
    int ActiveUsersCount,
    bool IsApproachingLimit,
    bool IsQuotaExceeded);

public sealed record BillingRecordDto(
    Guid Id,
    string InvoiceNumber,
    decimal AmountVnd,
    string Currency,
    string PaymentMethod,
    string Status,
    DateTime BilledAtUtc,
    DateTime? PaidAtUtc,
    string? Notes);

public sealed record ReportSummaryDto(
    IReadOnlyList<(string Period, int Total, int Approved, int Failed)> ProcessedByPeriod,
    IReadOnlyList<(string SupplierName, int InvoiceCount, decimal TotalAmount, decimal TotalVat)> BySupplier,
    decimal TotalVatAmount,
    int AwaitingApprovalCount,
    int ProcessingFailureCount,
    int DuplicateCount,
    int MatchingDiscrepancyCount,
    decimal AverageOcrConfidence,
    decimal TotalEstimatedCostUsd,
    double AverageProcessingDurationSeconds,
    IReadOnlyList<(string UserEmail, int UploadedCount, int ApprovedCount)> UserProductivity);

public interface IApprovalWorkflowService
{
    Task<IReadOnlyList<WorkflowDefinitionDto>> GetWorkflowDefinitionsAsync(CancellationToken ct = default);
    Task<Result<Guid>> SaveWorkflowDefinitionAsync(Guid? id, SaveWorkflowDefinitionRequest request, CancellationToken ct = default);
    Task<Result> SubmitForApprovalAsync(Guid documentId, CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalRequestDto>> GetMyPendingApprovalsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalRequestDto>> GetAllPendingApprovalsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalHistoryItemDto>> GetApprovalHistoryAsync(Guid? documentId = null, CancellationToken ct = default);
    Task<Result> ProcessApprovalActionAsync(Guid approvalRequestId, ApprovalActionType actionType, string? comment, Guid? delegateToUserId = null, CancellationToken ct = default);
    Task<Result> FinalizeDocumentAsync(Guid documentId, CancellationToken ct = default);
}

public interface INotificationService
{
    Task NotifyAsync(
        Guid tenantId,
        Guid recipientUserId,
        NotificationType type,
        string title,
        string message,
        string? linkUrl = null,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        bool sendEmail = true,
        CancellationToken ct = default);

    Task<IReadOnlyList<NotificationDto>> GetMyNotificationsAsync(bool unreadOnly = false, int take = 50, CancellationToken ct = default);
    Task<int> GetUnreadCountAsync(CancellationToken ct = default);
    Task MarkAsReadAsync(Guid notificationId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(CancellationToken ct = default);
}

public interface IReportService
{
    Task<ReportSummaryDto> GenerateReportAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default);
    Task<byte[]> ExportReportExcelAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default);
    Task<byte[]> ExportReportPdfAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default);
}

public interface ISubscriptionService
{
    Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken ct = default);
    Task<TenantSubscriptionInfoDto?> GetCurrentSubscriptionAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BillingRecordDto>> GetBillingHistoryAsync(CancellationToken ct = default);
    Task<Result> CheckUploadQuotaAsync(Guid tenantId, long additionalBytes, CancellationToken ct = default);
    Task<Result> CheckAiQuotaAsync(Guid tenantId, CancellationToken ct = default);
    Task RecordDocumentUsageAsync(Guid tenantId, long bytesAdded, int ocrPages, int aiExtractions, decimal costUsd, CancellationToken ct = default);
    Task<Result> ChangePlanAsync(Guid planId, string paymentMethod, string? notes, CancellationToken ct = default);
}

public interface IDemoDataSeeder
{
    Task<Result<string>> ImportSampleDatasetForCurrentTenantAsync(CancellationToken ct = default);
}
