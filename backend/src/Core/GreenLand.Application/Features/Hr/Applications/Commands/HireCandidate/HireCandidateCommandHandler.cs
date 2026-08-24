using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Commands.HireCandidate;

public sealed class HireCandidateCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<HireCandidateCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(HireCandidateCommand request, CancellationToken cancellationToken)
    {
        var applicationRepository = unitOfWork.Repository<JobApplication>();

        var application = await applicationRepository.GetByIdAsync(request.ApplicationId, cancellationToken);

        if (application is null)
            return Result.Failure<Guid>(Error.NotFound("Application.NotFound", $"Application '{request.ApplicationId}' was not found."));

        if (!application.IsActive)
            return Result.Failure<Guid>(Error.Conflict("Application.NotActive", "This application has already reached a terminal stage."));

        var offer = await dbContext.Offers.AsNoTracking()
            .Where(o => o.ApplicationId == application.Id && o.Status == OfferStatus.Accepted)
            .OrderByDescending(o => o.Version)
            .FirstOrDefaultAsync(cancellationToken);

        if (offer is null)
            return Result.Failure<Guid>(Error.Conflict("Application.NoAcceptedOffer", "This application has no accepted offer to hire against."));

        var checks = await dbContext.PreEmploymentChecks.AsNoTracking()
            .Where(c => c.ApplicationId == application.Id)
            .ToListAsync(cancellationToken);

        if (checks.Count > 0 && checks.Any(c => !c.IsClearedForHire))
            return Result.Failure<Guid>(Error.Conflict("Application.PreEmploymentChecksIncomplete", "All pre-employment checks must be cleared before hiring."));

        var candidateRepository = unitOfWork.Repository<Candidate>();
        var candidate = await candidateRepository.GetByIdAsync(application.CandidateId, cancellationToken);

        if (candidate is null)
            return Result.Failure<Guid>(Error.NotFound("Candidate.NotFound", $"Candidate '{application.CandidateId}' was not found."));

        if (candidate.Gender is null || candidate.DateOfBirth is null)
            return Result.Failure<Guid>(Error.Validation("Candidate.IncompleteProfile", "The candidate's gender and date of birth must be recorded before hiring."));

        var employeeNumber = request.EmployeeNumber.Trim().ToUpperInvariant();
        var employeeRepository = unitOfWork.Repository<Employee>();

        var existingByNumber = await employeeRepository.FirstOrDefaultAsync(new EmployeeByNumberSpec(employeeNumber), cancellationToken);

        if (existingByNumber is not null)
            return Result.Failure<Guid>(Error.Conflict("Employee.NumberTaken", $"Employee number '{employeeNumber}' is already in use."));

        if (!string.IsNullOrWhiteSpace(candidate.NationalId))
        {
            var nationalIdTaken = await dbContext.Employees.AsNoTracking().AnyAsync(e => e.NationalId == candidate.NationalId, cancellationToken);

            if (nationalIdTaken)
                return Result.Failure<Guid>(Error.Conflict("Employee.NationalIdTaken", "An employee with this national ID already exists."));
        }

        var positionRepository = unitOfWork.Repository<Position>();
        var position = await positionRepository.GetByIdAsync(offer.PositionId, cancellationToken);

        if (position is null)
            return Result.Failure<Guid>(Error.Validation("Employee.InvalidPosition", "The offered position no longer exists."));

        if (position.Status is not PositionStatus.Vacant)
            return Result.Failure<Guid>(Error.Conflict("Employee.PositionNotVacant", "The offered position is no longer vacant."));

        var employee = Employee.Create(
            request.EmployeeNumber,
            candidate.Name,
            candidate.Gender.Value,
            candidate.DateOfBirth.Value,
            request.HireDate,
            request.EmployeeType,
            offer.PositionId,
            request.Fte,
            request.ManagerId,
            nationality: candidate.Nationality,
            nationalId: candidate.NationalId,
            passportNumber: candidate.PassportNumber,
            phoneNumber: candidate.Phone,
            personalEmail: candidate.Email);

        await employeeRepository.AddAsync(employee, cancellationToken);

        position.MarkFilled();
        positionRepository.Update(position);

        var assignment = EmploymentAssignment.Open(
            employee.Id, offer.PositionId, request.ManagerId, request.Fte, request.HireDate, "Hire");

        await unitOfWork.Repository<EmploymentAssignment>().AddAsync(assignment, cancellationToken);

        var now = dateTimeProvider.UtcNow;
        var fromStage = application.Stage;

        application.MarkHired(employee.Id, now);
        applicationRepository.Update(application);

        var history = ApplicationStageHistory.Create(application.Id, fromStage, ApplicationStage.Hired, now, currentUser.Username, "Hired");
        await unitOfWork.Repository<ApplicationStageHistory>().AddAsync(history, cancellationToken);

        var requisitionRepository = unitOfWork.Repository<RecruitmentRequisition>();
        var requisition = await requisitionRepository.GetByIdAsync(application.RequisitionId, cancellationToken);

        if (requisition is not null && requisition.Status is RequisitionStatus.Published or RequisitionStatus.OnHold)
        {
            requisition.RecordFill(now);
            requisitionRepository.Update(requisition);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(employee.Id);
    }
}
