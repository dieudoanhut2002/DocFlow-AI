using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Infrastructure.Ai;

public sealed partial class RuleBasedExtractionService : IAiExtractionService
{
    public string ProviderName => "RuleBased";

    [GeneratedRegex(@"(?:Số|No\.?|Invoice\s*No\.?|SHĐ|Số\s*HĐ)\s*[:#]?\s*([A-Za-z0-9\-/]{3,30})", RegexOptions.IgnoreCase)]
    private static partial Regex InvoiceNumberRegex();

    [GeneratedRegex(@"(?:Ký\s*hiệu|Symbol|KHHĐ|Mẫu\s*số)\s*[:#]?\s*([A-Za-z0-9\-/]{2,20})", RegexOptions.IgnoreCase)]
    private static partial Regex InvoiceSymbolRegex();

    [GeneratedRegex(@"(?:MST|Mã\s*số\s*thuế|Tax\s*(?:Code|ID))\s*[:#]?\s*(\d{10}(?:-\d{3}|\d{3})?)", RegexOptions.IgnoreCase)]
    private static partial Regex TaxCodeRegex();

    [GeneratedRegex(@"(?:Ngày|Date|Ngày\s*lập)\s*[:#]?\s*(\d{1,2}[/\-\.]\d{1,2}[/\-\.]\d{2,4}|\d{4}-\d{2}-\d{2})", RegexOptions.IgnoreCase)]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"(?:Tổng\s*tiền\s*thanh\s*toán|Tổng\s*cộng|Total\s*Amount|Grand\s*Total)\s*[:#]?\s*([\d\.,]+)", RegexOptions.IgnoreCase)]
    private static partial Regex TotalAmountRegex();

    [GeneratedRegex(@"(?:Cộng\s*tiền\s*hàng|Thành\s*tiền\s*chưa\s*thuế|Subtotal)\s*[:#]?\s*([\d\.,]+)", RegexOptions.IgnoreCase)]
    private static partial Regex SubtotalRegex();

    [GeneratedRegex(@"(?:Tiền\s*thuế\s*GTGT|VAT\s*Amount|Thuế\s*VAT)\s*[:#]?\s*([\d\.,]+)", RegexOptions.IgnoreCase)]
    private static partial Regex VatAmountRegex();

    [GeneratedRegex(@"(?:Thuế\s*suất|VAT\s*Rate)\s*[:#]?\s*(\d{1,2})\s*%", RegexOptions.IgnoreCase)]
    private static partial Regex VatRateRegex();

    [GeneratedRegex(@"(?:Đơn\s*vị\s*bán\s*hàng|Nhà\s*cung\s*cấp|Supplier|Seller)\s*[:#]?\s*(.+)", RegexOptions.IgnoreCase)]
    private static partial Regex SupplierNameRegex();

    public Task<AiExtractionOutput> ExtractAsync(
        Guid tenantId,
        Guid documentId,
        DocumentCategory category,
        OcrProcessResult ocrResult,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var fields = new List<ExtractionFieldOutput>();
        var lineItems = ocrResult.DeterministicLineItems?.ToList() ?? [];
        var text = ocrResult.RawText ?? string.Empty;

        // 1. If XML deterministic hints are present, use them directly with confidence 1.0
        if (ocrResult.DeterministicStructuredHints is { Count: > 0 } hints)
        {
            foreach (var kvp in hints)
            {
                if (!string.IsNullOrWhiteSpace(kvp.Value))
                {
                    fields.Add(new ExtractionFieldOutput(
                        kvp.Key, kvp.Value, NormalizeField(kvp.Key, kvp.Value),
                        1.00m, 1, kvp.Value, null, "XmlDeterministic", false));
                }
            }
        }
        else
        {
            // 2. Regex/rule extraction from OCR lines with geometry linkage
            TryExtractPattern(text, ocrResult.Blocks, InvoiceNumberRegex(), "InvoiceNumber", 0.85m, fields);
            TryExtractPattern(text, ocrResult.Blocks, InvoiceSymbolRegex(), "InvoiceSymbol", 0.82m, fields);
            TryExtractPattern(text, ocrResult.Blocks, DateRegex(), "IssueDate", 0.82m, fields);
            TryExtractPattern(text, ocrResult.Blocks, SupplierNameRegex(), "SupplierName", 0.78m, fields);
            TryExtractPattern(text, ocrResult.Blocks, TaxCodeRegex(), "SupplierTaxCode", 0.85m, fields);
            TryExtractPattern(text, ocrResult.Blocks, SubtotalRegex(), "SubtotalAmount", 0.80m, fields);
            TryExtractPattern(text, ocrResult.Blocks, VatRateRegex(), "VatRate", 0.80m, fields);
            TryExtractPattern(text, ocrResult.Blocks, VatAmountRegex(), "VatAmount", 0.80m, fields);
            TryExtractPattern(text, ocrResult.Blocks, TotalAmountRegex(), "TotalAmount", 0.85m, fields);

            // Detect currency explicitly from text if present
            if (text.Contains("USD", StringComparison.OrdinalIgnoreCase))
            {
                AddField(fields, "Currency", "USD", "USD", 0.90m, ocrResult.Blocks, "RuleBased");
            }
            else if (text.Contains("VND", StringComparison.OrdinalIgnoreCase) || text.Contains("VNĐ", StringComparison.OrdinalIgnoreCase) || text.Contains("đồng", StringComparison.OrdinalIgnoreCase))
            {
                AddField(fields, "Currency", "VND", "VND", 0.90m, ocrResult.Blocks, "RuleBased");
            }
        }

        sw.Stop();
        var overallConfidence = fields.Count > 0
            ? decimal.Round(fields.Average(f => f.Confidence ?? 0.5m), 4)
            : (decimal?)null;

        var rawJson = JsonSerializer.Serialize(new
        {
            provider = ProviderName,
            category = category.ToString(),
            fields = fields.ToDictionary(f => f.FieldName, f => f.NormalizedValue ?? f.ExtractedValue),
            lineItemCount = lineItems.Count
        });

        return Task.FromResult(new AiExtractionOutput(
            Succeeded: true,
            Provider: ProviderName,
            ModelIdentifier: "rule-based-vn-v1",
            OverallConfidence: overallConfidence,
            RawStructuredJson: rawJson,
            Fields: fields,
            LineItems: lineItems,
            DurationMs: sw.ElapsedMilliseconds));
    }

    private static void TryExtractPattern(
        string text,
        IReadOnlyList<OcrBlockOutput> blocks,
        Regex regex,
        string fieldName,
        decimal confidence,
        List<ExtractionFieldOutput> fields)
    {
        var match = regex.Match(text);
        if (!match.Success || match.Groups.Count < 2)
        {
            return;
        }

        var rawVal = match.Groups[1].Value.Trim();
        if (string.IsNullOrWhiteSpace(rawVal))
        {
            return;
        }

        var matchingBlock = blocks.FirstOrDefault(b => b.Text.Contains(rawVal, StringComparison.OrdinalIgnoreCase));
        var geometryJson = matchingBlock != null
            ? JsonSerializer.Serialize(new { matchingBlock.Left, matchingBlock.Top, matchingBlock.Width, matchingBlock.Height })
            : null;

        fields.Add(new ExtractionFieldOutput(
            fieldName,
            rawVal,
            NormalizeField(fieldName, rawVal),
            confidence,
            matchingBlock?.PageNumber ?? 1,
            matchingBlock?.Text ?? match.Value.Trim(),
            geometryJson,
            "RuleBased",
            false));
    }

    private static void AddField(
        List<ExtractionFieldOutput> fields,
        string fieldName,
        string value,
        string normalized,
        decimal confidence,
        IReadOnlyList<OcrBlockOutput> blocks,
        string method)
    {
        if (fields.Any(f => f.FieldName == fieldName))
        {
            return;
        }

        var block = blocks.FirstOrDefault(b => b.Text.Contains(value, StringComparison.OrdinalIgnoreCase));
        var geom = block != null ? JsonSerializer.Serialize(new { block.Left, block.Top, block.Width, block.Height }) : null;
        fields.Add(new ExtractionFieldOutput(fieldName, value, normalized, confidence, block?.PageNumber, block?.Text, geom, method, false));
    }

    public static string? NormalizeField(string fieldName, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var trimmed = rawValue.Trim();

        if (fieldName.Contains("Date", StringComparison.OrdinalIgnoreCase))
        {
            string[] formats = ["yyyy-MM-dd", "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "d/M/yyyy", "dd/MM/yy"];
            if (DateOnly.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                return d.ToString("yyyy-MM-dd");
            }
            if (DateOnly.TryParse(trimmed, out var d2))
            {
                return d2.ToString("yyyy-MM-dd");
            }
        }

        if (fieldName.Contains("Amount", StringComparison.OrdinalIgnoreCase) ||
            fieldName.Contains("Subtotal", StringComparison.OrdinalIgnoreCase) ||
            fieldName.Contains("Total", StringComparison.OrdinalIgnoreCase) ||
            fieldName.Contains("VatRate", StringComparison.OrdinalIgnoreCase) ||
            fieldName.Contains("Shipping", StringComparison.OrdinalIgnoreCase))
        {
            var normalized = NormalizeNumberString(trimmed);
            if (decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out var dec))
            {
                return dec.ToString(CultureInfo.InvariantCulture);
            }
        }

        return trimmed;
    }

    private static string NormalizeNumberString(string input)
    {
        var clean = input.Replace(" ", "");
        // Handle Vietnamese formatting like 10.000.000 or 10.000,50 vs 10,000.50
        var dotCount = clean.Count(c => c == '.');
        var commaCount = clean.Count(c => c == ',');

        if (dotCount > 1 && commaCount == 0)
        {
            return clean.Replace(".", "");
        }
        if (commaCount > 1 && dotCount == 0)
        {
            return clean.Replace(",", "");
        }
        if (dotCount == 1 && commaCount == 0)
        {
            var parts = clean.Split('.');
            if (parts[1].Length == 3)
            {
                return clean.Replace(".", "");
            }
        }
        if (commaCount == 1 && dotCount == 0)
        {
            var parts = clean.Split(',');
            return parts[1].Length == 3 ? clean.Replace(",", "") : clean.Replace(',', '.');
        }
        if (dotCount >= 1 && commaCount == 1 && clean.LastIndexOf(',') > clean.LastIndexOf('.'))
        {
            return clean.Replace(".", "").Replace(',', '.');
        }

        return clean.Replace(",", "");
    }
}
