using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Worker;

public sealed class DocumentWorkerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly QueueOptions _queueOptions;
    private readonly ILogger<DocumentWorkerService> _logger;

    public DocumentWorkerService(
        IServiceScopeFactory scopeFactory,
        IOptions<QueueOptions> queueOptions,
        ILogger<DocumentWorkerService> logger)
    {
        _scopeFactory = scopeFactory;
        _queueOptions = queueOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DocFlow AI Background Worker started (Queue Provider: {Provider}).", _queueOptions.Provider);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunIterationAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error in DocumentWorkerService loop.");
            }

            await Task.Delay(Math.Max(500, _queueOptions.PollIntervalMilliseconds), stoppingToken);
        }
    }

    private async Task RunIterationAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
        var queueService = scope.ServiceProvider.GetRequiredService<IProcessingQueueService>();
        var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

        // 1. Publish pending Outbox messages
        await orchestrator.ProcessPendingOutboxAsync(ct);

        // 2. Receive messages from configured Queue (SQS or in-process Channel)
        var maxConcurrency = Math.Max(1, _queueOptions.WorkerMaxConcurrency);
        var messages = await queueService.ReceiveMessagesAsync(maxConcurrency, ct);
        foreach (var (msg, receiptHandle) in messages)
        {
            using var jobScope = _scopeFactory.CreateScope();
            var jobOrch = jobScope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
            var ok = await jobOrch.ProcessJobAsync(msg.TenantId, msg.DocumentId, msg.JobId, msg.IdempotencyKey, ct);
            if (ok)
            {
                await queueService.AcknowledgeMessageAsync(receiptHandle, ct);
            }
        }

        // 3. In Development mode, also poll SQL Server Pending/Retrying jobs so Web & Worker can run as separate OS processes
        if (string.Equals(_queueOptions.Provider, "Development", StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.UtcNow;
            var pendingJobs = await db.DocumentProcessingJobs
                .IgnoreQueryFilters()
                .Where(j => j.Status == JobStatus.Pending ||
                            (j.Status == JobStatus.Retrying && (j.NextRetryAtUtc == null || j.NextRetryAtUtc <= now)))
                .OrderBy(j => j.CreatedAtUtc)
                .Take(maxConcurrency)
                .Select(j => new { j.TenantId, j.DocumentId, j.Id, j.IdempotencyKey })
                .ToListAsync(ct);

            foreach (var job in pendingJobs)
            {
                using var jobScope = _scopeFactory.CreateScope();
                var jobOrch = jobScope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
                await jobOrch.ProcessJobAsync(job.TenantId, job.DocumentId, job.Id, job.IdempotencyKey, ct);
            }
        }
    }
}
