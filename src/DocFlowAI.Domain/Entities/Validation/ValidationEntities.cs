using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.Validation;

public sealed class ValidationRule : TenantBaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Financial";
    public ValidationSeverity Severity { get; set; } = ValidationSeverity.Error;
    public bool IsEnabled { get; set; } = true;
    public bool IsSystemRule { get; set; } = true;
    public string? ConfigurationJson { get; set; }
}

public sealed class ValidationResult : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public bool IsValid { get; set; }
    public int ErrorCount { get; set; }
    public int WarningCount { get; set; }
    public int InfoCount { get; set; }
    public DateTime ValidatedAtUtc { get; set; } = DateTime.UtcNow;

    public Document Document { get; set; } = null!;
    public ICollection<ValidationIssue> Issues { get; set; } = [];
}

public sealed class ValidationIssue : TenantBaseEntity
{
    public Guid ValidationResultId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string? FieldName { get; set; }
    public ValidationSeverity Severity { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? ExpectedValue { get; set; }
    public string? ActualValue { get; set; }

    public ValidationResult ValidationResult { get; set; } = null!;
}

public sealed class DuplicateDetectionResult : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid CandidateDocumentId { get; set; }
    public DuplicateClassification Classification { get; set; }
    public decimal SimilarityScore { get; set; }
    public string MatchedSignals { get; set; } = string.Empty;
    public DuplicateResolutionStatus ResolutionStatus { get; set; } = DuplicateResolutionStatus.Unresolved;
    public Guid? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolutionNote { get; set; }

    public Document Document { get; set; } = null!;
    public Document CandidateDocument { get; set; } = null!;
}
