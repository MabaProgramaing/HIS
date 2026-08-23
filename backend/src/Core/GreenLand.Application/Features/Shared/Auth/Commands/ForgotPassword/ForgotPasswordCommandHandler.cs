using System.Net;
using System.Security.Cryptography;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Shared.Auth.Commands.ForgotPassword;

public sealed class ForgotPasswordCommandHandler(
    IUnitOfWork unitOfWork,
    ICacheService cacheService,
    IEmailService emailService,
    IAppLinkBuilder linkBuilder,
    IAuditService auditService,
    ILogger<ForgotPasswordCommandHandler> logger)
    : IRequestHandler<ForgotPasswordCommand, Result>
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    public async Task<Result> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(new AppUserByEmailSpec(email), cancellationToken);

        if (user is not null && user.IsActive)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await cacheService.SetAsync(CacheKeys.PasswordReset(token), user.Id, TokenLifetime, cancellationToken);

            var resetUrl = linkBuilder.BuildPasswordResetUrl(token);

            var html = $"""
                <p>Hello {WebUtility.HtmlEncode(user.Name.FullName)},</p>
                <p>Click the link below to reset your GreenLand HIS password. This link expires in 1 hour.</p>
                <p><a href="{resetUrl}">{WebUtility.HtmlEncode(resetUrl)}</a></p>
                <p>If you didn't request this, you can safely ignore this email.</p>
                """;

            try
            {
                await emailService.SendAsync(email, "Reset your GreenLand HIS password", html, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send password reset email for user {UserId}", user.Id);
            }

            await auditService.RecordAsync(
                AuditEventTypes.PasswordResetRequested, AuditResults.Success,
                actorUserId: user.Id, actorUsername: user.Username, cancellationToken: cancellationToken);
        }

        // Always succeeds, whether or not the email matched an account -- otherwise this becomes an
        // account-enumeration oracle for anyone probing email addresses.
        return Result.Success();
    }
}
