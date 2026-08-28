using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.RecordCorrections;

// Requesting a correction to a signed record (spec §87). Signed records are never quietly edited,
// so this is the route that makes "this is wrong" itself part of the record.

public sealed record RecordCorrectionRequestDto(
    Guid Id,
    Guid PatientId,
    string? PatientFirstName,
    string? PatientLastName,
    string? Mrn,
    string TargetEntityType,
    Guid TargetEntityId,
    string TargetDescription,
    string WhatIsWrong,
    string ProposedCorrection,
    Guid? ReasonItemId,
    string? Reason,
    string Status,
    Guid RequestedBy,
    string? RequestedByName,
    DateTimeOffset RequestedAt,
    Guid? ReviewedBy,
    string? ReviewedByName,
    DateTimeOffset? ReviewedAt,
    string? ReviewDecisionNotes);

public sealed record RequestRecordCorrectionCommand(
    Guid PatientId,
    string TargetEntityType,
    Guid TargetEntityId,
    string TargetDescription,
    string WhatIsWrong,
    string ProposedCorrection,
    Guid? ReasonItemId = null,
    string? Reason = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:record-corrections:write";
}

public sealed record ReviewRecordCorrectionCommand(Guid Id, bool Approve, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:record-corrections:review";
}

public sealed record WithdrawRecordCorrectionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:record-corrections:write";
}

public sealed record ListRecordCorrectionsForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<RecordCorrectionRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:record-corrections:read";
}

/// <summary>The review worklist: every request still waiting on a decision, oldest first.</summary>
public sealed record GetOpenRecordCorrectionWorklistQuery
    : IQuery<Result<IReadOnlyList<RecordCorrectionRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:record-corrections:read";
}

public sealed class RequestRecordCorrectionCommandValidator : AbstractValidator<RequestRecordCorrectionCommand>
{
    public RequestRecordCorrectionCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.TargetEntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TargetEntityId).NotEmpty();
        RuleFor(x => x.TargetDescription).MaximumLength(500);
        RuleFor(x => x.WhatIsWrong).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.ProposedCorrection).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class ReviewRecordCorrectionCommandValidator : AbstractValidator<ReviewRecordCorrectionCommand>
{
    public ReviewRecordCorrectionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Notes).NotEmpty().When(x => !x.Approve).WithMessage("A rejection must say why.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class RequestRecordCorrectionCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RequestRecordCorrectionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RequestRecordCorrectionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } requesterId)
            return Result.Failure<Guid>(Error.Unauthorized("RecordCorrection.NoUser", "No signed-in user."));

        var correction = RecordCorrectionRequest.Create(
            request.PatientId,
            request.TargetEntityType,
            request.TargetEntityId,
            request.TargetDescription,
            request.WhatIsWrong,
            request.ProposedCorrection,
            requesterId,
            dateTimeProvider.UtcNow,
            request.ReasonItemId,
            request.Reason);

        await unitOfWork.Repository<RecordCorrectionRequest>().AddAsync(correction, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(correction.Id);
    }
}

