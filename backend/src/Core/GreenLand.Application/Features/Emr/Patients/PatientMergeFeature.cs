using System.Text.Json;
using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients;

// Governed physical merge of duplicate patient charts (spec §3). Detection has existed for a
// while; this is the part that actually makes two charts one -- request, second-person review,
// explicit execution, nothing deleted, and a receipt of exactly what moved.

public sealed record PatientMergeRequestDto(
    Guid Id,
    Guid SourcePatientId,
    string? SourceName,
    string? SourceMrn,
    Guid TargetPatientId,
    string? TargetName,
    string? TargetMrn,
    string Reason,
    string Status,
    Guid RequestedBy,
    string? RequestedByName,
    DateTimeOffset RequestedAt,
    Guid? ReviewedBy,
    string? ReviewedByName,
    DateTimeOffset? ReviewedAt,
    string? ReviewNotes,
    DateTimeOffset? ExecutedAt,
    string? ExecutionSummary);

public sealed record RequestPatientMergeCommand(Guid SourcePatientId, Guid TargetPatientId, string Reason)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:patient-merge:request";
}

public sealed record ReviewPatientMergeCommand(Guid RequestId, bool Approve, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patient-merge:review";
}

public sealed record WithdrawPatientMergeCommand(Guid RequestId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patient-merge:request";
}

/// <summary>The point of no casual return: moves every clinical record and deactivates the source chart.</summary>
public sealed record ExecutePatientMergeCommand(Guid RequestId) : ICommand<Result<string>>, IRequirePermission
{
    public string PermissionCode => "emr:patient-merge:execute";
}

public sealed record ListPatientMergeRequestsQuery(bool OpenOnly = false)
    : IQuery<Result<IReadOnlyList<PatientMergeRequestDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patient-merge:read";
}

public sealed class RequestPatientMergeCommandValidator : AbstractValidator<RequestPatientMergeCommand>
{
    public RequestPatientMergeCommandValidator()
    {
        RuleFor(x => x.SourcePatientId).NotEmpty();
        RuleFor(x => x.TargetPatientId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}

public sealed class RequestPatientMergeCommandHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RequestPatientMergeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RequestPatientMergeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("PatientMerge.NoUser", "No signed-in user."));

        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.SourcePatientId || p.Id == request.TargetPatientId)
            .Select(p => new { p.Id, p.MergedIntoPatientId })
            .ToListAsync(cancellationToken);

        if (patients.Count != 2)
            return Result.Failure<Guid>(Error.NotFound("PatientMerge.PatientNotFound", "Both patients must exist."));

        if (patients.Any(p => p.MergedIntoPatientId is not null))
            return Result.Failure<Guid>(Error.Conflict("PatientMerge.AlreadyMerged", "One of these charts has already been merged."));

        var openExists = await dbContext.PatientMergeRequests.AsNoTracking()
            .AnyAsync(m =>
                (m.Status == PatientMergeStatus.Requested || m.Status == PatientMergeStatus.Approved)
                && (m.SourcePatientId == request.SourcePatientId || m.TargetPatientId == request.SourcePatientId
                    || m.SourcePatientId == request.TargetPatientId || m.TargetPatientId == request.TargetPatientId),
                cancellationToken);

        if (openExists)
            return Result.Failure<Guid>(Error.Conflict("PatientMerge.AlreadyOpen", "One of these charts is already in an open merge request."));

        PatientMergeRequest merge;

        try
        {
            merge = PatientMergeRequest.Create(
                request.SourcePatientId, request.TargetPatientId, request.Reason, userId, dateTimeProvider.UtcNow);
        }
        catch (ArgumentException exception)
        {
            return Result.Failure<Guid>(Error.Validation("PatientMerge.Invalid", exception.Message));
        }

        dbContext.PatientMergeRequests.Add(merge);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(merge.Id);
    }
}

public sealed class ReviewPatientMergeCommandHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReviewPatientMergeCommand, Result>
{
    public async Task<Result> Handle(ReviewPatientMergeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } reviewerId)
            return Result.Failure(Error.Unauthorized("PatientMerge.NoUser", "No signed-in user."));

        var merge = await dbContext.PatientMergeRequests
            .FirstOrDefaultAsync(m => m.Id == request.RequestId, cancellationToken);

        if (merge is null)
            return Result.Failure(Error.NotFound("PatientMerge.NotFound", "Merge request not found."));

        try
        {
            if (request.Approve)
                merge.Approve(reviewerId, dateTimeProvider.UtcNow, request.Notes);
            else
                merge.Reject(reviewerId, dateTimeProvider.UtcNow, request.Notes ?? string.Empty);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("PatientMerge.CannotReview", exception.Message));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class WithdrawPatientMergeCommandHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<WithdrawPatientMergeCommand, Result>
{
    public async Task<Result> Handle(WithdrawPatientMergeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("PatientMerge.NoUser", "No signed-in user."));

        var merge = await dbContext.PatientMergeRequests
            .FirstOrDefaultAsync(m => m.Id == request.RequestId, cancellationToken);

        if (merge is null)
            return Result.Failure(Error.NotFound("PatientMerge.NotFound", "Merge request not found."));

        try
        {
            merge.Withdraw(userId);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(Error.Conflict("PatientMerge.CannotWithdraw", exception.Message));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed class ExecutePatientMergeCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IPatientMergeExecutor executor,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ExecutePatientMergeCommand, Result<string>>
{
    public async Task<Result<string>> Handle(ExecutePatientMergeCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<string>(Error.Unauthorized("PatientMerge.NoUser", "No signed-in user."));

        var merge = await dbContext.PatientMergeRequests
            .FirstOrDefaultAsync(m => m.Id == request.RequestId, cancellationToken);

        if (merge is null)
            return Result.Failure<string>(Error.NotFound("PatientMerge.NotFound", "Merge request not found."));

        if (merge.Status != PatientMergeStatus.Approved)
            return Result.Failure<string>(Error.Conflict("PatientMerge.NotApproved", "A merge executes only from an approval."));

        var source = await dbContext.Patients.FirstOrDefaultAsync(p => p.Id == merge.SourcePatientId, cancellationToken);
        var target = await dbContext.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Id == merge.TargetPatientId, cancellationToken);

        if (source is null || target is null)
            return Result.Failure<string>(Error.NotFound("PatientMerge.PatientNotFound", "Both patients must exist."));

        if (source.MergedIntoPatientId is not null || target.MergedIntoPatientId is not null)
            return Result.Failure<string>(Error.Conflict("PatientMerge.AlreadyMerged", "One of these charts has already been merged."));

        // Everything moves or nothing does: the repointing, the source deactivation and the receipt
        // commit as one transaction.
        return await unitOfWork.ExecuteInTransactionAsync<Result<string>>(async ct =>
        {
            var moved = await executor.MoveClinicalRecordsAsync(merge.SourcePatientId, merge.TargetPatientId, ct);

            var summary = JsonSerializer.Serialize(moved);

            source.MarkMergedInto(merge.TargetPatientId);
            merge.MarkExecuted(userId, dateTimeProvider.UtcNow, summary);

            await dbContext.SaveChangesAsync(ct);

            return Result.Success(summary);
        }, cancellationToken);
    }
}

public sealed class ListPatientMergeRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPatientMergeRequestsQuery, Result<IReadOnlyList<PatientMergeRequestDto>>>
{
    public async Task<Result<IReadOnlyList<PatientMergeRequestDto>>> Handle(
        ListPatientMergeRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PatientMergeRequests.AsNoTracking();

        if (request.OpenOnly)
            query = query.Where(m => m.Status == PatientMergeStatus.Requested || m.Status == PatientMergeStatus.Approved);

        var merges = await query.ToListAsync(cancellationToken);

        var patientIds = merges.SelectMany(m => new[] { m.SourcePatientId, m.TargetPatientId }).Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName, p.Mrn })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var userIds = merges.Select(m => m.RequestedBy)
            .Concat(merges.Where(m => m.ReviewedBy is not null).Select(m => m.ReviewedBy!.Value))
            .Distinct()
            .ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        return Result.Success<IReadOnlyList<PatientMergeRequestDto>>(merges
            .OrderByDescending(m => m.RequestedAt)
            .Select(m =>
            {
                patients.TryGetValue(m.SourcePatientId, out var source);
                patients.TryGetValue(m.TargetPatientId, out var target);

                return new PatientMergeRequestDto(
                    m.Id,
                    m.SourcePatientId,
                    source is null ? null : $"{source.FirstName} {source.LastName}".Trim(),
                    source?.Mrn,
                    m.TargetPatientId,
                    target is null ? null : $"{target.FirstName} {target.LastName}".Trim(),
                    target?.Mrn,
                    m.Reason,
                    m.Status.ToString(),
                    m.RequestedBy,
                    users.GetValueOrDefault(m.RequestedBy),
                    m.RequestedAt,
                    m.ReviewedBy,
                    m.ReviewedBy is { } reviewer ? users.GetValueOrDefault(reviewer) : null,
                    m.ReviewedAt,
                    m.ReviewNotes,
                    m.ExecutedAt,
                    m.ExecutionSummary);
            })
            .ToList());
    }
}
