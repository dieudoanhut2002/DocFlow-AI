using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Entities.Documents;

namespace DocFlowAI.Domain.Entities.OcrAndAi;

public sealed class OcrResult : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ExternalJobId { get; set; }
    public string Status { get; set; } = "Completed";
    public string RawText { get; set; } = string.Empty;
    public int PageCount { get; set; }
    public decimal? AverageConfidence { get; set; }
    public string? ErrorDetails { get; set; }
    public long DurationMs { get; set; }
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;

    public Document Document { get; set; } = null!;
    public ICollection<OcrBlock> Blocks { get; set; } = [];
}

public sealed class OcrBlock : TenantBaseEntity
{
    public Guid OcrResultId { get; set; }
    public int PageNumber { get; set; }
    public string BlockType { get; set; } = "LINE";
    public string Text { get; set; } = string.Empty;
    public decimal? Confidence { get; set; }
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string? ExternalBlockId { get; set; }

    public OcrResult OcrResult { get; set; } = null!;
}

public sealed class ExtractionResult : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid? OcrResultId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ModelIdentifier { get; set; }
    public decimal? OverallConfidence { get; set; }
    public string RawStructuredJson { get; set; } = "{}";
    public long DurationMs { get; set; }
    public DateTime ExtractedAtUtc { get; set; } = DateTime.UtcNow;

    public Document Document { get; set; } = null!;
    public ICollection<ExtractedField> Fields { get; set; } = [];
    public ICollection<ExtractionLineItem> LineItems { get; set; } = [];
}

public sealed class ExtractedField : TenantBaseEntity
{
    public Guid ExtractionResultId { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? ExtractedValue { get; set; }
    public string? NormalizedValue { get; set; }
    public decimal? Confidence { get; set; }
    public int? SourcePage { get; set; }
    public string? SourceText { get; set; }
    public string? SourceGeometryJson { get; set; }
    public string ExtractionMethod { get; set; } = "RuleBased";
    public bool IsCalculated { get; set; }
    public bool IsManuallyCorrected { get; set; }
    public string? OriginalExtractedValue { get; set; }
    public DateTime? CorrectedAtUtc { get; set; }
    public Guid? CorrectedByUserId { get; set; }

    public ExtractionResult ExtractionResult { get; set; } = null!;
}

public sealed class ExtractionLineItem : TenantBaseEntity
{
    public Guid ExtractionResultId { get; set; }
    public int LineNumber { get; set; }
    public string? ItemCode { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Unit { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal? Confidence { get; set; }
    public bool IsManuallyCorrected { get; set; }

    public ExtractionResult ExtractionResult { get; set; } = null!;
}

public sealed class AiUsageRecord : TenantBaseEntity
{
    public Guid? DocumentId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? ModelIdentifier { get; set; }
    public int OcrPages { get; set; }
    public int OcrOperations { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public long DurationMs { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ProcessingProviderLog : TenantBaseEntity
{
    public Guid? DocumentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public string? RequestSummary { get; set; }
    public string? ResponseSummary { get; set; }
    public string? ErrorMessage { get; set; }
    public long DurationMs { get; set; }
    public DateTime LoggedAtUtc { get; set; } = DateTime.UtcNow;
}
