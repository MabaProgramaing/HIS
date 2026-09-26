using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Commands;

public sealed class CreateDischargeSummaryCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateDischargeSummaryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDischargeSummaryCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var encounterExists = await dbContext.Encounters.AsNoTracking()
            .AnyAsync(e => e.Id == request.EncounterId && e.PatientId == request.PatientId, cancellationToken);

        if (!encounterExists)
            return Result.Failure<Guid>(Error.Validation("DischargeSummary.InvalidEncounter", "The specified encounter does not exist for this patient."));

        var draftExists = await dbContext.DischargeSummaries.AsNoTracking()
            .AnyAsync(s => s.EncounterId == request.EncounterId, cancellationToken);

        if (draftExists)
            return Result.Failure<Guid>(Error.Conflict("DischargeSummary.AlreadyExists", "A discharge summary already exists for this encounter."));

        if (request.AdmissionId is not null)
        {
            var admissionExists = await dbContext.Admissions.AsNoTracking()
                .AnyAsync(a => a.Id == request.AdmissionId && a.PatientId == request.PatientId, cancellationToken);

            if (!admissionExists)
                return Result.Failure<Guid>(Error.Validation("DischargeSummary.InvalidAdmission", "The specified admission does not exist for this patient."));
        }

        var summary = DischargeSummary.Create(
            request.PatientId, request.EncounterId, currentUser.UserId.Value, dateTimeProvider.UtcNow, request.AdmissionId);

        await unitOfWork.Repository<DischargeSummary>().AddAsync(summary, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(summary.Id);
    }
}

public sealed class UpdateDischargeSummaryCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateDischargeSummaryCommand, Result>
{
    public async Task<Result> Handle(UpdateDischargeSummaryCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DischargeSummary>();
        var summary = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (summary is null)
            return Result.Failure(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."));

        // Structured final diagnosis (policy §12).
        var finalDiagnosisText = request.FinalDiagnosisText;
        if (request.FinalDiagnosisId is { } diagnosisId)
        {
            var name = await dbContext.DiagnosisDefinitions.AsNoTracking()
                .Where(d => d.Id == diagnosisId && d.IsActive).Select(d => d.NameEn)
                .FirstOrDefaultAsync(cancellationToken);
            if (name is null)
                return Result.Failure(Error.Validation("DischargeSummary.InvalidDiagnosis", "The selected final diagnosis is not an active catalog entry."));
            finalDiagnosisText ??= name;
        }

        try
        {
            summary.UpdateContent(
                request.AdmissionReason,
                request.AdmissionDiagnosisText,
                request.FinalDiagnosisId,
                finalDiagnosisText,
                request.RelevantHistory,
                request.KeyFindings,
                request.ProceduresSummary,
                request.SurgerySummary,
                request.LaboratorySummary,
                request.RadiologySummary,
                request.HospitalCourse,
                request.ConditionAtDischarge,
                request.DischargeMedications,
                request.FollowUpInstructions,
                request.Diet,
                request.Activity,
                request.WarningSigns);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DischargeSummary.Finalized", ex.Message));
        }

        repository.Update(summary);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class FinalizeDischargeSummaryCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<FinalizeDischargeSummaryCommand, Result>
{
    public async Task<Result> Handle(FinalizeDischargeSummaryCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<DischargeSummary>();
        var summary = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (summary is null)
            return Result.Failure(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."));

        try
        {
            summary.Finalize(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DischargeSummary.InvalidStatus", ex.Message));
        }

        repository.Update(summary);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class SubmitDischargeSummaryForReviewCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitDischargeSummaryForReviewCommand, Result>
{
    public async Task<Result> Handle(SubmitDischargeSummaryForReviewCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<DischargeSummary>();
        var summary = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (summary is null)
            return Result.Failure(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."));

        try
        {
            summary.SubmitForReview(currentUser.UserId.Value, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DischargeSummary.InvalidStatus", ex.Message));
        }

        repository.Update(summary);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class ReturnDischargeSummaryForChangesCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReturnDischargeSummaryForChangesCommand, Result>
{
    public async Task<Result> Handle(ReturnDischargeSummaryForChangesCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<DischargeSummary>();
        var summary = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (summary is null)
            return Result.Failure(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."));

        try
        {
            summary.ReturnForChanges(currentUser.UserId.Value, dateTimeProvider.UtcNow, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DischargeSummary.InvalidStatus", ex.Message));
        }

        repository.Update(summary);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class AmendDischargeSummaryCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AmendDischargeSummaryCommand, Result>
{
    public async Task<Result> Handle(AmendDischargeSummaryCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var repository = unitOfWork.Repository<DischargeSummary>();
        var summary = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (summary is null)
            return Result.Failure(Error.NotFound("DischargeSummary.NotFound", $"Discharge summary '{request.Id}' was not found."));

        try
        {
            summary.Amend(currentUser.UserId.Value, dateTimeProvider.UtcNow, request.Amendment, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DischargeSummary.InvalidStatus", ex.Message));
        }

        repository.Update(summary);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
