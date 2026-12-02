using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Validation;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocFlowAI.Infrastructure.Validation;

public sealed class DuplicateDetectionService : IDuplicateDetectionService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;

    public DuplicateDetectionService(DocFlowDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public async Task<IReadOnlyList<DuplicateCandidateDto>> DetectDuplicatesAsync(Guid documentId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var doc = await _db.Documents
            .Include(d => d.Files)
            .FirstOrDefaultAsync(d => d.Id == documentId && d.TenantId == tenantId, ct);

        if (doc == null)
        {
            return [];
        }

        var primaryChecksum = doc.Files.FirstOrDefault(f => f.IsPrimary)?.Sha256Checksum;

        var others = await _db.Documents
            .Include(d => d.Files)
            .Where(d => d.TenantId == tenantId && d.Id != documentId && !d.IsDeleted)
            .ToListAsync(ct);

        // Clear unresolved auto-detections before re-evaluating
        var existing = await _db.DuplicateDetectionResults
            .Where(r => r.TenantId == tenantId && r.DocumentId == documentId && r.ResolutionStatus == DuplicateResolutionStatus.Unresolved)
            .ToListAsync(ct);
        _db.DuplicateDetectionResults.RemoveRange(existing);

        var candidates = new List<DuplicateDetectionResult>();
        var highestClassification = DuplicateClassification.None;

        foreach (var other in others)
        {
            var signals = new List<string>();
            decimal score = 0m;
            var classification = DuplicateClassification.None;

            var otherChecksum = other.Files.FirstOrDefault(f => f.IsPrimary)?.Sha256Checksum;
            if (!string.IsNullOrEmpty(primaryChecksum) && string.Equals(primaryChecksum, otherChecksum, StringComparison.OrdinalIgnoreCase))
            {
                signals.Add("SHA-256 tệp trùng khớp 100%");
                score = 1.00m;
                classification = DuplicateClassification.ExactFileDuplicate;
            }
            else
            {
                var sameInvoiceNo = !string.IsNullOrWhiteSpace(doc.DocumentNumber) &&
                    string.Equals(doc.DocumentNumber.Trim(), other.DocumentNumber?.Trim(), StringComparison.OrdinalIgnoreCase);
                var sameTaxCode = !string.IsNullOrWhiteSpace(doc.SupplierTaxCodeExtracted) &&
                    string.Equals(doc.SupplierTaxCodeExtracted.Trim(), other.SupplierTaxCodeExtracted?.Trim(), StringComparison.OrdinalIgnoreCase);
                var sameSymbol = !string.IsNullOrWhiteSpace(doc.InvoiceSymbol) &&
                    string.Equals(doc.InvoiceSymbol.Trim(), other.InvoiceSymbol?.Trim(), StringComparison.OrdinalIgnoreCase);
                var sameDate = doc.IssueDate.HasValue && doc.IssueDate == other.IssueDate;
                var sameAmount = doc.TotalAmount.HasValue && other.TotalAmount.HasValue &&
                    Math.Abs(doc.TotalAmount.Value - other.TotalAmount.Value) <= 1m;

                if (sameInvoiceNo) { signals.Add("Trùng số hóa đơn"); score += 0.40m; }
                if (sameTaxCode) { signals.Add("Trùng MST nhà cung cấp"); score += 0.25m; }
                if (sameSymbol) { signals.Add("Trùng ký hiệu hóa đơn"); score += 0.15m; }
                if (sameDate) { signals.Add("Trùng ngày lập"); score += 0.10m; }
                if (sameAmount) { signals.Add("Trùng tổng tiền"); score += 0.10m; }

                if (sameInvoiceNo && sameTaxCode && (sameSymbol || sameAmount))
                {
                    classification = DuplicateClassification.SameInvoiceDifferentFile;
                }
                else if (score >= 0.65m)
                {
                    classification = DuplicateClassification.PotentialDuplicate;
                }
                else if (sameTaxCode && sameAmount && !sameInvoiceNo && sameDate)
                {
                    classification = DuplicateClassification.SimilarLegitimate;
                }
            }

            if (classification != DuplicateClassification.None)
            {
                var alreadyResolved = await _db.DuplicateDetectionResults
                    .AnyAsync(r => r.TenantId == tenantId && r.DocumentId == documentId && r.CandidateDocumentId == other.Id, ct);

                if (!alreadyResolved)
                {
                    candidates.Add(new DuplicateDetectionResult
                    {
                        TenantId = tenantId,
                        DocumentId = documentId,
                        CandidateDocumentId = other.Id,
                        Classification = classification,
                        SimilarityScore = Math.Min(1.0m, score),
                        MatchedSignals = string.Join("; ", signals),
                        ResolutionStatus = DuplicateResolutionStatus.Unresolved
                    });
                }

                if ((int)classification < (int)highestClassification || highestClassification == DuplicateClassification.None)
                {
                    // ExactFileDuplicate (1) is highest severity
                    highestClassification = classification;
                }
            }
        }

        if (candidates.Count > 0)
        {
            _db.DuplicateDetectionResults.AddRange(candidates);
            doc.DuplicateStatus = highestClassification;
        }
        else if (doc.DuplicateStatus != DuplicateClassification.None)
        {
            var remaining = await _db.DuplicateDetectionResults
                .AnyAsync(r => r.TenantId == tenantId && r.DocumentId == documentId && r.ResolutionStatus == DuplicateResolutionStatus.Unresolved, ct);
            if (!remaining)
            {
                doc.DuplicateStatus = DuplicateClassification.None;
            }
        }

        await _db.SaveChangesAsync(ct);

        return await _db.DuplicateDetectionResults
            .Include(r => r.CandidateDocument)
                .ThenInclude(cd => cd.Files)
            .Where(r => r.TenantId == tenantId && r.DocumentId == documentId)
            .Select(r => new DuplicateCandidateDto(
                r.Id,
                r.CandidateDocumentId,
                r.CandidateDocument.DocumentNumber,
                r.CandidateDocument.Files.Where(f => f.IsPrimary).Select(f => f.OriginalFileName).FirstOrDefault() ?? "",
                r.CandidateDocument.SupplierNameExtracted,
                r.CandidateDocument.TotalAmount,
                r.CandidateDocument.IssueDate,
                r.Classification,
                r.SimilarityScore,
                r.MatchedSignals,
                r.ResolutionStatus,
                r.ResolutionNote))
            .ToListAsync(ct);
    }
}
