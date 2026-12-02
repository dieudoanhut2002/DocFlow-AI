using DocFlowAI.Domain.Common;
using DocFlowAI.Domain.Enums;

namespace DocFlowAI.Domain.Rules;

public static class DocumentStateMachine
{
    private static readonly Dictionary<DocumentProcessingStatus, HashSet<DocumentProcessingStatus>> AllowedTransitions = new()
    {
        [DocumentProcessingStatus.Uploaded] =
        [
            DocumentProcessingStatus.Pending,
            DocumentProcessingStatus.Queued,
            DocumentProcessingStatus.Cancelled,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.Pending] =
        [
            DocumentProcessingStatus.Queued,
            DocumentProcessingStatus.OcrProcessing,
            DocumentProcessingStatus.Cancelled,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.Queued] =
        [
            DocumentProcessingStatus.OcrProcessing,
            DocumentProcessingStatus.Cancelled,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.OcrProcessing] =
        [
            DocumentProcessingStatus.OcrCompleted,
            DocumentProcessingStatus.Failed,
            DocumentProcessingStatus.Cancelled
        ],
        [DocumentProcessingStatus.OcrCompleted] =
        [
            DocumentProcessingStatus.AiProcessing,
            DocumentProcessingStatus.ExtractionCompleted,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.AiProcessing] =
        [
            DocumentProcessingStatus.ExtractionCompleted,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.ExtractionCompleted] =
        [
            DocumentProcessingStatus.Validating,
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.Validating] =
        [
            DocumentProcessingStatus.ValidationCompleted,
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.ValidationCompleted] =
        [
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.AwaitingApproval,
            DocumentProcessingStatus.Failed
        ],
        [DocumentProcessingStatus.ReviewRequired] =
        [
            DocumentProcessingStatus.Validating,
            DocumentProcessingStatus.AwaitingApproval,
            DocumentProcessingStatus.Queued,
            DocumentProcessingStatus.Rejected,
            DocumentProcessingStatus.Cancelled
        ],
        [DocumentProcessingStatus.AwaitingApproval] =
        [
            DocumentProcessingStatus.Approved,
            DocumentProcessingStatus.Rejected,
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.Cancelled
        ],
        [DocumentProcessingStatus.Approved] =
        [
            DocumentProcessingStatus.Finalized
        ],
        [DocumentProcessingStatus.Rejected] =
        [
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.Queued,
            DocumentProcessingStatus.Cancelled
        ],
        [DocumentProcessingStatus.Failed] =
        [
            DocumentProcessingStatus.Queued,
            DocumentProcessingStatus.Pending,
            DocumentProcessingStatus.ReviewRequired,
            DocumentProcessingStatus.Cancelled
        ],
        [DocumentProcessingStatus.Finalized] = [],
        [DocumentProcessingStatus.Cancelled] = []
    };

    public static bool CanTransition(DocumentProcessingStatus current, DocumentProcessingStatus next)
    {
        if (current == next)
        {
            return true;
        }

        return AllowedTransitions.TryGetValue(current, out var allowed) && allowed.Contains(next);
    }

    public static void EnsureValidTransition(DocumentProcessingStatus current, DocumentProcessingStatus next)
    {
        if (!CanTransition(current, next))
        {
            throw new DomainException(
                $"Chuyển trạng thái không hợp lệ từ '{current}' sang '{next}'.",
                "INVALID_DOCUMENT_STATUS_TRANSITION");
        }
    }
}
