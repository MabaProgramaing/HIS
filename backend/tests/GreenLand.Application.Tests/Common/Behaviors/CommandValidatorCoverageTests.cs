using System.Reflection;
using FluentValidation;
using GreenLand.Application.Common.Messaging;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Every command that takes free text has a validator, or is listed as a known gap with a reason (HIS-238).
///
/// <para>
/// <b>Why the pipeline cannot notice.</b> <c>ValidationBehavior&lt;TRequest, TResponse&gt;</c> takes an
/// <c>IEnumerable&lt;IValidator&lt;TRequest&gt;&gt;</c> and runs what it is given — and <b>an empty collection
/// is a pass</b>. Nothing is mis-wired: <c>AddValidatorsFromAssembly</c> registers all 793 validators that
/// exist. So "validated" is a property of whether somebody remembered to write one, and nothing reported the
/// ones nobody remembered.
/// </para>
///
/// <para>
/// <b>What it cost.</b> The domain guards its own inputs and throws <c>ArgumentException</c> when they are
/// blank — 1,993 of those in the domain, 667 guarding <c>IsNullOrWhiteSpace</c>. Until HIS-238 added an
/// <c>ArgumentException</c> arm to <c>GlobalExceptionHandler</c>, every reachable one came back as <b>500,
/// "An unexpected error occurred."</b>, logged as an unhandled server fault. The traced case was a blank
/// amendment on a <b>discharge summary</b>. That arm is the funnel; this test is what stops the population
/// growing behind it.
/// </para>
///
/// <para>
/// <b>The population is derived, never listed</b> — a hand-kept count is what made a single-line
/// <c>grep ': ICommand&lt;'</c> report 439 where a continuation-line-aware pass finds over a thousand, the same
/// 61 % undercount that made HIS-237's source block say 26 where there were 35. Reflection has no such blind
/// spot, and <see cref="ThePopulationIsDerived_AndIsReported"/> prints the figures so a reader can see the
/// shape rather than take it on trust.
/// </para>
///
/// <para>
/// <b>THE KNOWN-GAP LIST IS THE DELIVERABLE, and it is CLOSED.</b> It names the commands that were in the gap
/// when HIS-238 measured it, so <b>a command added tomorrow is not covered by it and fails this test</b>. That
/// is the whole mechanism: an auto-generated list derived from the gap itself would be vacuously green and
/// would absorb every future offender silently. Entries come off the list by having a validator written, and
/// <see cref="NoKnownGapNamesACommandThatNoLongerQualifies"/> forces the deletion so the number can only go
/// down.
/// </para>
///
/// <para>
/// <b>The gap splits into two kinds, and the split is measured rather than asserted.</b> Of the 124 commands,
/// <b>41 declare a REQUIRED (non-nullable) string</b> — those are the traced defect's shape, where a blank
/// reaches a domain guard that was written to refuse it. The other <b>83 declare only OPTIONAL (nullable)
/// strings</b>, where a blank or absent value is legitimate by design and <c>NotEmpty</c> is not the missing
/// check. Both are listed, because both would benefit from length bounds, but they are not the same debt and
/// the list says so.
/// </para>
/// </summary>
public class CommandValidatorCoverageTests(ITestOutputHelper output)
{
    /// <summary>
    /// Commands with a REQUIRED string parameter and no validator — the traced defect's exact shape: a blank
    /// reaches a domain guard written to refuse it. Each now answers 400 through the
    /// <c>ArgumentException</c> arm instead of 500, but without the field name a validator would have named.
    /// <b>Writing the validator is the fix; deleting the entry is how it is recorded.</b>
    /// </summary>
    private static readonly string[] KnownGapWithRequiredText =
    [
        "AdjustLeaveBalanceCommand",
        "CancelAdmissionCommand",
        "CancelPayrollRunCommand",
        "CaptureInvoiceReferenceCommand",
        "CreateHrRequestTypeCommand",
        "CreateLeaveTypeCommand",
        "CreateLogicalKitCommand",
        "CreatePayrollRunCommand",
        "CreateProcedureTemplateCommand",
        "CreateWorkforcePlanningScenarioCommand",
        "FinalizePathologyReportCommand",
        "IngestRfidReadsCommand",
        "MarkPickLineUnavailableCommand",
        "PlaceLegalHoldCommand",
        "RecordImagingReportCommand",
        "RecordPatientConsumptionCommand",
        "RecordPharmacyDispenseConsumptionCommand",
        "RecordUnfulfilledQuantityCommand",
        "RefreshAccessTokenCommand",
        "RegisterRfidTagCommand",
        "RejectLeaveRequestCommand",
        "RejectPayrollBankPaymentLineCommand",
        "RejectPayrollRunCommand",
        "ReturnDischargeSummaryForChangesCommand",
        "ReversePatientConsumptionCommand",
        "ReversePayrollRunCommand",
        "SetDecisionSupportRuleActiveCommand",
        "SetMyNotificationPreferenceCommand",
        "UpdateDiagnosisDefinitionCommand",
        "UpdateHrRequestTypeCommand",
        "UpdateLabTestDefinitionCommand",
        "UpdateLeaveTypeCommand",
        "UpdateMedicationDefinitionCommand",
        "UpdateProcedureDefinitionCommand",
        "UpdateRadiologyStudyDefinitionCommand",
        "UpdateWorkflowTemplateDraftCommand",
        "UpdateWorkforcePlanningScenarioCommand",
        "UploadCandidateDocumentCommand",
        "UploadPolicyDocumentCommand",
        "VerifyMfaCommand",
        "VoidPayslipCommand",
    ];

