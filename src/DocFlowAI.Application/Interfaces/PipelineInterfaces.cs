using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record OcrBlockOutput(
    int PageNumber,
    string BlockType,
    string Text,
    decimal? Confidence,
    double Left,
    double Top,
    double Width,
    double Height,
    string? ExternalBlockId = null);

public sealed record OcrProcessResult(
    bool Succeeded,
    string Provider,
    string? ExternalJobId,
    string RawText,
    int PageCount,
    decimal? AverageConfidence,
    IReadOnlyList<OcrBlockOutput> Blocks,
    Dictionary<string, string?>? DeterministicStructuredHints = null,
    IReadOnlyList<ExtractionLineOutput>? DeterministicLineItems = null,
    string? ErrorDetails = null,
    long DurationMs = 0);

public interface IOcrService
{
    string ProviderName { get; }
    Task<OcrProcessResult> ProcessAsync(
        Guid tenantId,
        Guid documentId,
        string fileName,
        string contentType,
        Stream fileStream,
        DocumentCategory category,
        CancellationToken ct = default);
}

public sealed record ExtractionFieldOutput(
    string FieldName,
    string? ExtractedValue,
    string? NormalizedValue,
    decimal? Confidence,
    int? SourcePage,
    string? SourceText,
    string? SourceGeometryJson,
    string ExtractionMethod,
    bool IsCalculated = false);

public sealed record ExtractionLineOutput(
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
    decimal? Confidence);

public sealed record AiExtractionOutput(
    bool Succeeded,
    string Provider,
    string? ModelIdentifier,
    decimal? OverallConfidence,
    string RawStructuredJson,
    IReadOnlyList<ExtractionFieldOutput> Fields,
    IReadOnlyList<ExtractionLineOutput> LineItems,
    int InputTokens = 0,
    int OutputTokens = 0,
    long DurationMs = 0,
    string? ErrorMessage = null);

public interface IAiExtractionService
{
    string ProviderName { get; }
    Task<AiExtractionOutput> ExtractAsync(
        Guid tenantId,
        Guid documentId,
        DocumentCategory category,
        OcrProcessResult ocrResult,
        CancellationToken ct = default);
}

public interface IDocumentValidationService
{
    Task<Result<bool>> ValidateDocumentAsync(Guid documentId, CancellationToken ct = default);
    Task<IReadOnlyList<(Guid Id, string Code, string Name, string Description, string Category, ValidationSeverity Severity, bool IsEnabled)>> GetRulesAsync(CancellationToken ct = default);
    Task<Result> ToggleRuleAsync(Guid ruleId, bool isEnabled, ValidationSeverity severity, CancellationToken ct = default);
}

public interface IDuplicateDetectionService
{
    Task<IReadOnlyList<DuplicateCandidateDto>> DetectDuplicatesAsync(Guid documentId, CancellationToken ct = default);
}

public sealed record ProcessingQueueMessage(
    Guid TenantId,
    Guid DocumentId,
    Guid JobId,
    string IdempotencyKey,
    string Stage);

public interface IProcessingQueueService
{
    string ProviderName { get; }
    Task EnqueueDocumentProcessingAsync(ProcessingQueueMessage message, CancellationToken ct = default);
    Task<IReadOnlyList<(ProcessingQueueMessage Message, string? ReceiptHandle)>> ReceiveMessagesAsync(int maxMessages, CancellationToken ct = default);
    Task AcknowledgeMessageAsync(string? receiptHandle, CancellationToken ct = default);
}

public interface IDocumentPipelineOrchestrator
{
    Task<int> ProcessPendingOutboxAsync(CancellationToken ct = default);
    Task<bool> ProcessJobAsync(Guid tenantId, Guid documentId, Guid jobId, string idempotencyKey, CancellationToken ct = default);
}
