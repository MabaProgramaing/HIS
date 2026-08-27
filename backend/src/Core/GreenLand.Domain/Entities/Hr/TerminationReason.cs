namespace GreenLand.Domain.Entities.Hr;

/// <summary>The exhaustive termination-reason list spec §97 requires Offboarding to support.</summary>
public enum TerminationReason
{
    Resignation = 1,
    Retirement = 2,
    ContractExpiration = 3,
    EmployerTermination = 4,
    Death = 5,
    EndOfTraining = 6,
    EndOfSecondment = 7
}
