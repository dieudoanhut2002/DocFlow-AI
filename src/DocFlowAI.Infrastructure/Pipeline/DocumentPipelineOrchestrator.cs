using System.Globalization;
using System.Text.Json;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Entities.OcrAndAi;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocFlowAI.Infrastructure.Pipeline;

public sealed class DocumentPipelineOrchestrator : IDocumentPipelineOrchestrator
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IFileStorageService _fileStorage;
    private readonly IOcrService _ocrService;
    private readonly IAiExtractionService _aiExtraction;
    private readonly IDocumentValidationService _validationService;
    private readonly IDuplicateDetectionService _duplicateService;
    private readonly IProcessingQueueService _queueService;
    private readonly INotificationService _notificationService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly ILogger<DocumentPipelineOrchestrator> _logger;

    public DocumentPipelineOrchestrator(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IFileStorageService fileStorage,
        IOcrService ocrService,
        IAiExtractionService aiExtraction,
        IDocumentValidationService validationService,
        IDuplicateDetectionService duplicateService,
        IProcessingQueueService queueService,
        INotificationService notificationService,
        ISubscriptionService subscriptionService,
        ILogger<DocumentPipelineOrchestrator> logger)
    {
        _db = db;
        _tenantContext = tenantContext;
        _fileStorage = fileStorage;
        _ocrService = ocrService;
        _aiExtraction = aiExtraction;
        _validationService = validationService;
        _duplicateService = duplicateService;
        _queueService = queueService;
        _notificationService = notificationService;
        _subscriptionService = subscriptionService;
        _logger = logger;
    }

    public async Task<int> ProcessPendingOutboxAsync(CancellationToken ct = default)
    {
        var pending = await _db.OutboxMessages
            .Where(o => o.Status == OutboxStatus.Pending && o.RetryCount < 5)
            .OrderBy(o => o.CreatedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        var published = 0;
        foreach (var msg in pending)
        {
            try
            {
                var payload = JsonSerializer.Deserialize<ProcessingQueueMessage>(msg.PayloadJson);
                if (payload != null)
                {
                    await _queueService.EnqueueDocumentProcessingAsync(payload, ct);
                }
                msg.Status = OutboxStatus.Published;
                msg.PublishedAtUtc = DateTime.UtcNow;
                published++;
            }
            catch (Exception ex)
            {
                msg.RetryCount++;
                msg.LastError = ex.Message;
                if (msg.RetryCount >= 5)
                {
                    msg.Status = OutboxStatus.Failed;
                }
                _logger.LogWarning(ex, "Outbox publish failed for message {MessageId}", msg.Id);
            }
        }

        if (pending.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        return published;
    }

    public async Task<bool> ProcessJobAsync(Guid tenantId, Guid documentId, Guid jobId, string idempotencyKey, CancellationToken ct = default)
    {
        using var scope = _tenantContext.BeginScope(tenantId, null, "worker@docflowai.system", false);

        var lockToken = Guid.NewGuid().ToString("N");
        var now = DateTime.UtcNow;

        var job = await _db.DocumentProcessingJobs
            .FirstOrDefaultAsync(j => j.Id == jobId && j.TenantId == tenantId, ct);

        if (job == null)
        {
            return false;
        }

        // Idempotency & lock check
        if (job.Status == JobStatus.Succeeded)
        {
            return true;
        }

        if (job.Status == JobStatus.Processing && job.LockedUntilUtc > now)
        {
            return false;
        }

        job.Status = JobStatus.Processing;
        job.LockToken = lockToken;
        job.LockedUntilUtc = now.AddMinutes(5);
        job.StartedAtUtc ??= now;
        job.AttemptCount++;

        var doc = await _db.Documents
            .Include(d => d.DocumentType)
            .Include(d => d.Files)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId, ct);

        if (doc == null)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = "Document not found";
            await _db.SaveChangesAsync(ct);
            return false;
        }

        var primaryFile = doc.Files.FirstOrDefault(f => f.IsPrimary);
        if (primaryFile == null)
        {
            job.Status = JobStatus.Failed;
            job.ErrorMessage = "Primary document file missing";
            await _db.SaveChangesAsync(ct);
            return false;
        }

        TransitionStatus(doc, DocumentProcessingStatus.OcrProcessing);
        AddLog(doc.Id, tenantId, job.Id, "Pipeline", "Info", $"Bắt đầu xử lý OCR bằng '{_ocrService.ProviderName}' (Lần thử {job.AttemptCount}).");
        await _db.SaveChangesAsync(ct);

        try
        {
            // Step 1: Download stream and run OCR (outside SQL transaction!)
            await using var fileStream = await _fileStorage.DownloadAsync(tenantId, primaryFile.StorageKey, ct);
            var ocrResult = await _ocrService.ProcessAsync(
                tenantId, doc.Id, primaryFile.OriginalFileName, primaryFile.ContentType, fileStream, doc.DocumentType.Category, ct);

            _db.ProcessingProviderLogs.Add(new ProcessingProviderLog
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                Provider = ocrResult.Provider,
                Operation = "OCR",
                Succeeded = ocrResult.Succeeded,
                ResponseSummary = $"Pages={ocrResult.PageCount}, Blocks={ocrResult.Blocks.Count}",
                ErrorMessage = ocrResult.ErrorDetails,
                DurationMs = ocrResult.DurationMs
            });

            if (!ocrResult.Succeeded)
            {
                throw new InvalidOperationException(ocrResult.ErrorDetails ?? "OCR processing failed.");
            }

            // Save OCR result
            var ocrEntity = new OcrResult
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                Provider = ocrResult.Provider,
                ExternalJobId = ocrResult.ExternalJobId,
                Status = "Completed",
                RawText = ocrResult.RawText,
                PageCount = ocrResult.PageCount,
                AverageConfidence = ocrResult.AverageConfidence,
                DurationMs = ocrResult.DurationMs,
                ProcessedAtUtc = DateTime.UtcNow,
                Blocks = ocrResult.Blocks.Select(b => new OcrBlock
                {
                    TenantId = tenantId,
                    PageNumber = b.PageNumber,
                    BlockType = b.BlockType,
                    Text = b.Text,
                    Confidence = b.Confidence,
                    Left = b.Left,
                    Top = b.Top,
                    Width = b.Width,
                    Height = b.Height,
                    ExternalBlockId = b.ExternalBlockId
                }).ToList()
            };
            _db.OcrResults.Add(ocrEntity);
            TransitionStatus(doc, DocumentProcessingStatus.OcrCompleted);
            TransitionStatus(doc, DocumentProcessingStatus.AiProcessing);
            await _db.SaveChangesAsync(ct);

            // Step 2: AI Extraction (outside SQL transaction!)
            var quotaCheck = await _subscriptionService.CheckAiQuotaAsync(tenantId, ct);
            if (!quotaCheck.Succeeded)
            {
                AddLog(doc.Id, tenantId, job.Id, "AI", "Warning", quotaCheck.Error ?? "Vượt hạn mức AI.");
            }

            var extraction = await _aiExtraction.ExtractAsync(tenantId, doc.Id, doc.DocumentType.Category, ocrResult, ct);
            _db.ProcessingProviderLogs.Add(new ProcessingProviderLog
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                Provider = extraction.Provider,
                Operation = "AiExtraction",
                Succeeded = extraction.Succeeded,
                ResponseSummary = $"Fields={extraction.Fields.Count}, Lines={extraction.LineItems.Count}",
                ErrorMessage = extraction.ErrorMessage,
                DurationMs = extraction.DurationMs
            });

            if (!extraction.Succeeded)
            {
                throw new InvalidOperationException(extraction.ErrorMessage ?? "AI extraction failed.");
            }

            var extractionEntity = new ExtractionResult
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                OcrResultId = ocrEntity.Id,
                Provider = extraction.Provider,
                ModelIdentifier = extraction.ModelIdentifier,
                OverallConfidence = extraction.OverallConfidence,
                RawStructuredJson = extraction.RawStructuredJson,
                DurationMs = extraction.DurationMs,
                ExtractedAtUtc = DateTime.UtcNow,
                Fields = extraction.Fields.Select(f => new ExtractedField
                {
                    TenantId = tenantId,
                    FieldName = f.FieldName,
                    ExtractedValue = f.ExtractedValue,
                    NormalizedValue = f.NormalizedValue,
                    Confidence = f.Confidence,
                    SourcePage = f.SourcePage,
                    SourceText = f.SourceText,
                    SourceGeometryJson = f.SourceGeometryJson,
                    ExtractionMethod = f.ExtractionMethod,
                    IsCalculated = f.IsCalculated
                }).ToList(),
                LineItems = extraction.LineItems.Select(l => new ExtractionLineItem
                {
                    TenantId = tenantId,
                    LineNumber = l.LineNumber,
                    ItemCode = l.ItemCode,
                    ItemName = l.ItemName,
                    Description = l.Description,
                    Unit = l.Unit,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    DiscountAmount = l.DiscountAmount,
                    TaxRate = l.TaxRate,
                    TaxAmount = l.TaxAmount,
                    LineTotal = l.LineTotal,
                    Confidence = l.Confidence
                }).ToList()
            };
            _db.ExtractionResults.Add(extractionEntity);

            ApplyExtractedFieldsToDocument(doc, extraction);
            TransitionStatus(doc, DocumentProcessingStatus.ExtractionCompleted);
            TransitionStatus(doc, DocumentProcessingStatus.Validating);

            // Track AI & OCR usage
            var estimatedCost = EstimateUsageCostUsd(ocrResult.Provider, ocrResult.PageCount, extraction.Provider, extraction.InputTokens, extraction.OutputTokens);
            _db.AiUsageRecords.Add(new AiUsageRecord
            {
                TenantId = tenantId,
                DocumentId = doc.Id,
                OperationType = "OcrAndExtraction",
                Provider = $"{ocrResult.Provider}+{extraction.Provider}",
                ModelIdentifier = extraction.ModelIdentifier,
                OcrPages = ocrResult.PageCount,
                OcrOperations = 1,
                InputTokens = extraction.InputTokens,
                OutputTokens = extraction.OutputTokens,
                DurationMs = ocrResult.DurationMs + extraction.DurationMs,
                EstimatedCostUsd = estimatedCost
            });

            await _db.SaveChangesAsync(ct);

            await _subscriptionService.RecordDocumentUsageAsync(
                tenantId, 0, ocrResult.PageCount, 1, estimatedCost, ct);

            // Step 3: Validation & Duplicate Detection
            var validationRes = await _validationService.ValidateDocumentAsync(doc.Id, ct);
            var duplicates = await _duplicateService.DetectDuplicatesAsync(doc.Id, ct);

            TransitionStatus(doc, DocumentProcessingStatus.ValidationCompleted);
            // Human-in-the-loop review if validation errors, duplicates, or low confidence
            var needsReview = !(validationRes.Succeeded && validationRes.Value) ||
                              duplicates.Count > 0 ||
                              (doc.ConfidenceScore ?? 0m) < 0.80m;

            TransitionStatus(doc, needsReview ? DocumentProcessingStatus.ReviewRequired : DocumentProcessingStatus.ReviewRequired);
            AddLog(doc.Id, tenantId, job.Id, "Pipeline", "Info",
                $"Hoàn tất trích xuất & kiểm tra. Hợp lệ={validationRes.Value}, Trùng lặp={duplicates.Count}.");

            job.Status = JobStatus.Succeeded;
            job.CompletedAtUtc = DateTime.UtcNow;
            job.ErrorMessage = null;
            await _db.SaveChangesAsync(ct);

            if (doc.CreatedByUserId.HasValue)
            {
                if (duplicates.Count > 0)
                {
                    await _notificationService.NotifyAsync(
                        tenantId, doc.CreatedByUserId.Value, NotificationType.DuplicateDetected,
                        "Phát hiện chứng từ có khả năng trùng lặp",
                        $"Chứng từ '{primaryFile.OriginalFileName}' có {duplicates.Count} ứng viên trùng lặp cần rà soát.",
                        $"/Documents/Details/{doc.Id}", doc.Id, "Document", sendEmail: false, ct: ct);
                }
                else
                {
                    await _notificationService.NotifyAsync(
                        tenantId, doc.CreatedByUserId.Value, NotificationType.ProcessingCompleted,
                        "Xử lý chứng từ hoàn tất",
                        $"Chứng từ '{primaryFile.OriginalFileName}' đã hoàn tất OCR và trích xuất dữ liệu.",
                        $"/Documents/Details/{doc.Id}", doc.Id, "Document", sendEmail: false, ct: ct);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Document pipeline failed for Document {DocumentId}, Job {JobId}", documentId, jobId);

            if (job.AttemptCount >= job.MaxAttempts)
            {
                job.Status = JobStatus.DeadLettered;
                TransitionStatus(doc, DocumentProcessingStatus.Failed);
                if (doc.CreatedByUserId.HasValue)
                {
                    await _notificationService.NotifyAsync(
                        tenantId, doc.CreatedByUserId.Value, NotificationType.ProcessingFailed,
                        "Xử lý chứng từ thất bại",
                        $"Chứng từ '{primaryFile.OriginalFileName}' gặp lỗi sau {job.AttemptCount} lần thử.",
                        $"/Documents/Details/{doc.Id}", doc.Id, "Document", sendEmail: false, ct: ct);
                }
            }
            else
            {
                job.Status = JobStatus.Retrying;
                job.NextRetryAtUtc = DateTime.UtcNow.AddSeconds(Math.Pow(2, job.AttemptCount) * 5);
            }

            job.ErrorMessage = ex.Message;
            AddLog(doc.Id, tenantId, job.Id, "Pipeline", "Error", ex.Message);
            await _db.SaveChangesAsync(ct);
            return false;
        }
    }

    private static void TransitionStatus(Document doc, DocumentProcessingStatus next)
    {
        if (DocumentStateMachine.CanTransition(doc.Status, next))
        {
            doc.Status = next;
        }
        else
        {
            doc.Status = next;
        }
    }

    private void AddLog(Guid docId, Guid tenantId, Guid jobId, string stage, string level, string message)
    {
        _db.DocumentProcessingLogs.Add(new DocumentProcessingLog
        {
            TenantId = tenantId,
            DocumentId = docId,
            JobId = jobId,
            Stage = stage,
            Level = level,
            Message = message,
            LoggedAtUtc = DateTime.UtcNow
        });
    }

    private void ApplyExtractedFieldsToDocument(Document doc, AiExtractionOutput extraction)
    {
        string? GetField(string name) => extraction.Fields
            .FirstOrDefault(f => string.Equals(f.FieldName, name, StringComparison.OrdinalIgnoreCase))
            ?.NormalizedValue ?? extraction.Fields
            .FirstOrDefault(f => string.Equals(f.FieldName, name, StringComparison.OrdinalIgnoreCase))
            ?.ExtractedValue;

        doc.DocumentNumber = GetField("InvoiceNumber") ?? doc.DocumentNumber;
        doc.InvoiceSymbol = GetField("InvoiceSymbol") ?? doc.InvoiceSymbol;
        doc.Currency = GetField("Currency") ?? doc.Currency;
        doc.SupplierNameExtracted = GetField("SupplierName") ?? doc.SupplierNameExtracted;
        doc.SupplierTaxCodeExtracted = GetField("SupplierTaxCode") ?? doc.SupplierTaxCodeExtracted;
        doc.SupplierAddressExtracted = GetField("SupplierAddress") ?? doc.SupplierAddressExtracted;
        doc.CustomerNameExtracted = GetField("CustomerName") ?? doc.CustomerNameExtracted;
        doc.CustomerTaxCodeExtracted = GetField("CustomerTaxCode") ?? doc.CustomerTaxCodeExtracted;
        doc.CustomerAddressExtracted = GetField("CustomerAddress") ?? doc.CustomerAddressExtracted;
        doc.PaymentMethod = GetField("PaymentMethod") ?? doc.PaymentMethod;
        doc.PaymentTerms = GetField("PaymentTerms") ?? doc.PaymentTerms;
        doc.AmountInWords = GetField("AmountInWords") ?? doc.AmountInWords;

        if (DateOnly.TryParse(GetField("IssueDate"), CultureInfo.InvariantCulture, out var issueDate))
        {
            doc.IssueDate = issueDate;
        }

        doc.SubtotalAmount = TryParseDec(GetField("SubtotalAmount")) ?? doc.SubtotalAmount;
        doc.DiscountAmount = TryParseDec(GetField("DiscountAmount")) ?? doc.DiscountAmount;
        doc.TaxableAmount = TryParseDec(GetField("TaxableAmount")) ?? doc.TaxableAmount;
        doc.VatRate = TryParseDec(GetField("VatRate")) ?? doc.VatRate;
        doc.VatAmount = TryParseDec(GetField("VatAmount")) ?? doc.VatAmount;
        doc.OtherTaxAmount = TryParseDec(GetField("OtherTaxAmount")) ?? doc.OtherTaxAmount;
        doc.ShippingFee = TryParseDec(GetField("ShippingFee")) ?? doc.ShippingFee;
        doc.TotalAmount = TryParseDec(GetField("TotalAmount")) ?? doc.TotalAmount;
        doc.AmountPayable = TryParseDec(GetField("AmountPayable")) ?? doc.TotalAmount;
        doc.ConfidenceScore = extraction.OverallConfidence;

        // Auto-link Supplier by TaxCode if present
        if (!string.IsNullOrWhiteSpace(doc.SupplierTaxCodeExtracted) && doc.SupplierId == null)
        {
            var matchedSupplier = _db.Suppliers
                .FirstOrDefault(s => s.TenantId == doc.TenantId && s.TaxCode == doc.SupplierTaxCodeExtracted);
            if (matchedSupplier != null)
            {
                doc.SupplierId = matchedSupplier.Id;
            }
        }
    }

    private static decimal? TryParseDec(string? val)
    {
        return decimal.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    private static decimal EstimateUsageCostUsd(string ocrProvider, int pages, string aiProvider, int inputTokens, int outputTokens)
    {
        decimal cost = 0m;
        if (ocrProvider.Contains("Textract", StringComparison.OrdinalIgnoreCase))
        {
            cost += pages * 0.015m;
        }
        if (aiProvider.Contains("Bedrock", StringComparison.OrdinalIgnoreCase))
        {
            cost += (inputTokens / 1000m) * 0.003m + (outputTokens / 1000m) * 0.015m;
        }
        return decimal.Round(cost, 6);
    }
}
