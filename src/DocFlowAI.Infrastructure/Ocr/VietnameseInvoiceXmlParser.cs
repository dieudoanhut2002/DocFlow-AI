using System.Globalization;
using System.Xml.Linq;
using DocFlowAI.Application.Interfaces;

namespace DocFlowAI.Infrastructure.Ocr;

public static class VietnameseInvoiceXmlParser
{
    public static (Dictionary<string, string?> Fields, List<ExtractionLineOutput> LineItems, string RawSummary) Parse(Stream xmlStream)
    {
        if (xmlStream.CanSeek)
        {
            xmlStream.Position = 0;
        }

        var doc = XDocument.Load(xmlStream, LoadOptions.PreserveWhitespace);
        var fields = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var lines = new List<ExtractionLineOutput>();

        string? FindFirst(params string[] localNames)
        {
            foreach (var name in localNames)
            {
                var el = doc.Descendants().FirstOrDefault(x => string.Equals(x.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
                if (el != null && !string.IsNullOrWhiteSpace(el.Value))
                {
                    return el.Value.Trim();
                }
            }
            return null;
        }

        string? FindUnder(string parentLocalName, params string[] childLocalNames)
        {
            var parent = doc.Descendants().FirstOrDefault(x => string.Equals(x.Name.LocalName, parentLocalName, StringComparison.OrdinalIgnoreCase));
            if (parent == null)
            {
                return null;
            }
            foreach (var name in childLocalNames)
            {
                var el = parent.Descendants().FirstOrDefault(x => string.Equals(x.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));
                if (el != null && !string.IsNullOrWhiteSpace(el.Value))
                {
                    return el.Value.Trim();
                }
            }
            return null;
        }

        // Standard TT78/ND123 tags + common XML invoice tags
        fields["InvoiceNumber"] = FindFirst("SHDon", "InvoiceNumber", "ID");
        fields["InvoiceSymbol"] = FindFirst("KHHDon", "KHMSHDon", "InvoiceSymbol");
        fields["InvoiceType"] = FindFirst("THDon", "InvoiceTypeCode");
        fields["IssueDate"] = FindFirst("NLap", "IssueDate", "InvoiceDate");
        fields["Currency"] = FindFirst("DVTTe", "DocumentCurrencyCode", "Currency") ?? "VND";
        fields["PaymentMethod"] = FindFirst("HTTToan", "PaymentMeansCode", "PaymentMethod");

        // Supplier (NBan)
        fields["SupplierName"] = FindUnder("NBan", "Ten", "Name") ?? FindFirst("SupplierName");
        fields["SupplierTaxCode"] = FindUnder("NBan", "MST", "TaxCode") ?? FindFirst("SupplierTaxCode");
        fields["SupplierAddress"] = FindUnder("NBan", "DChi", "Address") ?? FindFirst("SupplierAddress");

        // Buyer (NMua)
        fields["CustomerName"] = FindUnder("NMua", "Ten", "Name") ?? FindFirst("CustomerName");
        fields["CustomerTaxCode"] = FindUnder("NMua", "MST", "TaxCode") ?? FindFirst("CustomerTaxCode");
        fields["CustomerAddress"] = FindUnder("NMua", "DChi", "Address") ?? FindFirst("CustomerAddress");

        // Totals (TToan)
        fields["SubtotalAmount"] = FindUnder("TToan", "TgTCThue", "LineExtensionAmount") ?? FindFirst("SubtotalAmount", "TgTCThue");
        fields["DiscountAmount"] = FindUnder("TToan", "TTCKTMai", "AllowanceTotalAmount") ?? FindFirst("DiscountAmount");
        fields["VatRate"] = FindFirst("TSuat", "TaxPercent", "VatRate")?.Replace("%", "").Trim();
        fields["VatAmount"] = FindUnder("TToan", "TgTThue", "TaxAmount") ?? FindFirst("VatAmount", "TgTThue");
        fields["TotalAmount"] = FindUnder("TToan", "TgTTTBSo", "PayableAmount", "TotalAmount") ?? FindFirst("TotalAmount", "TgTTTBSo");
        fields["AmountPayable"] = fields["TotalAmount"];
        fields["AmountInWords"] = FindUnder("TToan", "TgTTTBChu") ?? FindFirst("AmountInWords", "TgTTTBChu");

        // Line items (HHDVu / InvoiceLine)
        var lineElements = doc.Descendants()
            .Where(x => string.Equals(x.Name.LocalName, "HHDVu", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(x.Name.LocalName, "InvoiceLine", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var index = 1;
        foreach (var el in lineElements)
        {
            string? GetChild(params string[] names)
            {
                foreach (var n in names)
                {
                    var c = el.Descendants().FirstOrDefault(x => string.Equals(x.Name.LocalName, n, StringComparison.OrdinalIgnoreCase));
                    if (c != null && !string.IsNullOrWhiteSpace(c.Value))
                    {
                        return c.Value.Trim();
                    }
                }
                return null;
            }

            var lineNo = ParseInt(GetChild("STT", "ID"), index);
            var itemCode = GetChild("MHHDVu", "ItemCode");
            var itemName = GetChild("THHDVu", "Name", "Description") ?? $"Dòng hàng {lineNo}";
            var unit = GetChild("DVTinh", "UnitCode", "Unit");
            var qty = ParseDecimal(GetChild("SLuong", "InvoicedQuantity", "Quantity"));
            var unitPrice = ParseDecimal(GetChild("DGia", "PriceAmount", "UnitPrice"));
            var discount = ParseDecimal(GetChild("STCKhau", "DiscountAmount"));
            var taxRateStr = GetChild("TSuat", "TaxPercent", "TaxRate")?.Replace("%", "").Trim();
            var taxRate = ParseDecimal(taxRateStr);
            var lineTotal = ParseDecimal(GetChild("ThTien", "LineExtensionAmount", "LineTotal"));
            var taxAmount = ParseDecimal(GetChild("TThue", "TaxAmount"));
            if (taxAmount == 0m && taxRate > 0m && lineTotal > 0m)
            {
                taxAmount = decimal.Round(lineTotal * taxRate / 100m, 2, MidpointRounding.AwayFromZero);
            }

            lines.Add(new ExtractionLineOutput(
                lineNo,
                itemCode,
                itemName,
                itemName,
                unit,
                qty,
                unitPrice,
                discount,
                taxRate,
                taxAmount,
                lineTotal == 0m ? decimal.Round(qty * unitPrice - discount, 2, MidpointRounding.AwayFromZero) : lineTotal,
                1.00m));

            index++;
        }

        // Compute taxable amount if not directly present
        if (!fields.ContainsKey("TaxableAmount") || string.IsNullOrWhiteSpace(fields["TaxableAmount"]))
        {
            fields["TaxableAmount"] = fields.GetValueOrDefault("SubtotalAmount");
        }

        var rawSummary = $"[XML Deterministic Parse] Số HĐ: {fields.GetValueOrDefault("InvoiceNumber")} | " +
                         $"NCC: {fields.GetValueOrDefault("SupplierName")} ({fields.GetValueOrDefault("SupplierTaxCode")}) | " +
                         $"Tổng tiền: {fields.GetValueOrDefault("TotalAmount")} {fields.GetValueOrDefault("Currency")} | " +
                         $"Số dòng hàng: {lines.Count}";

        return (fields, lines, rawSummary);
    }

    private static decimal ParseDecimal(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0m;
        }
        return decimal.TryParse(raw.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m;
    }

    private static int ParseInt(string? raw, int fallback)
    {
        return int.TryParse(raw, out var v) ? v : fallback;
    }
}
