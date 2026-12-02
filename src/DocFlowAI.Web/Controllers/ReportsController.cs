using DocFlowAI.Application.Interfaces;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize(Policy = Permissions.ReportsView)]
public sealed class ReportsController(
    IReportService reportService,
    IProcurementService procurementService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct)
    {
        var report = await reportService.GenerateReportAsync(fromDate, toDate, supplierId, department, ct);
        ViewBag.FromDate = fromDate;
        ViewBag.ToDate = toDate;
        ViewBag.SupplierId = supplierId;
        ViewBag.Department = department;
        ViewBag.Suppliers = (await procurementService.GetSuppliersAsync(new PaginationRequest { PageSize = 100 }, null, ct)).Items;
        return View(report);
    }

    [HttpGet]
    [Authorize(Policy = Permissions.ReportsExport)]
    public async Task<IActionResult> ExportExcel(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct)
    {
        var bytes = await reportService.ExportReportExcelAsync(fromDate, toDate, supplierId, department, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"DocFlow_Report_{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet]
    [Authorize(Policy = Permissions.ReportsExport)]
    public async Task<IActionResult> ExportPdf(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct)
    {
        var bytes = await reportService.ExportReportPdfAsync(fromDate, toDate, supplierId, department, ct);
        return File(bytes, "application/pdf", $"DocFlow_Report_{DateTime.UtcNow:yyyyMMdd}.pdf");
    }
}
