using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Formulary;

public sealed record MedicationAlternativeDto(
    Guid Id,
    Guid MedicationConceptId,
    string MedicationGenericName,
    Guid AlternativeConceptId,
    string AlternativeCode,
    string AlternativeGenericName,
    string? AlternativeStrength,
    MedicationAlternativeType AlternativeType,
    int Rank,
    bool RequiresPrescriberApproval,
    FormularyStatus? AlternativeFormularyStatus,
    string? Notes,
    bool IsActive);

/// <summary>
/// The substitution options for one medication, best first (spec §40). Carries the alternative's
/// own formulary status so a shortage screen never offers a swap the hospital has itself withdrawn.
/// </summary>
public sealed record ListMedicationAlternativesQuery(Guid MedicationConceptId, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<MedicationAlternativeDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:alternatives:read";
}

public sealed class ListMedicationAlternativesQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<ListMedicationAlternativesQuery, Result<IReadOnlyList<MedicationAlternativeDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationAlternativeDto>>> Handle(
        ListMedicationAlternativesQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var query = dbContext.MedicationAlternatives.AsNoTracking()
            .Where(a => a.MedicationConceptId == request.MedicationConceptId);

        if (!request.IncludeInactive)
            query = query.Where(a => a.IsActive);

        var rows = await query
            .OrderBy(a => a.Rank)
            .Select(a => new MedicationAlternativeDto(
                a.Id,
                a.MedicationConceptId,
                dbContext.MedicationConcepts.Where(c => c.Id == a.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault()!,
                a.AlternativeConceptId,
                dbContext.MedicationConcepts.Where(c => c.Id == a.AlternativeConceptId)
                    .Select(c => c.Code).FirstOrDefault()!,
                dbContext.MedicationConcepts.Where(c => c.Id == a.AlternativeConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault()!,
                dbContext.MedicationConcepts.Where(c => c.Id == a.AlternativeConceptId)
                    .Select(c => c.StrengthDisplay).FirstOrDefault(),
                a.AlternativeType,
                a.Rank,
                a.RequiresPrescriberApproval,
                dbContext.FormularyEntries
                    .Where(f => f.MedicationConceptId == a.AlternativeConceptId && f.EffectiveFrom <= today
                                && (f.EffectiveTo == null || f.EffectiveTo >= today))
                    .OrderByDescending(f => f.Version)
                    .Select(f => (FormularyStatus?)f.Status)
                    .FirstOrDefault(),
                a.Notes,
                a.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<MedicationAlternativeDto>>(rows);
    }
}

public sealed record SaveMedicationAlternativeCommand(
    Guid? Id,
    Guid MedicationConceptId,
    Guid AlternativeConceptId,
    MedicationAlternativeType AlternativeType,
    int Rank,
    bool RequiresPrescriberApproval,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:alternatives:write";

    public string EntityName => "MedicationAlternative";

    public string? EntityId => Id?.ToString();
}

public sealed class SaveMedicationAlternativeCommandValidator : AbstractValidator<SaveMedicationAlternativeCommand>
{
    public SaveMedicationAlternativeCommandValidator()
    {
        RuleFor(x => x.MedicationConceptId).NotEmpty();
        RuleFor(x => x.AlternativeConceptId).NotEmpty()
            .NotEqual(x => x.MedicationConceptId).WithMessage("A medication cannot be its own alternative.");
        RuleFor(x => x.AlternativeType).IsInEnum();
        RuleFor(x => x.Rank).InclusiveBetween(1, 100);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class SaveMedicationAlternativeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SaveMedicationAlternativeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveMedicationAlternativeCommand request, CancellationToken cancellationToken)
    {
        var conceptIds = new[] { request.MedicationConceptId, request.AlternativeConceptId };
        var found = await dbContext.MedicationConcepts.AsNoTracking()
            .CountAsync(c => conceptIds.Contains(c.Id), cancellationToken);

        if (found != 2)
        {
            return Result.Failure<Guid>(Error.Validation(
                "MedicationAlternative.InvalidMedication", "One or both of the selected medications do not exist."));
        }

        var duplicate = await dbContext.MedicationAlternatives.AsNoTracking()
            .AnyAsync(
                a => a.MedicationConceptId == request.MedicationConceptId
                     && a.AlternativeConceptId == request.AlternativeConceptId
                     && a.AlternativeType == request.AlternativeType
                     && (request.Id == null || a.Id != request.Id),
                cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "MedicationAlternative.Duplicate", "That substitution relationship is already defined."));
        }

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.MedicationAlternatives.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

                if (existing is null)
                {
                    return Result.Failure<Guid>(Error.NotFound(
                        "MedicationAlternative.NotFound", "The requested alternative does not exist."));
                }

                existing.Update(request.AlternativeType, request.Rank, request.RequiresPrescriberApproval, request.Notes);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var alternative = MedicationAlternative.Create(
                request.MedicationConceptId, request.AlternativeConceptId, request.AlternativeType,
                request.Rank, request.RequiresPrescriberApproval, request.Notes);

            await unitOfWork.Repository<MedicationAlternative>().AddAsync(alternative, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(alternative.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("MedicationAlternative.InvalidRequest", ex.Message));
        }
    }
}

public sealed record SetMedicationAlternativeActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:alternatives:write";

    public string EntityName => "MedicationAlternative";

    public string? EntityId => Id.ToString();
}

public sealed class SetMedicationAlternativeActiveCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetMedicationAlternativeActiveCommand, Result>
{
    public async Task<Result> Handle(SetMedicationAlternativeActiveCommand request, CancellationToken cancellationToken)
    {
        var alternative = await dbContext.MedicationAlternatives.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (alternative is null)
            return Result.Failure(Error.NotFound("MedicationAlternative.NotFound", "The requested alternative does not exist."));

        if (request.IsActive)
            alternative.Activate();
        else
            alternative.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
