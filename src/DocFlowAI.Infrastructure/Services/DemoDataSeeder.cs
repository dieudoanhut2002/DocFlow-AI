using System.Text;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class DemoDataSeeder : IDemoDataSeeder
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IProcurementService _procurementService;
    private readonly IDocumentService _documentService;
    private readonly IDocumentPipelineOrchestrator _orchestrator;

    public DemoDataSeeder(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IProcurementService procurementService,
        IDocumentService documentService,
        IDocumentPipelineOrchestrator orchestrator)
    {
        _db = db;
        _tenantContext = tenantContext;
        _procurementService = procurementService;
        _documentService = documentService;
        _orchestrator = orchestrator;
    }

    public async Task<Result<string>> ImportSampleDatasetForCurrentTenantAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var existingSuppliers = await _db.Suppliers.Where(s => s.TenantId == tenantId).ToListAsync(ct);

        Guid supId1;
        var sup1 = existingSuppliers.FirstOrDefault(s => s.Code == "NCC-FPT");
        if (sup1 == null)
        {
            var res1 = await _procurementService.CreateSupplierAsync(new SaveSupplierRequest(
                "NCC-FPT", "Công ty Cổ phần Hệ thống Thông tin FPT", "0101245486",
                "Tòa nhà FPT, Duy Tân, Cầu Giấy, Hà Nội", "Nguyễn Văn An", "billing@fpt-demo.vn", "024-7300-7300",
                "VN", "VND", "Net 30", SupplierStatus.Active), ct);
            if (!res1.Succeeded) return Result<string>.Failure(res1.Error ?? "Lỗi tạo NCC mẫu.");
            supId1 = res1.Value;
        }
        else
        {
            supId1 = sup1.Id;
        }

        if (!await _db.PurchaseOrders.AnyAsync(p => p.TenantId == tenantId && p.PoNumber == "PO-2026-001", ct))
        {
            var poRes = await _procurementService.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest(
                "PO-2026-001",
                supId1,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5)),
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                "VND",
                "Đơn hàng thiết bị văn phòng mẫu (Dataset Demo)",
                [
                    new PurchaseOrderItemInput("LAP-01", "Máy tính xách tay doanh nghiệp Dell Latitude 5440", 10m, "Chiếc", 22_000_000m, 0m, 10m),
                    new PurchaseOrderItemInput("MON-24", "Màn hình Dell 24 inch P2423D", 10m, "Chiếc", 4_500_000m, 0m, 10m)
                ]), ct);

            if (poRes.Succeeded)
            {
                var po = await _procurementService.GetPurchaseOrderAsync(poRes.Value, ct);
                if (po != null)
                {
                    // Create Goods Receipt with partial quantity discrepancy (9 monitors received vs 10 ordered) to demonstrate 3-way matching!
                    await _procurementService.CreateGoodsReceiptAsync(new CreateGoodsReceiptRequest(
                        "GR-2026-001",
                        po.Id,
                        DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
                        "Kho Trung Tâm HCM",
                        "Trần Thị Bình",
                        "Phiếu nhập kho mẫu (thiếu 1 màn hình để minh họa đối chiếu 3 bên)",
                        po.Items.Select((item, idx) => new GoodsReceiptItemInput(
                            item.Id, item.ItemCode, item.Description, item.Unit,
                            item.Quantity, idx == 1 ? item.Quantity - 1m : item.Quantity, idx == 1 ? 1m : 0m,
                            idx == 1 ? "Thiếu 1 màn hình khi giao" : null)).ToList()), ct);
                }
            }
        }

        // Import real sample Vietnamese e-invoice XML (TT78 format) if not already uploaded
        var invoiceType = await _db.DocumentTypes.FirstAsync(d => d.Category == DocumentCategory.PurchaseInvoice, ct);
        var hasSampleDoc = await _db.Documents.AnyAsync(d => d.TenantId == tenantId && d.DocumentNumber == "0000128", ct);
        if (!hasSampleDoc)
        {
            const string sampleXml = """
                <?xml version="1.0" encoding="utf-8"?>
                <HDon>
                  <DLHDon>
                    <TTChung>
                      <THDon>Hóa đơn giá trị gia tăng</THDon>
                      <KHHDon>1C26TAA</KHHDon>
                      <SHDon>0000128</SHDon>
                      <NLap>2026-12-01</NLap>
                      <DVTTe>VND</DVTTe>
                      <HTTToan>TM/CK</HTTToan>
                    </TTChung>
                    <NDHDon>
                      <NBan>
                        <Ten>Công ty Cổ phần Hệ thống Thông tin FPT</Ten>
                        <MST>0101245486</MST>
                        <DChi>Tòa nhà FPT, Duy Tân, Cầu Giấy, Hà Nội</DChi>
                      </NBan>
                      <NMua>
                        <Ten>Công ty TNHH DocFlow Việt Nam</Ten>
                        <MST>0300588569</MST>
                        <DChi>Quận 10, TP. Hồ Chí Minh</DChi>
                      </NMua>
                      <DSHHDVu>
                        <HHDVu>
                          <STT>1</STT>
                          <MHHDVu>LAP-01</MHHDVu>
                          <THHDVu>Máy tính xách tay doanh nghiệp Dell Latitude 5440</THHDVu>
                          <DVTinh>Chiếc</DVTinh>
                          <SLuong>10</SLuong>
                          <DGia>22000000</DGia>
                          <TSuat>10%</TSuat>
                          <ThTien>220000000</ThTien>
                        </HHDVu>
                        <HHDVu>
                          <STT>2</STT>
                          <MHHDVu>MON-24</MHHDVu>
                          <THHDVu>Màn hình Dell 24 inch P2423D</THHDVu>
                          <DVTinh>Chiếc</DVTinh>
                          <SLuong>10</SLuong>
                          <DGia>4500000</DGia>
                          <TSuat>10%</TSuat>
                          <ThTien>45000000</ThTien>
                        </HHDVu>
                      </DSHHDVu>
                      <TToan>
                        <TgTCThue>265000000</TgTCThue>
                        <TgTThue>26500000</TgTThue>
                        <TgTTTBSo>291500000</TgTTTBSo>
                        <TgTTTBChu>Hai trăm chín mươi mốt triệu năm trăm nghìn đồng</TgTTTBChu>
                      </TToan>
                    </NDHDon>
                  </DLHDon>
                </HDon>
                """;

            var xmlBytes = Encoding.UTF8.GetBytes(sampleXml);
            var uploadRes = await _documentService.UploadDocumentAsync(new DocumentUploadInput(
                "HD_0000128_FPT_Demo.xml",
                "application/xml",
                xmlBytes.LongLength,
                () => new MemoryStream(xmlBytes),
                invoiceType.Id,
                DocumentSourceChannel.BulkImport,
                "Phòng Công Nghệ Thông Tin",
                "Hóa đơn điện tử XML mẫu theo chuẩn TT78"), ct);

            if (uploadRes.Succeeded)
            {
                var job = await _db.DocumentProcessingJobs
                    .FirstOrDefaultAsync(j => j.DocumentId == uploadRes.Value && j.TenantId == tenantId, ct);
                if (job != null)
                {
                    await _orchestrator.ProcessJobAsync(tenantId, uploadRes.Value, job.Id, job.IdempotencyKey, ct);
                }
            }
        }

        return Result<string>.Success("Đã nhập bộ dữ liệu mẫu (Nhà cung cấp, PO-2026-001, Phiếu nhập kho GR-2026-001 và Hóa đơn điện tử XML 0000128).");
    }
}
