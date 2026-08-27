using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Commands.RecordIntakeOutput;

public sealed class RecordIntakeOutputCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordIntakeOutputCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordIntakeOutputCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("IntakeOutputRecord.InvalidEncounter", "The specified encounter does not exist for this patient."));

        // Structured entry (policy §16): coded values resolve the text snapshots.
        var category = request.Category;
        if (request.CategoryItemId is { } categoryItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, categoryItemId, "io-category", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            category = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(category))
            return Result.Failure<Guid>(Error.Validation("IntakeOutputRecord.CategoryRequired", "Either a category reference or a category is required."));

        IntakeOutputRecord record;

        try
        {
            record = IntakeOutputRecord.Create(
                request.PatientId, request.EncounterId, request.Type, category, request.AmountMl, currentUser.UserId.Value, dateTimeProvider.UtcNow, request.Notes, request.CategoryItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("IntakeOutputRecord.InvalidRequest", ex.Message));
        }

        var repository = unitOfWork.Repository<IntakeOutputRecord>();
        await repository.AddAsync(record, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(record.Id);
    }
}
