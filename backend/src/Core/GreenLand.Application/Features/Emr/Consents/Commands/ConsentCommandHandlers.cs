using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Consents.Commands;

public sealed class CaptureConsentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CaptureConsentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CaptureConsentCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured consent type (policy §16).
        var consentTypeName = request.ConsentTypeName;
        if (request.ConsentTypeItemId is { } consentTypeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, consentTypeItemId, "consent-type", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            consentTypeName = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(consentTypeName))
            return Result.Failure<Guid>(Error.Validation("PatientConsent.TypeRequired", "Either a consent-type reference or a consent type is required."));

        PatientConsent consent;

        try
        {
            consent = PatientConsent.Create(
                request.PatientId,
                consentTypeName,
                request.GivenBy,
                currentUser.UserId.Value,
                dateTimeProvider.UtcNow,
                request.ConsentTypeItemId,
                request.EncounterId,
                request.GuardianName,
                request.Version,
                request.WitnessName,
                request.SignatureReference,
                request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PatientConsent.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<PatientConsent>().AddAsync(consent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(consent.Id);
    }
}

public sealed class WithdrawConsentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<WithdrawConsentCommand, Result>
{
    public async Task<Result> Handle(WithdrawConsentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PatientConsent>();
        var consent = await repository.GetByIdAsync(request.ConsentId, cancellationToken);

        if (consent is null)
            return Result.Failure(Error.NotFound("PatientConsent.NotFound", $"Consent '{request.ConsentId}' was not found."));

        try
        {
            consent.Withdraw(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PatientConsent.InvalidStatus", ex.Message));
        }

        repository.Update(consent);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
