using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Application.Interfaces;

public sealed record DashboardFilterRequest(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? DocumentTypeId = null,
    string? Department = null,
    DocumentProcessingStatus? Status = null,
    Guid? SupplierId = null,
    Guid? UploadedByUserId = null);

public sealed record DailyVolumePoint(string DateLabel, int Count, decimal TotalAmount);
public sealed record StatusDistributionPoint(string Status, int Count);
public sealed record TopSupplierPoint(string SupplierName, int InvoiceCount, decimal TotalAmount);
public sealed record ConfidenceBucketPoint(string RangeLabel, int Count);

public sealed record DashboardMetricsDto(
    int TotalDocuments,
    int DocumentsReceivedToday,
    int DocumentsAwaitingOcr,
    int DocumentsBeingProcessed,
    int DocumentsRequiringReview,
    int DocumentsWithErrors,
    int DocumentsAwaitingApproval,
    int ApprovedDocuments,
    int RejectedDocuments,
    int DuplicateDocumentsDetected,
    decimal TotalProcessingCostUsd,
    double AverageProcessingTimeSeconds,
    double ErrorRatePercent,
    IReadOnlyList<DailyVolumePoint> ProcessingTrend,
    IReadOnlyList<StatusDistributionPoint> StatusDistribution,
    IReadOnlyList<ConfidenceBucketPoint> ConfidenceDistribution,
    IReadOnlyList<TopSupplierPoint> TopSuppliers);

public interface IDashboardService
{
    Task<DashboardMetricsDto> GetMetricsAsync(DashboardFilterRequest filter, CancellationToken ct = default);
}
