using DocFlowAI.Shared.Common;

namespace DocFlowAI.Application.Interfaces;

public sealed record AuthLoginRequest(string Email, string Password, bool RememberMe, string? IpAddress, string? UserAgent);

public sealed record AuthApiTokenResult(string AccessToken, DateTime ExpiresAtUtc, LoginResultDto User);

public interface IAuthService
{
    Task<Result<RegisterResult>> RegisterCompanyAsync(RegisterCompanyRequest request, CancellationToken ct = default);
    Task<Result<LoginResultDto>> PasswordSignInAsync(AuthLoginRequest request, CancellationToken ct = default);
    Task<Result<AuthApiTokenResult>> IssueApiTokenAsync(AuthLoginRequest request, CancellationToken ct = default);
    Task SignOutAsync(CancellationToken ct = default);
    Task<Result> SwitchTenantAsync(Guid targetTenantId, CancellationToken ct = default);
    Task<Result> ConfirmEmailAsync(Guid userId, string token, CancellationToken ct = default);
    Task<Result<string?>> GeneratePasswordResetTokenAsync(string email, CancellationToken ct = default);
    Task<Result> ResetPasswordAsync(string email, string token, string newPassword, CancellationToken ct = default);
    Task<Result> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct = default);
}
