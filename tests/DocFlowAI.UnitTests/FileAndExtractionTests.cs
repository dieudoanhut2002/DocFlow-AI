using System.Text;
using DocFlowAI.Application.Validation;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Ai;
using DocFlowAI.Infrastructure.Ocr;
using FluentAssertions;

namespace DocFlowAI.UnitTests;

public class FileAndExtractionTests
{
    [Fact]
    public void FileSignatureValidator_ShouldRejectSpoofedPdfAndXssXml()
    {
        using var fakePdf = new MemoryStream(Encoding.UTF8.GetBytes("MZ-this-is-not-a-pdf"));
        var (okPdf, _) = FileSignatureValidator.ValidateFile("invoice.pdf", "application/pdf", fakePdf);
        okPdf.Should().BeFalse();

        using var realPdf = new MemoryStream("%PDF-1.7\n..."u8.ToArray());
        var (okRealPdf, _) = FileSignatureValidator.ValidateFile("invoice.pdf", "application/pdf", realPdf);
        okRealPdf.Should().BeTrue();

        using var xssXml = new MemoryStream("<script>alert(1)</script>"u8.ToArray());
        var (okXss, _) = FileSignatureValidator.ValidateFile("bad.xml", "application/xml", xssXml);
        okXss.Should().BeFalse();
    }

    [Fact]
    public async Task LocalOcrAndRuleBasedExtraction_ShouldParseVietnameseXmlDeterministically()
    {
        const string xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <HDon>
              <DLHDon>
                <TTChung><KHHDon>1C26TAA</KHHDon><SHDon>000999</SHDon><NLap>2026-11-20</NLap><DVTTe>VND</DVTTe></TTChung>
                <NDHDon>
                  <NBan><Ten>Công ty ABC</Ten><MST>0101245486</MST></NBan>
                  <DSHHDVu><HHDVu><STT>1</STT><THHDVu>Dịch vụ Cloud</THHDVu><DVTinh>Gói</DVTinh><SLuong>2</SLuong><DGia>5000000</DGia><TSuat>10%</TSuat><ThTien>10000000</ThTien></HHDVu></DSHHDVu>
                  <TToan><TgTCThue>10000000</TgTCThue><TgTThue>1000000</TgTThue><TgTTTBSo>11000000</TgTTTBSo></TToan>
                </NDHDon>
              </DLHDon>
            </HDon>
            """;

        var ocr = new LocalDevelopmentOcrService();
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var ocrRes = await ocr.ProcessAsync(Guid.NewGuid(), Guid.NewGuid(), "hd.xml", "application/xml", ms, DocumentCategory.PurchaseInvoice);

        ocrRes.Succeeded.Should().BeTrue();
        ocrRes.DeterministicLineItems.Should().HaveCount(1);

        var ai = new RuleBasedExtractionService();
        var extRes = await ai.ExtractAsync(Guid.NewGuid(), Guid.NewGuid(), DocumentCategory.PurchaseInvoice, ocrRes);

        extRes.Succeeded.Should().BeTrue();
        extRes.Fields.Should().Contain(f => f.FieldName == "InvoiceNumber" && f.NormalizedValue == "000999");
        extRes.Fields.Should().Contain(f => f.FieldName == "TotalAmount" && f.NormalizedValue == "11000000");
        extRes.LineItems.Should().HaveCount(1);
    }
}
