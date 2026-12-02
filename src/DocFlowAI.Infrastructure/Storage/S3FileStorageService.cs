using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Storage;

public sealed class S3FileStorageService : IFileStorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly StorageOptions _options;

    public S3FileStorageService(IAmazonS3 s3Client, IOptions<StorageOptions> options)
    {
        _s3Client = s3Client;
        _options = options.Value;
    }

    public async Task<StoredFileResult> UploadAsync(
        Guid tenantId,
        Guid documentId,
        string folder,
        string originalFileName,
        string contentType,
        Stream content,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.S3BucketName))
        {
            throw new InvalidOperationException("Storage:S3BucketName chưa được cấu hình cho môi trường AWS S3.");
        }

        var ext = Path.GetExtension(originalFileName)?.ToLowerInvariant() ?? string.Empty;
        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var storageKey = $"tenants/{tenantId:D}/documents/{documentId:D}/{folder}/{storedFileName}";

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        using var bufferStream = new MemoryStream();
        await content.CopyToAsync(bufferStream, ct);
        var bytes = bufferStream.ToArray();
        var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        bufferStream.Position = 0;
        var putRequest = new PutObjectRequest
        {
            BucketName = _options.S3BucketName,
            Key = storageKey,
            InputStream = bufferStream,
            ContentType = contentType,
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256
        };
        putRequest.Metadata.Add("tenant-id", tenantId.ToString("D"));
        putRequest.Metadata.Add("document-id", documentId.ToString("D"));
        putRequest.Metadata.Add("sha256", checksum);

        await _s3Client.PutObjectAsync(putRequest, ct);

        return new StoredFileResult("S3", storageKey, storedFileName, bytes.LongLength, checksum);
    }

    public async Task<Stream> DownloadAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        EnsureTenantPrefix(tenantId, storageKey);
        var response = await _s3Client.GetObjectAsync(_options.S3BucketName, storageKey, ct);
        return response.ResponseStream;
    }

    public async Task DeleteAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        EnsureTenantPrefix(tenantId, storageKey);
        await _s3Client.DeleteObjectAsync(_options.S3BucketName, storageKey, ct);
    }

    public async Task<bool> ExistsAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        EnsureTenantPrefix(tenantId, storageKey);
        try
        {
            await _s3Client.GetObjectMetadataAsync(_options.S3BucketName, storageKey, ct);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public Task<string> GetDownloadUrlAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        EnsureTenantPrefix(tenantId, storageKey);
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.S3BucketName,
            Key = storageKey,
            Expires = DateTime.UtcNow.AddMinutes(_options.PreSignedUrlExpirationMinutes),
            Verb = HttpVerb.GET
        };
        var url = _s3Client.GetPreSignedURL(request);
        return Task.FromResult(url);
    }

    private static void EnsureTenantPrefix(Guid tenantId, string storageKey)
    {
        var expectedPrefix = $"tenants/{tenantId:D}/";
        if (!storageKey.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Từ chối truy cập đối tượng S3 ngoài phạm vi Tenant.");
        }
    }
}
