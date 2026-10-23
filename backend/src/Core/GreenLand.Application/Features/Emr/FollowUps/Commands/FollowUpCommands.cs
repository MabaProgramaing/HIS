using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.FollowUps.Commands;

public sealed record CreateFollowUpCommand(
    Guid PatientId,
    string? Specialty,
    DateOnly RecommendedDate,
    Guid? SpecialtyItemId = null,
    Guid? EncounterId = null,
    Guid? ResponsibleProviderId = null,
    string? Reason = null,
    string? Instructions = null,
    // Standardized outcome measures to take at the follow-up (OutcomeInstruments codes, e.g. BERG, TUG).
    IReadOnlyList<string>? RequiredOutcomeInstruments = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:write";
}

/// <summary>Links an appointment already booked for the patient to the follow-up it fulfils.</summary>
public sealed record LinkFollowUpAppointmentCommand(Guid FollowUpId, Guid AppointmentId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:write";
}

/// <summary>Replaces the outcome measures an open follow-up asks for; an empty list asks for none.</summary>
public sealed record SetFollowUpOutcomeMeasuresCommand(Guid FollowUpId, IReadOnlyList<string> InstrumentCodes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:write";
}

public sealed record CompleteFollowUpCommand(Guid FollowUpId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:write";
}

public sealed record CancelFollowUpCommand(Guid FollowUpId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:follow-ups:write";
}
