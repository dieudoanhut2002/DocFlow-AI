using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.SystemAdminAccess)]
public sealed class AdminController(ITenantManagementService tenantService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Tenants(CancellationToken ct)
    {
        var tenants = await tenantService.GetAllTenantsForAdminAsync(ct);
        return View(tenants);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTenantStatus(Guid tenantId, TenantStatus status, CancellationToken ct)
    {
        var res = await tenantService.UpdateTenantStatusByAdminAsync(tenantId, status, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã cập nhật trạng thái Tenant." : res.Error;
        return RedirectToAction("Tenants");
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs([FromQuery] PaginationRequest request, CancellationToken ct)
    {
        var page = await tenantService.GetAuditLogsAsync(request, null, null, allTenants: true, ct);
        return View(page);
    }
}
