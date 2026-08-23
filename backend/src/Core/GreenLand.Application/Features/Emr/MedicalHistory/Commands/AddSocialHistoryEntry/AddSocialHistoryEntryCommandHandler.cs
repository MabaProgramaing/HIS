using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicalHistory.Commands.AddSocialHistoryEntry;

public sealed class AddSocialHistoryEntryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AddSocialHistoryEntryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddSocialHistoryEntryCommand request, CancellationToken cancellationToken)
    {
        var patientExists = await dbContext.Patients.AsNoTracking()
            .AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var entry = SocialHistoryEntry.Create(request.PatientId, request.Category, request.Detail, dateTimeProvider.UtcNow);

        var repository = unitOfWork.Repository<SocialHistoryEntry>();
        await repository.AddAsync(entry, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(entry.Id);
    }
}
