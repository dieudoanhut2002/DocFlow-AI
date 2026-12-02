using Amazon.SimpleEmail;
using Amazon.SimpleEmail.Model;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Notifications;

public sealed class LocalDevelopmentEmailService : IEmailService
{
    private readonly ILogger<LocalDevelopmentEmailService> _logger;

    public LocalDevelopmentEmailService(ILogger<LocalDevelopmentEmailService> logger)
    {
        _logger = logger;
    }

    public Task<(bool Succeeded, string? ErrorMessage)> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[DEV EMAIL] To: {ToEmail} | Subject: {Subject} | BodyLength: {Length}",
            toEmail, subject, htmlBody.Length);
        return Task.FromResult<(bool, string?)>((true, null));
    }
}

public sealed class SesEmailService : IEmailService
{
    private readonly IAmazonSimpleEmailService _ses;
    private readonly EmailOptions _options;
    private readonly ILogger<SesEmailService> _logger;

    public SesEmailService(IAmazonSimpleEmailService ses, IOptions<EmailOptions> options, ILogger<SesEmailService> logger)
    {
        _ses = ses;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<(bool Succeeded, string? ErrorMessage)> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        try
        {
            var req = new SendEmailRequest
            {
                Source = $"{_options.FromName} <{_options.FromAddress}>",
                Destination = new Destination { ToAddresses = [toEmail] },
                Message = new Message
                {
                    Subject = new Content(subject),
                    Body = new Body { Html = new Content(htmlBody) }
                }
            };

            await _ses.SendEmailAsync(req, ct);
            return (true, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Amazon SES send email failed to {ToEmail}", toEmail);
            return (false, ex.Message);
        }
    }
}

public sealed class TelegramNotificationChannelStub : INotificationChannel
{
    private readonly ILogger<TelegramNotificationChannelStub> _logger;
    public string ChannelName => "Telegram";

    public TelegramNotificationChannelStub(ILogger<TelegramNotificationChannelStub> logger)
    {
        _logger = logger;
    }

    public Task<(bool Succeeded, string? ErrorMessage)> SendAsync(string recipient, string title, string message, CancellationToken ct = default)
    {
        _logger.LogInformation("Telegram extension point invoked for {Recipient}: {Title}", recipient, title);
        return Task.FromResult<(bool, string?)>((true, null));
    }
}

public sealed class NotificationService : INotificationService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IEmailService _emailService;

    public NotificationService(DocFlowDbContext db, ITenantContext tenantContext, IEmailService emailService)
    {
        _db = db;
        _tenantContext = tenantContext;
        _emailService = emailService;
    }

    public async Task NotifyAsync(
        Guid tenantId,
        Guid recipientUserId,
        DocFlowAI.Domain.Enums.NotificationType type,
        string title,
        string message,
        string? linkUrl = null,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        bool sendEmail = true,
        CancellationToken ct = default)
    {
        var notification = new Notification
        {
            TenantId = tenantId,
            RecipientUserId = recipientUserId,
            Type = type,
            Title = title,
            Message = message,
            LinkUrl = linkUrl,
            RelatedEntityId = relatedEntityId,
            RelatedEntityType = relatedEntityType,
            IsRead = false
        };

        _db.Notifications.Add(notification);

        if (sendEmail)
        {
            var email = await _db.Users
                .Where(u => u.Id == recipientUserId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(email))
            {
                var (ok, err) = await _emailService.SendAsync(
                    email,
                    $"[DocFlow AI] {title}",
                    $"<h3>{System.Net.WebUtility.HtmlEncode(title)}</h3><p>{System.Net.WebUtility.HtmlEncode(message)}</p>",
                    ct);

                _db.NotificationDeliveries.Add(new NotificationDelivery
                {
                    TenantId = tenantId,
                    NotificationId = notification.Id,
                    Channel = NotificationChannel.Email,
                    RecipientAddress = email,
                    Status = ok ? DeliveryStatus.Sent : DeliveryStatus.Failed,
                    AttemptCount = 1,
                    SentAtUtc = ok ? DateTime.UtcNow : null,
                    ErrorMessage = err
                });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetMyNotificationsAsync(bool unreadOnly = false, int take = 50, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();

        var query = _db.Notifications
            .Where(n => n.TenantId == tenantId && n.RecipientUserId == userId);

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        return await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Title, n.Message, n.LinkUrl, n.IsRead, n.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<int> GetUnreadCountAsync(CancellationToken ct = default)
    {
        if (!_tenantContext.CurrentTenantId.HasValue || !_tenantContext.CurrentUserId.HasValue)
        {
            return 0;
        }

        var tenantId = _tenantContext.CurrentTenantId.Value;
        var userId = _tenantContext.CurrentUserId.Value;
        return await _db.Notifications.CountAsync(n => n.TenantId == tenantId && n.RecipientUserId == userId && !n.IsRead, ct);
    }

    public async Task MarkAsReadAsync(Guid notificationId, CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();
        var item = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.TenantId == tenantId && n.RecipientUserId == userId, ct);
        if (item != null && !item.IsRead)
        {
            item.IsRead = true;
            item.ReadAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task MarkAllAsReadAsync(CancellationToken ct = default)
    {
        var tenantId = _tenantContext.RequireTenantId();
        var userId = _tenantContext.RequireUserId();
        var items = await _db.Notifications
            .Where(n => n.TenantId == tenantId && n.RecipientUserId == userId && !n.IsRead)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var item in items)
        {
            item.IsRead = true;
            item.ReadAtUtc = now;
        }
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class ManualPaymentGateway : IPaymentGateway
{
    public string ProviderName => "ManualBankTransfer";

    public Task<PaymentInitiationResult> CreatePaymentIntentAsync(
        Guid tenantId,
        Guid subscriptionId,
        decimal amountVnd,
        string currency,
        string returnUrl,
        CancellationToken ct = default)
    {
        return Task.FromResult(new PaymentInitiationResult(
            IsSupported: true,
            Status: "PendingManualVerification",
            PaymentUrl: null,
            ExternalReference: $"MANUAL-{subscriptionId.ToString("N")[..10].ToUpperInvariant()}",
            Message: "Ghi nhận yêu cầu thanh toán chuyển khoản thủ công. Quản trị viên hệ thống sẽ xác nhận sau khi nhận được giao dịch."));
    }
}
