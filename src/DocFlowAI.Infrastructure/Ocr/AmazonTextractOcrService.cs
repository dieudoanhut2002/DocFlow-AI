using System.Diagnostics;
using System.Text;
using Amazon.Textract;
using Amazon.Textract.Model;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Ocr;

public sealed class AmazonTextractOcrService : IOcrService
{
    private readonly IAmazonTextract _textract;
    private readonly StorageOptions _storageOptions;
    private readonly OcrOptions _ocrOptions;
    private readonly ILogger<AmazonTextractOcrService> _logger;

    public string ProviderName => "AmazonTextract";

    public AmazonTextractOcrService(
        IAmazonTextract textract,
        IOptions<StorageOptions> storageOptions,
        IOptions<OcrOptions> ocrOptions,
        ILogger<AmazonTextractOcrService> logger)
    {
        _textract = textract;
        _storageOptions = storageOptions.Value;
        _ocrOptions = ocrOptions.Value;
        _logger = logger;
    }

    public async Task<OcrProcessResult> ProcessAsync(
        Guid tenantId,
        Guid documentId,
        string fileName,
        string contentType,
        Stream fileStream,
        DocumentCategory category,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var ext = Path.GetExtension(fileName).ToLowerInvariant();

        if (ext == ".xml")
        {
            var (fields, lines, summary) = VietnameseInvoiceXmlParser.Parse(fileStream);
            sw.Stop();
            return new OcrProcessResult(
                true, "XmlDeterministicParser", $"xml-{documentId:N}", summary, 1, 1.00m,
                [new OcrBlockOutput(1, "LINE", summary, 1.00m, 0.05, 0.05, 0.90, 0.08)],
                fields, lines, null, sw.ElapsedMilliseconds);
        }

        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();

        try
        {
            if (category is DocumentCategory.PurchaseInvoice or DocumentCategory.SalesInvoice or DocumentCategory.PaymentVoucher
                && ext is ".png" or ".jpg" or ".jpeg")
            {
                var expenseResp = await _textract.AnalyzeExpenseAsync(new AnalyzeExpenseRequest
                {
                    Document = new Amazon.Textract.Model.Document { Bytes = new MemoryStream(bytes) }
                }, ct);

                var hints = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                var rawBuilder = new StringBuilder();
                var blocks = new List<OcrBlockOutput>();

                foreach (var expenseDoc in expenseResp.ExpenseDocuments)
                {
                    foreach (var field in expenseDoc.SummaryFields)
                    {
                        var key = field.Type?.Text ?? "UNKNOWN";
                        var val = field.ValueDetection?.Text;
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            rawBuilder.AppendLine($"{key}: {val}");
                            MapExpenseField(key, val, hints);
                            var box = field.ValueDetection?.Geometry?.BoundingBox;
                            if (box != null)
                            {
                                blocks.Add(new OcrBlockOutput(
                                    field.PageNumber ?? 1, "LINE", val,
                                    (decimal)(field.ValueDetection?.Confidence ?? 90f) / 100m,
                                    box.Left ?? 0, box.Top ?? 0, box.Width ?? 0.1, box.Height ?? 0.03));
                            }
                        }
                    }
                }

                sw.Stop();
                return new OcrProcessResult(
                    true, ProviderName, $"textract-expense-{documentId:N}",
                    rawBuilder.ToString(), 1, 0.90m, blocks, hints, null, null, sw.ElapsedMilliseconds);
            }

            if (ext is ".png" or ".jpg" or ".jpeg")
            {
                var analyzeResp = await _textract.AnalyzeDocumentAsync(new AnalyzeDocumentRequest
                {
                    Document = new Amazon.Textract.Model.Document { Bytes = new MemoryStream(bytes) },
                    FeatureTypes = [FeatureType.TABLES, FeatureType.FORMS]
                }, ct);

                sw.Stop();
                return BuildFromTextractBlocks(analyzeResp.Blocks, $"textract-sync-{documentId:N}", sw.ElapsedMilliseconds);
            }

            // DetectDocumentText fallback for single-page or small docs; multipage PDFs require S3 async job
            var detectResp = await _textract.DetectDocumentTextAsync(new DetectDocumentTextRequest
            {
                Document = new Amazon.Textract.Model.Document { Bytes = new MemoryStream(bytes) }
            }, ct);

            sw.Stop();
            return BuildFromTextractBlocks(detectResp.Blocks, $"textract-detect-{documentId:N}", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Amazon Textract processing failed for Document {DocumentId}", documentId);
            return new OcrProcessResult(
                false, ProviderName, null, string.Empty, 0, null, [],
                ErrorDetails: $"Amazon Textract error: {ex.Message}", DurationMs: sw.ElapsedMilliseconds);
        }
    }

    private OcrProcessResult BuildFromTextractBlocks(List<Block> textractBlocks, string jobId, long durationMs)
    {
        var rawBuilder = new StringBuilder();
        var blocks = new List<OcrBlockOutput>();
        var confidences = new List<float>();
        var maxPage = 1;

        foreach (var b in textractBlocks.Where(x => x.BlockType == BlockType.LINE))
        {
            var page = b.Page ?? 1;
            maxPage = Math.Max(maxPage, page);
            if (!string.IsNullOrWhiteSpace(b.Text))
            {
                rawBuilder.AppendLine(b.Text);
            }

            var conf = b.Confidence ?? 90f;
            confidences.Add(conf);
            var box = b.Geometry?.BoundingBox;
            blocks.Add(new OcrBlockOutput(
                page, "LINE", b.Text ?? string.Empty, (decimal)conf / 100m,
                box?.Left ?? 0, box?.Top ?? 0, box?.Width ?? 0.1, box?.Height ?? 0.03, b.Id));
        }

        var avgConf = confidences.Count > 0 ? (decimal)confidences.Average() / 100m : (decimal?)null;
        return new OcrProcessResult(true, ProviderName, jobId, rawBuilder.ToString(), maxPage, avgConf, blocks, DurationMs: durationMs);
    }

    private static void MapExpenseField(string key, string val, Dictionary<string, string?> hints)
    {
        switch (key.ToUpperInvariant())
        {
            case "INVOICE_RECEIPT_ID": hints["InvoiceNumber"] = val; break;
            case "INVOICE_RECEIPT_DATE": hints["IssueDate"] = val; break;
            case "VENDOR_NAME": hints["SupplierName"] = val; break;
            case "TAX_PAYER_ID": hints["SupplierTaxCode"] = val; break;
            case "VENDOR_ADDRESS": hints["SupplierAddress"] = val; break;
            case "SUBTOTAL": hints["SubtotalAmount"] = val; break;
            case "TAX": hints["VatAmount"] = val; break;
            case "TOTAL": hints["TotalAmount"] = val; break;
        }
    }
}
