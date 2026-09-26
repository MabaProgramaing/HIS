using System.Linq.Expressions;
using FluentValidation;

namespace GreenLand.Application.Features.Shared.WebAuthn;

/// <summary>
/// The ceremony-payload checks shared by the two complete-ceremony validators (HIS-184), in the shape
/// HIS-163 established for <c>ConditionJson</c>: the rule is not written here, the reader is asked.
///
/// <para>
/// Both commands carried the same single <c>.NotEmpty()</c> over a browser-supplied JSON blob, so fixing one
/// and not the other would leave the same hole one endpoint along — which is the reason HIS-163 shared its
/// rules between create and update rather than writing them twice.
/// </para>
/// </summary>
internal static class WebAuthnJsonRules
{
    internal static void AddAssertionResponseRules<TCommand>(
        this AbstractValidator<TCommand> validator,
        Expression<Func<TCommand, string>> assertionResponseJson,
        string propertyName)
    {
        validator.RuleFor(assertionResponseJson).NotEmpty()
            .Custom((json, context) =>
            {
                if (string.IsNullOrWhiteSpace(json))
                    return;

                if (!WebAuthnResponseReader.TryReadAssertion(json, out _, out var error))
                    context.AddFailure(propertyName, error!);
            });
    }

    internal static void AddAttestationResponseRules<TCommand>(
        this AbstractValidator<TCommand> validator,
        Expression<Func<TCommand, string>> attestationResponseJson,
        string propertyName)
    {
        validator.RuleFor(attestationResponseJson).NotEmpty()
            .Custom((json, context) =>
            {
                if (string.IsNullOrWhiteSpace(json))
                    return;

                if (!WebAuthnResponseReader.TryReadAttestation(json, out var error))
                    context.AddFailure(propertyName, error!);
            });
    }
}
