using System.Diagnostics;
using System.Text.Json;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Ai;

public sealed class AmazonBedrockExtractionService : IAiExtractionService
{
    private readonly IAmazonBedrockRuntime _bedrockClient;
    private readonly AiOptions _options;
    private readonly ILogger<AmazonBedrockExtractionService> _logger;

    public string ProviderName => "AmazonBedrock";

    public AmazonBedrockExtractionService(
        IAmazonBedrockRuntime bedrockClient,
        IOptions<AiOptions> options,
        ILogger<AmazonBedrockExtractionService> logger)
    {
        _bedrockClient = bedrockClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiExtractionOutput> ExtractAsync(
        Guid tenantId,
        Guid documentId,
        DocumentCategory category,
        OcrProcessResult ocrResult,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        // Deterministic XML invoices never need LLM calls
        if (ocrResult.DeterministicStructuredHints is { Count: > 0 })
        {
            var fallback = new RuleBasedExtractionService();
            return await fallback.ExtractAsync(tenantId, documentId, category, ocrResult, ct);
        }

        try
        {
            var systemPrompt = """
                You are a financial document extraction engine for Vietnamese and international business documents.
                CRITICAL RULES:
                1. NEVER invent, guess, or fabricate missing values. If a field is not explicitly present in the OCR text, return null.
                2. NEVER silently calculate missing totals and present them as source facts.
                3. Return ONLY valid JSON matching the exact schema below.
                Schema:
                {
                  "fields": {
                    "InvoiceNumber": string|null,
                    "InvoiceSymbol": string|null,
                    "InvoiceType": string|null,
                    "IssueDate": "yyyy-MM-dd"|null,
                    "Currency": string|null,
                    "SupplierName": string|null,
                    "SupplierTaxCode": string|null,
                    "SupplierAddress": string|null,
                    "CustomerName": string|null,
                    "CustomerTaxCode": string|null,
                    "CustomerAddress": string|null,
                    "PaymentMethod": string|null,
                    "PaymentTerms": string|null,
                    "SubtotalAmount": number|null,
                    "DiscountAmount": number|null,
                    "TaxableAmount": number|null,
                    "VatRate": number|null,
                    "VatAmount": number|null,
                    "OtherTaxAmount": number|null,
                    "ShippingFee": number|null,
                    "TotalAmount": number|null,
                    "AmountPayable": number|null,
                    "AmountInWords": string|null
                  },
                  "lineItems": [
                    {
                      "lineNumber": int,
                      "itemCode": string|null,
                      "itemName": string,
                      "unit": string|null,
                      "quantity": number,
                      "unitPrice": number,
                      "discountAmount": number,
                      "taxRate": number,
                      "taxAmount": number,
                      "lineTotal": number
                    }
                  ],
                  "confidence": number
                }
                """;

            var request = new ConverseRequest
            {
                ModelId = _options.BedrockModelId,
                System = [new SystemContentBlock { Text = systemPrompt }],
                Messages =
                [
                    new Message
                    {
                        Role = ConversationRole.User,
                        Content =
                        [
                            new ContentBlock
                            {
                                Text = $"Document Category: {category}\nOCR Text:\n{ocrResult.RawText}"
                            }
                        ]
                    }
                ],
                InferenceConfig = new InferenceConfiguration
                {
                    MaxTokens = _options.MaxTokens,
                    Temperature = 0f
                }
            };

            var response = await _bedrockClient.ConverseAsync(request, ct);
            sw.Stop();

            var responseText = response.Output?.Message?.Content?.FirstOrDefault()?.Text ?? "{}";
            var jsonText = ExtractJsonPayload(responseText);

            using var jsonDoc = JsonDocument.Parse(jsonText);
            var root = jsonDoc.RootElement;

            var fields = new List<ExtractionFieldOutput>();
            if (root.TryGetProperty("fields", out var fieldsElem) && fieldsElem.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in fieldsElem.EnumerateObject())
                {
                    if (prop.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                    {
                        continue;
                    }
                    var val = prop.Value.ToString();
                    fields.Add(new ExtractionFieldOutput(
                        prop.Name,
                        val,
                        RuleBasedExtractionService.NormalizeField(prop.Name, val),
                        0.90m,
                        1,
                        null,
                        null,
                        ProviderName,
                        false));
                }
            }

            var lineItems = new List<ExtractionLineOutput>();
            if (root.TryGetProperty("lineItems", out var linesElem) && linesElem.ValueKind == JsonValueKind.Array)
            {
                var idx = 1;
                foreach (var item in linesElem.EnumerateArray())
                {
                    lineItems.Add(new ExtractionLineOutput(
                        item.TryGetProperty("lineNumber", out var ln) && ln.TryGetInt32(out var lni) ? lni : idx,
                        item.TryGetProperty("itemCode", out var ic) ? ic.GetString() : null,
                        item.TryGetProperty("itemName", out var iname) ? iname.GetString() ?? $"Item {idx}" : $"Item {idx}",
                        null,
                        item.TryGetProperty("unit", out var u) ? u.GetString() : null,
                        GetDecimalProp(item, "quantity"),
                        GetDecimalProp(item, "unitPrice"),
                        GetDecimalProp(item, "discountAmount"),
                        GetDecimalProp(item, "taxRate"),
                        GetDecimalProp(item, "taxAmount"),
                        GetDecimalProp(item, "lineTotal"),
                        0.88m));
                    idx++;
                }
            }

            var overallConf = root.TryGetProperty("confidence", out var confEl) && confEl.TryGetDecimal(out var c)
                ? c
                : 0.90m;

            return new AiExtractionOutput(
                Succeeded: true,
                Provider: ProviderName,
                ModelIdentifier: _options.BedrockModelId,
                OverallConfidence: overallConf,
                RawStructuredJson: jsonText,
                Fields: fields,
                LineItems: lineItems,
                InputTokens: response.Usage?.InputTokens ?? 0,
                OutputTokens: response.Usage?.OutputTokens ?? 0,
                DurationMs: sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Amazon Bedrock extraction failed for Document {DocumentId}", documentId);
            return new AiExtractionOutput(
                Succeeded: false,
                Provider: ProviderName,
                ModelIdentifier: _options.BedrockModelId,
                OverallConfidence: null,
                RawStructuredJson: "{}",
                Fields: [],
                LineItems: [],
                DurationMs: sw.ElapsedMilliseconds,
                ErrorMessage: $"Amazon Bedrock error: {ex.Message}");
        }
    }

    private static decimal GetDecimalProp(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out var prop) && prop.TryGetDecimal(out var d) ? d : 0m;
    }

    private static string ExtractJsonPayload(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : "{}";
    }
}
