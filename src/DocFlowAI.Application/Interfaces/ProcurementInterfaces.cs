using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record SupplierDto(
    Guid Id,
    string Code,
    string Name,
    string? TaxCode,
    string? Address,
    string? ContactPerson,
    string? Email,
    string? Phone,
    string CountryCode,
    string Currency,
    string? PaymentTerms,
    SupplierStatus Status,
    int DocumentCount,
    decimal TotalInvoicedAmount);

public sealed record SaveSupplierRequest(
    string Code,
    string Name,
    string? TaxCode = null,
    string? Address = null,
    string? ContactPerson = null,
    string? Email = null,
    string? Phone = null,
    string CountryCode = "VN",
    string Currency = "VND",
    string? PaymentTerms = null,
    SupplierStatus Status = SupplierStatus.Active);

public sealed record PurchaseOrderItemInput(
    string? ItemCode,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxRate);

public sealed record PurchaseOrderItemDto(
    Guid Id,
    int LineNumber,
    string? ItemCode,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxRate,
    decimal TaxAmount,
    decimal LineTotal);

public sealed record PurchaseOrderDto(
    Guid Id,
    string PoNumber,
    Guid SupplierId,
    string SupplierName,
    DateOnly OrderDate,
    DateOnly? ExpectedDeliveryDate,
    string Currency,
    decimal SubtotalAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    PurchaseOrderStatus Status,
    string? Notes,
    IReadOnlyList<PurchaseOrderItemDto> Items);

public sealed record CreatePurchaseOrderRequest(
    string PoNumber,
    Guid SupplierId,
    DateOnly OrderDate,
    DateOnly? ExpectedDeliveryDate = null,
    string Currency = "VND",
    string? Notes = null,
    IReadOnlyList<PurchaseOrderItemInput> Items = null!);

public sealed record GoodsReceiptItemInput(
    Guid? PurchaseOrderItemId,
    string? ItemCode,
    string Description,
    string Unit,
    decimal QuantityOrdered,
    decimal QuantityReceived,
    decimal QuantityRejected,
    string? Notes);

public sealed record GoodsReceiptItemDto(
    Guid Id,
    Guid? PurchaseOrderItemId,
    int LineNumber,
    string? ItemCode,
    string Description,
    string Unit,
    decimal QuantityOrdered,
    decimal QuantityReceived,
    decimal QuantityRejected,
    string? Notes);

public sealed record GoodsReceiptDto(
    Guid Id,
    string ReceiptNumber,
    Guid PurchaseOrderId,
    string PoNumber,
    Guid SupplierId,
    string SupplierName,
    DateOnly ReceiptDate,
    string Warehouse,
    string? ReceivedByName,
    string? Notes,
    IReadOnlyList<GoodsReceiptItemDto> Items);

public sealed record CreateGoodsReceiptRequest(
    string ReceiptNumber,
    Guid PurchaseOrderId,
    DateOnly ReceiptDate,
    string Warehouse,
    string? ReceivedByName,
    string? Notes,
    IReadOnlyList<GoodsReceiptItemInput> Items);

public sealed record MatchingDiscrepancyDto(
    Guid Id,
    string Dimension,
    string? ItemCodeOrName,
    ValidationSeverity Severity,
    string ExpectedValue,
    string ActualValue,
    decimal? VarianceAmount,
    string Description,
    bool IsResolved,
    string? ResolutionNote);

public sealed record MatchingSessionDto(
    Guid Id,
    Guid DocumentId,
    string? DocumentNumber,
    Guid? PurchaseOrderId,
    string? PoNumber,
    Guid? GoodsReceiptId,
    string? ReceiptNumber,
    MatchingStatus Status,
    decimal PoTotalAmount,
    decimal ReceivedTotalEstimated,
    decimal InvoiceTotalAmount,
    decimal AmountVariance,
    decimal QuantityVariance,
    int DiscrepancyCount,
    string Summary,
    bool IsOverrideApproved,
    string? OverrideReason,
    DateTime ExecutedAtUtc,
    IReadOnlyList<MatchingDiscrepancyDto> Discrepancies);

public interface IProcurementService
{
    Task<PagedResult<SupplierDto>> GetSuppliersAsync(PaginationRequest request, SupplierStatus? status = null, CancellationToken ct = default);
    Task<SupplierDto?> GetSupplierAsync(Guid id, CancellationToken ct = default);
    Task<Result<Guid>> CreateSupplierAsync(SaveSupplierRequest request, CancellationToken ct = default);
    Task<Result> UpdateSupplierAsync(Guid id, SaveSupplierRequest request, CancellationToken ct = default);
    Task<byte[]> ExportSuppliersExcelAsync(CancellationToken ct = default);
    Task<Result<int>> ImportSuppliersExcelAsync(Stream stream, CancellationToken ct = default);

    Task<PagedResult<PurchaseOrderDto>> GetPurchaseOrdersAsync(PaginationRequest request, PurchaseOrderStatus? status = null, CancellationToken ct = default);
    Task<PurchaseOrderDto?> GetPurchaseOrderAsync(Guid id, CancellationToken ct = default);
    Task<Result<Guid>> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest request, CancellationToken ct = default);
    Task<Result> UpdatePurchaseOrderStatusAsync(Guid id, PurchaseOrderStatus status, CancellationToken ct = default);
    Task<Result<int>> ImportPurchaseOrdersExcelAsync(Stream stream, CancellationToken ct = default);

    Task<PagedResult<GoodsReceiptDto>> GetGoodsReceiptsAsync(PaginationRequest request, Guid? purchaseOrderId = null, CancellationToken ct = default);
    Task<GoodsReceiptDto?> GetGoodsReceiptAsync(Guid id, CancellationToken ct = default);
    Task<Result<Guid>> CreateGoodsReceiptAsync(CreateGoodsReceiptRequest request, CancellationToken ct = default);
}

public interface IThreeWayMatchingService
{
    Task<Result<MatchingSessionDto>> ExecuteMatchingAsync(Guid documentId, Guid? purchaseOrderId = null, Guid? goodsReceiptId = null, CancellationToken ct = default);
    Task<PagedResult<MatchingSessionDto>> GetMatchingSessionsAsync(PaginationRequest request, MatchingStatus? status = null, CancellationToken ct = default);
    Task<MatchingSessionDto?> GetMatchingSessionAsync(Guid sessionId, CancellationToken ct = default);
    Task<Result> ResolveDiscrepancyAsync(Guid discrepancyId, string resolutionNote, CancellationToken ct = default);
    Task<Result> OverrideMatchingAsync(Guid sessionId, string reason, CancellationToken ct = default);
}
