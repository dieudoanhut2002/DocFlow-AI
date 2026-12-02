using System.ComponentModel.DataAnnotations;
using DocFlowAI.Application.Interfaces;
using DocFlowAI.Domain.Enums;
using DocFlowAI.Shared.Common;

namespace DocFlowAI.Web.Models;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập họ và tên.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [MinLength(8, ErrorMessage = "Mật khẩu tối thiểu 8 ký tự.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên công ty.")]
    public string CompanyName { get; set; } = string.Empty;

    public string? TaxCode { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
}

public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;
    public string? GeneratedDevToken { get; set; }
}

public sealed class ResetPasswordViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
    [Required]
    public string Token { get; set; } = string.Empty;
    [Required, MinLength(8), DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class AcceptInvitationViewModel
{
    [Required]
    public string Token { get; set; } = string.Empty;
    public string? FullName { get; set; }
    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

public sealed class DashboardViewModel
{
    public DashboardFilterRequest Filter { get; set; } = new();
    public DashboardMetricsDto Metrics { get; set; } = null!;
    public IReadOnlyList<DocumentTypeDto> DocumentTypes { get; set; } = [];
    public IReadOnlyList<SupplierDto> Suppliers { get; set; } = [];
}

public sealed class DocumentListViewModel
{
    public DocumentListFilter Filter { get; set; } = new();
    public PagedResult<DocumentListItemDto> Page { get; set; } = new();
    public IReadOnlyList<DocumentTypeDto> DocumentTypes { get; set; } = [];
    public IReadOnlyList<SupplierDto> Suppliers { get; set; } = [];
    public string ActiveViewTitle { get; set; } = "Tất cả chứng từ";
}

public sealed class DocumentUploadViewModel
{
    public IReadOnlyList<DocumentTypeDto> DocumentTypes { get; set; } = [];
    public int MaxUploadFileSizeMb { get; set; } = 25;
    public int MaxFilesPerBatch { get; set; } = 20;
}

public sealed class DocumentDetailViewModel
{
    public DocumentDetailDto Document { get; set; } = null!;
    public IReadOnlyList<PurchaseOrderDto> AvailablePurchaseOrders { get; set; } = [];
}

public sealed class CreatePurchaseOrderViewModel
{
    [Required]
    public string PoNumber { get; set; } = $"PO-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}";
    [Required]
    public Guid SupplierId { get; set; }
    public DateOnly OrderDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? ExpectedDeliveryDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
    public string Currency { get; set; } = "VND";
    public string? Notes { get; set; }
    public List<PurchaseOrderItemInput> Items { get; set; } = [new("", "", 1m, "Cái", 0m, 0m, 10m)];
    public IReadOnlyList<SupplierDto> Suppliers { get; set; } = [];
}
