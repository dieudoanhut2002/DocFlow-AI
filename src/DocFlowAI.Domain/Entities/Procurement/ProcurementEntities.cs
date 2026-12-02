using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.Procurement;

public sealed class Supplier : TenantBaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string? ContactPerson { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string CountryCode { get; set; } = "VN";
    public string Currency { get; set; } = "VND";
    public string? PaymentTerms { get; set; }
    public SupplierStatus Status { get; set; } = SupplierStatus.Active;

    public ICollection<PurchaseOrder> PurchaseOrders { get; set; } = [];
}

public sealed class PurchaseOrder : TenantBaseEntity
{
    public string PoNumber { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public DateOnly OrderDate { get; set; }
    public DateOnly? ExpectedDeliveryDate { get; set; }
    public string Currency { get; set; } = "VND";
    public decimal SubtotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }

    public Supplier Supplier { get; set; } = null!;
    public ICollection<PurchaseOrderItem> Items { get; set; } = [];
    public ICollection<GoodsReceipt> GoodsReceipts { get; set; } = [];
}

public sealed class PurchaseOrderItem : TenantBaseEntity
{
    public Guid PurchaseOrderId { get; set; }
    public int LineNumber { get; set; }
    public string? ItemCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "Cái";
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    public PurchaseOrder PurchaseOrder { get; set; } = null!;
}

public sealed class GoodsReceipt : TenantBaseEntity
{
    public string ReceiptNumber { get; set; } = string.Empty;
    public Guid PurchaseOrderId { get; set; }
    public Guid SupplierId { get; set; }
    public DateOnly ReceiptDate { get; set; }
    public string Warehouse { get; set; } = "Kho chính";
    public string? ReceivedByName { get; set; }
    public string? Notes { get; set; }

    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public Supplier Supplier { get; set; } = null!;
    public ICollection<GoodsReceiptItem> Items { get; set; } = [];
}

public sealed class GoodsReceiptItem : TenantBaseEntity
{
    public Guid GoodsReceiptId { get; set; }
    public Guid? PurchaseOrderItemId { get; set; }
    public int LineNumber { get; set; }
    public string? ItemCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Unit { get; set; } = "Cái";
    public decimal QuantityOrdered { get; set; }
    public decimal QuantityReceived { get; set; }
    public decimal QuantityRejected { get; set; }
    public string? Notes { get; set; }

    public GoodsReceipt GoodsReceipt { get; set; } = null!;
}

public sealed class MatchingSession : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public Guid? GoodsReceiptId { get; set; }
    public MatchingStatus Status { get; set; } = MatchingStatus.AwaitingDocuments;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? ExecutedByUserId { get; set; }
    public bool IsOverrideApproved { get; set; }
    public string? OverrideReason { get; set; }

    public Document Document { get; set; } = null!;
    public PurchaseOrder? PurchaseOrder { get; set; }
    public GoodsReceipt? GoodsReceipt { get; set; }
    public MatchingResult? Result { get; set; }
}

public sealed class MatchingResult : TenantBaseEntity
{
    public Guid MatchingSessionId { get; set; }
    public MatchingStatus Status { get; set; }
    public decimal PoTotalAmount { get; set; }
    public decimal ReceivedTotalEstimated { get; set; }
    public decimal InvoiceTotalAmount { get; set; }
    public decimal AmountVariance { get; set; }
    public decimal QuantityVariance { get; set; }
    public int DiscrepancyCount { get; set; }
    public string Summary { get; set; } = string.Empty;

    public MatchingSession MatchingSession { get; set; } = null!;
    public ICollection<MatchingDiscrepancy> Discrepancies { get; set; } = [];
}

public sealed class MatchingDiscrepancy : TenantBaseEntity
{
    public Guid MatchingResultId { get; set; }
    public string Dimension { get; set; } = string.Empty;
    public string? ItemCodeOrName { get; set; }
    public ValidationSeverity Severity { get; set; }
    public string ExpectedValue { get; set; } = string.Empty;
    public string ActualValue { get; set; } = string.Empty;
    public decimal? VarianceAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsResolved { get; set; }
    public string? ResolutionNote { get; set; }

    public MatchingResult MatchingResult { get; set; } = null!;
}
