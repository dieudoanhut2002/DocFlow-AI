using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Procurement;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class ThreeWayMatchingService : IThreeWayMatchingService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;

    public ThreeWayMatchingService(DocFlowDbContext db, ITenantContext tenantContext, IAuditService auditService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _auditService = auditService;
    }

    public async Task<Result<MatchingSessionDto>> ExecuteMatchingAsync(Guid documentId, Guid? purchaseOrderId = null, Guid? goodsReceiptId = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.CurrentUserId;

        var doc = await _db.Documents
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);
        if (doc == null)
        {
            return Result<MatchingSessionDto>.Failure("Không tìm thấy chứng từ hóa đơn.");
        }

        var targetPoId = purchaseOrderId ?? doc.PurchaseOrderId;
        PurchaseOrder? po = null;
        if (targetPoId.HasValue)
        {
            po = await _db.PurchaseOrders
                .Include(p => p.Supplier)
                .Include(p => p.Items)
                .Include(p => p.GoodsReceipts)
                    .ThenInclude(g => g.Items)
                .FirstOrDefaultAsync(p => p.Id == targetPoId.Value && p.TenantId == tenantId, ct);
        }
        else if (doc.SupplierId.HasValue)
        {
            po = await _db.PurchaseOrders
                .Include(p => p.Supplier)
                .Include(p => p.Items)
                .Include(p => p.GoodsReceipts)
                    .ThenInclude(g => g.Items)
                .Where(p => p.TenantId == tenantId && p.SupplierId == doc.SupplierId.Value && p.Status != PurchaseOrderStatus.Cancelled)
                .OrderByDescending(p => p.OrderDate)
                .FirstOrDefaultAsync(ct);
        }

        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        var qtyTolPercent = settings?.MatchingQuantityTolerancePercent ?? 0m;
        var priceTolPercent = settings?.MatchingPriceTolerancePercent ?? 0m;
        var amountTol = settings?.RoundingTolerance ?? 1.00m;

        var latestExtraction = await _db.ExtractionResults
            .Include(e => e.LineItems)
            .Where(e => e.DocumentId == documentId && e.TenantId == tenantId)
            .OrderByDescending(e => e.ExtractedAtUtc)
            .FirstOrDefaultAsync(ct);

        var discrepancies = new List<MatchingDiscrepancy>();

        if (po == null)
        {
            var awaitingSession = new MatchingSession
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                Status = MatchingStatus.AwaitingDocuments,
                ExecutedByUserId = userId,
                Result = new MatchingResult
                {
                    TenantId = tenantId,
                    Status = MatchingStatus.AwaitingDocuments,
                    InvoiceTotalAmount = doc.TotalAmount ?? 0m,
                    Summary = "Chưa liên kết hoặc chưa tìm thấy Đơn đặt hàng (PO) phù hợp để đối chiếu."
                }
            };
            _db.MatchingSessions.Add(awaitingSession);
            doc.MatchingStatus = MatchingStatus.AwaitingDocuments;
            await _db.SaveChangesAsync(ct);
            return Result<MatchingSessionDto>.Success(MapDto(awaitingSession, doc, null, null));
        }

        doc.PurchaseOrderId = po.Id;
        var goodsReceipts = goodsReceiptId.HasValue
            ? po.GoodsReceipts.Where(g => g.Id == goodsReceiptId.Value).ToList()
            : po.GoodsReceipts.ToList();

        var selectedGr = goodsReceipts.OrderByDescending(g => g.ReceiptDate).FirstOrDefault();

        if (goodsReceipts.Count == 0)
        {
            discrepancies.Add(new MatchingDiscrepancy
            {
                TenantId = tenantId,
                Dimension = "DeliveryStatus",
                Severity = ValidationSeverity.Error,
                ExpectedValue = "Có phiếu nhập kho (GR)",
                ActualValue = "Chưa có phiếu nhập kho",
                Description = $"PO '{po.PoNumber}' chưa có phiếu nhập kho xác nhận giao hàng."
            });
        }

        // 1. Check Supplier
        if (doc.SupplierId.HasValue && doc.SupplierId.Value != po.SupplierId)
        {
            discrepancies.Add(new MatchingDiscrepancy
            {
                TenantId = tenantId,
                Dimension = "Supplier",
                Severity = ValidationSeverity.Error,
                ExpectedValue = po.Supplier.Name,
                ActualValue = doc.SupplierNameExtracted ?? doc.SupplierId.ToString()!,
                Description = "Nhà cung cấp trên hóa đơn không khớp với PO."
            });
        }

        // 2. Check Currency
        if (!string.Equals(doc.Currency, po.Currency, StringComparison.OrdinalIgnoreCase))
        {
            discrepancies.Add(new MatchingDiscrepancy
            {
                TenantId = tenantId,
                Dimension = "Currency",
                Severity = ValidationSeverity.Error,
                ExpectedValue = po.Currency,
                ActualValue = doc.Currency,
                Description = "Loại tiền tệ trên hóa đơn khác PO."
            });
        }

        // 3. Line-item quantity & unit price check (PO vs GR vs Invoice)
        var invoiceLines = latestExtraction?.LineItems.ToList() ?? [];
        var allGrItems = goodsReceipts.SelectMany(g => g.Items).ToList();

        decimal totalQtyVariance = 0m;
        decimal receivedEstimatedTotal = 0m;

        foreach (var poItem in po.Items)
        {
            var receivedQty = allGrItems
                .Where(g => g.PurchaseOrderItemId == poItem.Id ||
                            (!string.IsNullOrWhiteSpace(poItem.ItemCode) && string.Equals(g.ItemCode, poItem.ItemCode, StringComparison.OrdinalIgnoreCase)) ||
                            string.Equals(g.Description.Trim(), poItem.Description.Trim(), StringComparison.OrdinalIgnoreCase))
                .Sum(g => g.QuantityReceived);

            receivedEstimatedTotal += receivedQty * poItem.UnitPrice * (1 + poItem.TaxRate / 100m);

            var invItem = invoiceLines.FirstOrDefault(l =>
                (!string.IsNullOrWhiteSpace(poItem.ItemCode) && string.Equals(l.ItemCode, poItem.ItemCode, StringComparison.OrdinalIgnoreCase)) ||
                l.ItemName.Contains(poItem.Description, StringComparison.OrdinalIgnoreCase) ||
                poItem.Description.Contains(l.ItemName, StringComparison.OrdinalIgnoreCase));

            var invoicedQty = invItem?.Quantity ?? 0m;
            var invoicedPrice = invItem?.UnitPrice ?? 0m;

            if (invItem == null)
            {
                discrepancies.Add(new MatchingDiscrepancy
                {
                    TenantId = tenantId,
                    Dimension = "Item",
                    ItemCodeOrName = poItem.Description,
                    Severity = ValidationSeverity.Warning,
                    ExpectedValue = $"SL {poItem.Quantity:N2}",
                    ActualValue = "Không có trên hóa đơn",
                    Description = $"Mặt hàng '{poItem.Description}' có trong PO nhưng chưa thấy trên dòng hàng hóa đơn."
                });
                continue;
            }

            // Compare Ordered vs Received vs Invoiced quantity
            var referenceQty = goodsReceipts.Count > 0 ? receivedQty : poItem.Quantity;
            var qtyDiff = invoicedQty - referenceQty;
            totalQtyVariance += Math.Abs(qtyDiff);

            var allowedQtyVar = referenceQty * qtyTolPercent / 100m;
            if (Math.Abs(qtyDiff) > allowedQtyVar)
            {
                discrepancies.Add(new MatchingDiscrepancy
                {
                    TenantId = tenantId,
                    Dimension = "Quantity",
                    ItemCodeOrName = poItem.Description,
                    Severity = ValidationSeverity.Error,
                    ExpectedValue = $"PO: {poItem.Quantity:N2}, Nhập kho: {receivedQty:N2}",
                    ActualValue = $"Hóa đơn: {invoicedQty:N2}",
                    VarianceAmount = qtyDiff,
                    Description = $"Chênh lệch số lượng '{poItem.Description}': Đặt {poItem.Quantity:N2}, Nhận {receivedQty:N2}, Hóa đơn {invoicedQty:N2} (Lệch {qtyDiff:+0.##;-0.##;0})."
                });
            }

            // Unit price check
            var allowedPriceVar = poItem.UnitPrice * priceTolPercent / 100m;
            var priceDiff = invoicedPrice - poItem.UnitPrice;
            if (Math.Abs(priceDiff) > Math.Max(allowedPriceVar, 0.01m))
            {
                discrepancies.Add(new MatchingDiscrepancy
                {
                    TenantId = tenantId,
                    Dimension = "UnitPrice",
                    ItemCodeOrName = poItem.Description,
                    Severity = ValidationSeverity.Error,
                    ExpectedValue = poItem.UnitPrice.ToString("N2"),
                    ActualValue = invoicedPrice.ToString("N2"),
                    VarianceAmount = priceDiff,
                    Description = $"Chênh lệch đơn giá '{poItem.Description}': PO {poItem.UnitPrice:N2}, Hóa đơn {invoicedPrice:N2}."
                });
            }
        }

        // 4. Total amount check
        var invTotal = doc.TotalAmount ?? 0m;
        var amountVar = invTotal - po.TotalAmount;
        if (Math.Abs(amountVar) > amountTol)
        {
            discrepancies.Add(new MatchingDiscrepancy
            {
                TenantId = tenantId,
                Dimension = "TotalAmount",
                Severity = Math.Abs(amountVar) > (po.TotalAmount * 0.05m) ? ValidationSeverity.Error : ValidationSeverity.Warning,
                ExpectedValue = po.TotalAmount.ToString("N2"),
                ActualValue = invTotal.ToString("N2"),
                VarianceAmount = amountVar,
                Description = $"Tổng tiền hóa đơn ({invTotal:N2}) chênh lệch so với PO ({po.TotalAmount:N2}): {amountVar:+N2;-N2;0}."
            });
        }

        // Determine MatchingStatus
        var errorCount = discrepancies.Count(d => d.Severity == ValidationSeverity.Error);
        var warningCount = discrepancies.Count(d => d.Severity == ValidationSeverity.Warning);

        var status = goodsReceipts.Count == 0
            ? MatchingStatus.Mismatched
            : errorCount > 0
                ? MatchingStatus.Mismatched
                : warningCount > 0
                    ? MatchingStatus.MatchedWithWarnings
                    : MatchingStatus.Matched;

        var summary = status switch
        {
            MatchingStatus.Matched => $"Khớp hoàn toàn 3 bên: PO {po.PoNumber}, Phiếu nhập kho {selectedGr?.ReceiptNumber}, Hóa đơn {doc.DocumentNumber}.",
            MatchingStatus.MatchedWithWarnings => $"Khớp có {warningCount} cảnh báo nhỏ cần lưu ý.",
            _ => $"Phát hiện {errorCount} sai lệch nghiêm trọng và {warningCount} cảnh báo khi đối chiếu 3 bên."
        };

        var session = new MatchingSession
        {
            TenantId = tenantId,
            DocumentId = doc.Id,
            PurchaseOrderId = po.Id,
            GoodsReceiptId = selectedGr?.Id,
            Status = status,
            ExecutedAtUtc = DateTime.UtcNow,
            ExecutedByUserId = userId,
            Result = new MatchingResult
            {
                TenantId = tenantId,
                Status = status,
                PoTotalAmount = po.TotalAmount,
                ReceivedTotalEstimated = decimal.Round(receivedEstimatedTotal, 2),
                InvoiceTotalAmount = invTotal,
                AmountVariance = amountVar,
                QuantityVariance = totalQtyVariance,
                DiscrepancyCount = discrepancies.Count,
                Summary = summary,
                Discrepancies = discrepancies
            }
        };

        _db.MatchingSessions.Add(session);
        doc.MatchingStatus = status;
        await _db.SaveChangesAsync(ct);

        await _auditService.LogAsync("ThreeWayMatchingExecuted", "MatchingSession", session.Id.ToString(),
            new { doc.Id, po.PoNumber, status, discrepancies = discrepancies.Count }, ct: ct);

        return Result<MatchingSessionDto>.Success(MapDto(session, doc, po, selectedGr));
    }

    public async Task<PagedResult<MatchingSessionDto>> GetMatchingSessionsAsync(PaginationRequest request, MatchingStatus? status = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.MatchingSessions
            .AsNoTracking()
            .Include(m => m.Document)
            .Include(m => m.PurchaseOrder)
            .Include(m => m.GoodsReceipt)
            .Include(m => m.Result)
                .ThenInclude(r => r!.Discrepancies)
            .Where(m => m.TenantId == tenantId);

        if (status.HasValue)
            query = query.Where(m => m.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(m =>
                (m.Document.DocumentNumber != null && m.Document.DocumentNumber.Contains(term)) ||
                (m.PurchaseOrder != null && m.PurchaseOrder.PoNumber.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var list = await query
            .OrderByDescending(m => m.ExecutedAtUtc)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<MatchingSessionDto>
        {
            Items = list.Select(s => MapDto(s, s.Document, s.PurchaseOrder, s.GoodsReceipt)).ToList(),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }

    public async Task<MatchingSessionDto?> GetMatchingSessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var s = await _db.MatchingSessions
            .Include(m => m.Document)
            .Include(m => m.PurchaseOrder)
            .Include(m => m.GoodsReceipt)
            .Include(m => m.Result)
                .ThenInclude(r => r!.Discrepancies)
            .FirstOrDefaultAsync(m => m.Id == sessionId && m.TenantId == tenantId, ct);

        return s == null ? null : MapDto(s, s.Document, s.PurchaseOrder, s.GoodsReceipt);
    }

    public async Task<Result> ResolveDiscrepancyAsync(Guid discrepancyId, string resolutionNote, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var disc = await _db.MatchingDiscrepancies.FirstOrDefaultAsync(d => d.Id == discrepancyId && d.TenantId == tenantId, ct);
        if (disc == null) return Result.Failure("Không tìm thấy sai lệch.");

        disc.IsResolved = true;
        disc.ResolutionNote = resolutionNote.Trim();
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("MatchingDiscrepancyResolved", "MatchingDiscrepancy", discrepancyId.ToString(), new { resolutionNote }, ct: ct);
        return Result.Success();
    }

    public async Task<Result> OverrideMatchingAsync(Guid sessionId, string reason, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var session = await _db.MatchingSessions.Include(m => m.Document).FirstOrDefaultAsync(m => m.Id == sessionId && m.TenantId == tenantId, ct);
        if (session == null) return Result.Failure("Không tìm thấy phiên đối chiếu.");

        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        if (settings is { AllowMismatchAutoApproval: false } && string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure("Bắt buộc nhập lý do ngoại lệ khi xác nhận bỏ qua sai lệch đối chiếu.");
        }

        session.IsOverrideApproved = true;
        session.OverrideReason = reason.Trim();
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("MatchingOverridden", "MatchingSession", sessionId.ToString(), new { reason }, ct: ct);
        return Result.Success();
    }

    private static MatchingSessionDto MapDto(MatchingSession s, Domain.Entities.Documents.Document doc, PurchaseOrder? po, GoodsReceipt? gr) =>
        new(
            s.Id,
            s.DocumentId,
            doc.DocumentNumber,
            s.PurchaseOrderId,
            po?.PoNumber,
            s.GoodsReceiptId,
            gr?.ReceiptNumber,
            s.Status,
            s.Result?.PoTotalAmount ?? 0m,
            s.Result?.ReceivedTotalEstimated ?? 0m,
            s.Result?.InvoiceTotalAmount ?? (doc.TotalAmount ?? 0m),
            s.Result?.AmountVariance ?? 0m,
            s.Result?.QuantityVariance ?? 0m,
            s.Result?.DiscrepancyCount ?? 0,
            s.Result?.Summary ?? "",
            s.IsOverrideApproved,
            s.OverrideReason,
            s.ExecutedAtUtc,
            s.Result?.Discrepancies.Select(d => new MatchingDiscrepancyDto(
                d.Id, d.Dimension, d.ItemCodeOrName, d.Severity, d.ExpectedValue, d.ActualValue,
                d.VarianceAmount, d.Description, d.IsResolved, d.ResolutionNote)).ToList() ?? []);
}
