using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using DocFlowAI.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.DocumentsView)]
public sealed class DocumentsController(
    IDocumentService documentService,
    IProcurementService procurementService,
    ITenantManagementService tenantService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] DocumentListFilter filter, CancellationToken ct)
    {
        return await RenderListView(filter, "Tất cả chứng từ", ct);
    }

    [HttpGet]
    public async Task<IActionResult> PendingReview([FromQuery] DocumentListFilter filter, CancellationToken ct)
    {
        filter.Status = DocumentProcessingStatus.ReviewRequired;
        return await RenderListView(filter, "Chứng từ cần rà soát", ct);
    }

    [HttpGet]
    public async Task<IActionResult> ProcessingErrors([FromQuery] DocumentListFilter filter, CancellationToken ct)
    {
        filter.Status = DocumentProcessingStatus.Failed;
        return await RenderListView(filter, "Chứng từ lỗi xử lý", ct);
    }

    [HttpGet]
    public async Task<IActionResult> Duplicates([FromQuery] DocumentListFilter filter, CancellationToken ct)
    {
        var page = await documentService.GetDocumentsAsync(new DocumentListFilter
        {
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize,
            SearchTerm = filter.SearchTerm
        }, ct);

        // Filter duplicates across tenant
        var dupItems = page.Items.Where(i => i.DuplicateStatus != DuplicateClassification.None).ToList();
        var vm = new DocumentListViewModel
        {
            Filter = filter,
            Page = new PagedResult<DocumentListItemDto>
            {
                Items = dupItems,
                PageNumber = page.PageNumber,
                PageSize = page.PageSize,
                TotalCount = dupItems.Count
            },
            DocumentTypes = await documentService.GetDocumentTypesAsync(ct),
            ActiveViewTitle = "Chứng từ nghi ngờ trùng lặp"
        };
        return View("Duplicates", vm);
    }

    private async Task<IActionResult> RenderListView(DocumentListFilter filter, string title, CancellationToken ct)
    {
        var page = await documentService.GetDocumentsAsync(filter, ct);
        var docTypes = await documentService.GetDocumentTypesAsync(ct);
        var suppliers = await procurementService.GetSuppliersAsync(new PaginationRequest { PageSize = 100 }, null, ct);

        return View("Index", new DocumentListViewModel
        {
            Filter = filter,
            Page = page,
            DocumentTypes = docTypes,
            Suppliers = suppliers.Items,
            ActiveViewTitle = title
        });
    }

    [HttpGet]
    [Authorize(Policy = Permissions.DocumentsUpload)]
    public async Task<IActionResult> Upload(CancellationToken ct)
    {
        var tenant = await tenantService.GetCurrentTenantAsync(ct);
        var docTypes = await documentService.GetDocumentTypesAsync(ct);
        return View(new DocumentUploadViewModel
        {
            DocumentTypes = docTypes,
            MaxUploadFileSizeMb = tenant?.MaxUploadFileSizeMb ?? 25,
            MaxFilesPerBatch = tenant?.MaxFilesPerBatch ?? 20
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsUpload)]
    public async Task<IActionResult> UploadFiles(
        List<IFormFile> files,
        Guid documentTypeId,
        DocumentSourceChannel sourceChannel,
        string? department,
        string? notes,
        CancellationToken ct)
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { error = "Vui lòng chọn ít nhất 1 tệp để tải lên." });
        }

        var inputs = files.Select(f => new DocumentUploadInput(
            f.FileName,
            f.ContentType,
            f.Length,
            () => f.OpenReadStream(),
            documentTypeId,
            sourceChannel,
            department,
            notes)).ToList();

        var results = await documentService.UploadBatchAsync(inputs, ct);
        var responseItems = files.Select((f, idx) => new
        {
            fileName = f.FileName,
            succeeded = results[idx].Succeeded,
            documentId = results[idx].Succeeded ? results[idx].Value : (Guid?)null,
            error = results[idx].Error
        }).ToList();

        return Ok(new { items = responseItems });
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var detail = await documentService.GetDocumentDetailAsync(id, ct);
        if (detail == null) return NotFound();

        var pos = await procurementService.GetPurchaseOrdersAsync(new PaginationRequest { PageSize = 100 }, null, ct);
        return View(new DocumentDetailViewModel
        {
            Document = detail,
            AvailablePurchaseOrders = pos.Items
        });
    }

    [HttpGet]
    public async Task<IActionResult> ViewFile(Guid id, bool download = false, CancellationToken ct = default)
    {
        var res = await documentService.OpenDocumentFileAsync(id, ct);
        if (!res.Succeeded) return NotFound();

        if (download)
        {
            return File(res.Value.Stream, res.Value.ContentType, res.Value.FileName);
        }

        Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(res.Value.FileName)}\"";
        return File(res.Value.Stream, res.Value.ContentType);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsEdit)]
    public async Task<IActionResult> UpdateExtracted(
        Guid id,
        string? documentNumber,
        string? invoiceSymbol,
        DateOnly? issueDate,
        string currency,
        string? supplierName,
        string? supplierTaxCode,
        string? supplierAddress,
        string? customerName,
        string? customerTaxCode,
        decimal? subtotalAmount,
        decimal? discountAmount,
        decimal? taxableAmount,
        decimal? vatRate,
        decimal? vatAmount,
        decimal? totalAmount,
        decimal? amountPayable,
        string? notes,
        CancellationToken ct)
    {
        var overrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["InvoiceNumber"] = documentNumber,
            ["InvoiceSymbol"] = invoiceSymbol,
            ["IssueDate"] = issueDate?.ToString("yyyy-MM-dd"),
            ["Currency"] = currency,
            ["SupplierName"] = supplierName,
            ["SupplierTaxCode"] = supplierTaxCode,
            ["SubtotalAmount"] = subtotalAmount?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["VatAmount"] = vatAmount?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["TotalAmount"] = totalAmount?.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };

        var res = await documentService.UpdateExtractedDataAsync(id, new UpdateExtractedFieldsRequest(
            documentNumber, invoiceSymbol, issueDate, currency,
            supplierName, supplierTaxCode, supplierAddress,
            customerName, customerTaxCode,
            subtotalAmount, discountAmount, taxableAmount, vatRate, vatAmount, totalAmount, amountPayable,
            notes, overrides), ct);

        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded
            ? "Đã lưu chỉnh sửa và chạy lại kiểm tra hợp lệ."
            : res.Error;

        return RedirectToAction("Details", new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsRetry)]
    public async Task<IActionResult> Requeue(Guid id, CancellationToken ct)
    {
        var res = await documentService.RequeueProcessingAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã đưa chứng từ vào hàng đợi xử lý lại." : res.Error;
        return RedirectToAction("Details", new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsRetry)]
    public async Task<IActionResult> BulkRequeue(List<Guid> selectedIds, CancellationToken ct)
    {
        var count = 0;
        foreach (var id in selectedIds ?? [])
        {
            var r = await documentService.RequeueProcessingAsync(id, ct);
            if (r.Succeeded) count++;
        }
        TempData["Success"] = $"Đã đưa {count} chứng từ vào hàng đợi xử lý lại.";
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsResolveDuplicates)]
    public async Task<IActionResult> ResolveDuplicate(Guid duplicateResultId, Guid documentId, DuplicateResolutionStatus resolution, string? note, CancellationToken ct)
    {
        var res = await documentService.ResolveDuplicateAsync(duplicateResultId, resolution, note, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã ghi nhận quyết định xử lý trùng lặp." : res.Error;
        return RedirectToAction("Details", new { id = documentId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await documentService.DeleteDocumentAsync(id, ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? "Đã xóa chứng từ." : res.Error;
        return RedirectToAction("Index");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.DocumentsExport)]
    public async Task<IActionResult> ExportExcel([FromQuery] DocumentListFilter filter, CancellationToken ct)
    {
        var bytes = await documentService.ExportDocumentsExcelAsync(filter, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"DocFlow_Documents_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }
}