public sealed class ReviewRecordCorrectionCommandHandler(
    IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviewRecordCorrectionCommand, Result>
{
    public async Task<Result> Handle(ReviewRecordCorrectionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } reviewerId)
            return Result.Failure(Error.Unauthorized("RecordCorrection.NoUser", "No signed-in user."));

        var repository = unitOfWork.Repository<RecordCorrectionRequest>();
        var correction = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (correction is null)
            return Result.Failure(Error.NotFound("RecordCorrection.NotFound", "Correction request not found."));

        try
        {
            if (request.Approve)
                correction.Approve(reviewerId, dateTimeProvider.UtcNow, request.Notes);
            else
                correction.Reject(reviewerId, dateTimeProvider.UtcNow, request.Notes!);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("RecordCorrection.CannotReview", exception.Message));
        }
        catch (ArgumentException exception)
        {
            return Result.Failure(Error.Validation("RecordCorrection.InvalidReview", exception.Message));
        }

        repository.Update(correction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class WithdrawRecordCorrectionCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser)
    : IRequestHandler<WithdrawRecordCorrectionCommand, Result>
{
    public async Task<Result> Handle(WithdrawRecordCorrectionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } requesterId)
            return Result.Failure(Error.Unauthorized("RecordCorrection.NoUser", "No signed-in user."));

        var repository = unitOfWork.Repository<RecordCorrectionRequest>();
        var correction = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (correction is null)
            return Result.Failure(Error.NotFound("RecordCorrection.NotFound", "Correction request not found."));

        try
        {
            correction.Withdraw(requesterId);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("RecordCorrection.CannotWithdraw", exception.Message));
        }

        repository.Update(correction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class ListRecordCorrectionsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRecordCorrectionsForPatientQuery, Result<IReadOnlyList<RecordCorrectionRequestDto>>>
{
    public async Task<Result<IReadOnlyList<RecordCorrectionRequestDto>>> Handle(
        ListRecordCorrectionsForPatientQuery request, CancellationToken cancellationToken)
    {
        var requests = await dbContext.RecordCorrectionRequests.AsNoTracking()
            .Where(correction => correction.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var dtos = await RecordCorrectionProjection.ToDtosAsync(dbContext, requests, includePatient: false, cancellationToken);

        return Result.Success<IReadOnlyList<RecordCorrectionRequestDto>>(
            dtos.OrderByDescending(dto => dto.RequestedAt).ToList());
    }
}

public sealed class GetOpenRecordCorrectionWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOpenRecordCorrectionWorklistQuery, Result<IReadOnlyList<RecordCorrectionRequestDto>>>
{
    public async Task<Result<IReadOnlyList<RecordCorrectionRequestDto>>> Handle(
        GetOpenRecordCorrectionWorklistQuery request, CancellationToken cancellationToken)
    {
        var requests = await dbContext.RecordCorrectionRequests.AsNoTracking()
            .Where(correction => correction.Status == RecordCorrectionStatus.Requested)
            .ToListAsync(cancellationToken);

        var dtos = await RecordCorrectionProjection.ToDtosAsync(dbContext, requests, includePatient: true, cancellationToken);

        return Result.Success<IReadOnlyList<RecordCorrectionRequestDto>>(
            dtos.OrderBy(dto => dto.RequestedAt).ToList());
    }
}

internal static class RecordCorrectionProjection
{
    public static async Task<List<RecordCorrectionRequestDto>> ToDtosAsync(
        IApplicationDbContext dbContext,
        List<RecordCorrectionRequest> requests,
        bool includePatient,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
            return [];

        var userIds = requests
            .Select(correction => correction.RequestedBy)
            .Concat(requests.Where(correction => correction.ReviewedBy is not null).Select(correction => correction.ReviewedBy!.Value))
            .Distinct()
            .ToList();

        var names = await dbContext.AppUsers.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => $"{user.Name.FirstName} {user.Name.LastName}".Trim(), cancellationToken);

        var patients = includePatient
            ? await dbContext.Patients.AsNoTracking()
                .Where(patient => requests.Select(correction => correction.PatientId).Contains(patient.Id))
                .Select(patient => new { patient.Id, patient.Name.FirstName, patient.Name.LastName, patient.Mrn })
                .ToDictionaryAsync(patient => patient.Id, cancellationToken)
            : [];

        return requests
            .Select(correction =>
            {
                patients.TryGetValue(correction.PatientId, out var patient);

                return new RecordCorrectionRequestDto(
                    correction.Id,
                    correction.PatientId,
                    patient?.FirstName,
                    patient?.LastName,
                    patient?.Mrn,
                    correction.TargetEntityType,
                    correction.TargetEntityId,
                    correction.TargetDescription,
                    correction.WhatIsWrong,
                    correction.ProposedCorrection,
                    correction.ReasonItemId,
                    correction.Reason,
                    correction.Status.ToString(),
                    correction.RequestedBy,
                    names.GetValueOrDefault(correction.RequestedBy),
                    correction.RequestedAt,
                    correction.ReviewedBy,
                    correction.ReviewedBy is { } reviewedBy ? names.GetValueOrDefault(reviewedBy) : null,
                    correction.ReviewedAt,
                    correction.ReviewDecisionNotes);
            })
            .ToList();
    }
}
