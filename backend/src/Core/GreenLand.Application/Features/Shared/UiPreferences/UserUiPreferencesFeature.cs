using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.UiPreferences;

/// <summary>
/// The caller's own theme and density (HIS-070). Signed-in is the only requirement -- it is one's
/// own screen -- and a user who never changed anything reads the defaults rather than a 404, so the
/// shell has one path: read, apply, write on change.
/// </summary>
public sealed record UserUiPreferencesDto(string Theme, string Density)
{
    public static UserUiPreferencesDto Default { get; } = new(UserUiPreference.ThemeSystem, UserUiPreference.DensityComfortable);

    public static UserUiPreferencesDto From(UserUiPreference preference) => new(preference.Theme, preference.Density);
}

public sealed record GetMyUiPreferencesQuery : IQuery<Result<UserUiPreferencesDto>>, ISelfScopedRequest;

public sealed class GetMyUiPreferencesQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetMyUiPreferencesQuery, Result<UserUiPreferencesDto>>
{
    public async Task<Result<UserUiPreferencesDto>> Handle(GetMyUiPreferencesQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<UserUiPreferencesDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var stored = await dbContext.UserUiPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        return Result.Success(stored is null ? UserUiPreferencesDto.Default : UserUiPreferencesDto.From(stored));
    }
}

/// <summary>Both at once: the shell writes the whole pair, so a stale density cannot overwrite a fresh theme.</summary>
public sealed record SetMyUiPreferencesCommand(string Theme, string Density) : ICommand<Result<UserUiPreferencesDto>>, ISelfScopedRequest;

public sealed class SetMyUiPreferencesCommandValidator : AbstractValidator<SetMyUiPreferencesCommand>
{
    public SetMyUiPreferencesCommandValidator()
    {
        RuleFor(x => x.Theme).NotEmpty().Must(UserUiPreference.IsTheme)
            .WithMessage(x => $"'{x.Theme}' is not a theme; expected one of {string.Join(", ", UserUiPreference.Themes)}.");
        RuleFor(x => x.Density).NotEmpty().Must(UserUiPreference.IsDensity)
            .WithMessage(x => $"'{x.Density}' is not a density; expected one of {string.Join(", ", UserUiPreference.Densities)}.");
    }
}

public sealed class SetMyUiPreferencesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<SetMyUiPreferencesCommand, Result<UserUiPreferencesDto>>
{
    public async Task<Result<UserUiPreferencesDto>> Handle(SetMyUiPreferencesCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<UserUiPreferencesDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var existing = await dbContext.UserUiPreferences.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        UserUiPreference preference;
        if (existing is null)
        {
            preference = UserUiPreference.Create(userId, request.Theme, request.Density);
            await unitOfWork.Repository<UserUiPreference>().AddAsync(preference, cancellationToken);
        }
        else
        {
            existing.Set(request.Theme, request.Density);
            preference = existing;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(UserUiPreferencesDto.From(preference));
    }
}
