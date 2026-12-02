using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DocFlowAI.Web.Controllers.Api.V1;

[ApiController]
[Route("api/v1/suppliers")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.SuppliersView)]
[EnableRateLimiting("api")]
public sealed class SuppliersApiController(IProcurementService procurementService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] PaginationRequest request, [FromQuery] SupplierStatus? status, CancellationToken ct)
        => Ok(await procurementService.GetSuppliersAsync(request, status, ct));

    [HttpPost, Authorize(Policy = Permissions.SuppliersManage)]
    public async Task<IActionResult> Create([FromBody] SaveSupplierRequest request, CancellationToken ct)
    {
        var res = await procurementService.CreateSupplierAsync(request, ct);
        return res.Succeeded ? Ok(new { id = res.Value }) : BadRequest(new { error = res.Error });
    }

    [HttpPut("{id:guid}"), Authorize(Policy = Permissions.SuppliersManage)]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveSupplierRequest request, CancellationToken ct)
    {
        var res = await procurementService.UpdateSupplierAsync(id, request, ct);
        return res.Succeeded ? NoContent() : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/purchase-orders")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.ProcurementView)]
[EnableRateLimiting("api")]
public sealed class PurchaseOrdersApiController(IProcurementService procurementService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] PaginationRequest request, [FromQuery] PurchaseOrderStatus? status, CancellationToken ct)
        => Ok(await procurementService.GetPurchaseOrdersAsync(request, status, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var po = await procurementService.GetPurchaseOrderAsync(id, ct);
        return po == null ? NotFound() : Ok(po);
    }

    [HttpPost, Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> Create([FromBody] CreatePurchaseOrderRequest request, CancellationToken ct)
    {
        var res = await procurementService.CreatePurchaseOrderAsync(request, ct);
        return res.Succeeded ? CreatedAtAction(nameof(Get), new { id = res.Value }, new { id = res.Value }) : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/goods-receipts")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.ProcurementView)]
[EnableRateLimiting("api")]
public sealed class GoodsReceiptsApiController(IProcurementService procurementService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] PaginationRequest request, [FromQuery] Guid? purchaseOrderId, CancellationToken ct)
        => Ok(await procurementService.GetGoodsReceiptsAsync(request, purchaseOrderId, ct));

    [HttpPost, Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> Create([FromBody] CreateGoodsReceiptRequest request, CancellationToken ct)
    {
        var res = await procurementService.CreateGoodsReceiptAsync(request, ct);
        return res.Succeeded ? Ok(new { id = res.Value }) : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/matching")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.ProcurementView)]
[EnableRateLimiting("api")]
public sealed class MatchingApiController(IThreeWayMatchingService matchingService) : ControllerBase
{
    public sealed record ExecuteMatchingApiRequest(Guid DocumentId, Guid? PurchaseOrderId, Guid? GoodsReceiptId);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] PaginationRequest request, [FromQuery] MatchingStatus? status, CancellationToken ct)
        => Ok(await matchingService.GetMatchingSessionsAsync(request, status, ct));

    [HttpPost("execute"), Authorize(Policy = Permissions.MatchingExecute)]
    public async Task<IActionResult> Execute([FromBody] ExecuteMatchingApiRequest request, CancellationToken ct)
    {
        var res = await matchingService.ExecuteMatchingAsync(request.DocumentId, request.PurchaseOrderId, request.GoodsReceiptId, ct);
        return res.Succeeded ? Ok(res.Value) : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/approvals")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.ApprovalsView)]
[EnableRateLimiting("api")]
public sealed class ApprovalsApiController(IApprovalWorkflowService workflowService) : ControllerBase
{
    public sealed record ApprovalActionApiRequest(ApprovalActionType ActionType, string? Comment, Guid? DelegateToUserId);

    [HttpGet("pending")]
    public async Task<IActionResult> GetPending(CancellationToken ct)
        => Ok(await workflowService.GetMyPendingApprovalsAsync(ct));

    [HttpPost("{documentId:guid}/submit"), Authorize(Policy = Permissions.DocumentsEdit)]
    public async Task<IActionResult> Submit(Guid documentId, CancellationToken ct)
    {
        var res = await workflowService.SubmitForApprovalAsync(documentId, ct);
        return res.Succeeded ? Ok() : BadRequest(new { error = res.Error });
    }

    [HttpPost("{requestId:guid}/act"), Authorize(Policy = Permissions.ApprovalsAct)]
    public async Task<IActionResult> Act(Guid requestId, [FromBody] ApprovalActionApiRequest body, CancellationToken ct)
    {
        var res = await workflowService.ProcessApprovalActionAsync(requestId, body.ActionType, body.Comment, body.DelegateToUserId, ct);
        return res.Succeeded ? Ok() : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/reports")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.ReportsView)]
[EnableRateLimiting("api")]
public sealed class ReportsApiController(IReportService reportService) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, [FromQuery] Guid? supplierId, [FromQuery] string? department, CancellationToken ct)
        => Ok(await reportService.GenerateReportAsync(fromDate, toDate, supplierId, department, ct));
}

[ApiController]
[Route("api/v1/subscriptions")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}")]
[EnableRateLimiting("api")]
public sealed class SubscriptionsApiController(ISubscriptionService subscriptionService) : ControllerBase
{
    [HttpGet("plans")]
    public async Task<IActionResult> Plans(CancellationToken ct)
        => Ok(await subscriptionService.GetPlansAsync(ct));

    [HttpGet("current"), Authorize(Policy = Permissions.SubscriptionManage)]
    public async Task<IActionResult> Current(CancellationToken ct)
        => Ok(await subscriptionService.GetCurrentSubscriptionAsync(ct));
}

[ApiController]
[Route("api/v1/notifications")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}")]
[EnableRateLimiting("api")]
public sealed class NotificationsApiController(INotificationService notificationService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool unreadOnly = false, CancellationToken ct = default)
        => Ok(await notificationService.GetMyNotificationsAsync(unreadOnly, 50, ct));

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await notificationService.MarkAsReadAsync(id, ct);
        return NoContent();
    }
}
