using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using DocFlowAI.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.ProcurementView)]
public sealed class ProcurementController(
    IProcurementService procurementService,
    IThreeWayMatchingService matchingService,
    IDocumentService documentService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> PurchaseOrders([FromQuery] PaginationRequest request, PurchaseOrderStatus? status, CancellationToken ct)
    {
        var page = await procurementService.GetPurchaseOrdersAsync(request, status, ct);
        ViewBag.FilterStatus = status;
        ViewBag.SearchTerm = request.SearchTerm;
        return View(page);
    }

    [HttpGet]
    [Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> CreatePurchaseOrder(CancellationToken ct)
    {
        var suppliers = await procurementService.GetSuppliersAsync(new PaginationRequest { PageSize = 100 }, SupplierStatus.Active, ct);
        return View(new CreatePurchaseOrderViewModel { Suppliers = suppliers.Items });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> CreatePurchaseOrder(CreatePurchaseOrderViewModel model, CancellationToken ct)
    {
        var items = model.Items?.Where(i => !string.IsNullOrWhiteSpace(i.Description)).ToList() ?? [];
        var res = await procurementService.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(
            model.PoNumber, model.SupplierId, model.OrderDate, model.ExpectedDeliveryDate, model.Currency, model.Notes, items), ct);

        if (!res.Succeeded)
        {
            TempData["Error"] = res.Error;
            model.Suppliers = (await procurementService.GetSuppliersAsync(new PaginationRequest { PageSize = 100 }, SupplierStatus.Active, ct)).Items;
            return View(model);
        }

        TempData["Success"] = "Đã tạo Đơn đặt hàng (PO) thành công.";
        return RedirectToAction("PurchaseOrderDetails", new { id = res.Value });
    }

    [HttpGet]
    public async Task<IActionResult> PurchaseOrderDetails(Guid id, CancellationToken ct)
    {
        var po = await procurementService.GetPurchaseOrderAsync(id, ct);
        if (po == null) return NotFound();
        return View(po);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> ImportPurchaseOrdersExcel(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Error"] = "Vui lòng chọn tệp Excel (.xlsx).";
            return RedirectToAction("PurchaseOrders");
        }
        await using var stream = file.OpenReadStream();
        var res = await procurementService.ImportPurchaseOrdersExcelAsync(stream, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Đã nhập {res.Value} đơn đặt hàng từ Excel." : res.Error;
        return RedirectToAction("PurchaseOrders");
    }

    [HttpGet]
    public async Task<IActionResult> GoodsReceipts([FromQuery] PaginationRequest request, Guid? purchaseOrderId, CancellationToken ct)
    {
        var page = await procurementService.GetGoodsReceiptsAsync(request, purchaseOrderId, ct);
        ViewBag.SearchTerm = request.SearchTerm;
        return View(page);
    }

    [HttpGet]
    [Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> CreateGoodsReceipt(Guid? purchaseOrderId, CancellationToken ct)
    {
        var pos = await procurementService.GetPurchaseOrdersAsync(new PaginationRequest { PageSize = 100 }, null, ct);
        ViewBag.PurchaseOrders = pos.Items;
        ViewBag.SelectedPo = purchaseOrderId.HasValue
            ? await procurementService.GetPurchaseOrderAsync(purchaseOrderId.Value, ct)
            : pos.Items.FirstOrDefault();
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.ProcurementManage)]
    public async Task<IActionResult> CreateGoodsReceipt(
        string receiptNumber,
        Guid purchaseOrderId,
        DateOnly receiptDate,
        string warehouse,
        string? receivedByName,
        string? notes,
        List<GoodsReceiptItemInput> items,
        CancellationToken ct)
    {
        var res = await procurementService.CreateGoodsReceiptAsync(new CreateGoodsReceiptRequest(
            receiptNumber, purchaseOrderId, receiptDate, warehouse, receivedByName, notes, items ?? []), ct);

        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã tạo Phiếu nhập kho thành công." : res.Error;
        return res.Succeeded
            ? RedirectToAction("GoodsReceiptDetails", new { id = res.Value })
            : RedirectToAction("CreateGoodsReceipt", new { purchaseOrderId });
    }

    [HttpGet]
    public async Task<IActionResult> GoodsReceiptDetails(Guid id, CancellationToken ct)
    {
        var gr = await procurementService.GetGoodsReceiptAsync(id, ct);
        if (gr == null) return NotFound();
        return View(gr);
    }

    [HttpGet]
    public async Task<IActionResult> Matching([FromQuery] PaginationRequest request, MatchingStatus? status, CancellationToken ct)
    {
        var page = await matchingService.GetMatchingSessionsAsync(request, status, ct);
        var docs = await documentService.GetDocumentsAsync(new DocumentListFilter { PageSize = 50 }, ct);
        var pos = await procurementService.GetPurchaseOrdersAsync(new PaginationRequest { PageSize = 50 }, null, ct);
        ViewBag.Documents = docs.Items;
        ViewBag.PurchaseOrders = pos.Items;
        ViewBag.FilterStatus = status;
        return View(page);
    }

    [HttpGet]
    public async Task<IActionResult> MatchingDetails(Guid id, CancellationToken ct)
    {
        var session = await matchingService.GetMatchingSessionAsync(id, ct);
        if (session == null) return NotFound();
        return View(session);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.MatchingExecute)]
    public async Task<IActionResult> ExecuteMatching(Guid documentId, Guid? purchaseOrderId, Guid? goodsReceiptId, CancellationToken ct)
    {
        var res = await matchingService.ExecuteMatchingAsync(documentId, purchaseOrderId, goodsReceiptId, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? $"Đã chạy đối chiếu 3 bên. Kết quả: {res.Value!.Status}"
            : res.Error;
        return res.Succeeded
            ? RedirectToAction("MatchingDetails", new { id = res.Value!.Id })
            : RedirectToAction("Matching");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.MatchingExecute)]
    public async Task<IActionResult> ResolveDiscrepancy(Guid discrepancyId, Guid sessionId, string resolutionNote, CancellationToken ct)
    {
        var res = await matchingService.ResolveDiscrepancyAsync(discrepancyId, resolutionNote, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã xác nhận giải quyết sai lệch." : res.Error;
        return RedirectToAction("MatchingDetails", new { id = sessionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.MatchingExecute)]
    public async Task<IActionResult> OverrideMatching(Guid sessionId, string reason, CancellationToken ct)
    {
        var res = await matchingService.OverrideMatchingAsync(sessionId, reason, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã ghi nhận phê duyệt ngoại lệ cho phiên đối chiếu." : res.Error;
        return RedirectToAction("MatchingDetails", new { id = sessionId });
    }
}
