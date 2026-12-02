using DocFlowAI.Application.Interfaces;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using DocFlowAI.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize]
public sealed class HomeController(
    IDashboardService dashboardService,
    IDocumentService documentService,
    IProcurementService procurementService,
    IDemoDataSeeder demoDataSeeder) : Controller
{
    [HttpGet]
    [Authorize(Policy = Permissions.DashboardView)]
    public async Task<IActionResult> Index([FromQuery] DashboardFilterRequest filter, CancellationToken ct)
    {
        var metrics = await dashboardService.GetMetricsAsync(filter, ct);
        var docTypes = await documentService.GetDocumentTypesAsync(ct);
        var suppliers = await procurementService.GetSuppliersAsync(new PaginationRequest { PageSize = 100 }, null, ct);

        return View(new DashboardViewModel
        {
            Filter = filter,
            Metrics = metrics,
            DocumentTypes = docTypes,
            Suppliers = suppliers.Items
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.DocumentsUpload)]
    public async Task<IActionResult> ImportDemoDataset(CancellationToken ct)
    {
        var res = await demoDataSeeder.ImportSampleDatasetForCurrentTenantAsync(ct);
        TempData[res.Succeeded ? "Success" : "Error"] = res.Succeeded ? res.Value : res.Error;
        return RedirectToAction("Index");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
