using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Validation;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Validation;

public sealed class DocumentValidationService : IDocumentValidationService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;

    public DocumentValidationService(DocFlowDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public async Task<Result<bool>> ValidateDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents
            .Include(d => d.DocumentType)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId, ct);

        if (doc == null)
        {
            return Result<bool>.Failure("Không tìm thấy chứng từ.");
        }

        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        var tolerance = settings?.RoundingTolerance ?? 1.00m;

        var rules = await _db.ValidationRules
            .Where(r => r.TenantId == tenantId && r.IsEnabled)
            .ToListAsync(ct);

        var latestExtraction = await _db.ExtractionResults
            .Include(e => e.LineItems)
            .Where(e => e.DocumentId == documentId && e.TenantId == tenantId)
            .OrderByDescending(e => e.ExtractedAtUtc)
            .FirstOrDefaultAsync(ct);

        var issues = new List<ValidationIssue>();

        void AddIssue(string ruleCode, string? fieldName, ValidationSeverity defaultSeverity, string message, string? expected = null, string? actual = null)
        {
            var configured = rules.FirstOrDefault(r => r.Code == ruleCode);
            if (rules.Count > 0 && configured == null)
            {
                return; // Rule disabled by tenant
            }

            issues.Add(new ValidationIssue
            {
                TenantId = tenantId,
                RuleCode = ruleCode,
                FieldName = fieldName,
                Severity = configured?.Severity ?? defaultSeverity,
                Message = message,
                ExpectedValue = expected,
                ActualValue = actual
            });
        }

        // 1. Required fields (for invoices/POs)
        var isInvoice = doc.DocumentType.Category is DocumentCategory.PurchaseInvoice or DocumentCategory.SalesInvoice;
        if (isInvoice)
        {
            if (string.IsNullOrWhiteSpace(doc.DocumentNumber))
            {
                AddIssue("REQ_DOC_NUMBER", "DocumentNumber", ValidationSeverity.Error, "Thiếu số hóa đơn.");
            }
            if (!doc.IssueDate.HasValue)
            {
                AddIssue("REQ_ISSUE_DATE", "IssueDate", ValidationSeverity.Error, "Thiếu ngày lập hóa đơn.");
            }
            if (string.IsNullOrWhiteSpace(doc.SupplierNameExtracted) && string.IsNullOrWhiteSpace(doc.SupplierTaxCodeExtracted))
            {
                AddIssue("REQ_SUPPLIER", "SupplierName", ValidationSeverity.Error, "Thiếu tên hoặc mã số thuế nhà cung cấp.");
            }
            if (!doc.TotalAmount.HasValue || doc.TotalAmount.Value <= 0m)
            {
                AddIssue("REQ_TOTAL_AMOUNT", "TotalAmount", ValidationSeverity.Error, "Tổng tiền hóa đơn chưa hợp lệ hoặc chưa trích xuất được.");
            }
        }

        // 2. Line-item math
        if (latestExtraction is { LineItems.Count: > 0 })
        {
            decimal sumLines = 0m;
            foreach (var line in latestExtraction.LineItems)
            {
                var expectedLine = FinancialCalculator.CalculateLineSubtotal(line.Quantity, line.UnitPrice, line.DiscountAmount);
                sumLines += line.LineTotal;
                if (!FinancialCalculator.WithinTolerance(expectedLine, line.LineTotal, tolerance))
                {
                    AddIssue(
                        "FIN_LINE_MATH",
                        $"LineItem[{line.LineNumber}]",
                        ValidationSeverity.Error,
                        $"Dòng {line.LineNumber} ('{line.ItemName}') sai phép tính thành tiền: {line.Quantity} × {line.UnitPrice} - {line.DiscountAmount}.",
                        expectedLine.ToString("N2"),
                        line.LineTotal.ToString("N2"));
                }
            }

            if (doc.SubtotalAmount.HasValue && !FinancialCalculator.WithinTolerance(sumLines, doc.SubtotalAmount.Value, tolerance))
            {
                AddIssue(
                    "FIN_LINE_MATH",
                    "SubtotalAmount",
                    ValidationSeverity.Error,
                    "Tổng thành tiền các dòng hàng không khớp Cộng tiền hàng (Subtotal).",
                    sumLines.ToString("N2"),
                    doc.SubtotalAmount.Value.ToString("N2"));
            }
        }

        // 3. Subtotal + VAT + Shipping - Discount = TotalAmount
        if (doc.SubtotalAmount.HasValue && doc.TotalAmount.HasValue)
        {
            var taxable = doc.TaxableAmount ?? (doc.SubtotalAmount.Value - (doc.DiscountAmount ?? 0m));
            var expectedVat = doc.VatRate.HasValue
                ? FinancialCalculator.CalculateTaxAmount(taxable, doc.VatRate.Value)
                : (doc.VatAmount ?? 0m);

            if (doc.VatAmount.HasValue && doc.VatRate.HasValue && !FinancialCalculator.WithinTolerance(expectedVat, doc.VatAmount.Value, tolerance))
            {
                AddIssue(
                    "FIN_TOTAL_MATH",
                    "VatAmount",
                    ValidationSeverity.Warning,
                    $"Tiền thuế VAT ({doc.VatAmount.Value:N2}) chênh lệch so với thuế suất {doc.VatRate.Value}% trên tiền tính thuế ({expectedVat:N2}).",
                    expectedVat.ToString("N2"),
                    doc.VatAmount.Value.ToString("N2"));
            }

            var expectedTotal = taxable + (doc.VatAmount ?? 0m) + (doc.OtherTaxAmount ?? 0m) + (doc.ShippingFee ?? 0m);
            if (!FinancialCalculator.WithinTolerance(expectedTotal, doc.TotalAmount.Value, tolerance))
            {
                AddIssue(
                    "FIN_TOTAL_MATH",
                    "TotalAmount",
                    ValidationSeverity.Error,
                    "Tổng cộng thanh toán không khớp Tiền tính thuế + VAT + Phí khác.",
                    expectedTotal.ToString("N2"),
                    doc.TotalAmount.Value.ToString("N2"));
            }
        }

        // 4. Vietnam MST checksum validation
        if (!string.IsNullOrWhiteSpace(doc.SupplierTaxCodeExtracted) && !VietnameseTaxCodeValidator.IsValid(doc.SupplierTaxCodeExtracted))
        {
            AddIssue(
                "BUS_VN_MST",
                "SupplierTaxCode",
                ValidationSeverity.Warning,
                $"Mã số thuế nhà cung cấp '{doc.SupplierTaxCodeExtracted}' không đúng cấu trúc Mod-11 MST Việt Nam.",
                "MST 10 hoặc 10-3 số hợp lệ",
                doc.SupplierTaxCodeExtracted);
        }

        // 5. Issue date sanity check
        if (doc.IssueDate.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (doc.IssueDate.Value > today.AddDays(1))
            {
                AddIssue("BUS_DATE_SANITY", "IssueDate", ValidationSeverity.Warning, "Ngày lập hóa đơn nằm trong tương lai.");
            }
            else if (doc.IssueDate.Value < today.AddDays(-365))
            {
                AddIssue("BUS_DATE_SANITY", "IssueDate", ValidationSeverity.Information, "Chứng từ có ngày lập hơn 1 năm trước.");
            }
        }

        // Remove previous validation result for clean re-validation
        var previous = await _db.ValidationResults
            .Where(v => v.DocumentId == documentId && v.TenantId == tenantId)
            .ToListAsync(ct);
        _db.ValidationResults.RemoveRange(previous);

        var errorCount = issues.Count(i => i.Severity == ValidationSeverity.Error);
        var warningCount = issues.Count(i => i.Severity == ValidationSeverity.Warning);
        var infoCount = issues.Count(i => i.Severity == ValidationSeverity.Information);

        var result = new ValidationResult
        {
            TenantId = tenantId,
            DocumentId = documentId,
            IsValid = errorCount == 0,
            ErrorCount = errorCount,
            WarningCount = warningCount,
            InfoCount = infoCount,
            ValidatedAtUtc = DateTime.UtcNow,
            Issues = issues
        };

        _db.ValidationResults.Add(result);
        await _db.SaveChangesAsync(ct);

        return Result<bool>.Success(result.IsValid);
    }

    public async Task<IReadOnlyList<(Guid Id, string Code, string Name, string Description, string Category, ValidationSeverity Severity, bool IsEnabled)>> GetRulesAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var rules = await _db.ValidationRules
            .Where(r => r.TenantId == tenantId)
            .OrderBy(r => r.Category)
            .ThenBy(r => r.Code)
            .ToListAsync(ct);

        return rules.Select(r => (r.Id, r.Code, r.Name, r.Description, r.Category, r.Severity, r.IsEnabled)).ToList();
    }

    public async Task<Result> ToggleRuleAsync(Guid ruleId, bool isEnabled, ValidationSeverity severity, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var rule = await _db.ValidationRules.FirstOrDefaultAsync(r => r.Id == ruleId && r.TenantId == tenantId, ct);
        if (rule == null)
        {
            return Result.Failure("Không tìm thấy quy tắc kiểm tra.");
        }

        rule.IsEnabled = isEnabled;
        rule.Severity = severity;
        await _db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
