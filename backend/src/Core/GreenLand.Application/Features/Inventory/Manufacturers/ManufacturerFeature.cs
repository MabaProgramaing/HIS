using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Manufacturers;

// ---- DTO ----------------------------------------------------------------------------------------

public sealed record ManufacturerDto(Guid Id, string Code, string Name, string? ArabicName, string? Country, bool IsActive);

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateManufacturerCommand(string Code, string Name, string? ArabicName = null, string? Country = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:manufacturers:write";

    public string EntityName => "Manufacturer";

    public string? Summary => $"Manufacturer {Code} created";
}

public sealed class CreateManufacturerCommandValidator : AbstractValidator<CreateManufacturerCommand>
{
    public CreateManufacturerCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}

public sealed class CreateManufacturerCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateManufacturerCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateManufacturerCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.Manufacturers.AsNoTracking().AnyAsync(m => m.Code == code, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Manufacturer.CodeTaken", $"Manufacturer code '{code}' is already in use."));

        var manufacturer = Manufacturer.Create(request.Code, request.Name, request.ArabicName, request.Country);
        await unitOfWork.Repository<Manufacturer>().AddAsync(manufacturer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(manufacturer.Id);
    }
}

// ---- Update ------------------------------------------------------------------------------------

public sealed record UpdateManufacturerCommand(Guid Id, string Name, string? ArabicName = null, string? Country = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:manufacturers:write";

    public string EntityName => "Manufacturer";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Manufacturer {Id} updated";
}

public sealed class UpdateManufacturerCommandValidator : AbstractValidator<UpdateManufacturerCommand>
{
    public UpdateManufacturerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.Country).MaximumLength(100);
    }
}

public sealed class UpdateManufacturerCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateManufacturerCommand, Result>
{
    public async Task<Result> Handle(UpdateManufacturerCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<Manufacturer>();
        var manufacturer = await repo.GetByIdAsync(request.Id, cancellationToken);
        if (manufacturer is null)
            return Result.Failure(Error.NotFound("Manufacturer.NotFound", $"Manufacturer '{request.Id}' was not found."));

        manufacturer.Update(request.Name, request.ArabicName, request.Country);
        repo.Update(manufacturer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- SetActive --------------------------------------------------------------------------------

public sealed record SetManufacturerActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:manufacturers:write";

    public string EntityName => "Manufacturer";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Manufacturer {Id} {(IsActive ? "activated" : "deactivated")}";
}

public sealed class SetManufacturerActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetManufacturerActiveCommand, Result>
{
    public async Task<Result> Handle(SetManufacturerActiveCommand request, CancellationToken cancellationToken)
    {
        var repo = unitOfWork.Repository<Manufacturer>();
        var manufacturer = await repo.GetByIdAsync(request.Id, cancellationToken);
        if (manufacturer is null)
            return Result.Failure(Error.NotFound("Manufacturer.NotFound", $"Manufacturer '{request.Id}' was not found."));

        if (request.IsActive) manufacturer.Activate(); else manufacturer.Deactivate();
        repo.Update(manufacturer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- List --------------------------------------------------------------------------------------

public sealed record ListManufacturersQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<ManufacturerDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:manufacturers:read";
}

public sealed class ListManufacturersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListManufacturersQuery, Result<IReadOnlyList<ManufacturerDto>>>
{
    public async Task<Result<IReadOnlyList<ManufacturerDto>>> Handle(ListManufacturersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Manufacturers.AsNoTracking();
        if (!request.IncludeInactive)
            query = query.Where(m => m.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim();
            query = query.Where(m => m.Code.Contains(s) || m.Name.Contains(s));
        }

        var list = await query
            .OrderBy(m => m.Name)
            .Select(m => new ManufacturerDto(m.Id, m.Code, m.Name, m.ArabicName, m.Country, m.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ManufacturerDto>>(list);
    }
}
