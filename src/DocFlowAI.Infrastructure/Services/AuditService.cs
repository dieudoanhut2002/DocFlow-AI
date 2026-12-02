using System.Text.Json;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Entities.Supporting;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;

namespace DocFlowAI.Infrastructure.Services;

public sealed class AuditService : IAuditService
{
    private readonly DocFlowDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(
        DocFlowDbContext db,
        ITenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task LogAsync(
        string action,
        string entityType,
        string entityId,
        object? details = null,
        Guid? tenantIdOverride = null,
        Guid? userIdOverride = null,
        string? userEmailOverride = null,
        CancellationToken ct = default)
    {
        var ipAddress = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();
        var detailsJson = details == null ? null : JsonSerializer.Serialize(details);

        _db.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantIdOverride ?? _tenantContext.CurrentTenantId,
            UserId = userIdOverride ?? _tenantContext.CurrentUserId,
            UserEmail = userEmailOverride ?? _tenantContext.CurrentUserEmail,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = ipAddress,
            DetailsJson = detailsJson,
            OccurredAtUtc = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
    }
}