    /// <summary>
    /// Commands whose only string parameters are OPTIONAL (nullable) and which have no validator. A blank or
    /// absent value is legitimate here, so emptiness is not the missing check — what these lack is a length
    /// bound, which matters because most of the columns behind them are bounded and would throw at the
    /// database instead. Lower priority than the list above, and listed so the distinction is on the record.
    /// </summary>
    private static readonly string[] KnownGapWithOptionalTextOnly =
    [
        "AccountForCaseLineCommand",
        "AcknowledgeResignationRequestCommand",
        "AddKitComponentCommand",
        "AddProcedureBomLineCommand",
        "AddProcedureTemplateVersionCommand",
        "AmendFormularyEntryCommand",
        "AmendRfqCommand",
        "ApproveExpenseClaimCommand",
        "ApproveInsuranceEnrollmentCommand",
        "ApproveLeaveRequestCommand",
        "ApprovePayrollRunCommand",
        "ApproveShiftSwapRequestCommand",
        "AwardQuotationLinesCommand",
        "BeginAnaesthesiaCommand",
        "BreakKitSealCommand",
        "CancelBenefitEnrollmentCommand",
        "CancelCompensationChangeRequestCommand",
        "CancelCustomerCreditNoteCommand",
        "CancelExpenseClaimCommand",
        "CancelLeaveRequestCommand",
        "CancelSupplierDebitNoteCommand",
        "CloseCarePlanCommand",
        "CloseDepartmentRequisitionCommand",
        "ClosePurchaseOrderCommand",
        "CloseRecallCommand",
        "ConfirmFloorStockReceiptCommand",
        "ConfirmPickCommand",
        "ConvertReservationToIssueCommand",
        "CorrectLaboratoryResultCommand",
        "CreateDepartmentRequisitionCommand",
        "CreateGoodsReceiptFromAsnCommand",
        "CreateInventoryAdjustmentCommand",
        "CreateLeaveRequestCommand",
        "CreatePickingStrategyPolicyCommand",
        "CreateResignationRequestCommand",
        "CreateStockReservationCommand",
        "CreateStockTransferCommand",
        "CreateSupplierReturnCommand",
        "CreateSystemJournalEntryCommand",
        "DecideSubstitutionAcknowledgementCommand",
        "DeclineOfferCommand",
        "EscalateAbsenceCommand",
        "EssClaimOpenShiftCommand",
        "HoldForDestructionCommand",
        "MarkAllNotificationsReadCommand",
        "MarkDispenseDeliveredCommand",
        "OpenCaseSupplyCommand",
        "OpenDestructionBatchCommand",
        "ReassignRosterEntryCommand",
        "ReclassifyAbsenceCommand",
        "RecordAdministrationGivenCommand",
        "RecordLaborObservationCommand",
        "RecordPurchaseRequisitionApprovalOutcomeCommand",
        "RecordQualityInspectionCommand",
        "RejectApplicationCommand",
        "RejectPrivilegeRequestCommand",
        "RejectRequisitionCommand",
        "RejectResignationRequestCommand",
        "RejectShiftSwapRequestCommand",
        "ReleasePreparationCommand",
        "ReleaseQuarantinedStockCommand",
        "RemoveRosterEntryCommand",
        "RequestSubstitutionAcknowledgementCommand",
        "ResolveTransferDiscrepancyCommand",
        "ReturnCompensationChangeRequestForModificationCommand",
        "ReverseJournalEntryCommand",
        "ReviewBreakGlassAccessCommand",
        "ReviewPatientMergeCommand",
        "SavePatientLeafletVersionCommand",
        "SetCandidateBlacklistedCommand",
        "SetFormularyAgendaItemStatusCommand",
        "SetPurchaseOrderTermsCommand",
        "StartCredentialVerificationCommand",
        "TerminateBenefitEnrollmentCommand",
        "TerminateContractCommand",
        "TerminateInsuranceEnrollmentCommand",
        "UpdateEmployeeBankingInfoCommand",
        "UpdateOppeMetricsCommand",
        "UpdatePickingStrategyPolicyCommand",
        "UpdatePurchaseRequisitionDraftCommand",
        "UpdateShortageCommand",
        "UpdateSupplierItemCommand",
        "WithdrawOfferCommand",
    ];

