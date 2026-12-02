namespace DocFlowAI.Application.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public bool AutoCreateDatabase { get; set; } = true;
    public bool AutoApplyMigrations { get; set; } = true;
    public bool SeedInitialData { get; set; } = true;
    public bool SeedDevelopmentDemoData { get; set; } = true;
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";
    public string Provider { get; set; } = "Local";
    public string LocalBasePath { get; set; } = "local-storage";
    public string S3BucketName { get; set; } = string.Empty;
    public string AwsRegion { get; set; } = "ap-southeast-1";
    public int PreSignedUrlExpirationMinutes { get; set; } = 15;
}

public sealed class OcrOptions
{
    public const string SectionName = "Ocr";
    public string Provider { get; set; } = "Development";
    public string AwsRegion { get; set; } = "ap-southeast-1";
    public int AsyncJobTimeoutSeconds { get; set; } = 120;
}

public sealed class AiOptions
{
    public const string SectionName = "Ai";
    public string Provider { get; set; } = "RuleBased";
    public string AwsRegion { get; set; } = "ap-southeast-1";
    public string BedrockModelId { get; set; } = "anthropic.claude-3-5-sonnet-20241022-v2:0";
    public int MaxTokens { get; set; } = 4096;
}

public sealed class QueueOptions
{
    public const string SectionName = "Queue";
    public string Provider { get; set; } = "Development";
    public string AwsRegion { get; set; } = "ap-southeast-1";
    public string DocumentUploadQueueUrl { get; set; } = string.Empty;
    public string OcrProcessingQueueUrl { get; set; } = string.Empty;
    public string AiExtractionQueueUrl { get; set; } = string.Empty;
    public string NotificationQueueUrl { get; set; } = string.Empty;
    public int WorkerMaxConcurrency { get; set; } = 4;
    public int PollIntervalMilliseconds { get; set; } = 1500;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public string Provider { get; set; } = "Development";
    public string FromAddress { get; set; } = "noreply@docflowai.local";
    public string FromName { get; set; } = "DocFlow AI";
    public string AwsRegion { get; set; } = "ap-southeast-1";
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "DocFlowAI";
    public string Audience { get; set; } = "DocFlowAI.ApiClients";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 60;
}
