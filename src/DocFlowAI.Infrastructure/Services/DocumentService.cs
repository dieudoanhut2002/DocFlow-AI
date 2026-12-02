using System.Text.Json;
using ClosedXML.Excel;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Validation;
using DocFlowAI.Domain.Entities.Documents;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Domain.Rules;
using DocFlowAI.Infrastructure.Persistence;
using DocFlowAI.Shared.Common;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Services;

public sealed class DocumentService : IDocumentService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IFileStorageService _fileStorage;
    private readonly IDocumentValidationService _validationService;
    private readonly IDuplicateDetectionService _duplicateService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IAuditService _auditService;

    public DocumentService(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IFileStorageService fileStorage,
        IDocumentValidationService validationService,
        IDuplicateDetectionService duplicateService,
        ISubscriptionService subscriptionService,
        IAuditService auditService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _fileStorage = fileStorage;
        _validationService = validationService;
        _duplicateService = duplicateService;
        _subscriptionService = subscriptionService;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<DocumentTypeDto>> GetDocumentTypesAsync(CancellationToken ct = default)
    {
        return await _db.DocumentTypes
            .AsNoTracking()
            .OrderBy(d => d.Category)
            .Select(d => new DocumentTypeDto(d.Id, d.Code, d.Name, d.NameVi, d.Category))
            .ToListAsync(ct);
    }

    public async Task<Result<Guid>> UploadDocumentAsync(DocumentUploadInput input, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var settings = await _db.TenantSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId, ct);
        var maxBytes = (settings?.MaxUploadFileSizeMb ?? 25) * 1024L * 1024L;
        if (input.FileSizeBytes <= 0 || input.FileSizeBytes > maxBytes)
        {
            return Result<Guid>.Failure($"Kích thước tệp '{input.FileName}' vượt quá giới hạn cho phép ({settings?.MaxUploadFileSizeMb ?? 25} MB).");
        }

        var quotaCheck = await _subscriptionService.CheckUploadQuotaAsync(tenantId, input.FileSizeBytes, ct);
        if (!quotaCheck.Succeeded)
        {
            return Result<Guid>.Failure(quotaCheck.Error ?? "Đã vượt hạn mức gói dịch vụ.");
        }

        var docTypeExists = await _db.DocumentTypes.AnyAsync(dt => dt.Id == input.DocumentTypeId, ct);
        if (!docTypeExists)
        {
            return Result<Guid>.Failure("Loại chứng từ không hợp lệ.");
        }

        await using var rawStream = input.OpenReadStream();
        using var buffer = new MemoryStream();
        await rawStream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        var (isValidSig, sigError) = FileSignatureValidator.ValidateFile(input.FileName, input.ContentType, buffer);
        if (!isValidSig)
        {
            return Result<Guid>.Failure(sigError ?? "Tệp không hợp lệ.");
        }

        var documentId = Guid.NewGuid();
        buffer.Position = 0;
        var stored = await _fileStorage.UploadAsync(tenantId, documentId, "original", input.FileName, input.ContentType, buffer, ct);

        var jobId = Guid.NewGuid();
        var idempotencyKey = $"doc-{documentId:N}-v1";

        var document = new Document
        {
            Id = documentId,
            TenantId = tenantId,
            DocumentTypeId = input.DocumentTypeId,
            Title = Path.GetFileNameWithoutExtension(input.FileName),
            Department = input.Department?.Trim(),
            Notes = input.Notes?.Trim(),
            SourceChannel = input.SourceChannel,
            Status = DocumentProcessingStatus.Queued,
            CreatedByUserId = userId
        };

        var fileEntity = new DocumentFile
        {
            TenantId = tenantId,
            DocumentId = documentId,
            OriginalFileName = Path.GetFileName(input.FileName),
            StoredFileName = stored.StoredFileName,
            ContentType = input.ContentType,
            FileExtension = Path.GetExtension(input.FileName).ToLowerInvariant(),
            FileSizeBytes = stored.FileSizeBytes,
            Sha256Checksum = stored.Sha256Checksum,
            StorageProvider = stored.StorageProvider,
            StorageKey = stored.StorageKey,
            IsPrimary = true,
            VersionNumber = 1
        };

        var job = new DocumentProcessingJob
        {
            Id = jobId,
            TenantId = tenantId,
            DocumentId = documentId,
            IdempotencyKey = idempotencyKey,
            JobType = "FullPipeline",
            Status = JobStatus.Pending,
            MaxAttempts = 3
        };

        var queueMessage = new ProcessingQueueMessage(tenantId, documentId, jobId, idempotencyKey, "FullPipeline");
        var outbox = new OutboxMessage
        {
            TenantId = tenantId,
            MessageType = nameof(ProcessingQueueMessage),
            PayloadJson = JsonSerializer.Serialize(queueMessage),
            Status = OutboxStatus.Pending
        };

        _db.Documents.Add(document);
        _db.DocumentFiles.Add(fileEntity);
        _db.DocumentProcessingJobs.Add(job);
        _db.OutboxMessages.Add(outbox);
        _db.DocumentProcessingLogs.Add(new DocumentProcessingLog
        {
            TenantId = tenantId,
            DocumentId = documentId,
            JobId = jobId,
            Stage = "Upload",
            Level = "Info",
            Message = $"Đã tải lên '{fileEntity.OriginalFileName}' ({stored.FileSizeBytes} bytes, SHA-256={stored.Sha256Checksum[..12]}...)."
        });

        await _db.SaveChangesAsync(ct);
        await _subscriptionService.RecordDocumentUsageAsync(tenantId, stored.FileSizeBytes, 0, 0, 0m, ct);
        await _auditService.LogAsync("DocumentUploaded", "Document", documentId.ToString(), new { fileEntity.OriginalFileName, stored.FileSizeBytes }, ct: ct);

        return Result<Guid>.Success(documentId);
    }

    public async Task<IReadOnlyList<Result<Guid>>> UploadBatchAsync(IReadOnlyList<DocumentUploadInput> inputs, CancellationToken ct = default)
    {
        var results = new List<Result<Guid>>(inputs.Count);
        foreach (var input in inputs)
        {
            results.Add(await UploadDocumentAsync(input, ct));
        }
        return results;
    }

    public async Task<PagedResult<DocumentListItemDto>> GetDocumentsAsync(DocumentListFilter filter, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var query = BuildFilteredQuery(tenantId, filter);

        var total = await query.CountAsync(ct);

        query = filter.SortBy?.ToLowerInvariant() switch
        {
            "totalamount" => filter.SortDescending ? query.OrderByDescending(d => d.TotalAmount) : query.OrderBy(d => d.TotalAmount),
            "issuedate" => filter.SortDescending ? query.OrderByDescending(d => d.IssueDate) : query.OrderBy(d => d.IssueDate),
            "documentnumber" => filter.SortDescending ? query.OrderByDescending(d => d.DocumentNumber) : query.OrderBy(d => d.DocumentNumber),
            _ => filter.SortDescending ? query.OrderByDescending(d => d.CreatedAtUtc) : query.OrderBy(d => d.CreatedAtUtc)
        };

        var docs = await query
            .Include(d => d.DocumentType)
            .Include(d => d.Files)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        var docIds = docs.Select(d => d.Id).ToList();
        var userIds = docs.Where(d => d.CreatedByUserId.HasValue).Select(d => d.CreatedByUserId!.Value).Distinct().ToList();
        var userEmails = await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? "", ct);
        var ocrStatuses = await _db.OcrResults
            .Where(o => docIds.Contains(o.DocumentId))
            .GroupBy(o => o.DocumentId)
            .Select(g => new { DocId = g.Key, Status = g.OrderByDescending(x => x.ProcessedAtUtc).Select(x => x.Status).FirstOrDefault() })
            .ToDictionaryAsync(x => x.DocId, x => x.Status ?? "Pending", ct);

        var items = docs.Select(d =>
        {
            var email = d.CreatedByUserId.HasValue && userEmails.TryGetValue(d.CreatedByUserId.Value, out var e) ? e : "System";
            var ocrStatus = ocrStatuses.TryGetValue(d.Id, out var os) ? os : "Pending";
            var fileName = d.Files.FirstOrDefault(f => f.IsPrimary)?.OriginalFileName ?? d.Title ?? "";
            return new DocumentListItemDto(
                d.Id, d.DocumentNumber, d.InvoiceSymbol, d.DocumentType.NameVi,
                d.SupplierNameExtracted, d.IssueDate, d.TotalAmount, d.Currency,
                d.Status, ocrStatus, d.ConfidenceScore, d.DuplicateStatus,
                d.MatchingStatus, d.CreatedAtUtc, email, fileName);
        }).ToList();

        return new PagedResult<DocumentListItemDto>
        {
            Items = items,
            PageNumber = filter.PageNumber,
            PageSize = filter.PageSize,
            TotalCount = total
        };
    }

    private IQueryable<Document> BuildFilteredQuery(Guid tenantId, DocumentListFilter filter)
    {
        var query = _db.Documents.AsNoTracking().Where(d => d.TenantId == tenantId && !d.IsDeleted);

        if (filter.DocumentTypeId.HasValue)
            query = query.Where(d => d.DocumentTypeId == filter.DocumentTypeId.Value);
        if (filter.Status.HasValue)
            query = query.Where(d => d.Status == filter.Status.Value);
        if (filter.FromDate.HasValue)
            query = query.Where(d => d.IssueDate >= filter.FromDate.Value || d.CreatedAtUtc >= filter.FromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (filter.ToDate.HasValue)
            query = query.Where(d => d.IssueDate <= filter.ToDate.Value || d.CreatedAtUtc <= filter.ToDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc));
        if (filter.SupplierId.HasValue)
            query = query.Where(d => d.SupplierId == filter.SupplierId.Value);
        if (filter.MinAmount.HasValue)
            query = query.Where(d => d.TotalAmount >= filter.MinAmount.Value);
        if (filter.MaxAmount.HasValue)
            query = query.Where(d => d.TotalAmount <= filter.MaxAmount.Value);
        if (!string.IsNullOrWhiteSpace(filter.Currency))
            query = query.Where(d => d.Currency == filter.Currency.Trim().ToUpperInvariant());
        if (filter.DuplicateStatus.HasValue)
            query = query.Where(d => d.DuplicateStatus == filter.DuplicateStatus.Value);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            query = query.Where(d =>
                (d.DocumentNumber != null && d.DocumentNumber.Contains(term)) ||
                (d.SupplierNameExtracted != null && d.SupplierNameExtracted.Contains(term)) ||
                (d.SupplierTaxCodeExtracted != null && d.SupplierTaxCodeExtracted.Contains(term)) ||
                (d.Title != null && d.Title.Contains(term)));
        }

        return query;
    }

    public async Task<DocumentDetailDto?> GetDocumentDetailAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents
            .Include(d => d.DocumentType)
            .Include(d => d.Files)
            .Include(d => d.ProcessingLogs)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);

        if (doc == null)
        {
            return null;
        }

        var primaryFile = doc.Files.FirstOrDefault(f => f.IsPrimary);

        var latestOcr = await _db.OcrResults
            .Include(o => o.Blocks)
            .Where(o => o.DocumentId == documentId && o.TenantId == tenantId)
            .OrderByDescending(o => o.ProcessedAtUtc)
            .FirstOrDefaultAsync(ct);

        var latestExtraction = await _db.ExtractionResults
            .Include(e => e.Fields)
            .Include(e => e.LineItems)
            .Where(e => e.DocumentId == documentId && e.TenantId == tenantId)
            .OrderByDescending(e => e.ExtractedAtUtc)
            .FirstOrDefaultAsync(ct);

        var latestValidation = await _db.ValidationResults
            .Include(v => v.Issues)
            .Where(v => v.DocumentId == documentId && v.TenantId == tenantId)
            .OrderByDescending(v => v.ValidatedAtUtc)
            .FirstOrDefaultAsync(ct);

        var duplicates = await _db.DuplicateDetectionResults
            .Include(r => r.CandidateDocument)
                .ThenInclude(cd => cd.Files)
            .Where(r => r.DocumentId == documentId && r.TenantId == tenantId)
            .Select(r => new DuplicateCandidateDto(
                r.Id, r.CandidateDocumentId, r.CandidateDocument.DocumentNumber,
                r.CandidateDocument.Files.Where(f => f.IsPrimary).Select(f => f.OriginalFileName).FirstOrDefault() ?? "",
                r.CandidateDocument.SupplierNameExtracted, r.CandidateDocument.TotalAmount,
                r.CandidateDocument.IssueDate, r.Classification, r.SimilarityScore,
                r.MatchedSignals, r.ResolutionStatus, r.ResolutionNote))
            .ToListAsync(ct);

        var approvalActions = await _db.ApprovalActions
            .Include(a => a.ApprovalRequest)
            .Where(a => a.TenantId == tenantId && a.ApprovalRequest.DocumentId == documentId)
            .OrderByDescending(a => a.ActionedAtUtc)
            .ToListAsync(ct);

        var actorIds = approvalActions.Select(a => a.ActorUserId).Distinct().ToList();
        var actorEmails = await _db.Users.Where(u => actorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email ?? "", ct);

        var approvalHistory = approvalActions.Select(a => new ApprovalHistoryItemDto(
            a.Id, a.ApprovalRequest.StepOrder, a.ApprovalRequest.StepName,
            a.ActionType, actorEmails.GetValueOrDefault(a.ActorUserId, "System"), a.Comment, a.ActionedAtUtc)).ToList();

        var docIdStr = documentId.ToString();
        var auditHistory = await _db.AuditLogs
            .Where(a => a.TenantId == tenantId && a.EntityId == docIdStr)
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(50)
            .Select(a => new AuditLogDto(a.Id, a.TenantId, a.UserEmail, a.Action, a.EntityType, a.EntityId, a.IpAddress, a.DetailsJson, a.OccurredAtUtc))
            .ToListAsync(ct);

        return new DocumentDetailDto(
            doc.Id, doc.DocumentTypeId, doc.DocumentType.NameVi, doc.DocumentType.Category,
            doc.SupplierId, doc.PurchaseOrderId,
            doc.DocumentNumber, doc.InvoiceSymbol, doc.Title, doc.Department, doc.IssueDate, doc.Currency,
            doc.SubtotalAmount, doc.DiscountAmount, doc.TaxableAmount, doc.VatRate, doc.VatAmount,
            doc.OtherTaxAmount, doc.ShippingFee, doc.TotalAmount, doc.AmountPayable, doc.AmountInWords,
            doc.SupplierNameExtracted, doc.SupplierTaxCodeExtracted, doc.SupplierAddressExtracted,
            doc.CustomerNameExtracted, doc.CustomerTaxCodeExtracted, doc.CustomerAddressExtracted,
            doc.PaymentMethod, doc.PaymentTerms, doc.SourceChannel, doc.Status, doc.ConfidenceScore,
            doc.DuplicateStatus, doc.MatchingStatus, doc.CreatedAtUtc,
            primaryFile?.Id, primaryFile?.OriginalFileName ?? "", primaryFile?.ContentType ?? "application/octet-stream",
            primaryFile?.FileExtension ?? "", primaryFile?.FileSizeBytes ?? 0, primaryFile?.Sha256Checksum ?? "",
            latestOcr?.Provider, latestOcr?.Status, latestOcr?.RawText, latestOcr?.PageCount ?? 0, latestOcr?.AverageConfidence,
            latestExtraction?.Provider, latestExtraction?.ModelIdentifier,
            latestOcr?.Blocks.OrderBy(b => b.PageNumber).ThenBy(b => b.Top).Select(b =>
                new OcrBlockDto(b.PageNumber, b.BlockType, b.Text, b.Confidence, b.Left, b.Top, b.Width, b.Height)).ToList() ?? [],
            latestExtraction?.Fields.Select(f =>
                new ExtractedFieldDto(f.Id, f.FieldName, f.ExtractedValue, f.NormalizedValue, f.Confidence,
                    f.SourcePage, f.SourceText, f.SourceGeometryJson, f.ExtractionMethod, f.IsCalculated,
                    f.IsManuallyCorrected, f.OriginalExtractedValue)).ToList() ?? [],
            latestExtraction?.LineItems.OrderBy(l => l.LineNumber).Select(l =>
                new ExtractionLineItemDto(l.Id, l.LineNumber, l.ItemCode, l.ItemName, l.Description, l.Unit,
                    l.Quantity, l.UnitPrice, l.DiscountAmount, l.TaxRate, l.TaxAmount, l.LineTotal,
                    l.Confidence, l.IsManuallyCorrected)).ToList() ?? [],
            latestValidation?.Issues.Select(i =>
                new ValidationIssueDto(i.Id, i.RuleCode, i.FieldName, i.Severity, i.Message, i.ExpectedValue, i.ActualValue)).ToList() ?? [],
            duplicates,
            approvalHistory,
            auditHistory,
            doc.ProcessingLogs.OrderByDescending(l => l.LoggedAtUtc).Select(l => (l.Stage, l.Level, l.Message, l.LoggedAtUtc)).ToList());
    }

    public async Task<Result<(Stream Stream, string ContentType, string FileName)>> OpenDocumentFileAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var file = await _db.DocumentFiles
            .FirstOrDefaultAsync(f => f.DocumentId == documentId && f.TenantId == tenantId && f.IsPrimary, ct);

        if (file == null)
        {
            return Result<(Stream, string, string)>.Failure("Không tìm thấy tệp chứng từ.");
        }

        var stream = await _fileStorage.DownloadAsync(tenantId, file.StorageKey, ct);
        await _auditService.LogAsync("DocumentDownloaded", "Document", documentId.ToString(), new { file.OriginalFileName }, ct: ct);
        return Result<(Stream, string, string)>.Success((stream, file.ContentType, file.OriginalFileName));
    }

    public async Task<Result> UpdateExtractedDataAsync(Guid documentId, UpdateExtractedFieldsRequest request, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);
        if (doc == null)
        {
            return Result.Failure("Không tìm thấy chứng từ.");
        }

        var changes = new Dictionary<string, object?>();
        void Track<T>(string name, T oldVal, T newVal)
        {
            if (!EqualityComparer<T>.Default.Equals(oldVal, newVal))
            {
                changes[name] = new { old = oldVal, @new = newVal };
            }
        }

        Track("DocumentNumber", doc.DocumentNumber, request.DocumentNumber);
        Track("InvoiceSymbol", doc.InvoiceSymbol, request.InvoiceSymbol);
        Track("IssueDate", doc.IssueDate, request.IssueDate);
        Track("SupplierName", doc.SupplierNameExtracted, request.SupplierName);
        Track("SupplierTaxCode", doc.SupplierTaxCodeExtracted, request.SupplierTaxCode);
        Track("SubtotalAmount", doc.SubtotalAmount, request.SubtotalAmount);
        Track("VatAmount", doc.VatAmount, request.VatAmount);
        Track("TotalAmount", doc.TotalAmount, request.TotalAmount);

        doc.DocumentNumber = request.DocumentNumber?.Trim();
        doc.InvoiceSymbol = request.InvoiceSymbol?.Trim();
        doc.IssueDate = request.IssueDate;
        doc.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "VND" : request.Currency.Trim().ToUpperInvariant();
        doc.SupplierNameExtracted = request.SupplierName?.Trim();
        doc.SupplierTaxCodeExtracted = request.SupplierTaxCode?.Trim();
        doc.SupplierAddressExtracted = request.SupplierAddress?.Trim();
        doc.CustomerNameExtracted = request.CustomerName?.Trim();
        doc.CustomerTaxCodeExtracted = request.CustomerTaxCode?.Trim();
        doc.SubtotalAmount = request.SubtotalAmount;
        doc.DiscountAmount = request.DiscountAmount;
        doc.TaxableAmount = request.TaxableAmount;
        doc.VatRate = request.VatRate;
        doc.VatAmount = request.VatAmount;
        doc.TotalAmount = request.TotalAmount;
        doc.AmountPayable = request.AmountPayable ?? request.TotalAmount;
        doc.Notes = request.Notes?.Trim();

        // Update ExtractedField records preserving OriginalExtractedValue
        var latestExtraction = await _db.ExtractionResults
            .Include(e => e.Fields)
            .Where(e => e.DocumentId == documentId && e.TenantId == tenantId)
            .OrderByDescending(e => e.ExtractedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (latestExtraction != null && request.FieldOverrides.Count > 0)
        {
            foreach (var kvp in request.FieldOverrides)
            {
                var field = latestExtraction.Fields.FirstOrDefault(f => string.Equals(f.FieldName, kvp.Key, StringComparison.OrdinalIgnoreCase));
                if (field != null && !string.Equals(field.NormalizedValue ?? field.ExtractedValue, kvp.Value, StringComparison.Ordinal))
                {
                    field.OriginalExtractedValue ??= field.ExtractedValue;
                    field.ExtractedValue = kvp.Value;
                    field.NormalizedValue = kvp.Value;
                    field.IsManuallyCorrected = true;
                    field.CorrectedAtUtc = DateTime.UtcNow;
                    field.CorrectedByUserId = userId;
                }
            }
        }

        if (doc.SupplierId == null && !string.IsNullOrWhiteSpace(doc.SupplierTaxCodeExtracted))
        {
            var sup = await _db.Suppliers.FirstOrDefaultAsync(s => s.TenantId == tenantId && s.TaxCode == doc.SupplierTaxCodeExtracted, ct);
            if (sup != null)
            {
                doc.SupplierId = sup.Id;
            }
        }

        await _db.SaveChangesAsync(ct);

        await _validationService.ValidateDocumentAsync(documentId, ct);
        await _duplicateService.DetectDuplicatesAsync(documentId, ct);
        await _auditService.LogAsync("DocumentDataCorrected", "Document", documentId.ToString(), changes, ct: ct);

        return Result.Success();
    }

    public async Task<Result> RequeueProcessingAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);
        if (doc == null)
        {
            return Result.Failure("Không tìm thấy chứng từ.");
        }

        DocumentStateMachine.EnsureValidTransition(doc.Status, DocumentProcessingStatus.Queued);
        doc.Status = DocumentProcessingStatus.Queued;

        var jobId = Guid.NewGuid();
        var idempotencyKey = $"doc-{documentId:N}-retry-{DateTime.UtcNow:yyyyMMddHHmmssfff}";

        _db.DocumentProcessingJobs.Add(new DocumentProcessingJob
        {
            Id = jobId,
            TenantId = tenantId,
            DocumentId = documentId,
            IdempotencyKey = idempotencyKey,
            JobType = "FullPipeline",
            Status = JobStatus.Pending,
            MaxAttempts = 3
        });

        _db.OutboxMessages.Add(new OutboxMessage
        {
            TenantId = tenantId,
            MessageType = nameof(ProcessingQueueMessage),
            PayloadJson = JsonSerializer.Serialize(new ProcessingQueueMessage(tenantId, documentId, jobId, idempotencyKey, "FullPipeline")),
            Status = OutboxStatus.Pending
        });

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("DocumentRequeued", "Document", documentId.ToString(), new { jobId }, ct: ct);
        return Result.Success();
    }

    public async Task<Result> ResolveDuplicateAsync(Guid duplicateResultId, DuplicateResolutionStatus resolution, string? note, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var record = await _db.DuplicateDetectionResults
            .FirstOrDefaultAsync(r => r.Id == duplicateResultId && r.TenantId == tenantId, ct);

        if (record == null)
        {
            return Result.Failure("Không tìm thấy bản ghi trùng lặp.");
        }

        record.ResolutionStatus = resolution;
        record.ResolvedByUserId = userId;
        record.ResolvedAtUtc = DateTime.UtcNow;
        record.ResolutionNote = note?.Trim();

        var hasUnresolved = await _db.DuplicateDetectionResults
            .AnyAsync(r => r.TenantId == tenantId && r.DocumentId == record.DocumentId && r.Id != duplicateResultId && r.ResolutionStatus == DuplicateResolutionStatus.Unresolved, ct);

        if (!hasUnresolved && resolution is DuplicateResolutionStatus.MarkedLegitimate or DuplicateResolutionStatus.Ignored)
        {
            var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == record.DocumentId && d.TenantId == tenantId, ct);
            if (doc != null)
            {
                doc.DuplicateStatus = DuplicateClassification.SimilarLegitimate;
            }
        }

        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("DuplicateResolved", "DuplicateDetectionResult", duplicateResultId.ToString(),
            new { record.DocumentId, resolution, note }, ct: ct);

        return Result.Success();
    }

    public async Task<Result> DeleteDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents.FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId && !d.IsDeleted, ct);
        if (doc == null)
        {
            return Result.Failure("Không tìm thấy chứng từ.");
        }

        if (doc.Status == DocumentProcessingStatus.Finalized)
        {
            return Result.Failure("Không thể xóa chứng từ đã hoàn tất/chốt sổ (Finalized).");
        }

        doc.IsDeleted = true;
        doc.DeletedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _auditService.LogAsync("DocumentDeleted", "Document", documentId.ToString(), new { doc.DocumentNumber }, ct: ct);
        return Result.Success();
    }

    public async Task<byte[]> ExportDocumentsExcelAsync(DocumentListFilter filter, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var docs = await BuildFilteredQuery(tenantId, filter)
            .Include(d => d.DocumentType)
            .OrderByDescending(d => d.CreatedAtUtc)
            .Take(5000)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Chứng từ");

        var headers = new[] { "Số chứng từ", "Ký hiệu", "Loại", "Nhà cung cấp", "MST NCC", "Ngày lập", "Tiền hàng", "VAT", "Tổng tiền", "Tiền tệ", "Trạng thái", "Độ tin cậy", "Trùng lặp", "Ngày tải lên" };
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        var row = 2;
        foreach (var d in docs)
        {
            ws.Cell(row, 1).Value = d.DocumentNumber ?? "";
            ws.Cell(row, 2).Value = d.InvoiceSymbol ?? "";
            ws.Cell(row, 3).Value = d.DocumentType.NameVi;
            ws.Cell(row, 4).Value = d.SupplierNameExtracted ?? "";
            ws.Cell(row, 5).Value = d.SupplierTaxCodeExtracted ?? "";
            ws.Cell(row, 6).Value = d.IssueDate?.ToString("dd/MM/yyyy") ?? "";
            ws.Cell(row, 7).Value = d.SubtotalAmount ?? 0m;
            ws.Cell(row, 8).Value = d.VatAmount ?? 0m;
            ws.Cell(row, 9).Value = d.TotalAmount ?? 0m;
            ws.Cell(row, 10).Value = d.Currency;
            ws.Cell(row, 11).Value = d.Status.ToString();
            ws.Cell(row, 12).Value = d.ConfidenceScore ?? 0m;
            ws.Cell(row, 13).Value = d.DuplicateStatus.ToString();
            ws.Cell(row, 14).Value = d.CreatedAtUtc.ToString("dd/MM/yyyy HH:mm");
            row++;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
