using ClosedXML.Excel;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Procurement;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class ProcurementService : IProcurementService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IAuditService _auditService;

    public ProcurementService(DocFlowDbContext db, ITenantContext tenantContext, IAuditService auditService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _auditService = auditService;
    }

    public async Task<PagedResult<SupplierDto>> GetSuppliersAsync(PaginationRequest request, SupplierStatus? status = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.Suppliers.AsNoTracking().Where(s => s.TenantId == tenantId);

        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(s => s.Name.Contains(term) || s.Code.Contains(term) || (s.TaxCode != null && s.TaxCode.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var suppliers = await query
            .OrderBy(s => s.Name)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var supIds = suppliers.Select(s => s.Id).ToList();
        var docStats = await _db.Documents
            .Where(d => d.TenantId == tenantId && d.SupplierId != null && supIds.Contains(d.SupplierId.Value) && !d.IsDeleted)
            .GroupBy(d => d.SupplierId!.Value)
            .Select(g => new { SupplierId = g.Key, Count = g.Count(), Total = g.Sum(x => x.TotalAmount ?? 0m) })
            .ToDictionaryAsync(x => x.SupplierId, ct);

        var items = suppliers.Select(s =>
        {
            docStats.TryGetValue(s.Id, out var st);
            return new SupplierDto(
                s.Id, s.Code, s.Name, s.TaxCode, s.Address, s.ContactPerson, s.Email, s.Phone,
                s.CountryCode, s.Currency, s.PaymentTerms, s.Status, st?.Count ?? 0, st?.Total ?? 0m);
        }).ToList();

        return new PagedResult<SupplierDto> { Items = items, PageNumber = request.PageNumber, PageSize = request.PageSize, TotalCount = total };
    }

    public async Task<SupplierDto?> GetSupplierAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var s = await _db.Suppliers.FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);
        if (s == null) return null;

        var docs = await _db.Documents.Where(d => d.TenantId == tenantId && d.SupplierId == id && !d.IsDeleted)
            .Select(d => d.TotalAmount ?? 0m).ToListAsync(ct);

        return new SupplierDto(
            s.Id, s.Code, s.Name, s.TaxCode, s.Address, s.ContactPerson, s.Email, s.Phone,
            s.CountryCode, s.Currency, s.PaymentTerms, s.Status, docs.Count, docs.Sum());
    }

    public async Task<Result<Guid>> CreateSupplierAsync(SaveSupplierRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Suppliers.AnyAsync(s => s.TenantId == tenantId && s.Code == code, ct))
        {
            return Result<Guid>.Failure($"Mã nhà cung cấp '{code}' đã tồn tại.");
        }

        var supplier = new Supplier
        {
            TenantId = tenantId,
            Code = code,
            Name = request.Name.Trim(),
            TaxCode = request.TaxCode?.Trim(),
            Address = request.Address?.Trim(),
            ContactPerson = request.ContactPerson?.Trim(),
            Email = request.Email?.Trim(),
            Phone = request.Phone?.Trim(),
            CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? "VN" : request.CountryCode.Trim().ToUpperInvariant(),
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "VND" : request.Currency.Trim().ToUpperInvariant(),
            PaymentTerms = request.PaymentTerms?.Trim(),
            Status = request.Status
        };

        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("SupplierCreated", "Supplier", supplier.Id.ToString(), new { supplier.Code, supplier.Name }, ct: ct);
        return Result<Guid>.Success(supplier.Id);
    }

    public async Task<Result> UpdateSupplierAsync(Guid id, SaveSupplierRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId, ct);
        if (supplier == null)
        {
            return Result.Failure("Không tìm thấy nhà cung cấp.");
        }

        supplier.Code = request.Code.Trim().ToUpperInvariant();
        supplier.Name = request.Name.Trim();
        supplier.TaxCode = request.TaxCode?.Trim();
        supplier.Address = request.Address?.Trim();
        supplier.ContactPerson = request.ContactPerson?.Trim();
        supplier.Email = request.Email?.Trim();
        supplier.Phone = request.Phone?.Trim();
        supplier.CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? "VN" : request.CountryCode.Trim().ToUpperInvariant();
        supplier.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "VND" : request.Currency.Trim().ToUpperInvariant();
        supplier.PaymentTerms = request.PaymentTerms?.Trim();
        supplier.Status = request.Status;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("SupplierUpdated", "Supplier", id.ToString(), new { supplier.Code, supplier.Name, supplier.Status }, ct: ct);
        return Result.Success();
    }

    public async Task<byte[]> ExportSuppliersExcelAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var list = await _db.Suppliers.Where(s => s.TenantId == tenantId).OrderBy(s => s.Name).ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Nhà cung cấp");
        var headers = new[] { "Mã NCC", "Tên nhà cung cấp", "Mã số thuế", "Địa chỉ", "Người liên hệ", "Email", "Điện thoại", "Quốc gia", "Tiền tệ", "Điều khoản TT", "Trạng thái" };
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var s in list)
        {
            ws.Cell(row, 1).Value = s.Code;
            ws.Cell(row, 2).Value = s.Name;
            ws.Cell(row, 3).Value = s.TaxCode ?? "";
            ws.Cell(row, 4).Value = s.Address ?? "";
            ws.Cell(row, 5).Value = s.ContactPerson ?? "";
            ws.Cell(row, 6).Value = s.Email ?? "";
            ws.Cell(row, 7).Value = s.Phone ?? "";
            ws.Cell(row, 8).Value = s.CountryCode;
            ws.Cell(row, 9).Value = s.Currency;
            ws.Cell(row, 10).Value = s.PaymentTerms ?? "";
            ws.Cell(row, 11).Value = s.Status.ToString();
            row++;
        }
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<Result<int>> ImportSuppliersExcelAsync(Stream stream, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var existingCodes = await _db.Suppliers.Where(s => s.TenantId == tenantId).Select(s => s.Code).ToHashSetAsync(ct);
        var imported = 0;

        foreach (var row in ws.RowsUsed().Skip(1))
        {
            var code = row.Cell(1).GetString().Trim().ToUpperInvariant();
            var name = row.Cell(2).GetString().Trim();
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name) || existingCodes.Contains(code))
            {
                continue;
            }

            _db.Suppliers.Add(new Supplier
            {
                TenantId = tenantId,
                Code = code,
                Name = name,
                TaxCode = row.Cell(3).GetString().Trim(),
                Address = row.Cell(4).GetString().Trim(),
                ContactPerson = row.Cell(5).GetString().Trim(),
                Email = row.Cell(6).GetString().Trim(),
                Phone = row.Cell(7).GetString().Trim(),
                CountryCode = string.IsNullOrWhiteSpace(row.Cell(8).GetString()) ? "VN" : row.Cell(8).GetString().Trim().ToUpperInvariant(),
                Currency = string.IsNullOrWhiteSpace(row.Cell(9).GetString()) ? "VND" : row.Cell(9).GetString().Trim().ToUpperInvariant(),
                PaymentTerms = row.Cell(10).GetString().Trim(),
                Status = SupplierStatus.Active
            });
            existingCodes.Add(code);
            imported++;
        }

        await _db.SaveChangesAsync(ct);
        return Result<int>.Success(imported);
    }

    public async Task<PagedResult<PurchaseOrderDto>> GetPurchaseOrdersAsync(PaginationRequest request, PurchaseOrderStatus? status = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.PurchaseOrders
            .AsNoTracking()
            .Include(p => p.Supplier)
            .Include(p => p.Items)
            .Where(p => p.TenantId == tenantId);

        if (status.HasValue)
            query = query.Where(p => p.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(p => p.PoNumber.Contains(term) || p.Supplier.Name.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var list = await query
            .OrderByDescending(p => p.OrderDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        var items = list.Select(MapPoDto).ToList();
        return new PagedResult<PurchaseOrderDto> { Items = items, PageNumber = request.PageNumber, PageSize = request.PageSize, TotalCount = total };
    }

    public async Task<PurchaseOrderDto?> GetPurchaseOrderAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var po = await _db.PurchaseOrders
            .Include(p => p.Supplier)
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct);

        return po == null ? null : MapPoDto(po);
    }

    public async Task<Result<Guid>> CreatePurchaseOrderAsync(CreatePurchaseOrderRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var poNo = request.PoNumber.Trim().ToUpperInvariant();
        if (await _db.PurchaseOrders.AnyAsync(p => p.TenantId == tenantId && p.PoNumber == poNo, ct))
        {
            return Result<Guid>.Failure($"Số đơn đặt hàng (PO) '{poNo}' đã tồn tại.");
        }

        var supplierExists = await _db.Suppliers.AnyAsync(s => s.Id == request.SupplierId && s.TenantId == tenantId, ct);
        if (!supplierExists)
        {
            return Result<Guid>.Failure("Nhà cung cấp không hợp lệ.");
        }

        if (request.Items.Count == 0)
        {
            return Result<Guid>.Failure("Đơn đặt hàng phải có ít nhất 1 dòng hàng.");
        }

        var po = new PurchaseOrder
        {
            TenantId = tenantId,
            PoNumber = poNo,
            SupplierId = request.SupplierId,
            OrderDate = request.OrderDate,
            ExpectedDeliveryDate = request.ExpectedDeliveryDate,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "VND" : request.Currency.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            Status = PurchaseOrderStatus.Approved
        };

        var lineNo = 1;
        decimal subtotal = 0m, totalDiscount = 0m, totalTax = 0m;

        foreach (var item in request.Items)
        {
            var lineSubtotal = FinancialCalculator.CalculateLineSubtotal(item.Quantity, item.UnitPrice, item.DiscountAmount);
            var lineTax = FinancialCalculator.CalculateTaxAmount(lineSubtotal, item.TaxRate);
            subtotal += lineSubtotal;
            totalDiscount += item.DiscountAmount;
            totalTax += lineTax;

            po.Items.Add(new PurchaseOrderItem
            {
                TenantId = tenantId,
                LineNumber = lineNo++,
                ItemCode = item.ItemCode?.Trim(),
                Description = item.Description.Trim(),
                Quantity = item.Quantity,
                Unit = string.IsNullOrWhiteSpace(item.Unit) ? "Cái" : item.Unit.Trim(),
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount,
                TaxRate = item.TaxRate,
                TaxAmount = lineTax,
                LineTotal = lineSubtotal
            });
        }

        po.SubtotalAmount = subtotal;
        po.DiscountAmount = totalDiscount;
        po.TaxAmount = totalTax;
        po.TotalAmount = subtotal + totalTax;

        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PurchaseOrderCreated", "PurchaseOrder", po.Id.ToString(), new { po.PoNumber, po.TotalAmount }, ct: ct);

        return Result<Guid>.Success(po.Id);
    }

    public async Task<Result> UpdatePurchaseOrderStatusAsync(Guid id, PurchaseOrderStatus status, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var po = await _db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct);
        if (po == null)
        {
            return Result.Failure("Không tìm thấy PO.");
        }

        po.Status = status;
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("PurchaseOrderStatusUpdated", "PurchaseOrder", id.ToString(), new { status }, ct: ct);
        return Result.Success();
    }

    public async Task<Result<int>> ImportPurchaseOrdersExcelAsync(Stream stream, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var suppliers = await _db.Suppliers.Where(s => s.TenantId == tenantId).ToDictionaryAsync(s => s.Code, s => s.Id, StringComparer.OrdinalIgnoreCase, ct);
        var existingPos = await _db.PurchaseOrders.Where(p => p.TenantId == tenantId).Select(p => p.PoNumber).ToHashSetAsync(ct);

        var grouped = ws.RowsUsed().Skip(1)
            .Select(r => new
            {
                PoNo = r.Cell(1).GetString().Trim().ToUpperInvariant(),
                SupCode = r.Cell(2).GetString().Trim().ToUpperInvariant(),
                ItemCode = r.Cell(3).GetString().Trim(),
                Description = r.Cell(4).GetString().Trim(),
                Unit = r.Cell(5).GetString().Trim(),
                Qty = r.Cell(6).TryGetValue<decimal>(out var q) ? q : 1m,
                UnitPrice = r.Cell(7).TryGetValue<decimal>(out var p) ? p : 0m,
                TaxRate = r.Cell(8).TryGetValue<decimal>(out var t) ? t : 10m
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.PoNo) && !existingPos.Contains(x.PoNo) && suppliers.ContainsKey(x.SupCode))
            .GroupBy(x => x.PoNo);

        var count = 0;
        foreach (var grp in grouped)
        {
            var first = grp.First();
            var req = new CreatePurchaseOrderRequest(
                grp.Key,
                suppliers[first.SupCode],
                DateOnly.FromDateTime(DateTime.UtcNow),
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)),
                "VND",
                "Imported from Excel",
                grp.Select(x => new PurchaseOrderItemInput(x.ItemCode, x.Description, x.Qty, x.Unit, x.UnitPrice, 0m, x.TaxRate)).ToList());

            var res = await CreatePurchaseOrderAsync(req, ct);
            if (res.Succeeded) count++;
        }

        return Result<int>.Success(count);
    }

    public async Task<PagedResult<GoodsReceiptDto>> GetGoodsReceiptsAsync(PaginationRequest request, Guid? purchaseOrderId = null, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = _db.GoodsReceipts
            .AsNoTracking()
            .Include(g => g.PurchaseOrder)
            .Include(g => g.Supplier)
            .Include(g => g.Items)
            .Where(g => g.TenantId == tenantId);

        if (purchaseOrderId.HasValue)
            query = query.Where(g => g.PurchaseOrderId == purchaseOrderId.Value);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(g => g.ReceiptNumber.Contains(term) || g.PurchaseOrder.PoNumber.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var list = await query
            .OrderByDescending(g => g.ReceiptDate)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResult<GoodsReceiptDto>
        {
            Items = list.Select(MapGrDto).ToList(),
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = total
        };
    }

    public async Task<GoodsReceiptDto?> GetGoodsReceiptAsync(Guid id, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var gr = await _db.GoodsReceipts
            .Include(g => g.PurchaseOrder)
            .Include(g => g.Supplier)
            .Include(g => g.Items)
            .FirstOrDefaultAsync(g => g.Id == id && g.TenantId == tenantId, ct);

        return gr == null ? null : MapGrDto(gr);
    }

    public async Task<Result<Guid>> CreateGoodsReceiptAsync(CreateGoodsReceiptRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var recNo = request.ReceiptNumber.Trim().ToUpperInvariant();
        if (await _db.GoodsReceipts.AnyAsync(g => g.TenantId == tenantId && g.ReceiptNumber == recNo, ct))
        {
            return Result<Guid>.Failure($"Số phiếu nhập kho '{recNo}' đã tồn tại.");
        }

        var po = await _db.PurchaseOrders
            .Include(p => p.Items)
            .Include(p => p.GoodsReceipts)
                .ThenInclude(gr => gr.Items)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId && p.TenantId == tenantId, ct);

        if (po == null)
        {
            return Result<Guid>.Failure("Không tìm thấy đơn đặt hàng (PO).");
        }

        var gr = new GoodsReceipt
        {
            TenantId = tenantId,
            ReceiptNumber = recNo,
            PurchaseOrderId = po.Id,
            SupplierId = po.SupplierId,
            ReceiptDate = request.ReceiptDate,
            Warehouse = string.IsNullOrWhiteSpace(request.Warehouse) ? "Kho chính" : request.Warehouse.Trim(),
            ReceivedByName = request.ReceivedByName?.Trim(),
            Notes = request.Notes?.Trim()
        };

        var lineNo = 1;
        foreach (var item in request.Items)
        {
            gr.Items.Add(new GoodsReceiptItem
            {
                TenantId = tenantId,
                PurchaseOrderItemId = item.PurchaseOrderItemId,
                LineNumber = lineNo++,
                ItemCode = item.ItemCode?.Trim(),
                Description = item.Description.Trim(),
                Unit = string.IsNullOrWhiteSpace(item.Unit) ? "Cái" : item.Unit.Trim(),
                QuantityOrdered = item.QuantityOrdered,
                QuantityReceived = item.QuantityReceived,
                QuantityRejected = item.QuantityRejected,
                Notes = item.Notes?.Trim()
            });
        }

        _db.GoodsReceipts.Add(gr);

        // Update PO receipt status (partial vs full)
        var totalOrdered = po.Items.Sum(i => i.Quantity);
        var prevReceived = po.GoodsReceipts.SelectMany(x => x.Items).Sum(i => i.QuantityReceived);
        var currentReceived = gr.Items.Sum(i => i.QuantityReceived);
        po.Status = (prevReceived + currentReceived) >= totalOrdered
            ? PurchaseOrderStatus.FullyReceived
            : PurchaseOrderStatus.PartiallyReceived;

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("GoodsReceiptCreated", "GoodsReceipt", gr.Id.ToString(), new { gr.ReceiptNumber, po.PoNumber }, ct: ct);

        return Result<Guid>.Success(gr.Id);
    }

    private static PurchaseOrderDto MapPoDto(PurchaseOrder po) => new(
        po.Id, po.PoNumber, po.SupplierId, po.Supplier.Name, po.OrderDate, po.ExpectedDeliveryDate,
        po.Currency, po.SubtotalAmount, po.DiscountAmount, po.TaxAmount, po.TotalAmount, po.Status, po.Notes,
        po.Items.OrderBy(i => i.LineNumber).Select(i => new PurchaseOrderItemDto(
            i.Id, i.LineNumber, i.ItemCode, i.Description, i.Quantity, i.Unit, i.UnitPrice,
            i.DiscountAmount, i.TaxRate, i.TaxAmount, i.LineTotal)).ToList());

    private static GoodsReceiptDto MapGrDto(GoodsReceipt gr) => new(
        gr.Id, gr.ReceiptNumber, gr.PurchaseOrderId, gr.PurchaseOrder.PoNumber, gr.SupplierId, gr.Supplier.Name,
        gr.ReceiptDate, gr.Warehouse, gr.ReceivedByName, gr.Notes,
        gr.Items.OrderBy(i => i.LineNumber).Select(i => new GoodsReceiptItemDto(
            i.Id, i.PurchaseOrderItemId, i.LineNumber, i.ItemCode, i.Description, i.Unit,
            i.QuantityOrdered, i.QuantityReceived, i.QuantityRejected, i.Notes)).ToList());
}
