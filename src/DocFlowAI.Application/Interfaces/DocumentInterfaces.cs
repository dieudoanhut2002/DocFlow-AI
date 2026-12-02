using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record DocumentUploadInput(
    string FileName,
    string ContentType,
    long FileSizeBytes,
    Func<Stream> OpenReadStream,
    Guid DocumentTypeId,
    DocumentSourceChannel SourceChannel = DocumentSourceChannel.ManualUpload,
    string? Department = null,
    string? Notes = null);

public sealed class DocumentListFilter : PaginationRequest
{
    public Guid? DocumentTypeId { get; set; }
    public DocumentProcessingStatus? Status { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public Guid? SupplierId { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public string? Currency { get; set; }
    public DuplicateClassification? DuplicateStatus { get; set; }
}

public sealed record DocumentListItemDto(
    Guid Id,
    string? DocumentNumber,
    string? InvoiceSymbol,
    string DocumentTypeName,
    string? SupplierName,
    DateOnly? IssueDate,
    decimal? TotalAmount,
    string Currency,
    DocumentProcessingStatus Status,
    string OcrStatus,
    decimal? ConfidenceScore,
    DuplicateClassification DuplicateStatus,
    MatchingStatus? MatchingStatus,
    DateTime CreatedAtUtc,
    string UploadedByEmail,
    string OriginalFileName);

public sealed record ExtractedFieldDto(
    Guid Id,
    string FieldName,
    string? ExtractedValue,
    string? NormalizedValue,
    decimal? Confidence,
    int? SourcePage,
    string? SourceText,
    string? SourceGeometryJson,
    string ExtractionMethod,
    bool IsCalculated,
    bool IsManuallyCorrected,
    string? OriginalExtractedValue);

public sealed record ExtractionLineItemDto(
    Guid Id,
    int LineNumber,
    string? ItemCode,
    string ItemName,
    string? Description,
    string? Unit,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxRate,
    decimal TaxAmount,
    decimal LineTotal,
    decimal? Confidence,
    bool IsManuallyCorrected);

public sealed record OcrBlockDto(
    int PageNumber,
    string BlockType,
    string Text,
    decimal? Confidence,
    double Left,
    double Top,
    double Width,
    double Height);

public sealed record ValidationIssueDto(
    Guid Id,
    string RuleCode,
    string? FieldName,
    ValidationSeverity Severity,
    string Message,
    string? ExpectedValue,
    string? ActualValue);

public sealed record DuplicateCandidateDto(
    Guid Id,
    Guid CandidateDocumentId,
    string? CandidateDocumentNumber,
    string CandidateFileName,
    string? CandidateSupplierName,
    decimal? CandidateTotalAmount,
    DateOnly? CandidateIssueDate,
    DuplicateClassification Classification,
    decimal SimilarityScore,
    string MatchedSignals,
    DuplicateResolutionStatus ResolutionStatus,
    string? ResolutionNote);

public sealed record DocumentDetailDto(
    Guid Id,
    Guid DocumentTypeId,
    string DocumentTypeName,
    DocumentCategory Category,
    Guid? SupplierId,
    Guid? PurchaseOrderId,
    string? DocumentNumber,
    string? InvoiceSymbol,
    string? Title,
    string? Department,
    DateOnly? IssueDate,
    string Currency,
    decimal? SubtotalAmount,
    decimal? DiscountAmount,
    decimal? TaxableAmount,
    decimal? VatRate,
    decimal? VatAmount,
    decimal? OtherTaxAmount,
    decimal? ShippingFee,
    decimal? TotalAmount,
    decimal? AmountPayable,
    string? AmountInWords,
    string? SupplierNameExtracted,
    string? SupplierTaxCodeExtracted,
    string? SupplierAddressExtracted,
    string? CustomerNameExtracted,
    string? CustomerTaxCodeExtracted,
    string? CustomerAddressExtracted,
    string? PaymentMethod,
    string? PaymentTerms,
    DocumentSourceChannel SourceChannel,
    DocumentProcessingStatus Status,
    decimal? ConfidenceScore,
    DuplicateClassification DuplicateStatus,
    MatchingStatus? MatchingStatus,
    DateTime CreatedAtUtc,
    Guid? PrimaryFileId,
    string OriginalFileName,
    string ContentType,
    string FileExtension,
    long FileSizeBytes,
    string Sha256Checksum,
    string? OcrProvider,
    string? OcrStatus,
    string? OcrRawText,
    int OcrPageCount,
    decimal? OcrAverageConfidence,
    string? ExtractionProvider,
    string? ExtractionModel,
    IReadOnlyList<OcrBlockDto> OcrBlocks,
    IReadOnlyList<ExtractedFieldDto> ExtractedFields,
    IReadOnlyList<ExtractionLineItemDto> LineItems,
    IReadOnlyList<ValidationIssueDto> ValidationIssues,
    IReadOnlyList<DuplicateCandidateDto> DuplicateCandidates,
    IReadOnlyList<ApprovalHistoryItemDto> ApprovalHistory,
    IReadOnlyList<AuditLogDto> AuditHistory,
    IReadOnlyList<(string Stage, string Level, string Message, DateTime LoggedAtUtc)> ProcessingLogs);

public sealed record UpdateExtractedFieldsRequest(
    string? DocumentNumber,
    string? InvoiceSymbol,
    DateOnly? IssueDate,
    string Currency,
    string? SupplierName,
    string? SupplierTaxCode,
    string? SupplierAddress,
    string? CustomerName,
    string? CustomerTaxCode,
    decimal? SubtotalAmount,
    decimal? DiscountAmount,
    decimal? TaxableAmount,
    decimal? VatRate,
    decimal? VatAmount,
    decimal? TotalAmount,
    decimal? AmountPayable,
    string? Notes,
    Dictionary<string, string?> FieldOverrides);

public sealed record DocumentTypeDto(Guid Id, string Code, string Name, string NameVi, DocumentCategory Category);

public interface IDocumentService
{
    Task<IReadOnlyList<DocumentTypeDto>> GetDocumentTypesAsync(CancellationToken ct = default);
    Task<Result<Guid>> UploadDocumentAsync(DocumentUploadInput input, CancellationToken ct = default);
    Task<IReadOnlyList<Result<Guid>>> UploadBatchAsync(IReadOnlyList<DocumentUploadInput> inputs, CancellationToken ct = default);
    Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentListFilter filter, CancellationToken ct = default);
    Task<DocumentDetailDto?> GetDocumentDetailAsync(Guid documentId, CancellationToken ct = default);
    Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenDocumentFileAsync(Guid documentId, CancellationToken ct = default);
    Task<Result> UpdateExtractedDataAsync(Guid documentId, UpdateExtractedFieldsRequest request, CancellationToken ct = default);
    Task<Result> RequeueProcessingAsync(Guid documentId, CancellationToken ct = default);
    Task<Result> ResolveDuplicateAsync(Guid duplicateResultId, DuplicateResolutionStatus resolution, string? note, CancellationToken ct = default);
    Task<Result> DeleteDocumentAsync(Guid documentId, CancellationToken ct = default);
    Task<byte[]> ExportDocumentsExcelAsync(DocumentListFilter filter, CancellationToken ct = default);
}
