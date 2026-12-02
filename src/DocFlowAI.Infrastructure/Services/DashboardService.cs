using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;

    public DashboardService(DocFlowDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public async Task<DashboardMetricsDto> GetMetricsAsync(DashboardFilterRequest filter, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var todayStartUtc = DateTime.UtcNow.Date;

        var query = _db.Documents
            .AsNoTracking()
            .Where(d => d.TenantId == tenantId && !d.IsDeleted);

        if (filter.FromDate.HasValue)
        {
            var fromDt = filter.FromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(d => d.CreatedAtUtc >= fromDt);
        }

        if (filter.ToDate.HasValue)
        {
            var toDt = filter.ToDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(d => d.CreatedAtUtc <= toDt);
        }

        if (filter.DocumentTypeId.HasValue)
        {
            query = query.Where(d => d.DocumentTypeId == filter.DocumentTypeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Department))
        {
            query = query.Where(d => d.Department == filter.Department);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(d => d.Status == filter.Status.Value);
        }

        if (filter.SupplierId.HasValue)
        {
            query = query.Where(d => d.SupplierId == filter.SupplierId.Value);
        }

        if (filter.UploadedByUserId.HasValue)
        {
            query = query.Where(d => d.CreatedByUserId == filter.UploadedByUserId.Value);
        }

        var docs = await query
            .Select(d => new
            {
                d.Id,
                d.Status,
                d.DuplicateStatus,
                d.ConfidenceScore,
                d.TotalAmount,
                d.SupplierNameExtracted,
                d.CreatedAtUtc
            })
            .ToListAsync(ct);

        var total = docs.Count;
        var receivedToday = docs.Count(d => d.CreatedAtUtc >= todayStartUtc);
        var awaitingOcr = docs.Count(d => d.Status is DocumentProcessingStatus.Uploaded or DocumentProcessingStatus.Pending or DocumentProcessingStatus.Queued);
        var beingProcessed = docs.Count(d => d.Status is DocumentProcessingStatus.OcrProcessing or DocumentProcessingStatus.OcrCompleted or DocumentProcessingStatus.AiProcessing or DocumentProcessingStatus.ExtractionCompleted or DocumentProcessingStatus.Validating);
        var requiringReview = docs.Count(d => d.Status == DocumentProcessingStatus.ReviewRequired);
        var withErrors = docs.Count(d => d.Status == DocumentProcessingStatus.Failed);
        var awaitingApproval = docs.Count(d => d.Status == DocumentProcessingStatus.AwaitingApproval);
        var approved = docs.Count(d => d.Status is DocumentProcessingStatus.Approved or DocumentProcessingStatus.Finalized);
        var rejected = docs.Count(d => d.Status == DocumentProcessingStatus.Rejected);
        var duplicates = docs.Count(d => d.DuplicateStatus != DuplicateClassification.None);

        var docIds = docs.Select(d => d.Id).ToList();
        var usageData = await _db.AiUsageRecords
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && (u.DocumentId == null || docIds.Contains(u.DocumentId.Value)))
            .Select(u => new { u.EstimatedCostUsd, u.DurationMs })
            .ToListAsync(ct);

        var totalCost = usageData.Sum(u => u.EstimatedCostUsd);
        var avgTimeSec = usageData.Count > 0 ? usageData.Average(u => u.DurationMs) / 1000.0 : 0.0;
        var errorRate = total > 0 ? Math.Round(withErrors * 100.0 / total, 2) : 0.0;

        var trend = docs
            .GroupBy(d => d.CreatedAtUtc.Date)
            .OrderBy(g => g.Key)
            .TakeLast(14)
            .Select(g => new DailyVolumePoint(g.Key.ToString("dd/MM"), g.Count(), g.Sum(x => x.TotalAmount ?? 0m)))
            .ToList();

        var statusDist = docs
            .GroupBy(d => d.Status.ToString())
            .Select(g => new StatusDistributionPoint(g.Key, g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();

        var confidenceBuckets = new List<ConfidenceBucketPoint>
        {
            new("≥ 90%", docs.Count(d => d.ConfidenceScore >= 0.90m)),
            new("70% - 89%", docs.Count(d => d.ConfidenceScore >= 0.70m && d.ConfidenceScore < 0.90m)),
            new("< 70%", docs.Count(d => d.ConfidenceScore != null && d.ConfidenceScore < 0.70m)),
            new("Chưa có", docs.Count(d => d.ConfidenceScore == null))
        };

        var topSuppliers = docs
            .Where(d => !string.IsNullOrWhiteSpace(d.SupplierNameExtracted))
            .GroupBy(d => d.SupplierNameExtracted!)
            .Select(g => new TopSupplierPoint(g.Key, g.Count(), g.Sum(x => x.TotalAmount ?? 0m)))
            .OrderByDescending(x => x.TotalAmount)
            .Take(5)
            .ToList();

        return new DashboardMetricsDto(
            total, receivedToday, awaitingOcr, beingProcessed, requiringReview,
            withErrors, awaitingApproval, approved, rejected, duplicates,
            totalCost, Math.Round(avgTimeSec, 2), errorRate,
            trend, statusDist, confidenceBuckets, topSuppliers);
    }
}
