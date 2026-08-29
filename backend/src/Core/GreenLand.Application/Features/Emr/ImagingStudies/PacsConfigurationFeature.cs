using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ImagingStudies;

// The PACS viewer seam (spec §41): a single admin-managed row. Reading it is open to anyone who can
// read imaging -- the imaging tab needs it to decide whether to render an "open in PACS" link.

public sealed record PacsConfigurationDto(string UrlTemplate, string? DisplayName, bool IsEnabled);

public sealed record GetPacsConfigurationQuery : IQuery<Result<PacsConfigurationDto?>>, IRequirePermission
{
    public string PermissionCode => "emr:imaging:read";
}

public sealed class GetPacsConfigurationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPacsConfigurationQuery, Result<PacsConfigurationDto?>>
{
    public async Task<Result<PacsConfigurationDto?>> Handle(
        GetPacsConfigurationQuery request, CancellationToken cancellationToken)
    {
        var configuration = await dbContext.PacsConfigurations.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        return Result.Success(configuration is null
            ? null
            : new PacsConfigurationDto(configuration.UrlTemplate, configuration.DisplayName, configuration.IsEnabled));
    }
}

public sealed record SetPacsConfigurationCommand(string UrlTemplate, string? DisplayName, bool IsEnabled)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed class SetPacsConfigurationCommandValidator : AbstractValidator<SetPacsConfigurationCommand>
{
    public SetPacsConfigurationCommandValidator()
    {
        RuleFor(x => x.UrlTemplate).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.DisplayName).MaximumLength(100);
    }
}

public sealed class SetPacsConfigurationCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<SetPacsConfigurationCommand, Result>
{
    public async Task<Result> Handle(SetPacsConfigurationCommand request, CancellationToken cancellationToken)
    {
        var existing = await dbContext.PacsConfigurations.FirstOrDefaultAsync(cancellationToken);

        try
        {
            if (existing is null)
                dbContext.PacsConfigurations.Add(PacsConfiguration.Create(request.UrlTemplate, request.DisplayName, request.IsEnabled));
            else
                existing.Update(request.UrlTemplate, request.DisplayName, request.IsEnabled);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure(Error.Validation("Pacs.InvalidTemplate", exception.Message));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
