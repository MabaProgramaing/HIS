using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.NursingTasks;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Adt.Commands.TransferAdmission;

public sealed class TransferAdmissionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<TransferAdmissionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(TransferAdmissionCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var admissionRepository = unitOfWork.Repository<Admission>();
        var admission = await admissionRepository.GetByIdAsync(request.AdmissionId, cancellationToken);

        if (admission is null)
            return Result.Failure<Guid>(Error.NotFound("Admission.NotFound", $"Admission '{request.AdmissionId}' was not found."));

        // Structured transfer reason (policy §16).
        var reason = request.Reason;
        if (request.ReasonItemId is { } reasonItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, reasonItemId, "reason-transfer", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            reason = resolved.Value;
        }

        AdmissionTransfer transfer;

        if (request.ToBedId is { } toBedId)
        {
            var bedRepository = unitOfWork.Repository<Bed>();
            var newBed = await bedRepository.GetByIdAsync(toBedId, cancellationToken);

            if (newBed is null || !newBed.IsActive)
                return Result.Failure<Guid>(Error.Validation("Admission.InvalidBed", "The target bed does not exist or is inactive."));

            if (newBed.Id == admission.BedId)
                return Result.Failure<Guid>(Error.Validation("Admission.SameBed", "The patient already occupies this bed."));

            if (newBed.Status != BedStatus.Available)
                return Result.Failure<Guid>(Error.Conflict("Admission.BedUnavailable", $"Bed '{newBed.Code}' is {newBed.Status}."));

            var newRoom = await dbContext.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == newBed.RoomId, cancellationToken);

            if (newRoom is null)
                return Result.Failure<Guid>(Error.Validation("Admission.InvalidBed", "The target bed's room could not be resolved."));

            var oldBed = await bedRepository.GetByIdAsync(admission.BedId, cancellationToken);
            var fromWardId = admission.WardId;
            var fromRoomId = admission.RoomId;
            var fromBedId = admission.BedId;

            var transferType = request.IsIcuTransfer
                ? AdmissionTransferType.Icu
                : newRoom.WardId != admission.WardId
                    ? AdmissionTransferType.Ward
                    : newRoom.Id != admission.RoomId
                        ? AdmissionTransferType.Room
                        : AdmissionTransferType.Bed;

            try
            {
                admission.TransferLocation(newRoom.WardId, newRoom.Id, newBed.Id, transferType);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Conflict("Admission.InvalidStatus", ex.Message));
            }

            newBed.Occupy();
            bedRepository.Update(newBed);

            // Open nursing work follows the patient to the new ward's worklist.
            if (newRoom.WardId != fromWardId)
                await NursingTaskQueue.FollowPatientAsync(dbContext, unitOfWork, admission.PatientId, newRoom.WardId, cancellationToken);

            if (oldBed is not null)
            {
                oldBed.Release();
                bedRepository.Update(oldBed);
            }

            transfer = AdmissionTransfer.Create(
                admission.Id, admission.PatientId, transferType, currentUser.UserId.Value, dateTimeProvider.UtcNow,
                fromWardId, fromRoomId, fromBedId, newRoom.WardId, newRoom.Id, newBed.Id,
                reasonItemId: request.ReasonItemId, reason: reason);
        }
        else
        {
            var toProviderId = request.ToProviderId!.Value;
            var providerExists = await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == toProviderId, cancellationToken);

            if (!providerExists)
                return Result.Failure<Guid>(Error.Validation("Admission.InvalidProvider", "The target provider does not exist."));

            var fromProviderId = admission.ResponsibleProviderId;

            try
            {
                admission.TransferResponsibility(toProviderId);
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Conflict("Admission.InvalidStatus", ex.Message));
            }

            transfer = AdmissionTransfer.Create(
                admission.Id, admission.PatientId, AdmissionTransferType.ClinicalResponsibility,
                currentUser.UserId.Value, dateTimeProvider.UtcNow,
                fromProviderId: fromProviderId, toProviderId: toProviderId,
                reasonItemId: request.ReasonItemId, reason: reason);
        }

        admissionRepository.Update(admission);
        await unitOfWork.Repository<AdmissionTransfer>().AddAsync(transfer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transfer.Id);
    }
}
