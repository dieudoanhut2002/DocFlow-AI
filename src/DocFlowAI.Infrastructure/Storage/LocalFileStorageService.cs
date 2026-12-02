using System.Security.Cryptography;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Application.Options;
using Microsoft.Extensions.Options;

namespace DocFlowAI.Infrastructure.Storage;

public sealed class LocalFileStorageService : IFileStorageService
{
    private readonly string _basePath;

    public LocalFileStorageService(IOptions<StorageOptions> options)
    {
        var configured = options.Value.LocalBasePath;
        _basePath = Path.IsPathRooted(configured)
            ? configured
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", configured));

        Directory.CreateDirectory(_basePath);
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
        var ext = Path.GetExtension(originalFileName)?.ToLowerInvariant() ?? string.Empty;
        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var storageKey = $"tenants/{tenantId:D}/documents/{documentId:D}/{folder}/{storedFileName}";
        var fullPath = ResolveSafePath(tenantId, storageKey);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        if (content.CanSeek)
        {
            content.Position = 0;
        }

        using var sha256 = SHA256.Create();
        long totalBytes = 0;

        await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                sha256.TransformBlock(buffer, 0, read, null, 0);
                totalBytes += read;
            }
            sha256.TransformFinalBlock([], 0, 0);
        }

        var checksum = Convert.ToHexString(sha256.Hash!).ToLowerInvariant();
        return new StoredFileResult("Local", storageKey, storedFileName, totalBytes, checksum);
    }

    public Task<Stream> DownloadAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(tenantId, storageKey);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Tệp không tồn tại trên hệ thống lưu trữ nội bộ.", storageKey);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(tenantId, storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(tenantId, storageKey);
        return Task.FromResult(File.Exists(fullPath));
    }

    public Task<string> GetDownloadUrlAsync(Guid tenantId, string storageKey, CancellationToken ct = default)
    {
        // Never expose physical local filesystem paths to clients; return relative authorized endpoint hint
        return Task.FromResult($"/api/v1/documents/file?key={Uri.EscapeDataString(storageKey)}");
    }

    private string ResolveSafePath(Guid tenantId, string storageKey)
    {
        var expectedPrefix = $"tenants/{tenantId:D}/";
        if (!storageKey.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Từ chối truy cập tệp không thuộc Tenant hiện tại.");
        }

        var relative = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_basePath, relative));
        var tenantRoot = Path.GetFullPath(Path.Combine(_basePath, "tenants", tenantId.ToString("D")));

        if (!fullPath.StartsWith(tenantRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Đường dẫn lưu trữ không hợp lệ (path traversal bị chặn).");
        }

        return fullPath;
    }
}
