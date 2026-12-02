using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.Documents;

public sealed class DocumentType : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameVi { get; set; } = string.Empty;
    public DocumentCategory Category { get; set; }
    public bool RequiresApproval { get; set; } = true;
    public bool IsSystem { get; set; } = true;
}

public sealed class Document : TenantBaseEntity
{
    public Guid DocumentTypeId { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public string? DocumentNumber { get; set; }
    public string? InvoiceSymbol { get; set; }
    public string? Title { get; set; }
    public string? Department { get; set; }
    public DateOnly? IssueDate { get; set; }
    public string Currency { get; set; } = "VND";
    public decimal? SubtotalAmount { get; set; }
    public decimal? DiscountAmount { get; set; }
    public decimal? TaxableAmount { get; set; }
    public decimal? VatRate { get; set; }
    public decimal? VatAmount { get; set; }
    public decimal? OtherTaxAmount { get; set; }
    public decimal? ShippingFee { get; set; }
    public decimal? TotalAmount { get; set; }
    public decimal? AmountPayable { get; set; }
    public string? AmountInWords { get; set; }
    public string? SupplierNameExtracted { get; set; }
    public string? SupplierTaxCodeExtracted { get; set; }
    public string? SupplierAddressExtracted { get; set; }
    public string? CustomerNameExtracted { get; set; }
    public string? CustomerTaxCodeExtracted { get; set; }
    public string? CustomerAddressExtracted { get; set; }
    public string? PaymentMethod { get; set; }
    public string? PaymentTerms { get; set; }

    public DocumentSourceChannel SourceChannel { get; set; } = DocumentSourceChannel.ManualUpload;
    public DocumentProcessingStatus Status { get; set; } = DocumentProcessingStatus.Uploaded;
    public decimal? ConfidenceScore { get; set; }
    public DuplicateClassification DuplicateStatus { get; set; } = DuplicateClassification.None;
    public MatchingStatus? MatchingStatus { get; set; }
    public string? Notes { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public DateTime? FinalizedAtUtc { get; set; }

    public DocumentType DocumentType { get; set; } = null!;
    public ICollection<DocumentFile> Files { get; set; } = [];
    public ICollection<DocumentPage> Pages { get; set; } = [];
    public ICollection<DocumentMetadata> Metadata { get; set; } = [];
    public ICollection<DocumentTag> Tags { get; set; } = [];
    public ICollection<DocumentVersion> Versions { get; set; } = [];
    public ICollection<DocumentProcessingJob> ProcessingJobs { get; set; } = [];
    public ICollection<DocumentProcessingLog> ProcessingLogs { get; set; } = [];
}

public sealed class DocumentFile : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Checksum { get; set; } = string.Empty;
    public string StorageProvider { get; set; } = "Local";
    public string StorageKey { get; set; } = string.Empty;
    public bool IsPrimary { get; set; } = true;
    public int VersionNumber { get; set; } = 1;

    public Document Document { get; set; } = null!;
}

public sealed class DocumentPage : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public int PageNumber { get; set; }
    public int? WidthPx { get; set; }
    public int? HeightPx { get; set; }
    public string? PreviewStorageKey { get; set; }

    public Document Document { get; set; } = null!;
}

public sealed class DocumentMetadata : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;

    public Document Document { get; set; } = null!;
}

public sealed class DocumentTag : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public string Tag { get; set; } = string.Empty;

    public Document Document { get; set; } = null!;
}

public sealed class DocumentVersion : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public int VersionNumber { get; set; }
    public string ChangeSummary { get; set; } = string.Empty;
    public string SnapshotJson { get; set; } = "{}";

    public Document Document { get; set; } = null!;
}

public sealed class DocumentProcessingJob : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string JobType { get; set; } = "FullPipeline";
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public int AttemptCount { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public string? LockToken { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime? NextRetryAtUtc { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }

    public Document Document { get; set; } = null!;
}

public sealed class DocumentProcessingLog : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid? JobId { get; set; }
    public string Stage { get; set; } = string.Empty;
    public string Level { get; set; } = "Info";
    public string Message { get; set; } = string.Empty;
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;

    public Document Document { get; set; } = null!;
}
