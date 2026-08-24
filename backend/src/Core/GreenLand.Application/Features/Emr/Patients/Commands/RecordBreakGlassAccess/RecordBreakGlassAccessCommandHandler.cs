using System.Text.Json;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Patients.Commands.RecordBreakGlassAccess;

public sealed class RecordBreakGlassAccessCommandHandler(IApplicationDbContext dbContext, IAuditService auditService, ICurrentUserService currentUser)
    : IRequestHandler<RecordBreakGlassAccessCommand, Result>
{
    public async Task<Result> Handle(RecordBreakGlassAccessCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        var metadata = JsonSerializer.Serialize(new { reason = request.Reason });

        await auditService.RecordAsync(
            ClinicalAuditEventTypes.BreakGlassAccessRequested,
            AuditResults.Success,
            actorUserId: currentUser.UserId,
            actorUsername: currentUser.Username,
            metadata: metadata,
            patientId: request.PatientId,
            entityType: nameof(Patient),
            entityId: request.PatientId,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
