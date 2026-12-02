using System.Text.Json;
using Amazon.SQS;
using Amazon.SQS.Model;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Queue;

public sealed class SqsProcessingQueueService : IProcessingQueueService
{
    private readonly IAmazonSQS _sqsClient;
    private readonly QueueOptions _options;
    private readonly ILogger<SqsProcessingQueueService> _logger;

    public string ProviderName => "AmazonSQS";

    public SqsProcessingQueueService(
        IAmazonSQS sqsClient,
        IOptions<QueueOptions> options,
        ILogger<SqsProcessingQueueService> logger)
    {
        _sqsClient = sqsClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task EnqueueDocumentProcessingAsync(ProcessingQueueMessage message, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DocumentUploadQueueUrl))
        {
            throw new InvalidOperationException("Queue:DocumentUploadQueueUrl chưa được cấu hình cho Amazon SQS.");
        }

        var payload = JsonSerializer.Serialize(message);
        var req = new SendMessageRequest
        {
            QueueUrl = _options.DocumentUploadQueueUrl,
            MessageBody = payload,
            MessageAttributes = new Dictionary<string, MessageAttributeValue>
            {
                ["TenantId"] = new() { DataType = "String", StringValue = message.TenantId.ToString() },
                ["IdempotencyKey"] = new() { DataType = "String", StringValue = message.IdempotencyKey }
            }
        };

        await _sqsClient.SendMessageAsync(req, ct);
    }

    public async Task<IReadOnlyList<(ProcessingQueueMessage Message, string? ReceiptHandle)>> ReceiveMessagesAsync(int maxMessages, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.DocumentUploadQueueUrl))
        {
            return [];
        }

        var response = await _sqsClient.ReceiveMessageAsync(new ReceiveMessageRequest
        {
            QueueUrl = _options.DocumentUploadQueueUrl,
            MaxNumberOfMessages = Math.Clamp(maxMessages, 1, 10),
            WaitTimeSeconds = 10
        }, ct);

        var results = new List<(ProcessingQueueMessage, string?)>();
        foreach (var msg in response.Messages)
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<ProcessingQueueMessage>(msg.Body);
                if (parsed != null)
                {
                    results.Add((parsed, msg.ReceiptHandle));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to deserialize SQS message {MessageId}", msg.MessageId);
            }
        }

        return results;
    }

    public async Task AcknowledgeMessageAsync(string? receiptHandle, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(receiptHandle) || string.IsNullOrWhiteSpace(_options.DocumentUploadQueueUrl))
        {
            return;
        }

        await _sqsClient.DeleteMessageAsync(_options.DocumentUploadQueueUrl, receiptHandle, ct);
    }
}