    private static readonly HashSet<string> KnownGap =
        [.. KnownGapWithRequiredText, .. KnownGapWithOptionalTextOnly];

    private static readonly Assembly ApplicationAssembly = typeof(ISelfScopedRequest).Assembly;

    private static ParameterInfo[] PrimaryParameters(Type type) =>
        type.GetConstructors()
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault()
            ?.GetParameters()
        ?? [];

    private static List<Type> Commands() =>
        [.. ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetInterfaces().Any(i =>
                i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>)))
            .OrderBy(t => t.Name, StringComparer.Ordinal)];

    /// <summary>The request types a registered validator exists for, found as the DI registration finds them.</summary>
    private static HashSet<Type> ValidatedRequestTypes() =>
        [.. ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(i => i.GetGenericArguments()[0])];

    private static List<Type> CommandsWithFreeTextAndNoValidator()
    {
        var validated = ValidatedRequestTypes();

        return [.. Commands()
            .Where(c => !validated.Contains(c))
            .Where(c => PrimaryParameters(c).Any(p => p.ParameterType == typeof(string)))];
    }

    [Fact]
    public void ThePopulationIsDerived_AndIsReported()
    {
        var commands = Commands();
        var validated = ValidatedRequestTypes();
        var gap = CommandsWithFreeTextAndNoValidator();

        output.WriteLine($"ICommand<> implementations:             {commands.Count}");
        output.WriteLine($"  with no registered IValidator<T>:    {commands.Count(c => !validated.Contains(c))}");
        output.WriteLine($"  of those, declaring a string:        {gap.Count}");
        output.WriteLine($"registered IValidator<T> types:        {validated.Count}");
        output.WriteLine($"known gap listed (required text):      {KnownGapWithRequiredText.Length}");
        output.WriteLine($"known gap listed (optional text only): {KnownGapWithOptionalTextOnly.Length}");

        // The floors. A reflection query that stopped matching would pass every check below it, which is the
        // one way a derived population can still lie (HIS-232's lesson, applied here).
        Assert.True(commands.Count > 500, $"Only {commands.Count} commands found; the reflection query has probably stopped matching.");
        Assert.True(validated.Count > 500, $"Only {validated.Count} validators found; the reflection query has probably stopped matching.");
    }

    [Fact]
    public void EveryCommandWithFreeTextHasAValidator_OrIsAListedKnownGap()
    {
        var unlisted = CommandsWithFreeTextAndNoValidator()
            .Select(c => c.Name)
            .Where(name => !KnownGap.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unlisted.Count == 0,
            $"{unlisted.Count} command(s) take free text and have no registered validator, and are not in the "
            + "HIS-238 known-gap list -- so they are NEW. Write the validator. A blank string on one of these "
            + "reaches the domain guard and now returns 400 rather than 500, which is correct but generic: it "
            + "loses the field name a validator would have named, and it relies on a guard existing at all. "
            + $"Do not add to the known-gap list; it is closed at the HIS-238 measurement: {string.Join(", ", unlisted)}");
    }

    [Fact]
    public void NoKnownGapNamesACommandThatNoLongerQualifies()
    {
        // The anti-rot half, and the half that makes the number able to fall. An entry for a command that has
        // since gained a validator, lost its strings or been deleted makes the debt look larger than it is and
        // hides the progress.
        var stillInTheGap = CommandsWithFreeTextAndNoValidator()
            .Select(c => c.Name)
            .ToHashSet(StringComparer.Ordinal);

        var stale = KnownGap.Where(name => !stillInTheGap.Contains(name)).OrderBy(n => n, StringComparer.Ordinal).ToList();

        Assert.True(
            stale.Count == 0,
            "These known-gap entries no longer name a command that takes free text without a validator -- the "
            + $"validator was written or the command changed, so delete the entries: {string.Join(", ", stale)}");
    }

    [Fact]
    public void TheTracedCommandIsFixed_AndIsNotOnTheList()
    {
        // AmendDischargeSummaryCommand is the one HIS-238 traced end to end: no validator, a blank Amendment
        // reaching DischargeSummary.Amend, ArgumentException, and a 500 reading "An unexpected error occurred."
        // It now has a validator, so it must NOT be in the gap -- this is the one entry whose absence is the
        // point rather than an accident.
        var amend = Commands().Single(c => c.Name == "AmendDischargeSummaryCommand");

        Assert.Contains(amend, ValidatedRequestTypes());
        Assert.DoesNotContain("AmendDischargeSummaryCommand", KnownGap);
    }
}
