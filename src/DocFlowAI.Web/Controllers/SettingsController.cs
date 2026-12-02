using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize]
public sealed class SettingsController(
    ITenantManagementService tenantService,
    IApprovalWorkflowService workflowService,
    IDocumentValidationService validationService,
    ISubscriptionService subscriptionService) : Controller
{
    [HttpGet]
    [Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> Company(CancellationToken ct)
    {
        var tenant = await tenantService.GetCurrentTenantAsync(ct);
        return View(tenant);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> Company(UpdateTenantProfileRequest request, CancellationToken ct)
    {
        var res = await tenantService.UpdateCurrentTenantAsync(request, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật hồ sơ doanh nghiệp và cấu hình." : res.Error;
        return RedirectToAction("Company");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.UsersView)]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        ViewBag.Roles = await tenantService.GetRolesAsync(ct);
        ViewBag.Invitations = await tenantService.GetPendingInvitationsAsync(ct);
        return View(await tenantService.GetTenantUsersAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> InviteUser(string email, string fullName, Guid roleId, string? department, CancellationToken ct)
    {
        var res = await tenantService.InviteUserAsync(email, fullName, roleId, department, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? $"Đã tạo lời mời cho {email}. Mã mời (Token): {res.Value!.Token}"
            : res.Error;
        return RedirectToAction("Users");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> UpdateUser(Guid tenantUserId, List<Guid> roleIds, TenantUserStatus status, string? department, string? jobTitle, CancellationToken ct)
    {
        var res = await tenantService.UpdateUserRolesAndStatusAsync(tenantUserId, roleIds ?? [], status, department, jobTitle, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật thành viên." : res.Error;
        return RedirectToAction("Users");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.RolesManage)]
    public async Task<IActionResult> Roles(CancellationToken ct)
    {
        ViewBag.AllPermissions = await tenantService.GetAllPermissionsAsync(ct);
        return View(await tenantService.GetRolesAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.RolesManage)]
    public async Task<IActionResult> UpdateRolePermissions(Guid roleId, List<string> permissionCodes, CancellationToken ct)
    {
        var res = await tenantService.UpdateRolePermissionsAsync(roleId, permissionCodes ?? [], ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật quyền cho vai trò." : res.Error;
        return RedirectToAction("Roles");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.WorkflowConfigure)]
    public async Task<IActionResult> Workflows(CancellationToken ct)
    {
        ViewBag.Roles = await tenantService.GetRolesAsync(ct);
        return View(await workflowService.GetWorkflowDefinitionsAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.WorkflowConfigure)]
    public async Task<IActionResult> SaveWorkflow(
        Guid? id,
        string name,
        string? description,
        DocumentCategory? documentCategory,
        decimal? minAmountThreshold,
        decimal? maxAmountThreshold,
        string? departmentFilter,
        bool isDefault,
        bool isActive,
        List<WorkflowStepInput> steps,
        CancellationToken ct)
    {
        var res = await workflowService.SaveWorkflowDefinitionAsync(id, new SaveWorkflowDefinitionRequest(
            name, description, documentCategory, minAmountThreshold, maxAmountThreshold,
            departmentFilter, false, false, isDefault, isActive, steps ?? []), ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã lưu quy trình phê duyệt." : res.Error;
        return RedirectToAction("Workflows");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> ValidationRules(CancellationToken ct)
    {
        var rules = await validationService.GetRulesAsync(ct);
        return View(rules);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> ToggleValidationRule(Guid ruleId, bool isEnabled, ValidationSeverity severity, CancellationToken ct)
    {
        var res = await validationService.ToggleRuleAsync(ruleId, isEnabled, severity, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật quy tắc kiểm tra." : res.Error;
        return RedirectToAction("ValidationRules");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.SubscriptionManage)]
    public async Task<IActionResult> Subscription(CancellationToken ct)
    {
        ViewBag.Plans = await subscriptionService.GetPlansAsync(ct);
        ViewBag.BillingHistory = await subscriptionService.GetBillingHistoryAsync(ct);
        return View(await subscriptionService.GetCurrentSubscriptionAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.SubscriptionManage)]
    public async Task<IActionResult> ChangePlan(Guid planId, string paymentMethod, string? notes, CancellationToken ct)
    {
        var res = await subscriptionService.ChangePlanAsync(planId, paymentMethod, notes, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật gói dịch vụ." : res.Error;
        return RedirectToAction("Subscription");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.AuditLogsView)]
    public async Task<IActionResult> AuditLogs([FromQuery] PaginationRequest request, string? actionFilter, string? entityType, CancellationToken ct)
    {
        var page = await tenantService.GetAuditLogsAsync(request, actionFilter, entityType, false, ct);
        ViewBag.ActionFilter = actionFilter;
        ViewBag.EntityType = entityType;
        ViewBag.SearchTerm = request.SearchTerm;
        return View(page);
    }
}
