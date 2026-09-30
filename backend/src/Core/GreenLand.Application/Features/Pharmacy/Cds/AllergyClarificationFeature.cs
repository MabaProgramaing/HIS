using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Cds;

public sealed record AllergyClarificationDto(
    Guid Id,
    Guid PharmacyOrderId,
    Guid? RelatedAllergyId,
    string? Allergen,
    string Question,
    ClarificationStatus Status,
    string? Response,
    DateTimeOffset RaisedAt,
    Guid RaisedByUserId,
    string RaisedByName,
    DateTimeOffset? RespondedAt,
    string? RespondedByName);

/// <summary>
/// Asks the prescriber to confirm or correct a recorded allergy (spec §19; HIS-087).
///
/// Pharmacy does not edit the allergy: the EMR owns the record, and a pharmacist who silently
/// "corrects" an allergy has removed a clinician's documented observation without their knowledge.
/// What pharmacy can do is ask, on the order, through the clarification channel that already tracks
/// the answer — and link the question to the allergy row so the answer lands somewhere specific.
///
/// The question is composed from the allergy's own fields rather than typed, so the prescriber is
/// asked about a named allergen and reaction rather than "please check the allergies".
/// </summary>
public sealed record RequestAllergyClarificationCommand(
    Guid PharmacyOrderId,
    Guid AllergyId,
    string? Question = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:verification:perform";

    public string EntityName => "PrescriberClarification";

    public string? EntityId => PharmacyOrderId.ToString();

    public string? Summary => "Allergy clarification requested from the prescriber";
}

public sealed class RequestAllergyClarificationCommandValidator : AbstractValidator<RequestAllergyClarificationCommand>
{
    public RequestAllergyClarificationCommandValidator()
    {
        RuleFor(x => x.PharmacyOrderId).NotEmpty();
        RuleFor(x => x.AllergyId).NotEmpty();
        RuleFor(x => x.Question).MaximumLength(2000);
    }
}

public sealed class RequestAllergyClarificationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RequestAllergyClarificationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        RequestAllergyClarificationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId && o.IsCurrentVersion, cancellationToken);

        if (order is null)
        {
            return Result.Failure<Guid>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist, or is not the current version."));
        }

        var allergy = await dbContext.Allergies.AsNoTracking()
            .Where(a => a.Id == request.AllergyId)
            .Select(a => new { a.Id, a.PatientId, a.Allergen, a.ReactionDescription, a.Severity })
            .FirstOrDefaultAsync(cancellationToken);

        if (allergy is null)
            return Result.Failure<Guid>(Error.NotFound("Allergy.NotFound", "The requested allergy record does not exist."));

        // An allergy belonging to somebody else is not a clarification, it is a mix-up.
        if (allergy.PatientId != order.PatientId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Allergy.WrongPatient", "That allergy record belongs to a different patient."));
        }

        var open = await dbContext.PrescriberClarifications.AsNoTracking()
            .AnyAsync(
                c => c.PharmacyOrderId == order.Id
                     && c.RelatedAllergyId == allergy.Id
                     && c.Status == ClarificationStatus.Open,
                cancellationToken);

        if (open)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Clarification.AlreadyOpen", "This allergy already has an unanswered clarification on this order."));
        }

        var question = string.IsNullOrWhiteSpace(request.Question)
            ? BuildQuestion(allergy.Allergen, allergy.ReactionDescription, allergy.Severity, order.MedicationDisplay)
            : request.Question.Trim();

        PrescriberClarification clarification;

        try
        {
            clarification = PrescriberClarification.Create(
                order.Id, order.OrderVersion, VerificationIssueType.Allergy, question, pharmacistId, clock.UtcNow);

            clarification.AboutAllergy(allergy.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Clarification.Invalid", ex.Message));
        }

        dbContext.PrescriberClarifications.Add(clarification);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(clarification.Id);
    }

    /// <summary>
    /// The question, composed from what is on the record. Naming the allergen, the reaction and the
    /// medicine is the difference between a prescriber answering in seconds and one opening three
    /// screens to work out what was being asked.
    /// </summary>
    private static string BuildQuestion(string allergen, string? reaction, AllergySeverity severity, string medication) =>
        $"This patient's record lists an allergy to {allergen}"
        + (string.IsNullOrWhiteSpace(reaction) ? string.Empty : $" (reaction: {reaction.Trim()})")
        + $", severity {severity}. {medication} has been ordered. "
        + "Please confirm the allergy is accurate and still applies, or correct it in the clinical record.";
}

/// <summary>The allergy clarifications raised on one order, and where each has got to (spec §19).</summary>
public sealed record AllergyClarificationsQuery(Guid PharmacyOrderId)
    : IQuery<Result<IReadOnlyList<AllergyClarificationDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:verification:read";
}

public sealed class AllergyClarificationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<AllergyClarificationsQuery, Result<IReadOnlyList<AllergyClarificationDto>>>
{
    public async Task<Result<IReadOnlyList<AllergyClarificationDto>>> Handle(
        AllergyClarificationsQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.PrescriberClarifications.AsNoTracking()
            .Where(c => c.PharmacyOrderId == request.PharmacyOrderId && c.RelatedAllergyId != null)
            .Select(c => new
            {
                Clarification = c,
                Allergen = dbContext.Allergies.Where(a => a.Id == c.RelatedAllergyId).Select(a => a.Allergen).FirstOrDefault(),
                RaisedByName = dbContext.AppUsers.Where(u => u.Id == c.RaisedByUserId)
                    .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
                RespondedByName = c.RespondedByUserId == null
                    ? null
                    : dbContext.AppUsers.Where(u => u.Id == c.RespondedByUserId)
                        .Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AllergyClarificationDto>>(rows
            .OrderByDescending(r => r.Clarification.RaisedAt)
            .Select(r => new AllergyClarificationDto(
                r.Clarification.Id,
                r.Clarification.PharmacyOrderId,
                r.Clarification.RelatedAllergyId,
                r.Allergen,
                r.Clarification.Question,
                r.Clarification.Status,
                r.Clarification.Response,
                r.Clarification.RaisedAt,
                r.Clarification.RaisedByUserId,
                r.RaisedByName ?? string.Empty,
                r.Clarification.RespondedAt,
                r.RespondedByName))
            .ToList());
    }
}
