namespace DocFlowAI.Application.Interfaces;

public interface ITenantContext
{
    Guid? CurrentTenantId { get; }
    Guid? CurrentUserId { get; }
    string? CurrentUserEmail { get; }
    bool IsSystemAdmin { get; }
    bool IsAuthenticated { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool HasPermission(string permission);
    Guid RequireTenantId();
    Guid RequireUserId();
    IDisposable BeginScope(Guid tenantId, Guid? userId = null, string? userEmail = null, bool isSystemAdmin = false);
}

public interface IAuditService
{
    Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object? details = null,
        Guid? tenantIdOverride = null,
        Guid? userIdOverride = null,
        string? userEmailOverride = null,
        CancellationToken ct = default);
}

public sealed record StoredFileResult(
    string StorageProvider,
    string StorageKey,
    string StoredFileName,
    long FileSizeBytes,
    string Sha256Checksum);

public interface IFileStorageService
{
    Task<StoredFileResult> UploadAsync(
        Guid tenantId,
        Guid documentId,
        string folder,
        string originalFileName,
        string contentType,
        Stream content,
        CancellationToken ct = default);

    Task<Stream> DownloadAsync(Guid tenantId, string storageKey, CancellationToken ct = default);
    Task DeleteAsync(Guid tenantId, string storageKey, CancellationToken ct = default);
    Task<bool> ExistsAsync(Guid tenantId, string storageKey, CancellationToken ct = default);
    Task<string> GetDownloadUrlAsync(Guid tenantId, string storageKey, CancellationToken ct = default);
}

public interface IEmailService
{
    Task<(bool Succeeded, string? ErrorMessage)> SendAsync(
        string toEmail,
        string subject,
        string htmlBody,
        CancellationToken ct = default);
}

public interface INotificationChannel
{
    string ChannelName { get; }
    Task<(bool Succeeded, string? ErrorMessage)> SendAsync(
        string recipient,
        string title,
        string message,
        CancellationToken ct = default);
}

public interface IPaymentGateway
{
    string ProviderName { get; }
    Task<PaymentInitiationResult> CreatePaymentIntentAsync(
        Guid tenantId,
        Guid subscriptionId,
        decimal amountVnd,
        string currency,
        string returnUrl,
        CancellationToken ct = default);
}

public sealed record PaymentInitiationResult(
    bool IsSupported,
    string Status,
    string? PaymentUrl,
    string? ExternalReference,
    string Message);
