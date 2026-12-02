using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;
using DocFlowAI.Shared.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DocFlowAI.Web.Controllers.Api.V1;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthApiController(IAuthService authService) : ControllerBase
{
    public sealed record ApiLoginDto(string Email, string Password);

    [HttpPost("login"), AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] ApiLoginDto request, CancellationToken ct)
    {
        var res = await authService.IssueApiTokenAsync(new AuthLoginRequest(
            request.Email, request.Password, false,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString()), ct);

        return res.Succeeded ? Ok(res.Value) : Unauthorized(new { error = res.Error });
    }

    [HttpPost("register"), AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterCompanyRequest request, CancellationToken ct)
    {
        var res = await authService.RegisterCompanyAsync(request, ct);
        return res.Succeeded ? Ok(res.Value) : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/tenants")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}")]
[EnableRateLimiting("api")]
public sealed class TenantsApiController(ITenantManagementService tenantService) : ControllerBase
{
    [HttpGet("current"), Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> GetCurrent(CancellationToken ct)
    {
        var dto = await tenantService.GetCurrentTenantAsync(ct);
        return dto == null ? NotFound() : Ok(dto);
    }

    [HttpPut("current"), Authorize(Policy = Permissions.CompanyManage)]
    public async Task<IActionResult> UpdateCurrent([FromBody] UpdateTenantProfileRequest request, CancellationToken ct)
    {
        var res = await tenantService.UpdateCurrentTenantAsync(request, ct);
        return res.Succeeded ? NoContent() : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/users")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.UsersView)]
[EnableRateLimiting("api")]
public sealed class UsersApiController(ITenantManagementService tenantService) : ControllerBase
{
    public sealed record InviteApiDto(string Email, string FullName, Guid RoleId, string? Department);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await tenantService.GetTenantUsersAsync(ct));

    [HttpPost("invite"), Authorize(Policy = Permissions.UsersManage)]
    public async Task<IActionResult> Invite([FromBody] InviteApiDto request, CancellationToken ct)
    {
        var res = await tenantService.InviteUserAsync(request.Email, request.FullName, request.RoleId, request.Department, ct);
        return res.Succeeded ? Ok(res.Value) : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/documents")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.DocumentsView)]
[EnableRateLimiting("api")]
public sealed class DocumentsApiController(IDocumentService documentService) : ControllerBase
{
    [HttpGet("types")]
    public async Task<IActionResult> GetTypes(CancellationToken ct)
        => Ok(await documentService.GetDocumentTypesAsync(ct));

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DocumentListFilter filter, CancellationToken ct)
        => Ok(await documentService.GetDocumentsAsync(filter, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var doc = await documentService.GetDocumentDetailAsync(id, ct);
        return doc == null ? NotFound() : Ok(doc);
    }

    [HttpPost("upload"), Authorize(Policy = Permissions.DocumentsUpload)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] Guid documentTypeId, [FromForm] string? department, CancellationToken ct)
    {
        if (file == null || file.Length == 0) return BadRequest(new { error = "File required." });
        var res = await documentService.UploadDocumentAsync(new DocumentUploadInput(
            file.FileName, file.ContentType, file.Length, () => file.OpenReadStream(),
            documentTypeId, DocumentSourceChannel.Api, department, null), ct);

        return res.Succeeded ? CreatedAtAction(nameof(Get), new { id = res.Value }, new { id = res.Value }) : BadRequest(new { error = res.Error });
    }

    [HttpPut("{id:guid}/extracted"), Authorize(Policy = Permissions.DocumentsEdit)]
    public async Task<IActionResult> UpdateExtracted(Guid id, [FromBody] UpdateExtractedFieldsRequest request, CancellationToken ct)
    {
        var res = await documentService.UpdateExtractedDataAsync(id, request, ct);
        return res.Succeeded ? NoContent() : BadRequest(new { error = res.Error });
    }

    [HttpPost("{id:guid}/requeue"), Authorize(Policy = Permissions.DocumentsRetry)]
    public async Task<IActionResult> Requeue(Guid id, CancellationToken ct)
    {
        var res = await documentService.RequeueProcessingAsync(id, ct);
        return res.Succeeded ? Accepted() : BadRequest(new { error = res.Error });
    }

    [HttpGet("{id:guid}/file"), Authorize(Policy = Permissions.DocumentsExport)]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var res = await documentService.OpenDocumentFileAsync(id, ct);
        return res.Succeeded ? File(res.Value.Stream, res.Value.ContentType, res.Value.FileName) : NotFound();
    }

    [HttpDelete("{id:guid}"), Authorize(Policy = Permissions.DocumentsDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var res = await documentService.DeleteDocumentAsync(id, ct);
        return res.Succeeded ? NoContent() : BadRequest(new { error = res.Error });
    }
}

[ApiController]
[Route("api/v1/ocr")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.DocumentsView)]
public sealed class OcrApiController(IDocumentService documentService) : ControllerBase
{
    [HttpGet("{documentId:guid}")]
    public async Task<IActionResult> GetOcr(Guid documentId, CancellationToken ct)
    {
        var doc = await documentService.GetDocumentDetailAsync(documentId, ct);
        if (doc == null) return NotFound();
        return Ok(new { doc.OcrProvider, doc.OcrStatus, doc.OcrPageCount, doc.OcrAverageConfidence, doc.OcrRawText, doc.OcrBlocks });
    }
}

[ApiController]
[Route("api/v1/extractions")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.DocumentsView)]
public sealed class ExtractionsApiController(IDocumentService documentService) : ControllerBase
{
    [HttpGet("{documentId:guid}")]
    public async Task<IActionResult> GetExtraction(Guid documentId, CancellationToken ct)
    {
        var doc = await documentService.GetDocumentDetailAsync(documentId, ct);
        if (doc == null) return NotFound();
        return Ok(new { doc.ExtractionProvider, doc.ExtractionModel, doc.ConfidenceScore, doc.ExtractedFields, doc.LineItems });
    }
}

[ApiController]
[Route("api/v1/validation")]
[Authorize(AuthenticationSchemes = $"Identity.Application,{JwtBearerDefaults.AuthenticationScheme}", Policy = Permissions.DocumentsView)]
public sealed class ValidationApiController(IDocumentValidationService validationService, IDocumentService documentService) : ControllerBase
{
    [HttpGet("rules")]
    public async Task<IActionResult> GetRules(CancellationToken ct)
    {
        var rules = await validationService.GetRulesAsync(ct);
        return Ok(rules.Select(r => new { r.Id, r.Code, r.Name, r.Description, r.Category, r.Severity, r.IsEnabled }));
    }

    [HttpPost("{documentId:guid}/run"), Authorize(Policy = Permissions.DocumentsEdit)]
    public async Task<IActionResult> RunValidation(Guid documentId, CancellationToken ct)
    {
        var res = await validationService.ValidateDocumentAsync(documentId, ct);
        if (!res.Succeeded) return BadRequest(new { error = res.Error });
        var detail = await documentService.GetDocumentDetailAsync(documentId, ct);
        return Ok(new { isValid = res.Value, issues = detail?.ValidationIssues });
    }
}
