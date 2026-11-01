using HotelRental.Application.Abstractions;
using HotelRental.Application.Auditing;
using HotelRental.Application.Auth;
using HotelRental.Application.Email;
using HotelRental.Application.Security;
using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Email;
using HotelRental.Domain.Auditing;
using HotelRental.Domain.Common;
using HotelRental.Domain.Email;
using HotelRental.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace HotelRental.Infrastructure.Identity;

internal sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    HotelRentalDbContext db,
    TokenService tokenService,
    IAuditService auditService,
    ICurrentUser currentUser,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider,
    IEmailSender emailSender,
    IEmailDispatcher emailDispatcher,
    IConfiguration configuration) : IAuthService
{
    private const string GenericLoginFailure = "Invalid email or password.";
    private const string UserEntity = "User";
    private const string InvalidResetLink = "The reset link is invalid or has expired. Request a new one.";

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive)
        {
            await auditService.WriteAsync(new AuditEvent(UserEntity, null, "PasswordResetRequested", Reason: "Unknown or inactive account",
                UserName: request.Email.Trim()), cancellationToken);
            return;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var baseUrl = (configuration["App:PublicBaseUrl"] ?? "https://localhost").TrimEnd('/');
        var link = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        var template = await db.EmailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == EmailTemplateCodes.PasswordReset, cancellationToken)
                       ?? DefaultEmailTemplates.All.First(t => t.Code == EmailTemplateCodes.PasswordReset);
        var rendered = EmailTemplateRenderer.Render(template.SubjectTemplate, template.HtmlBodyTemplate, template.TextBodyTemplate,
            new Dictionary<string, string> { ["UserName"] = user.DisplayName, ["ResetLink"] = link, ["ExpiryHours"] = "2" });
        var now = timeProvider.GetUtcNow();
        var outbox = new EmailOutbox
        {
            Purpose = EmailPurpose.PasswordReset,
            RecipientEmail = user.Email!,
            ReplyToEmail = emailSender.ReplyToEmail,
            Subject = rendered.Subject,
            HtmlBody = rendered.HtmlBody,
            TextBody = rendered.TextBody,
            MaxAttempts = emailSender.MaximumRetryCount,
            NextAttemptAt = now,
            CreatedAt = now,
            CreatedBy = "password-reset",
        };
        db.EmailOutbox.Add(outbox);
        auditService.Add(new AuditEvent(UserEntity, user.Id.ToString(), "PasswordResetRequested", UserId: user.Id, UserName: user.Email));
        await db.SaveChangesAsync(cancellationToken);
        await emailDispatcher.DispatchOneAsync(outbox.Id, "Manual", cancellationToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive)
        {
            throw new BusinessRuleException(InvalidResetLink);
        }

        var outcome = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!outcome.Succeeded)
        {
            throw new BusinessRuleException(outcome.Errors.Any(e => e.Code == "InvalidToken")
                ? InvalidResetLink
                : string.Join(" ", outcome.Errors.Select(e => e.Description)));
        }

        user.MustChangePassword = false;
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        await userManager.UpdateAsync(user);
        await RevokeAllAsync(user.Id, "Password reset", cancellationToken);
        await auditService.WriteAsync(new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.PasswordChange, Reason: "Reset by email link",
            UserId: user.Id, UserName: user.Email), cancellationToken);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.IsActive)
        {
            await FailLoginAsync(user, request.Email, user is null ? "Unknown account" : "Inactive account", cancellationToken);
        }

        if (await userManager.IsLockedOutAsync(user!))
        {
            await FailLoginAsync(user, request.Email, "Account locked out", cancellationToken);
        }

        if (!await userManager.CheckPasswordAsync(user!, request.Password))
        {
            await userManager.AccessFailedAsync(user!);
            await FailLoginAsync(user, request.Email, "Invalid password", cancellationToken);
        }

        await userManager.ResetAccessFailedCountAsync(user!);
        user!.LastLoginAt = timeProvider.GetUtcNow();
        await userManager.UpdateAsync(user);

        var result = await IssueTokensAsync(user, familyId: Guid.CreateVersion7(), cancellationToken);
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.Login, UserId: user.Id, UserName: user.Email),
            cancellationToken);
        return result;
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken)
            ?? throw new AuthenticationFailedException("The session has expired. Please sign in again.");

        if (stored.RevokedAt is not null)
        {
            // A rotated token was presented again: treat the whole token family as compromised.
            await RevokeFamilyAsync(stored.UserId, stored.FamilyId, "Reuse detected", cancellationToken);
            await auditService.WriteAsync(
                new AuditEvent(UserEntity, stored.UserId.ToString(), AuditActions.RefreshTokenReuse,
                    Reason: "Revoked refresh token was reused; all sessions in the family were revoked.",
                    UserId: stored.UserId),
                cancellationToken);
            throw new AuthenticationFailedException("The session has expired. Please sign in again.");
        }

        var user = await userManager.FindByIdAsync(stored.UserId.ToString());
        if (stored.ExpiresAt <= now || user is null || !user.IsActive || await userManager.IsLockedOutAsync(user))
        {
            stored.RevokedAt = now;
            stored.RevokedReason = "Expired or user unavailable";
            await db.SaveChangesAsync(cancellationToken);
            throw new AuthenticationFailedException("The session has expired. Please sign in again.");
        }

        var result = await IssueTokensAsync(user, stored.FamilyId, cancellationToken, replacing: stored);
        return result;
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (stored is null)
        {
            return;
        }

        await RevokeFamilyAsync(stored.UserId, stored.FamilyId, "Logout", cancellationToken);
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, stored.UserId.ToString(), AuditActions.Logout, UserId: stored.UserId),
            cancellationToken);
    }

    public async Task<AuthResult> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException(UserEntity, userId);
        var outcome = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!outcome.Succeeded)
        {
            throw new BusinessRuleException(string.Join(" ", outcome.Errors.Select(e => e.Description)));
        }

        user.MustChangePassword = false;
        await userManager.UpdateAsync(user);
        await RevokeAllAsync(user.Id, "Password changed", cancellationToken);

        var result = await IssueTokensAsync(user, Guid.CreateVersion7(), cancellationToken);
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user.Id.ToString(), AuditActions.PasswordChange, UserId: user.Id, UserName: user.Email),
            cancellationToken);
        return result;
    }

    public async Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException(UserEntity, userId);
        return ToCurrentUser(user, await userManager.GetRolesAsync(user));
    }

    internal async Task RevokeAllAsync(Guid userId, string reason, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    private async Task RevokeFamilyAsync(Guid userId, Guid familyId, string reason, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    private async Task<AuthResult> IssueTokensAsync(
        ApplicationUser user, Guid familyId, CancellationToken cancellationToken, RefreshToken? replacing = null)
    {
        var now = timeProvider.GetUtcNow();
        var roles = await userManager.GetRolesAsync(user);
        var (accessToken, accessExpiresAt) = tokenService.CreateAccessToken(user, roles);
        var rawRefreshToken = TokenService.CreateRefreshToken();
        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = TokenService.Hash(rawRefreshToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenDays),
            CreatedByIp = currentUser.IpAddress,
        };
        db.RefreshTokens.Add(refreshToken);

        if (replacing is not null)
        {
            replacing.RevokedAt = now;
            replacing.RevokedReason = "Rotated";
            replacing.ReplacedByTokenId = refreshToken.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new AuthResult(
            new AuthResponse(accessToken, accessExpiresAt, ToCurrentUser(user, roles)),
            rawRefreshToken,
            refreshToken.ExpiresAt);
    }

    private async Task FailLoginAsync(ApplicationUser? user, string email, string reason, CancellationToken cancellationToken)
    {
        await auditService.WriteAsync(
            new AuditEvent(UserEntity, user?.Id.ToString(), AuditActions.LoginFailed, Reason: reason,
                UserId: user?.Id, UserName: email.Trim()),
            cancellationToken);
        throw new AuthenticationFailedException(GenericLoginFailure);
    }

    internal static CurrentUserResponse ToCurrentUser(ApplicationUser user, IList<string> roles) =>
        new(user.Id, user.Email ?? string.Empty, user.DisplayName, roles.Order().ToList(), Permissions.ForRoles(roles),
            user.MustChangePassword);
}
