using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.ApprovalsView)]
public sealed class ApprovalsController(
    IApprovalWorkflowService workflowService,
    ITenantManagementService tenantService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Inbox(bool all = false, CancellationToken ct = default)
    {
        var items = all
            ? await workflowService.GetAllPendingApprovalsAsync(ct)
            : await workflowService.GetMyPendingApprovalsAsync(ct);

        ViewBag.ShowAll = all;
        ViewBag.TenantUsers = await tenantService.GetTenantUsersAsync(ct);
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> History(Guid? documentId = null, CancellationToken ct = default)
    {
        var history = await workflowService.GetApprovalHistoryAsync(documentId, ct);
        return View(history);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsEdit)]
    public async Task<IActionResult> Submit(Guid documentId, CancellationToken ct)
    {
        var res = await workflowService.SubmitForApprovalAsync(documentId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã trình duyệt chứng từ thành công." : res.Error;
        return RedirectToAction("Details", "Documents", new { id = documentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.ApprovalsAct)]
    public async Task<IActionResult> Act(Guid approvalRequestId, ApprovalActionType actionType, string? comment, Guid? delegateToUserId, CancellationToken ct)
    {
        var res = await workflowService.ProcessApprovalActionAsync(approvalRequestId, actionType, comment, delegateToUserId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã xử lý yêu cầu phê duyệt." : res.Error;
        return RedirectToAction("Inbox");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.ApprovalsAct)]
    public async Task<IActionResult> Finalize(Guid documentId, CancellationToken ct)
    {
        var res = await workflowService.FinalizeDocumentAsync(documentId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã chốt sổ (Finalize) chứng từ." : res.Error;
        return RedirectToAction("Details", "Documents", new { id = documentId });
    }
}
