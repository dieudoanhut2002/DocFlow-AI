namespace DocFlowAI.Application.Validation;

public static class FileSignatureValidator
{
    private static readonly Dictionary<string, HashSet<string>> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ["application/pdf"],
        [".png"] = ["image/png"],
        [".jpg"] = ["image/jpeg", "image/pjpeg"],
        [".jpeg"] = ["image/jpeg", "image/pjpeg"],
        [".tif"] = ["image/tiff"],
        [".tiff"] = ["image/tiff"],
        [".xml"] = ["application/xml", "text/xml"],
        [".xlsx"] = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "application/octet-stream"],
        [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/octet-stream"]
    };

    public static bool IsAllowedExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return !string.IsNullOrWhiteSpace(ext) && AllowedMimeTypes.ContainsKey(ext);
    }

    public static (bool IsValid, string? ErrorMessage) ValidateFile(string fileName, string contentType, Stream stream)
    {
        var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext) || !AllowedMimeTypes.TryGetValue(ext, out var allowedMimes))
        {
            return (false, $"Định dạng tệp '{ext}' không được hỗ trợ.");
        }

        if (!string.IsNullOrWhiteSpace(contentType) && !allowedMimes.Contains(contentType.Trim()))
        {
            // Allow generic application/octet-stream only if signature matches strongly
            if (!string.Equals(contentType.Trim(), "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            {
                return (false, $"MIME type '{contentType}' không khớp với phần mở rộng '{ext}'.");
            }
        }

        if (!stream.CanSeek)
        {
            return (false, "Stream tệp không hỗ trợ kiểm tra chữ ký.");
        }

        var originalPosition = stream.Position;
        try
        {
            stream.Position = 0;
            var header = new byte[512];
            var bytesRead = stream.Read(header, 0, header.Length);
            if (bytesRead == 0)
            {
                return (false, "Tệp rỗng không hợp lệ.");
            }

            var validSignature = ext switch
            {
                ".pdf" => bytesRead >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46, // %PDF
                ".png" => bytesRead >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                ".jpg" or ".jpeg" => bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".tif" or ".tiff" => bytesRead >= 4 &&
                    ((header[0] == 0x49 && header[1] == 0x49 && header[2] == 0x2A && header[3] == 0x00) ||
                     (header[0] == 0x4D && header[1] == 0x4D && header[2] == 0x00 && header[3] == 0x2A)),
                ".xlsx" or ".docx" => bytesRead >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04, // PK..
                ".xml" => IsLikelyXml(header.AsSpan(0, bytesRead)),
                _ => false
            };

            return validSignature
                ? (true, null)
                : (false, $"Chữ ký nhị phân (magic bytes) của tệp '{fileName}' không hợp lệ hoặc bị giả mạo.");
        }
        finally
        {
            stream.Position = originalPosition;
        }
    }

    private static bool IsLikelyXml(ReadOnlySpan<byte> header)
    {
        // Strip UTF-8 BOM if present
        if (header.Length >= 3 && header[0] == 0xEF && header[1] == 0xBB && header[2] == 0xBF)
        {
            header = header[3..];
        }

        var text = System.Text.Encoding.UTF8.GetString(header).TrimStart();
        if (!text.StartsWith('<'))
        {
            return false;
        }

        // Reject obvious HTML/script injection disguised as XML
        var lower = text.ToLowerInvariant();
        if (lower.Contains("<script") || lower.Contains("<!doctype html") || lower.Contains("<html"))
        {
            return false;
        }

        return true;
    }
}
