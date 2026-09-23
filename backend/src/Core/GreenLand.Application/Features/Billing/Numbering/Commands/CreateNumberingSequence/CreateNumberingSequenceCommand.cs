using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Numbering.Commands.CreateNumberingSequence;

/// <summary>Pre-configures a fiscal year's own numbering sequence for one document type, before its
/// first document is ever created -- optional, since <c>DocumentNumberGenerator</c> lazily creates
/// one with sensible defaults ("INV"/"PINV", 6-digit padding, starting at 1) the first time it's
/// needed. Lets an administrator pick a different prefix/padding/starting value up front instead.</summary>
public sealed record CreateNumberingSequenceCommand(
    NumberingDocumentType DocumentType, Guid FiscalYearId, string Prefix, int Padding, int StartingValue)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:numbering-sequences:write";
}
