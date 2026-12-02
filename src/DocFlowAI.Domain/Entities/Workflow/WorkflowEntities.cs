using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Entities.Workflow;

public sealed class WorkflowDefinition : TenantBaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DocumentCategory? DocumentCategory { get; set; }
    public decimal? MinAmountThreshold { get; set; }
    public decimal? MaxAmountThreshold { get; set; }
    public string? DepartmentFilter { get; set; }
    public Guid? SupplierIdFilter { get; set; }
    public bool RequireCleanValidation { get; set; }
    public bool RequireMatchedStatus { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<WorkflowStep> Steps { get; set; } = [];
}

public sealed class WorkflowStep : TenantBaseEntity
{
    public Guid WorkflowDefinitionId { get; set; }
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public string ApproverRoleName { get; set; } = string.Empty;
    public Guid? SpecificApproverUserId { get; set; }
    public int SlaHours { get; set; } = 48;

    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;
}

public sealed class WorkflowInstance : TenantBaseEntity
{
    public Guid DocumentId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    public int CurrentStepOrder { get; set; } = 1;
    public ApprovalStatus Status { get; set; } = ApprovalStatus.InProgress;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }

    public Document Document { get; set; } = null!;
    public WorkflowDefinition WorkflowDefinition { get; set; } = null!;
    public ICollection<ApprovalRequest> ApprovalRequests { get; set; } = [];
}

public sealed class ApprovalRequest : TenantBaseEntity
{
    public Guid WorkflowInstanceId { get; set; }
    public Guid DocumentId { get; set; }
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public Guid? AssignedToUserId { get; set; }
    public string AssignedRoleName { get; set; } = string.Empty;
    public Guid? DelegatedToUserId { get; set; }
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    public DateTime DueAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public WorkflowInstance WorkflowInstance { get; set; } = null!;
    public Document Document { get; set; } = null!;
    public ICollection<ApprovalAction> Actions { get; set; } = [];
}

public sealed class ApprovalAction : TenantBaseEntity
{
    public Guid ApprovalRequestId { get; set; }
    public Guid ActorUserId { get; set; }
    public ApprovalActionType ActionType { get; set; }
    public string? Comment { get; set; }
    public DateTime ActionedAtUtc { get; set; } = DateTime.UtcNow;

    public ApprovalRequest ApprovalRequest { get; set; } = null!;
}

public sealed class ApprovalDelegation : TenantBaseEntity
{
    public Guid FromUserId { get; set; }
    public Guid ToUserId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;
}
