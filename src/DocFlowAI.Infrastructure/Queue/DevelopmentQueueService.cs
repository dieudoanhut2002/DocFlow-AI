using System.Threading.Channels;
using DocFlowAI.Application.Interfaces;

namespace DocFlowAI.Infrastructure.Queue;

public sealed class DevelopmentQueueService : IProcessingQueueService
{
    private readonly Channel<ProcessingQueueMessage> _channel = Channel.CreateUnbounded<ProcessingQueueMessage>();

    public string ProviderName => "Development-InMemoryChannel";

    public async Task EnqueueDocumentProcessingAsync(ProcessingQueueMessage message, CancellationToken ct = default)
    {
        await _channel.Writer.WriteAsync(message, ct);
    }

    public Task<IReadOnlyList<(ProcessingQueueMessage Message, string? ReceiptHandle)>> ReceiveMessagesAsync(int maxMessages, CancellationToken ct = default)
    {
        var list = new List<(ProcessingQueueMessage, string?)>();
        while (list.Count < maxMessages && _channel.Reader.TryRead(out var msg))
        {
            list.Add((msg, msg.IdempotencyKey));
        }
        return Task.FromResult<IReadOnlyList<(ProcessingQueueMessage, string?)>>(list);
    }

    public Task AcknowledgeMessageAsync(string? receiptHandle, CancellationToken ct = default)
    {
        return Task.CompletedTask;
    }
}
