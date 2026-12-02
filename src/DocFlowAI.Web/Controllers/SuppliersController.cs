using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.SuppliersView)]
public sealed class SuppliersController(
    IProcurementService procurementService,
    IDocumentService documentService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] PaginationRequest request, SupplierStatus? status, CancellationToken ct)
    {
        var page = await procurementService.GetSuppliersAsync(request, status, ct);
        ViewBag.SearchTerm = request.SearchTerm;
        ViewBag.Status = status;
        return View(page);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var supplier = await procurementService.GetSupplierAsync(id, ct);
        if (supplier == null) return NotFound();

        var docs = await documentService.GetDocumentsAsync(new DocumentListFilter { SupplierId = id, PageSize = 50 }, ct);
        ViewBag.Documents = docs.Items;
        return View(supplier);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.SuppliersManage)]
    public async Task<IActionResult> Save(Guid? id, SaveSupplierRequest request, CancellationToken ct)
    {
        var res = id.HasValue && id.Value != Guid.Empty
            ? await procurementService.UpdateSupplierAsync(id.Value, request, ct)
            : ToResult(await procurementService.CreateSupplierAsync(request, ct));

        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã lưu thông tin nhà cung cấp." : res.Error;
        return RedirectToAction("Index");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(CancellationToken ct)
    {
        var bytes = await procurementService.ExportSuppliersExcelAsync(ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"DocFlow_Suppliers_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.SuppliersManage)]
    public async Task<IActionResult> ImportExcel(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
        {
            TempData["Error"] = "Vui lòng chọn tệp Excel.";
            return RedirectToAction("Index");
        }
        await using var stream = file.OpenReadStream();
        var res = await procurementService.ImportSuppliersExcelAsync(stream, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? $"Đã nhập {res.Value} nhà cung cấp." : res.Error;
        return RedirectToAction("Index");
    }

    private static Result ToResult<T>(Result<T> r) => r.Succeeded ? Result.Success() : Result.Failure(r.Error ?? "Lỗi");
}
