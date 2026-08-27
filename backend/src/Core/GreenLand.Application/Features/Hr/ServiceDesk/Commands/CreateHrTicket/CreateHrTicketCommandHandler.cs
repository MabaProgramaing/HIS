using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;

/// <summary>
/// SLA (<see cref="HrTicket.DueBy"/>) is a documented, transparent rule -- not configurable, matching
/// this codebase's existing stance on computed-not-configurable heuristics (e.g. Predictive Analytics).
/// Base days-to-due by priority: Urgent=1, High=2, Normal=5, Low=10. Two category overrides on top of
/// that baseline: routine certificate/admin requests (Employment/Salary Certificate, Bank Change) are
/// capped at 3 days regardless of the chosen priority -- these are quick standard asks -- and Complaints
/// are capped at 2 days, since a complaint should never sit on a "Low" priority pick.
/// </summary>
public sealed class CreateHrTicketCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreateHrTicketCommand, Result<Guid>>
{
    private static readonly Dictionary<TicketPriority, int> BaseSlaDays = new()
    {
        [TicketPriority.Urgent] = 1,
        [TicketPriority.High] = 2,
        [TicketPriority.Normal] = 5,
        [TicketPriority.Low] = 10
    };

    public async Task<Result<Guid>> Handle(CreateHrTicketCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var dueBy = today.AddDays(ComputeSlaDays(request.Priority, request.Category));

        var sequence = await dbContext.HrTickets.IgnoreQueryFilters().CountAsync(cancellationToken) + 1;
        var ticketNumber = $"TCK-{sequence:D6}";

        var ticket = HrTicket.Create(
            ticketNumber, request.EmployeeId, request.Category, request.Priority, request.Subject, request.Description, dueBy);

        await unitOfWork.Repository<HrTicket>().AddAsync(ticket, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(ticket.Id);
    }

    private static int ComputeSlaDays(TicketPriority priority, TicketCategory category)
    {
        var days = BaseSlaDays[priority];

        if (category is TicketCategory.EmploymentCertificate or TicketCategory.SalaryCertificate or TicketCategory.BankChange)
            days = Math.Min(days, 3);

        if (category == TicketCategory.Complaint)
            days = Math.Min(days, 2);

        return days;
    }
}
