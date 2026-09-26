using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.UiPreferences;

/// <summary>
/// The caller's own preferred language (HIS-230, spec §35). Signed-in is the only requirement — it is
/// one's own correspondence — so these sit beside the theme and density on the same self-scoped surface.
///
/// <para>
/// <b>Separate from <c>SetMyUiPreferencesCommand</c> on purpose.</b> That one writes theme and density
/// together, deliberately, so a stale density cannot overwrite a fresh theme. Language is not part of that
/// pair: it is written from a different place in the shell, at a different time, and folding it in would make
/// every language change also rewrite two values the caller may not have looked at.
/// </para>
///
/// <para>
/// <b>Null is a value here.</b> "No preference" is what every existing user has and it is not the same as
/// English — it means "whatever the sender would have sent anyway", which for a workflow notification is the
/// instance's own locale. Clearing is therefore done through the same call, with a blank value.
/// </para>
/// </summary>
public sealed record UserLanguageDto(string? PreferredLanguage, IReadOnlyList<string> Supported)
{
    public static UserLanguageDto From(string? preferredLanguage) =>
        new(preferredLanguage, AppUser.SupportedLanguages);
}

public sealed record GetMyPreferredLanguageQuery : IQuery<Result<UserLanguageDto>>, ISelfScopedRequest;

public sealed class GetMyPreferredLanguageQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetMyPreferredLanguageQuery, Result<UserLanguageDto>>
{
    public async Task<Result<UserLanguageDto>> Handle(GetMyPreferredLanguageQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<UserLanguageDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var user = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.PreferredLanguage })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
            return Result.Failure<UserLanguageDto>(Error.NotFound("User.NotFound", "The current user no longer exists."));

        // The supported list travels with the answer so the shell renders the choices it will be allowed to
        // send back, rather than carrying its own copy that can drift from the domain's.
        return Result.Success(UserLanguageDto.From(user.PreferredLanguage));
    }
}

public sealed record SetMyPreferredLanguageCommand(string? PreferredLanguage)
    : ICommand<Result<UserLanguageDto>>, ISelfScopedRequest;

public sealed class SetMyPreferredLanguageCommandValidator : AbstractValidator<SetMyPreferredLanguageCommand>
{
    public SetMyPreferredLanguageCommandValidator()
    {
        // Deliberately NOT NotEmpty: blank clears the preference, which is a state a person can choose.
        RuleFor(x => x.PreferredLanguage)
            .Must(AppUser.IsSupportedLanguage)
            .WithMessage(x => $"'{x.PreferredLanguage}' is not a supported language; expected one of {string.Join(", ", AppUser.SupportedLanguages)}, or blank for no preference.");
    }
}

public sealed class SetMyPreferredLanguageCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<SetMyPreferredLanguageCommand, Result<UserLanguageDto>>
{
    public async Task<Result<UserLanguageDto>> Handle(SetMyPreferredLanguageCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<UserLanguageDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var user = await dbContext.AppUsers.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return Result.Failure<UserLanguageDto>(Error.NotFound("User.NotFound", "The current user no longer exists."));

        user.SetPreferredLanguage(request.PreferredLanguage);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(UserLanguageDto.From(user.PreferredLanguage));
    }
}
