using System.Diagnostics;
using System.Text;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using UglyToad.PdfPig;

namespace DocFlowAI.Infrastructure.Ocr;

public sealed class LocalDevelopmentOcrService : IOcrService
{
    public string ProviderName => "Development-LocalOcr";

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

        if (fileStream.CanSeek)
        {
            fileStream.Position = 0;
        }

        try
        {
            if (ext == ".xml")
            {
                var (fields, lines, summary) = VietnameseInvoiceXmlParser.Parse(fileStream);
                sw.Stop();
                return new OcrProcessResult(
                    Succeeded: true,
                    Provider: "XmlDeterministicParser",
                    ExternalJobId: $"local-xml-{documentId:N}",
                    RawText: summary,
                    PageCount: 1,
                    AverageConfidence: 1.00m,
                    Blocks:
                    [
                        new OcrBlockOutput(1, "LINE", summary, 1.00m, 0.05, 0.05, 0.90, 0.08)
                    ],
                    DeterministicStructuredHints: fields,
                    DeterministicLineItems: lines,
                    DurationMs: sw.ElapsedMilliseconds);
            }

            if (ext == ".pdf")
            {
                using var ms = new MemoryStream();
                await fileStream.CopyToAsync(ms, ct);
                ms.Position = 0;

                using var pdf = PdfDocument.Open(ms);
                var rawBuilder = new StringBuilder();
                var blocks = new List<OcrBlockOutput>();
                var pageIndex = 0;

                foreach (var page in pdf.GetPages())
                {
                    pageIndex++;
                    var pageWidth = page.Width > 0 ? page.Width : 595.0;
                    var pageHeight = page.Height > 0 ? page.Height : 842.0;

                    var pageText = page.Text;
                    if (!string.IsNullOrWhiteSpace(pageText))
                    {
                        rawBuilder.AppendLine(pageText);
                    }

                    // Group words into approximate line blocks with normalized 0..1 bounding boxes
                    var words = page.GetWords().ToList();
                    var lineGroups = words
                        .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 6.0) * 6.0)
                        .OrderByDescending(g => g.Key);

                    foreach (var line in lineGroups)
                    {
                        var ordered = line.OrderBy(w => w.BoundingBox.Left).ToList();
                        var lineText = string.Join(" ", ordered.Select(w => w.Text));
                        if (string.IsNullOrWhiteSpace(lineText))
                        {
                            continue;
                        }

                        var minX = ordered.Min(w => w.BoundingBox.Left);
                        var maxX = ordered.Max(w => w.BoundingBox.Right);
                        var minY = ordered.Min(w => w.BoundingBox.Bottom);
                        var maxY = ordered.Max(w => w.BoundingBox.Top);

                        var normLeft = Math.Clamp(minX / pageWidth, 0.0, 1.0);
                        var normTop = Math.Clamp(1.0 - (maxY / pageHeight), 0.0, 1.0);
                        var normWidth = Math.Clamp((maxX - minX) / pageWidth, 0.01, 1.0 - normLeft);
                        var normHeight = Math.Clamp((maxY - minY) / pageHeight, 0.01, 1.0 - normTop);

                        blocks.Add(new OcrBlockOutput(
                            pageIndex,
                            "LINE",
                            lineText,
                            0.92m,
                            normLeft,
                            normTop,
                            normWidth,
                            normHeight));
                    }
                }

                sw.Stop();
                var rawText = rawBuilder.ToString().Trim();
                if (string.IsNullOrWhiteSpace(rawText))
                {
                    rawText = "[LocalDevelopmentOcrService] PDF không chứa lớp văn bản nhúng (scanned/image PDF). " +
                              "Hãy kích hoạt Amazon Textract ở môi trường AWS hoặc nhập/chỉnh sửa dữ liệu thủ công trong màn hình chi tiết.";
                }

                return new OcrProcessResult(
                    Succeeded: true,
                    Provider: ProviderName,
                    ExternalJobId: $"local-pdf-{documentId:N}",
                    RawText: rawText,
                    PageCount: Math.Max(1, pageIndex),
                    AverageConfidence: blocks.Count > 0 ? 0.92m : 0.40m,
                    Blocks: blocks,
                    DurationMs: sw.ElapsedMilliseconds);
            }

            // Images / XLSX / DOCX local honest capability notice
            sw.Stop();
            var notice = $"[LocalDevelopmentOcrService] Tệp '{fileName}' ({ext}) đã được lưu trữ an toàn. " +
                         "Bộ OCR cục bộ không thực hiện nhận dạng quang học (bitmap OCR) trên ảnh/scan mà không có Amazon Textract. " +
                         "Vui lòng kết nối Amazon Textract hoặc rà soát/nhập trường thủ công.";

            return new OcrProcessResult(
                Succeeded: true,
                Provider: ProviderName,
                ExternalJobId: $"local-file-{documentId:N}",
                RawText: notice,
                PageCount: 1,
                AverageConfidence: 0.50m,
                Blocks: [new OcrBlockOutput(1, "NOTICE", notice, 0.50m, 0.05, 0.05, 0.90, 0.10)],
                DurationMs: sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new OcrProcessResult(
                Succeeded: false,
                Provider: ProviderName,
                ExternalJobId: null,
                RawText: string.Empty,
                PageCount: 0,
                AverageConfidence: null,
                Blocks: [],
                ErrorDetails: $"Local OCR error: {ex.Message}",
                DurationMs: sw.ElapsedMilliseconds);
        }
    }
}
