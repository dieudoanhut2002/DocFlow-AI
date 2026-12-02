using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.SaaS;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IAuditService _auditService;

    public SubscriptionService(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IPaymentGateway paymentGateway,
        IAuditService auditService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _paymentGateway = paymentGateway;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken ct = default)
    {
        return await _db.SubscriptionPlans
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.MonthlyPriceVnd)
            .Select(p => new SubscriptionPlanDto(
                p.Id, p.Code, p.Name, p.Tier, p.MonthlyPriceVnd, p.AnnualPriceVnd,
                p.MaxDocumentsPerMonth, p.MaxStorageMb, p.MaxUsers, p.MaxAiExtractionsPerMonth,
                p.IncludesThreeWayMatching, p.IncludesApprovalWorkflow, p.IncludesReportingExport, p.IncludesApiAccess))
            .ToListAsync(ct);
    }

    public async Task<TenantSubscriptionInfoDto?> GetCurrentSubscriptionAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var sub = await _db.TenantSubscriptions
            .Include(s => s.SubscriptionPlan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (sub == null) return null;

        var now = DateTime.UtcNow;
        var usage = await _db.UsageRecords.FirstOrDefaultAsync(u => u.TenantId == tenantId && u.Year == now.Year && u.Month == now.Month, ct);
        var storage = await _db.StorageUsages.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        var userCount = await _db.TenantUsers.CountAsync(tu => tu.TenantId == tenantId && tu.Status == TenantUserStatus.Active, ct);

        var docsUsed = usage?.DocumentsUploaded ?? 0;
        var aiUsed = usage?.AiExtractionsExecuted ?? 0;
        var bytesUsed = storage?.TotalBytes ?? 0L;
        var maxStorageBytes = sub.SubscriptionPlan.MaxStorageMb * 1024L * 1024L;

        var approaching = docsUsed >= sub.SubscriptionPlan.MaxDocumentsPerMonth * 0.8 ||
                          bytesUsed >= maxStorageBytes * 0.8;
        var exceeded = docsUsed >= sub.SubscriptionPlan.MaxDocumentsPerMonth ||
                       bytesUsed >= maxStorageBytes ||
                       sub.Status == SubscriptionStatus.Expired;

        return new TenantSubscriptionInfoDto(
            sub.Id,
            new SubscriptionPlanDto(
                sub.SubscriptionPlan.Id, sub.SubscriptionPlan.Code, sub.SubscriptionPlan.Name, sub.SubscriptionPlan.Tier,
                sub.SubscriptionPlan.MonthlyPriceVnd, sub.SubscriptionPlan.AnnualPriceVnd,
                sub.SubscriptionPlan.MaxDocumentsPerMonth, sub.SubscriptionPlan.MaxStorageMb,
                sub.SubscriptionPlan.MaxUsers, sub.SubscriptionPlan.MaxAiExtractionsPerMonth,
                sub.SubscriptionPlan.IncludesThreeWayMatching, sub.SubscriptionPlan.IncludesApprovalWorkflow,
                sub.SubscriptionPlan.IncludesReportingExport, sub.SubscriptionPlan.IncludesApiAccess),
            sub.Status, sub.StartsAtUtc, sub.EndsAtUtc, sub.GracePeriodEndsAtUtc,
            docsUsed, aiUsed, bytesUsed, userCount, approaching, exceeded);
    }

    public async Task<IReadOnlyList<BillingRecordDto>> GetBillingHistoryAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        return await _db.BillingRecords
            .Where(b => b.TenantId == tenantId)
            .OrderByDescending(b => b.BilledAtUtc)
            .Select(b => new BillingRecordDto(b.Id, b.InvoiceNumber, b.AmountVnd, b.Currency, b.PaymentMethod, b.Status, b.BilledAtUtc, b.PaidAtUtc, b.Notes))
            .ToListAsync(ct);
    }

    public async Task<Result> CheckUploadQuotaAsync(Guid tenantId, long additionalBytes, CancellationToken ct = default)
    {
        var sub = await _db.TenantSubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.SubscriptionPlan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (sub == null) return Result.Success();
        if (sub.Status is SubscriptionStatus.Expired or SubscriptionStatus.Cancelled)
        {
            return Result.Failure("Gói dịch vụ của doanh nghiệp đã hết hạn hoặc bị hủy. Vui lòng gia hạn.");
        }

        var now = DateTime.UtcNow;
        var usage = await _db.UsageRecords.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.TenantId == tenantId && u.Year == now.Year && u.Month == now.Month, ct);

        if (usage != null && usage.DocumentsUploaded >= sub.SubscriptionPlan.MaxDocumentsPerMonth)
        {
            return Result.Failure($"Đã đạt giới hạn {sub.SubscriptionPlan.MaxDocumentsPerMonth} chứng từ/tháng của gói '{sub.SubscriptionPlan.Name}'.");
        }

        var storage = await _db.StorageUsages.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        var maxBytes = sub.SubscriptionPlan.MaxStorageMb * 1024L * 1024L;
        if (storage != null && (storage.TotalBytes + additionalBytes) > maxBytes)
        {
            return Result.Failure($"Đã đạt giới hạn dung lượng lưu trữ ({sub.SubscriptionPlan.MaxStorageMb} MB) của gói '{sub.SubscriptionPlan.Name}'.");
        }

        return Result.Success();
    }

    public async Task<Result> CheckAiQuotaAsync(Guid tenantId, CancellationToken ct = default)
    {
        var sub = await _db.TenantSubscriptions
            .IgnoreQueryFilters()
            .Include(s => s.SubscriptionPlan)
            .Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (sub == null) return Result.Success();

        var now = DateTime.UtcNow;
        var usage = await _db.UsageRecords.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.TenantId == tenantId && u.Year == now.Year && u.Month == now.Month, ct);

        if (usage != null && usage.AiExtractionsExecuted >= sub.SubscriptionPlan.MaxAiExtractionsPerMonth)
        {
            return Result.Failure($"Đã đạt giới hạn {sub.SubscriptionPlan.MaxAiExtractionsPerMonth} lượt trích xuất AI trong tháng.");
        }

        return Result.Success();
    }

    public async Task RecordDocumentUsageAsync(Guid tenantId, long bytesAdded, int ocrPages, int aiExtractions, decimal costUsd, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var usage = await _db.UsageRecords.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.TenantId == tenantId && u.Year == now.Year && u.Month == now.Month, ct);

        if (usage == null)
        {
            usage = new UsageRecord { TenantId = tenantId, Year = now.Year, Month = now.Month };
            _db.UsageRecords.Add(usage);
        }

        if (bytesAdded > 0) usage.DocumentsUploaded++;
        usage.OcrPagesProcessed += ocrPages;
        usage.AiExtractionsExecuted += aiExtractions;
        usage.StorageBytesUsed += bytesAdded;
        usage.EstimatedProcessingCostUsd += costUsd;

        if (bytesAdded > 0)
        {
            var storage = await _db.StorageUsages.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
            if (storage == null)
            {
                storage = new StorageUsage { TenantId = tenantId };
                _db.StorageUsages.Add(storage);
            }
            storage.TotalBytes += bytesAdded;
            storage.TotalFiles++;
            storage.LastCalculatedAtUtc = now;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<Result> ChangePlanAsync(Guid planId, string paymentMethod, string? notes, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == planId && p.IsActive, ct);
        if (plan == null) return Result.Failure("Không tìm thấy gói dịch vụ.");

        var current = await _db.TenantSubscriptions
            .Where(s => s.TenantId == tenantId && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing))
            .ToListAsync(ct);

        foreach (var old in current)
        {
            old.Status = SubscriptionStatus.Cancelled;
        }

        var newSub = new TenantSubscription
        {
            TenantId = tenantId,
            SubscriptionPlanId = plan.Id,
            Status = plan.MonthlyPriceVnd == 0m ? SubscriptionStatus.Active : SubscriptionStatus.Active,
            StartsAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddMonths(1),
            Notes = notes?.Trim()
        };
        _db.TenantSubscriptions.Add(newSub);

        var paymentIntent = await _paymentGateway.CreatePaymentIntentAsync(tenantId, newSub.Id, plan.MonthlyPriceVnd, "VND", "/Settings/Subscription", ct);

        _db.BillingRecords.Add(new BillingRecord
        {
            TenantId = tenantId,
            TenantSubscriptionId = newSub.Id,
            InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            AmountVnd = plan.MonthlyPriceVnd,
            Currency = "VND",
            PaymentMethod = paymentIntent.Status == "PendingManualVerification" ? _paymentGateway.ProviderName : paymentMethod,
            Status = plan.MonthlyPriceVnd == 0m ? "Paid" : "PendingManualConfirmation",
            ExternalTransactionId = paymentIntent.ExternalReference,
            BilledAtUtc = DateTime.UtcNow,
            Notes = paymentIntent.Message
        });

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("SubscriptionPlanChanged", "TenantSubscription", newSub.Id.ToString(), new { plan = plan.Code, plan.MonthlyPriceVnd }, ct: ct);

        return Result.Success();
    }
}
