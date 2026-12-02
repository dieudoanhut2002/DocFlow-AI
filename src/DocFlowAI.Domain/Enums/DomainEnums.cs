namespace DocFlowAI.Domain.Enums;

public enum TenantStatus
{
    Trial = 0,
    Active = 1,
    Suspended = 2,
    Cancelled = 3
}

public enum TenantUserStatus
{
    Invited = 0,
    Active = 1,
    Suspended = 2,
    Deactivated = 3
}

public enum DocumentCategory
{
    PurchaseInvoice = 1,
    SalesInvoice = 2,
    PurchaseOrder = 3,
    GoodsReceipt = 4,
    DeliveryNote = 5,
    Contract = 6,
    PaymentVoucher = 7,
    Other = 8
}

public enum DocumentSourceChannel
{
    ManualUpload = 1,
    Email = 2,
    Api = 3,
    Integration = 4,
    BulkImport = 5
}

public enum DocumentProcessingStatus
{
    Uploaded = 1,
    Pending = 2,
    Queued = 3,
    OcrProcessing = 4,
    OcrCompleted = 5,
    AiProcessing = 6,
    ExtractionCompleted = 7,
    Validating = 8,
    ValidationCompleted = 9,
    ReviewRequired = 10,
    AwaitingApproval = 11,
    Approved = 12,
    Rejected = 13,
    Finalized = 14,
    Failed = 15,
    Cancelled = 16
}

public enum JobStatus
{
    Pending = 1,
    Locked = 2,
    Processing = 3,
    Succeeded = 4,
    Retrying = 5,
    DeadLettered = 6,
    Failed = 7,
    Cancelled = 8
}

public enum ValidationSeverity
{
    Information = 1,
    Warning = 2,
    Error = 3
}

public enum DuplicateClassification
{
    None = 0,
    ExactFileDuplicate = 1,
    SameInvoiceDifferentFile = 2,
    PotentialDuplicate = 3,
    SimilarLegitimate = 4
}

public enum DuplicateResolutionStatus
{
    Unresolved = 0,
    ConfirmedDuplicate = 1,
    MarkedLegitimate = 2,
    Ignored = 3
}

public enum PurchaseOrderStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    PartiallyReceived = 4,
    FullyReceived = 5,
    Closed = 6,
    Cancelled = 7
}

public enum MatchingStatus
{
    AwaitingDocuments = 1,
    Matched = 2,
    MatchedWithWarnings = 3,
    PartiallyMatched = 4,
    Mismatched = 5
}

public enum ApprovalStatus
{
    Pending = 1,
    InProgress = 2,
    Approved = 3,
    Rejected = 4,
    ReturnedForCorrection = 5,
    Cancelled = 6,
    Expired = 7
}

public enum ApprovalActionType
{
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Returned = 4,
    Delegated = 5,
    Cancelled = 6
}

public enum SubscriptionTier
{
    Free = 1,
    Starter = 2,
    Business = 3,
    Enterprise = 4
}

public enum SubscriptionStatus
{
    Trialing = 1,
    Active = 2,
    PastDue = 3,
    GracePeriod = 4,
    Expired = 5,
    Cancelled = 6
}

public enum NotificationType
{
    UploadCompleted = 1,
    ProcessingCompleted = 2,
    ProcessingFailed = 3,
    ValidationFailed = 4,
    DuplicateDetected = 5,
    ApprovalRequested = 6,
    ApprovalCompleted = 7,
    DocumentRejected = 8,
    SubscriptionLimitApproaching = 9,
    SubscriptionExpired = 10
}

public enum NotificationChannel
{
    InApp = 1,
    Email = 2,
    Telegram = 3
}

public enum DeliveryStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
    Retrying = 4
}

public enum OutboxStatus
{
    Pending = 1,
    Published = 2,
    Failed = 3
}

public enum SupplierStatus
{
    Active = 1,
    Inactive = 2,
    Blocked = 3
}
