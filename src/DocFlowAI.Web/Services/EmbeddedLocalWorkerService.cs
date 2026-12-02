using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Web.Services;

public sealed class EmbeddedLocalWorkerService(
    IServiceScopeFactory scopeFactory,
    IOptions<QueueOptions> queueOptions,
    IConfiguration configuration,
    ILogger<EmbeddedLocalWorkerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue<bool>("Worker:RunEmbeddedInDevelopment") ||
            !string.Equals(queueOptions.Value.Provider, "Development", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        logger.LogInformation("Embedded local document processing worker active (Development mode).");

        // Wait briefly so HTTP server finishes startup
        await Task.Delay(1000, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var orchestrator = scope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
                var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

                await orchestrator.ProcessPendingOutboxAsync(stoppingToken);

                var now = DateTime.UtcNow;
                var jobs = await db.DocumentProcessingJobs
                    .IgnoreQueryFilters()
                    .Where(j => j.Status == JobStatus.Pending ||
                                (j.Status == JobStatus.Retrying && (j.NextRetryAtUtc == null || j.NextRetryAtUtc <= now)))
                    .OrderBy(j => j.CreatedAtUtc)
                    .Take(4)
                    .Select(j => new { j.TenantId, j.DocumentId, j.Id, j.IdempotencyKey })
                    .ToListAsync(stoppingToken);

                foreach (var job in jobs)
                {
                    using var jobScope = scopeFactory.CreateScope();
                    var jobOrch = jobScope.ServiceProvider.GetRequiredService<IDocumentPipelineOrchestrator>();
                    await jobOrch.ProcessJobAsync(job.TenantId, job.DocumentId, job.Id, job.IdempotencyKey, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Embedded worker iteration encountered an error.");
            }

            await Task.Delay(1500, stoppingToken);
        }
    }
}
