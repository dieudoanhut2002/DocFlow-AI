using ClosedXML.Excel;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DocFlowAI.Infrastructure.Services;

public sealed class ReportService : IReportService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;

    static ReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ReportService(DocFlowDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public async Task<ReportSummaryDto> GenerateReportAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.Documents.AsNoTracking().Where(d => d.TenantId == tenantId && !d.IsDeleted);

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(d => d.CreatedAtUtc >= start);
        }
        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(d => d.CreatedAtUtc <= end);
        }
        if (supplierId.HasValue) query = query.Where(d => d.SupplierId == supplierId.Value);
        if (!string.IsNullOrWhiteSpace(department)) query = query.Where(d => d.Department == department);

        var docs = await query.ToListAsync(ct);
        var docIds = docs.Select(d => d.Id).ToList();

        var processedByPeriod = docs
            .GroupBy(d => d.CreatedAtUtc.ToString("yyyy-MM"))
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Count(), g.Count(x => x.Status is DocumentProcessingStatus.Approved or DocumentProcessingStatus.Finalized), g.Count(x => x.Status == DocumentProcessingStatus.Failed)))
            .ToList();

        var bySupplier = docs
            .GroupBy(d => d.SupplierNameExtracted ?? "(Chưa xác định NCC)")
            .Select(g => (g.Key, g.Count(), g.Sum(x => x.TotalAmount ?? 0m), g.Sum(x => x.VatAmount ?? 0m)))
            .OrderByDescending(x => x.Item3)
            .Take(25)
            .ToList();

        var totalVat = docs.Sum(d => d.VatAmount ?? 0m);
        var awaitingApproval = docs.Count(d => d.Status == DocumentProcessingStatus.AwaitingApproval);
        var failures = docs.Count(d => d.Status == DocumentProcessingStatus.Failed);
        var duplicates = docs.Count(d => d.DuplicateStatus != DuplicateClassification.None);
        var matchingDiscrepancies = await _db.MatchingDiscrepancies
            .CountAsync(m => m.TenantId == tenantId && !m.IsResolved, ct);

        var confs = docs.Where(d => d.ConfidenceScore.HasValue).Select(d => d.ConfidenceScore!.Value).ToList();
        var avgConf = confs.Count > 0 ? decimal.Round(confs.Average(), 4) : 0m;

        var usage = await _db.AiUsageRecords
            .Where(u => u.TenantId == tenantId && (u.DocumentId == null || docIds.Contains(u.DocumentId.Value)))
            .ToListAsync(ct);

        var totalCost = usage.Sum(u => u.EstimatedCostUsd);
        var avgDur = usage.Count > 0 ? Math.Round(usage.Average(u => u.DurationMs) / 1000.0, 2) : 0.0;

        var uploaderIds = docs.Where(d => d.CreatedByUserId.HasValue).Select(d => d.CreatedByUserId!.Value).Distinct().ToList();
        var userMap = await _db.Users.Where(u => uploaderIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? "", ct);

        var productivity = docs
            .Where(d => d.CreatedByUserId.HasValue)
            .GroupBy(d => d.CreatedByUserId!.Value)
            .Select(g => (
                userMap.GetValueOrDefault(g.Key, g.Key.ToString()),
                g.Count(),
                g.Count(x => x.Status is DocumentProcessingStatus.Approved or DocumentProcessingStatus.Finalized)))
            .OrderByDescending(x => x.Item2)
            .ToList();

        return new ReportSummaryDto(
            processedByPeriod, bySupplier, totalVat, awaitingApproval, failures,
            duplicates, matchingDiscrepancies, avgConf, totalCost, avgDur, productivity);
    }

    public async Task<byte[]> ExportReportExcelAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default)
    {
        var report = await GenerateReportAsync(fromDate, toDate, supplierId, department, ct);
        using var wb = new XLWorkbook();

        var summaryWs = wb.Worksheets.Add("Tổng quan");
        summaryWs.Cell(1, 1).Value = "Chỉ số";
        summaryWs.Cell(1, 2).Value = "Giá trị";
        summaryWs.Cell(2, 1).Value = "Tổng thuế VAT"; summaryWs.Cell(2, 2).Value = report.TotalVatAmount;
        summaryWs.Cell(3, 1).Value = "Chờ duyệt"; summaryWs.Cell(3, 2).Value = report.AwaitingApprovalCount;
        summaryWs.Cell(4, 1).Value = "Lỗi xử lý"; summaryWs.Cell(4, 2).Value = report.ProcessingFailureCount;
        summaryWs.Cell(5, 1).Value = "Trùng lặp phát hiện"; summaryWs.Cell(5, 2).Value = report.DuplicateCount;
        summaryWs.Cell(6, 1).Value = "Sai lệch đối chiếu 3 bên chưa xử lý"; summaryWs.Cell(6, 2).Value = report.MatchingDiscrepancyCount;
        summaryWs.Cell(7, 1).Value = "Độ tin cậy OCR trung bình"; summaryWs.Cell(7, 2).Value = report.AverageOcrConfidence;
        summaryWs.Cell(8, 1).Value = "Chi phí xử lý ước tính (USD)"; summaryWs.Cell(8, 2).Value = report.TotalEstimatedCostUsd;
        summaryWs.Cell(9, 1).Value = "Thời gian xử lý TB (giây)"; summaryWs.Cell(9, 2).Value = report.AverageProcessingDurationSeconds;

        var supWs = wb.Worksheets.Add("Theo Nhà cung cấp");
        supWs.Cell(1, 1).Value = "Nhà cung cấp"; supWs.Cell(1, 2).Value = "Số hóa đơn"; supWs.Cell(1, 3).Value = "Tổng tiền"; supWs.Cell(1, 4).Value = "Thuế VAT";
        var row = 2;
        foreach (var s in report.BySupplier)
        {
            supWs.Cell(row, 1).Value = s.SupplierName;
            supWs.Cell(row, 2).Value = s.InvoiceCount;
            supWs.Cell(row, 3).Value = s.TotalAmount;
            supWs.Cell(row, 4).Value = s.TotalVat;
            row++;
        }

        var prodWs = wb.Worksheets.Add("Năng suất");
        prodWs.Cell(1, 1).Value = "Người dùng"; prodWs.Cell(1, 2).Value = "Số chứng từ tải lên"; prodWs.Cell(1, 3).Value = "Đã duyệt";
        row = 2;
        foreach (var p in report.UserProductivity)
        {
            prodWs.Cell(row, 1).Value = p.UserEmail;
            prodWs.Cell(row, 2).Value = p.UploadedCount;
            prodWs.Cell(row, 3).Value = p.ApprovedCount;
            row++;
        }

        summaryWs.Columns().AdjustToContents();
        supWs.Columns().AdjustToContents();
        prodWs.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportReportPdfAsync(DateOnly? fromDate, DateOnly? toDate, Guid? supplierId, string? department, CancellationToken ct = default)
    {
        var report = await GenerateReportAsync(fromDate, toDate, supplierId, department, ct);

        var pdfBytes = QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(30);
                page.Size(PageSizes.A4);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Text("BÁO CÁO PHÂN TÍCH DOCFLOW AI").Bold().FontSize(16);
                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().Text($"Ngày xuất: {DateTime.UtcNow:dd/MM/yyyy HH:mm} UTC");
                    col.Item().Text($"Tổng thuế VAT: {report.TotalVatAmount:N0} | Chờ duyệt: {report.AwaitingApprovalCount} | Lỗi: {report.ProcessingFailureCount} | Trùng lặp: {report.DuplicateCount}");
                    col.Item().Text($"Sai lệch đối chiếu: {report.MatchingDiscrepancyCount} | Độ tin cậy TB: {report.AverageOcrConfidence:P1} | Thời gian TB: {report.AverageProcessingDurationSeconds}s");

                    col.Item().PaddingTop(10).Text("Thống kê theo Nhà cung cấp").Bold().FontSize(12);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(1);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Text("Nhà cung cấp").Bold();
                            h.Cell().Text("Số HĐ").Bold();
                            h.Cell().Text("Tổng tiền").Bold();
                            h.Cell().Text("VAT").Bold();
                        });

                        foreach (var s in report.BySupplier)
                        {
                            table.Cell().Text(s.SupplierName);
                            table.Cell().Text(s.InvoiceCount.ToString());
                            table.Cell().Text(s.TotalAmount.ToString("N0"));
                            table.Cell().Text(s.TotalVat.ToString("N0"));
                        }
                    });
                });
            });
        }).GeneratePdf();

        return pdfBytes;
    }
}
