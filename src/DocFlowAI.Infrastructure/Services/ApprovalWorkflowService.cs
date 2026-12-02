using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Workflow;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class ApprovalWorkflowService : IApprovalWorkflowService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly INotificationService _notificationService;
    private readonly IAuditService _auditService;

    public ApprovalWorkflowService(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        INotificationService notificationService,
        IAuditService auditService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _notificationService = notificationService;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<WorkflowDefinitionDto>> GetWorkflowDefinitionsAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var list = await _db.WorkflowDefinitions
            .Include(w => w.Steps)
            .Where(w => w.TenantId == tenantId)
            .OrderByDescending(w => w.IsDefault)
            .ThenBy(w => w.Name)
            .ToListAsync(ct);

        return list.Select(w => new WorkflowDefinitionDto(
            w.Id, w.Name, w.Description, w.DocumentCategory, w.MinAmountThreshold, w.MaxAmountThreshold,
            w.DepartmentFilter, w.RequireCleanValidation, w.RequireMatchedStatus, w.IsDefault, w.IsActive,
            w.Steps.OrderBy(s => s.StepOrder).Select(s => new WorkflowStepInput(
                s.StepOrder, s.StepName, s.ApproverRoleName, s.SpecificApproverUserId, s.SlaHours)).ToList())).ToList();
    }

    public async Task<Result<Guid>> SaveWorkflowDefinitionAsync(Guid? id, SaveWorkflowDefinitionRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        if (request.Steps.Count == 0)
        {
            return Result<Guid>.Failure("Quy trình phê duyệt phải có ít nhất 1 bước.");
        }

        WorkflowDefinition wf;
        if (id.HasValue)
        {
            var existing = await _db.WorkflowDefinitions.Include(w => w.Steps).FirstOrDefaultAsync(w => w.Id == id.Value && w.TenantId == tenantId, ct);
            if (existing == null) return Result<Guid>.Failure("Không tìm thấy quy trình.");
            _db.WorkflowSteps.RemoveRange(existing.Steps);
            wf = existing;
        }
        else
        {
            wf = new WorkflowDefinition { TenantId = tenantId };
            _db.WorkflowDefinitions.Add(wf);
        }

        wf.Name = request.Name.Trim();
        wf.Description = request.Description?.Trim();
        wf.DocumentCategory = request.DocumentCategory;
        wf.MinAmountThreshold = request.MinAmountThreshold;
        wf.MaxAmountThreshold = request.MaxAmountThreshold;
        wf.DepartmentFilter = request.DepartmentFilter?.Trim();
        wf.RequireCleanValidation = request.RequireCleanValidation;
        wf.RequireMatchedStatus = request.RequireMatchedStatus;
        wf.IsDefault = request.IsDefault;
        wf.IsActive = request.IsActive;

        foreach (var step in request.Steps.OrderBy(s => s.StepOrder))
        {
            wf.Steps.Add(new WorkflowStep
            {
                TenantId = tenantId,
                StepOrder = step.StepOrder,
                StepName = step.StepName.Trim(),
                ApproverRoleName = step.ApproverRoleName.Trim(),
                SpecificApproverUserId = step.SpecificApproverUserId,
                SlaHours = Math.Max(1, step.SlaHours)
            });
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("WorkflowSaved", "WorkflowDefinition", wf.Id.ToString(), new { wf.Name, steps = wf.Steps.Count }, ct: ct);
        return Result<Guid>.Success(wf.Id);
    }

    public async Task<Result> SubmitForApprovalAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var doc = await _db.Documents
            .Include(d => d.DocumentType)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);

        if (doc == null) return Result.Failure("Không tìm thấy chứng từ.");

        // Enforce 3-way matching safety rule
        if (doc.MatchingStatus == MatchingStatus.Mismatched)
        {
            var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
            var hasOverride = await _db.MatchingSessions.AnyAsync(m => m.TenantId == tenantId && m.DocumentId == documentId && m.IsOverrideApproved, ct);
            if (!(settings?.AllowMismatchAutoApproval ?? false) && !hasOverride)
            {
                return Result.Failure("Hóa đơn đang bị sai lệch đối chiếu 3 bên (Mismatched). Phải xử lý sai lệch hoặc xác nhận ngoại lệ trước khi trình duyệt.");
            }
        }

        // Check unresolved exact duplicates
        var unresolvedDuplicate = await _db.DuplicateDetectionResults
            .AnyAsync(r => r.TenantId == tenantId && r.DocumentId == documentId && r.ResolutionStatus == DuplicateResolutionStatus.Unresolved &&
                           (r.Classification == DuplicateClassification.ExactFileDuplicate || r.Classification == DuplicateClassification.SameInvoiceDifferentFile), ct);

        if (unresolvedDuplicate)
        {
            return Result.Failure("Chứng từ đang có cảnh báo trùng lặp chưa được rà soát.");
        }

        // Match workflow definition by category, amount, department, or default
        var definitions = await _db.WorkflowDefinitions
            .Include(w => w.Steps)
            .Where(w => w.TenantId == tenantId && w.IsActive)
            .ToListAsync(ct);

        var selectedDef = definitions
            .Where(w =>
                (!w.DocumentCategory.HasValue || w.DocumentCategory == doc.DocumentType.Category) &&
                (!w.MinAmountThreshold.HasValue || (doc.TotalAmount ?? 0m) >= w.MinAmountThreshold.Value) &&
                (!w.MaxAmountThreshold.HasValue || (doc.TotalAmount ?? 0m) <= w.MaxAmountThreshold.Value) &&
                (string.IsNullOrWhiteSpace(w.DepartmentFilter) || string.Equals(w.DepartmentFilter, doc.Department, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(w => w.DocumentCategory.HasValue)
            .ThenByDescending(w => w.MinAmountThreshold.HasValue)
            .ThenByDescending(w => w.IsDefault)
            .FirstOrDefault() ?? definitions.FirstOrDefault(w => w.IsDefault);

        if (selectedDef == null || selectedDef.Steps.Count == 0)
        {
            return Result.Failure("Chưa cấu hình quy trình phê duyệt hợp lệ cho doanh nghiệp.");
        }

        var firstStep = selectedDef.Steps.OrderBy(s => s.StepOrder).First();
        var instance = new WorkflowInstance
        {
            TenantId = tenantId,
            DocumentId = doc.Id,
            WorkflowDefinitionId = selectedDef.Id,
            CurrentStepOrder = firstStep.StepOrder,
            Status = ApprovalStatus.InProgress,
            StartedAtUtc = DateTime.UtcNow
        };

        var approvalReq = new ApprovalRequest
        {
            TenantId = tenantId,
            WorkflowInstance = instance,
            DocumentId = doc.Id,
            StepOrder = firstStep.StepOrder,
            StepName = firstStep.StepName,
            AssignedToUserId = firstStep.SpecificApproverUserId,
            AssignedRoleName = firstStep.ApproverRoleName,
            Status = ApprovalStatus.Pending,
            DueAtUtc = DateTime.UtcNow.AddHours(firstStep.SlaHours)
        };

        _db.WorkflowInstances.Add(instance);
        _db.ApprovalRequests.Add(approvalReq);
        _db.ApprovalActions.Add(new ApprovalAction
        {
            TenantId = tenantId,
            ApprovalRequest = approvalReq,
            ActorUserId = userId,
            ActionType = ApprovalActionType.Submitted,
            Comment = $"Trình duyệt theo quy trình '{selectedDef.Name}'."
        });

        DocumentStateMachine.EnsureValidTransition(doc.Status, DocumentProcessingStatus.AwaitingApproval);
        doc.Status = DocumentProcessingStatus.AwaitingApproval;
        await _db.SaveChangesAsync(ct);

        await NotifyStepApproversAsync(tenantId, doc.Id, doc.DocumentNumber, firstStep.ApproverRoleName, firstStep.SpecificApproverUserId, ct);
        await _auditService.LogAsync("ApprovalSubmitted", "Document", doc.Id.ToString(), new { selectedDef.Name, firstStep.StepName }, ct: ct);

        return Result.Success();
    }

    public async Task<IReadOnlyList<ApprovalRequestDto>> GetMyPendingApprovalsAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var myRoles = await _db.TenantUsers
            .Where(tu => tu.TenantId == tenantId && tu.UserId == userId)
            .SelectMany(tu => tu.UserRoles.Select(ur => ur.Role.Name))
            .ToListAsync(ct);

        var delegatedFromIds = await _db.ApprovalDelegations
            .Where(d => d.TenantId == tenantId && d.ToUserId == userId && d.IsActive && d.StartAtUtc <= DateTime.UtcNow && d.EndAtUtc >= DateTime.UtcNow)
            .Select(d => d.FromUserId)
            .ToListAsync(ct);

        var requests = await _db.ApprovalRequests
            .Include(r => r.Document)
            .Where(r => r.TenantId == tenantId && r.Status == ApprovalStatus.Pending &&
                        (r.AssignedToUserId == userId ||
                         r.DelegatedToUserId == userId ||
                         (r.AssignedToUserId != null && delegatedFromIds.Contains(r.AssignedToUserId.Value)) ||
                         (r.AssignedToUserId == null && myRoles.Contains(r.AssignedRoleName))))
            .OrderBy(r => r.DueAtUtc)
            .ToListAsync(ct);

        return requests.Select(MapRequestDto).ToList();
    }

    public async Task<IReadOnlyList<ApprovalRequestDto>> GetAllPendingApprovalsAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var requests = await _db.ApprovalRequests
            .Include(r => r.Document)
            .Where(r => r.TenantId == tenantId && r.Status == ApprovalStatus.Pending)
            .OrderBy(r => r.DueAtUtc)
            .ToListAsync(ct);

        return requests.Select(MapRequestDto).ToList();
    }

    public async Task<IReadOnlyList<ApprovalHistoryItemDto>> GetApprovalHistoryAsync(Guid? documentId = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.ApprovalActions
            .Include(a => a.ApprovalRequest)
            .Where(a => a.TenantId == tenantId);

        if (documentId.HasValue)
        {
            query = query.Where(a => a.ApprovalRequest.DocumentId == documentId.Value);
        }

        var actions = await query.OrderByDescending(a => a.ActionedAtUtc).Take(200).ToListAsync(ct);
        var userIds = actions.Select(a => a.ActorUserId).Distinct().ToList();
        var emails = await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? "", ct);

        return actions.Select(a => new ApprovalHistoryItemDto(
            a.Id, a.ApprovalRequest.StepOrder, a.ApprovalRequest.StepName,
            a.ActionType, emails.GetValueOrDefault(a.ActorUserId, "System"), a.Comment, a.ActionedAtUtc)).ToList();
    }

    public async Task<Result> ProcessApprovalActionAsync(Guid approvalRequestId, ApprovalActionType actionType, string? comment, Guid? delegateToUserId = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var req = await _db.ApprovalRequests
            .Include(r => r.WorkflowInstance)
                .ThenInclude(wi => wi.WorkflowDefinition)
                    .ThenInclude(wd => wd.Steps)
            .Include(r => r.Document)
            .FirstOrDefaultAsync(r => r.Id == approvalRequestId && r.TenantId == tenantId, ct);

        if (req == null || req.Status != ApprovalStatus.Pending)
        {
            return Result.Failure("Yêu cầu phê duyệt không tồn tại hoặc đã được xử lý.");
        }

        if (actionType == ApprovalActionType.Delegated)
        {
            if (!delegateToUserId.HasValue) return Result.Failure("Vui lòng chọn người được ủy quyền.");
            req.DelegatedToUserId = delegateToUserId.Value;
            _db.ApprovalActions.Add(new ApprovalAction
            {
                TenantId = tenantId, ApprovalRequestId = req.Id, ActorUserId = userId,
                ActionType = ApprovalActionType.Delegated, Comment = comment?.Trim()
            });
            await _db.SaveChangesAsync(ct);
            await _auditService.LogAsync("ApprovalDelegated", "ApprovalRequest", req.Id.ToString(), new { delegateToUserId }, ct: ct);
            return Result.Success();
        }

        if (actionType is ApprovalActionType.Rejected or ApprovalActionType.Returned && string.IsNullOrWhiteSpace(comment))
        {
            return Result.Failure("Bắt buộc nhập lý do khi từ chối hoặc trả lại chứng từ.");
        }

        req.CompletedAtUtc = DateTime.UtcNow;
        _db.ApprovalActions.Add(new ApprovalAction
        {
            TenantId = tenantId, ApprovalRequestId = req.Id, ActorUserId = userId,
            ActionType = actionType, Comment = comment?.Trim()
        });

        if (actionType == ApprovalActionType.Rejected)
        {
            req.Status = ApprovalStatus.Rejected;
            req.WorkflowInstance.Status = ApprovalStatus.Rejected;
            req.WorkflowInstance.CompletedAtUtc = DateTime.UtcNow;
            req.Document.Status = DocumentProcessingStatus.Rejected;
            await _db.SaveChangesAsync(ct);

            if (req.Document.CreatedByUserId.HasValue)
            {
                await _notificationService.NotifyAsync(tenantId, req.Document.CreatedByUserId.Value, NotificationType.DocumentRejected,
                    "Chứng từ bị từ chối", $"Chứng từ {req.Document.DocumentNumber ?? req.Document.Title} đã bị từ chối: {comment}",
                    $"/Documents/Details/{req.DocumentId}", req.DocumentId, "Document", true, ct);
            }
            await _auditService.LogAsync("DocumentRejected", "Document", req.DocumentId.ToString(), new { comment }, ct: ct);
            return Result.Success();
        }

        if (actionType == ApprovalActionType.Returned)
        {
            req.Status = ApprovalStatus.ReturnedForCorrection;
            req.WorkflowInstance.Status = ApprovalStatus.ReturnedForCorrection;
            req.WorkflowInstance.CompletedAtUtc = DateTime.UtcNow;
            req.Document.Status = DocumentProcessingStatus.ReviewRequired;
            await _db.SaveChangesAsync(ct);
            await _auditService.LogAsync("DocumentReturnedForCorrection", "Document", req.DocumentId.ToString(), new { comment }, ct: ct);
            return Result.Success();
        }

        if (actionType == ApprovalActionType.Approved)
        {
            req.Status = ApprovalStatus.Approved;
            var nextStep = req.WorkflowInstance.WorkflowDefinition.Steps
                .Where(s => s.StepOrder > req.StepOrder)
                .OrderBy(s => s.StepOrder)
                .FirstOrDefault();

            if (nextStep != null)
            {
                req.WorkflowInstance.CurrentStepOrder = nextStep.StepOrder;
                var nextReq = new ApprovalRequest
                {
                    TenantId = tenantId,
                    WorkflowInstanceId = req.WorkflowInstanceId,
                    DocumentId = req.DocumentId,
                    StepOrder = nextStep.StepOrder,
                    StepName = nextStep.StepName,
                    AssignedToUserId = nextStep.SpecificApproverUserId,
                    AssignedRoleName = nextStep.ApproverRoleName,
                    Status = ApprovalStatus.Pending,
                    DueAtUtc = DateTime.UtcNow.AddHours(nextStep.SlaHours)
                };
                _db.ApprovalRequests.Add(nextReq);
                await _db.SaveChangesAsync(ct);
                await NotifyStepApproversAsync(tenantId, req.DocumentId, req.Document.DocumentNumber, nextStep.ApproverRoleName, nextStep.SpecificApproverUserId, ct);
            }
            else
            {
                req.WorkflowInstance.Status = ApprovalStatus.Approved;
                req.WorkflowInstance.CompletedAtUtc = DateTime.UtcNow;
                req.Document.Status = DocumentProcessingStatus.Approved;
                await _db.SaveChangesAsync(ct);

                if (req.Document.CreatedByUserId.HasValue)
                {
                    await _notificationService.NotifyAsync(tenantId, req.Document.CreatedByUserId.Value, NotificationType.ApprovalCompleted,
                        "Chứng từ đã được phê duyệt", $"Chứng từ {req.Document.DocumentNumber ?? req.Document.Title} đã được phê duyệt hoàn tất.",
                        $"/Documents/Details/{req.DocumentId}", req.DocumentId, "Document", true, ct);
                }
            }

            await _auditService.LogAsync("DocumentStepApproved", "Document", req.DocumentId.ToString(), new { req.StepName, comment }, ct: ct);
        }

        return Result.Success();
    }

    public async Task<Result> FinalizeDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);
        if (doc == null) return Result.Failure("Không tìm thấy chứng từ.");

        DocumentStateMachine.EnsureValidTransition(doc.Status, DocumentProcessingStatus.Finalized);
        doc.Status = DocumentProcessingStatus.Finalized;
        doc.FinalizedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("DocumentFinalized", "Document", documentId.ToString(), new { doc.DocumentNumber }, ct: ct);
        return Result.Success();
    }

    private async Task NotifyStepApproversAsync(Guid tenantId, Guid docId, string? docNo, string roleName, Guid? specificUserId, CancellationToken ct)
    {
        var recipientIds = specificUserId.HasValue
            ? [specificUserId.Value]
            : await _db.TenantUsers
                .Where(tu => tu.TenantId == tenantId && tu.Status == TenantUserStatus.Active && tu.UserRoles.Any(ur => ur.Role.Name == roleName))
                .Select(tu => tu.UserId)
                .ToListAsync(ct);

        foreach (var rid in recipientIds.Distinct())
        {
            await _notificationService.NotifyAsync(
                tenantId, rid, NotificationType.ApprovalRequested,
                "Yêu cầu phê duyệt chứng từ",
                $"Chứng từ {docNo ?? docId.ToString()[..8]} đang chờ bạn phê duyệt.",
                $"/Approvals/Inbox", docId, "Document", true, ct);
        }
    }

    private static ApprovalRequestDto MapRequestDto(ApprovalRequest r) => new(
        r.Id, r.WorkflowInstanceId, r.DocumentId, r.Document.DocumentNumber,
        r.Document.SupplierNameExtracted, r.Document.TotalAmount, r.Document.Currency,
        r.StepOrder, r.StepName, r.AssignedRoleName, r.AssignedToUserId, r.DelegatedToUserId,
        r.Status, r.DueAtUtc, r.CreatedAtUtc);
}
