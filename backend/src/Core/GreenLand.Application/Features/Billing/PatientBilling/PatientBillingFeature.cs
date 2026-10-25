using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.Insurance;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PatientBilling;

public static class PatientBillingPermissions
{
    public const string ManageServices = "billing:services:manage";

    public const string Read = "billing:patient-charges:read";

    public const string Write = "billing:patient-charges:write";
}

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record BillableServiceDto(
    Guid Id, string Code, string NameEn, string? NameAr, string Category, decimal Price,
    Guid? DepartmentItemId, string? Department, Guid? RevenueAccountId, bool IsActive,
    string? OrderableKind = null, Guid? OrderableDefinitionId = null, string? Orderable = null);

public sealed record PatientChargeDto(
    Guid Id, Guid? BillableServiceId, string ServiceCode, string Description, string? DescriptionAr, string Category,
    decimal Quantity, decimal UnitPrice, decimal Amount, string Status, Guid? EncounterId, Guid? AppointmentId,
    DateTimeOffset ChargedAt, Guid? SalesInvoiceId, string? InvoiceNumber, string? VoidReason, bool Automatic,
    Guid? ClinicalOrderId = null, decimal InsurerShare = 0, decimal PatientShare = 0, decimal CopayAmount = 0,
    string? ApprovalNumber = null, bool NeedsApproval = false, string? ClaimStatus = null, decimal ClaimRejectedAmount = 0,
    string? ClaimRejectionReason = null, Guid? InventoryItemId = null, bool IsPriced = true,
    decimal CreditDueQuantity = 0, decimal CreditedQuantity = 0);

public sealed record PatientInvoiceDto(
    Guid Id, string Number, DateOnly InvoiceDate, string Status, decimal Amount, decimal AmountPaid, decimal Balance, string? CurrencyCode);

public sealed record CashAccountDto(Guid Id, string Code, string Name);

/// <summary>Everything the chart's Billing tab shows, plus whether billing is set up enough to invoice today.</summary>
public sealed record PatientBillingDto(
    Guid PatientId,
    Guid? CustomerId,
    IReadOnlyList<PatientChargeDto> Charges,
    IReadOnlyList<PatientInvoiceDto> Invoices,
    decimal PendingAmount,
    decimal OutstandingBalance,
    bool HasOpenFiscalPeriod,
    IReadOnlyList<CashAccountDto> CashAccounts,
    PatientInsuranceDto? Insurance = null,
    decimal PendingInsurerAmount = 0);

/// <summary>
/// The patient's invoice for their share (null when the insurer covers every selected charge in full) and
/// the insurer shares now waiting to be claimed.
/// </summary>
public sealed record PatientInvoiceResultDto(
    Guid? InvoiceId, string? Number, decimal Amount, bool Posted, string? NotPostedReason, decimal InsurerAmount = 0);

// --- requests -------------------------------------------------------------------------------------

public sealed record ListBillableServicesQuery(string? Search = null, BillableServiceCategory? Category = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<BillableServiceDto>>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Read;
}

public sealed record CreateBillableServiceCommand(
    string Code, string NameEn, string? NameAr, BillableServiceCategory Category, decimal Price,
    Guid? DepartmentItemId = null, Guid? RevenueAccountId = null,
    BillableOrderableKind? OrderableKind = null, Guid? OrderableDefinitionId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IBillableServiceFields
{
    public string PermissionCode => PatientBillingPermissions.ManageServices;
}

public sealed record UpdateBillableServiceCommand(
    Guid Id, string NameEn, string? NameAr, BillableServiceCategory Category, decimal Price,
    Guid? DepartmentItemId = null, Guid? RevenueAccountId = null,
    BillableOrderableKind? OrderableKind = null, Guid? OrderableDefinitionId = null)
    : ICommand<Result>, IRequirePermission, IBillableServiceFields
{
    public string PermissionCode => PatientBillingPermissions.ManageServices;
}

public sealed record SetBillableServiceActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.ManageServices;
}

public sealed record GetPatientBillingQuery(Guid PatientId) : IQuery<Result<PatientBillingDto>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Read;
}

/// <summary>A charge added by hand (a procedure, a dressing) -- optionally against one of the patient's visits.</summary>
public sealed record AddPatientChargeCommand(Guid PatientId, Guid BillableServiceId, decimal Quantity = 1, Guid? EncounterId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

public sealed record VoidPatientChargeCommand(Guid Id, Guid ReasonItemId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

/// <summary>
/// Puts pending charges on one sales invoice for the patient (opening their billing account the first time),
/// then posts it when <paramref name="Post"/> is set and the user may post. The invoice is an ordinary
/// sales invoice: accounts, numbering, discounts and posting all follow the billing module's own rules.
/// </summary>
public sealed record InvoicePatientChargesCommand(Guid PatientId, IReadOnlyList<Guid> ChargeIds, bool Post = true)
    : ICommand<Result<PatientInvoiceResultDto>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

/// <summary>Cash (or card) taken at the desk against one of the patient's posted invoices.</summary>
public sealed record RecordPatientPaymentCommand(Guid PatientId, Guid SalesInvoiceId, decimal Amount, Guid CashAccountId, string? Reference = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

public interface IBillableServiceFields
{
    string NameEn { get; }

    string? NameAr { get; }

    BillableServiceCategory Category { get; }

    decimal Price { get; }

    Guid? DepartmentItemId { get; }

    BillableOrderableKind? OrderableKind { get; }

    Guid? OrderableDefinitionId { get; }

    /// <summary>The orderable the service is charged for, when both halves are given.</summary>
    BillableOrderable? Orderable => OrderableKind is { } kind && OrderableDefinitionId is { } id ? new BillableOrderable(kind, id) : null;
}

public sealed class BillableServiceFieldsValidator : AbstractValidator<IBillableServiceFields>
{
    public BillableServiceFieldsValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(BillableService.MaxNameLength);
        RuleFor(x => x.NameAr).MaximumLength(BillableService.MaxNameLength);
        RuleFor(x => x.Category).IsInEnum()
            .NotEqual(BillableServiceCategory.Pharmacy).WithMessage("Medication is charged from the pharmacy's dispensed items, not as a service.");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.DepartmentItemId).Null()
            .When(x => x.Category != BillableServiceCategory.Consultation)
            .WithMessage("Only a consultation fee is tied to a department.");
        RuleFor(x => x.OrderableKind).IsInEnum().When(x => x.OrderableKind.HasValue);
        RuleFor(x => x.OrderableDefinitionId).NotNull().NotEqual(Guid.Empty).When(x => x.OrderableKind.HasValue)
            .WithMessage("Choose the test, study or procedure this service is charged for.");
        RuleFor(x => x.OrderableKind).NotNull().When(x => x.OrderableDefinitionId.HasValue);
        RuleFor(x => x.Category)
            .Must((x, category) => x.Orderable is not { } orderable || orderable.Category == category)
            .WithMessage("A lab test is charged as Laboratory, an imaging study as Imaging and a procedure as Procedure.");
    }
}

public sealed class CreateBillableServiceCommandValidator : AbstractValidator<CreateBillableServiceCommand>
{
    public CreateBillableServiceCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(BillableService.MaxCodeLength).Matches("^[A-Za-z0-9._-]+$")
            .WithMessage("Use letters, digits, '.', '_' or '-' only.");
        Include(new BillableServiceFieldsValidator());
    }
}

public sealed class UpdateBillableServiceCommandValidator : AbstractValidator<UpdateBillableServiceCommand>
{
    public UpdateBillableServiceCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        Include(new BillableServiceFieldsValidator());
    }
}

public sealed class AddPatientChargeCommandValidator : AbstractValidator<AddPatientChargeCommand>
{
    public AddPatientChargeCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.BillableServiceId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(1000);
    }
}

public sealed class InvoicePatientChargesCommandValidator : AbstractValidator<InvoicePatientChargesCommand>
{
    public InvoicePatientChargesCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ChargeIds).NotEmpty().Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("A charge is listed twice.");
    }
}

public sealed class RecordPatientPaymentCommandValidator : AbstractValidator<RecordPatientPaymentCommand>
{
    public RecordPatientPaymentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.SalesInvoiceId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Reference).MaximumLength(100);
    }
}

// --- shared rules ---------------------------------------------------------------------------------

/// <summary>Charges captured where care happens, called from the clinical side in the same transaction.</summary>
public static class VisitCharges
{
    public static string ConsultationKey(Guid encounterId) => $"visit-consultation:{encounterId}";

    /// <summary>
    /// The consultation fee for a visit just opened: the department's active consultation service, if the
    /// hospital has priced one. Added to the caller's unit of work, so the visit and its charge are saved
    /// together or not at all; a department without a fee simply has nothing to charge.
    /// </summary>
    public static async Task CaptureConsultationAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Encounter encounter, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (encounter.DepartmentItemId is not { } departmentItemId)
            return;

        var service = await dbContext.BillableServices.AsNoTracking()
            .FirstOrDefaultAsync(s => s.DepartmentItemId == departmentItemId && s.IsActive
                && s.Category == BillableServiceCategory.Consultation, cancellationToken);

        if (service is null)
            return;

        await unitOfWork.Repository<PatientCharge>().AddAsync(
            PatientCharge.Capture(encounter.PatientId, service, 1, now, encounter.Id, sourceKey: ConsultationKey(encounter.Id)),
            cancellationToken);
    }

    public static string OrderKey(Guid orderId) => $"order:{orderId}";

    /// <summary>
    /// The charge for a lab, imaging or procedure order just placed: the active service priced for that
    /// test, study or procedure, if the hospital has priced one. Added to the caller's unit of work, so the
    /// order and its charge are saved together; an unpriced orderable charges nothing.
    /// </summary>
    public static async Task CaptureOrderAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ClinicalOrder order, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var services = dbContext.BillableServices.AsNoTracking().Where(s => s.IsActive);

        var service = order.LabTestDefinitionId is { } lab
            ? await services.FirstOrDefaultAsync(s => s.LabTestDefinitionId == lab, cancellationToken)
            : order.RadiologyStudyDefinitionId is { } study
                ? await services.FirstOrDefaultAsync(s => s.RadiologyStudyDefinitionId == study, cancellationToken)
                : order.ProcedureDefinitionId is { } procedure
                    ? await services.FirstOrDefaultAsync(s => s.ProcedureDefinitionId == procedure, cancellationToken)
                    : null;

        if (service is null)
            return;

        // An order placed during a visit that came from an appointment belongs to that appointment too.
        var appointmentId = await dbContext.Appointments.AsNoTracking()
            .Where(a => a.EncounterId == order.EncounterId)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        await unitOfWork.Repository<PatientCharge>().AddAsync(
            PatientCharge.Capture(order.PatientId, service, 1, now, order.EncounterId, appointmentId, OrderKey(order.Id), order.Id),
            cancellationToken);
    }

    /// <summary>
    /// An order cancelled before it was done: its charge, if not yet invoiced, is voided as "service not
    /// performed". One already on an invoice is left for billing to credit -- an invoice is a financial
    /// document and is never rewritten from the clinical side.
    /// </summary>
    public static async Task VoidForCancelledOrderAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid orderId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var charges = await dbContext.PatientCharges
            .Where(c => c.ClinicalOrderId == orderId && c.Status == PatientChargeStatus.Pending)
            .ToListAsync(cancellationToken);

        if (charges.Count == 0)
            return;

        var reason = await dbContext.ClinicalCatalogItems.AsNoTracking()
            .Join(dbContext.ClinicalCatalogs.AsNoTracking().Where(c => c.Code == "reason-charge-void"), i => i.CatalogId, c => c.Id, (i, c) => i)
            .Where(i => i.Code == "NOT-PERFORMED")
            .Select(i => new { i.Id, i.NameEn })
            .FirstOrDefaultAsync(cancellationToken);

        if (reason is null)
            return;

        foreach (var charge in charges)
        {
            charge.Void(reason.Id, reason.NameEn, now);
            unitOfWork.Repository<PatientCharge>().Update(charge);
        }
    }

    /// <summary>A visit opened for an appointment: its charges carry the appointment too.</summary>
    public static async Task LinkAppointmentAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid encounterId, Guid appointmentId, CancellationToken cancellationToken)
    {
        var charges = await dbContext.PatientCharges
            .Where(c => c.EncounterId == encounterId && c.AppointmentId == null)
            .ToListAsync(cancellationToken);

        foreach (var charge in charges)
        {
            charge.LinkAppointment(appointmentId);
            unitOfWork.Repository<PatientCharge>().Update(charge);
        }
    }

    /// <summary>An invoice was cancelled or voided: the charges on it are owed again and can be re-invoiced.</summary>
    public static async Task HandBackAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid salesInvoiceId, CancellationToken cancellationToken)
    {
        var charges = await dbContext.PatientCharges.Where(c => c.SalesInvoiceId == salesInvoiceId).ToListAsync(cancellationToken);

        foreach (var charge in charges)
        {
            charge.ReleaseFromInvoice();
            unitOfWork.Repository<PatientCharge>().Update(charge);
        }
    }

    /// <summary>The open fiscal period a document dated <paramref name="date"/> falls into, if any.</summary>
    public static Task<FiscalPeriod?> OpenPeriodAsync(IApplicationDbContext dbContext, DateOnly date, CancellationToken cancellationToken) =>
        dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.Status == FiscalPeriodStatus.Open && p.StartDate <= date && p.EndDate >= date)
            .OrderBy(p => p.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

    public static readonly Error NoOpenPeriod = Error.Validation(
        "PatientBilling.NoOpenFiscalPeriod",
        "There is no open fiscal period for today. Open one in Billing → Fiscal years before invoicing.");
}

public static class PatientInvoices
{
    /// <summary>Posted and not yet settled: what a payment can be taken against and what counts as owed.</summary>
    public static bool IsPayable(SalesInvoiceStatus status) =>
        status is SalesInvoiceStatus.Posted or SalesInvoiceStatus.PartiallyPaid;
}

// --- handlers: price list -------------------------------------------------------------------------

public sealed class ListBillableServicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBillableServicesQuery, Result<IReadOnlyList<BillableServiceDto>>>
{
    public async Task<Result<IReadOnlyList<BillableServiceDto>>> Handle(ListBillableServicesQuery request, CancellationToken cancellationToken)
    {
        var services = dbContext.BillableServices.AsNoTracking();

        if (!request.IncludeInactive)
            services = services.Where(s => s.IsActive);

        if (request.Category is { } category)
            services = services.Where(s => s.Category == category);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            services = services.Where(s => s.Code.ToLower().Contains(term) || s.NameEn.ToLower().Contains(term)
                || (s.NameAr != null && s.NameAr.Contains(term)));
        }

        var rows = await services
            .GroupJoin(dbContext.ClinicalCatalogItems.AsNoTracking(), s => s.DepartmentItemId, d => d.Id, (s, d) => new { s, d })
            .SelectMany(x => x.d.DefaultIfEmpty(), (x, d) => new { x.s, Department = d == null ? null : d.NameEn })
            .OrderBy(x => x.s.Category).ThenBy(x => x.s.Code)
            .ToListAsync(cancellationToken);

        var labIds = rows.Where(r => r.s.LabTestDefinitionId.HasValue).Select(r => r.s.LabTestDefinitionId!.Value).ToList();
        var studyIds = rows.Where(r => r.s.RadiologyStudyDefinitionId.HasValue).Select(r => r.s.RadiologyStudyDefinitionId!.Value).ToList();
        var procedureIds = rows.Where(r => r.s.ProcedureDefinitionId.HasValue).Select(r => r.s.ProcedureDefinitionId!.Value).ToList();

        var names = (await dbContext.LabTestDefinitions.AsNoTracking().Where(d => labIds.Contains(d.Id)).Select(d => new { d.Id, d.NameEn }).ToListAsync(cancellationToken))
            .Concat(await dbContext.RadiologyStudyDefinitions.AsNoTracking().Where(d => studyIds.Contains(d.Id)).Select(d => new { d.Id, d.NameEn }).ToListAsync(cancellationToken))
            .Concat(await dbContext.ProcedureDefinitions.AsNoTracking().Where(d => procedureIds.Contains(d.Id)).Select(d => new { d.Id, d.NameEn }).ToListAsync(cancellationToken))
            .ToDictionary(d => d.Id, d => d.NameEn);

        return Result.Success<IReadOnlyList<BillableServiceDto>>(
        [
            .. rows.Select(r =>
            {
                var orderable = BillableServiceRules.OrderableOf(r.s);
                return new BillableServiceDto(
                    r.s.Id, r.s.Code, r.s.NameEn, r.s.NameAr, r.s.Category.ToString(), r.s.Price,
                    r.s.DepartmentItemId, r.Department, r.s.RevenueAccountId, r.s.IsActive,
                    orderable?.Kind.ToString(), orderable?.DefinitionId,
                    orderable is null ? null : names.GetValueOrDefault(orderable.DefinitionId));
            }),
        ]);
    }
}

internal static class BillableServiceRules
{
    public static BillableOrderable? OrderableOf(BillableService service) =>
        service.LabTestDefinitionId is { } lab ? new BillableOrderable(BillableOrderableKind.LabTest, lab)
        : service.RadiologyStudyDefinitionId is { } study ? new BillableOrderable(BillableOrderableKind.ImagingStudy, study)
        : service.ProcedureDefinitionId is { } procedure ? new BillableOrderable(BillableOrderableKind.Procedure, procedure)
        : null;

    public static async Task<Error?> CheckReferencesAsync(
        IApplicationDbContext dbContext, Guid? departmentItemId, Guid? revenueAccountId, CancellationToken cancellationToken,
        BillableOrderable? orderable = null)
    {
        if (orderable is not null)
        {
            var exists = orderable.Kind switch
            {
                BillableOrderableKind.LabTest => await dbContext.LabTestDefinitions.AsNoTracking().AnyAsync(d => d.Id == orderable.DefinitionId, cancellationToken),
                BillableOrderableKind.ImagingStudy => await dbContext.RadiologyStudyDefinitions.AsNoTracking().AnyAsync(d => d.Id == orderable.DefinitionId, cancellationToken),
                _ => await dbContext.ProcedureDefinitions.AsNoTracking().AnyAsync(d => d.Id == orderable.DefinitionId, cancellationToken),
            };

            if (!exists)
                return Error.Validation("BillableService.InvalidOrderable", "The test, study or procedure does not exist.");
        }

        if (departmentItemId is { } departmentId)
        {
            var department = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, departmentId, "department", cancellationToken);
            if (department.IsFailure)
                return department.FirstError;
        }

        if (revenueAccountId is { } accountId
            && !await dbContext.Accounts.AsNoTracking().AnyAsync(a => a.Id == accountId && a.IsActive && a.IsPostingAccount, cancellationToken))
            return Error.Validation("BillableService.InvalidRevenueAccount", "The revenue account must be an active posting account.");

        return null;
    }

    public static readonly Error Duplicate = Error.Conflict(
        "BillableService.Duplicate",
        "Another service already uses this code, or this department, test, study or procedure already has an active service.");
}

public sealed class CreateBillableServiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateBillableServiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBillableServiceCommand request, CancellationToken cancellationToken)
    {
        var orderable = ((IBillableServiceFields)request).Orderable;

        if (await BillableServiceRules.CheckReferencesAsync(dbContext, request.DepartmentItemId, request.RevenueAccountId, cancellationToken, orderable) is { } error)
            return Result.Failure<Guid>(error);

        var service = BillableService.Create(
            request.Code, request.NameEn, request.NameAr, request.Category, request.Price, request.DepartmentItemId, request.RevenueAccountId, orderable);

        await unitOfWork.Repository<BillableService>().AddAsync(service, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(BillableServiceRules.Duplicate);
        }

        return Result.Success(service.Id);
    }
}

public sealed class UpdateBillableServiceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdateBillableServiceCommand, Result>
{
    public async Task<Result> Handle(UpdateBillableServiceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BillableService>();
        var service = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (service is null)
            return Result.Failure(Error.NotFound("BillableService.NotFound", $"Service '{request.Id}' was not found."));

        var orderable = ((IBillableServiceFields)request).Orderable;

        if (await BillableServiceRules.CheckReferencesAsync(dbContext, request.DepartmentItemId, request.RevenueAccountId, cancellationToken, orderable) is { } error)
            return Result.Failure(error);

        // Charges already captured keep the price they were captured at.
        service.Update(request.NameEn, request.NameAr, request.Category, request.Price, request.DepartmentItemId, request.RevenueAccountId, orderable);
        repository.Update(service);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure(BillableServiceRules.Duplicate);
        }

        return Result.Success();
    }
}

public sealed class SetBillableServiceActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetBillableServiceActiveCommand, Result>
{
    public async Task<Result> Handle(SetBillableServiceActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<BillableService>();
        var service = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (service is null)
            return Result.Failure(Error.NotFound("BillableService.NotFound", $"Service '{request.Id}' was not found."));

        if (request.IsActive)
            service.Activate();
        else
            service.Deactivate();

        repository.Update(service);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure(BillableServiceRules.Duplicate);
        }

        return Result.Success();
    }
}

// --- handlers: the patient's account --------------------------------------------------------------

public sealed class GetPatientBillingQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetPatientBillingQuery, Result<PatientBillingDto>>
{
    public async Task<Result<PatientBillingDto>> Handle(GetPatientBillingQuery request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<PatientBillingDto>(Error.NotFound("Patient.NotFound", "The patient was not found."));

        var rows = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.PatientId == request.PatientId)
            .GroupJoin(dbContext.SalesInvoices.AsNoTracking(), c => c.SalesInvoiceId, i => i.Id, (c, i) => new { c, i })
            .SelectMany(x => x.i.DefaultIfEmpty(), (x, i) => new { Charge = x.c, InvoiceNumber = i == null ? null : i.Number })
            .ToListAsync(cancellationToken);

        var codes = await PatientChargeCodes.LoadAsync(dbContext, [.. rows.Select(r => r.Charge)], cancellationToken);
        var charges = rows
            .Select(r => new { r.Charge, codes.GetValueOrDefault(r.Charge.Id)?.Code, codes.GetValueOrDefault(r.Charge.Id)?.NameAr, r.InvoiceNumber })
            .ToList();

        // Pending charges show the split they would get if invoiced now; invoiced ones show the split they got.
        var terms = await InsuranceSplitter.TermsForAsync(dbContext, request.PatientId, cancellationToken);
        var pending = charges.Select(c => c.Charge).Where(c => c.Status == PatientChargeStatus.Pending).ToList();
        var preview = await InsuranceSplitter.SplitAsync(dbContext, terms, pending, cancellationToken);

        var batchIds = charges.Where(c => c.Charge.ClaimBatchId.HasValue).Select(c => c.Charge.ClaimBatchId!.Value).Distinct().ToList();
        var batchStatuses = await dbContext.InsuranceClaimBatches.AsNoTracking()
            .Where(b => batchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Status, cancellationToken);

        var customerId = await dbContext.Customers.AsNoTracking()
            .Where(c => c.PatientId == request.PatientId)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var invoices = customerId is { } id
            ? await dbContext.SalesInvoices.AsNoTracking()
                .Where(i => i.CustomerId == id)
                .ToListAsync(cancellationToken)
            : [];

        var today = Emr.Appointments.ClinicClock.LocalDate(clock.UtcNow);
        var hasOpenPeriod = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken) is not null;

        var cashAccounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => a.IsCashAccount && a.IsActive && a.IsPostingAccount)
            .OrderBy(a => a.Code)
            .Select(a => new CashAccountDto(a.Id, a.Code, a.Name))
            .ToListAsync(cancellationToken);

        var chargeDtos = charges
            .OrderByDescending(c => c.Charge.ChargedAt)
            .Select(c =>
            {
                var charge = c.Charge;
                var insurer = charge.Status switch
                {
                    PatientChargeStatus.Pending => preview.GetValueOrDefault(charge.Id)?.InsurerShare ?? 0,
                    PatientChargeStatus.Invoiced => charge.InsurerShare,
                    _ => 0,
                };
                var copay = charge.Status == PatientChargeStatus.Pending ? preview.GetValueOrDefault(charge.Id)?.CopayAmount ?? 0 : charge.CopayAmount;

                return new PatientChargeDto(
                    charge.Id, charge.BillableServiceId, c.Code ?? string.Empty, charge.Description, c.NameAr, charge.Category.ToString(),
                    charge.Quantity, charge.UnitPrice, charge.Amount, charge.Status.ToString(), charge.EncounterId,
                    charge.AppointmentId, charge.ChargedAt, charge.SalesInvoiceId, c.InvoiceNumber, charge.VoidReason,
                    charge.SourceKey is not null, charge.ClinicalOrderId,
                    insurer, charge.Status == PatientChargeStatus.Voided ? 0 : charge.Amount - insurer, copay,
                    charge.ApprovalNumber, InsuranceSplitter.NeedsApproval(terms, charge),
                    InsuranceClaims.StatusOf(charge, charge.ClaimBatchId is { } batch ? batchStatuses.GetValueOrDefault(batch) : null),
                    charge.ClaimRejectedAmount, charge.ClaimRejectionReason, charge.InventoryItemId, charge.IsPriced,
                    charge.CreditDueQuantity, charge.CreditedQuantity);
            })
            .ToList();

        var invoiceDtos = invoices
            .OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.Number)
            .Select(i => new PatientInvoiceDto(i.Id, i.Number, i.InvoiceDate, i.Status.ToString(), i.Amount, i.AmountPaid, i.Balance, i.CurrencyCode))
            .ToList();

        var live = invoices.Where(i => PatientInvoices.IsPayable(i.Status)).ToList();

        return Result.Success(new PatientBillingDto(
            request.PatientId,
            customerId,
            chargeDtos,
            invoiceDtos,
            chargeDtos.Where(c => c.Status == nameof(PatientChargeStatus.Pending)).Sum(c => c.PatientShare),
            live.Sum(i => i.Balance),
            hasOpenPeriod,
            cashAccounts,
            await InsuranceMapping.PolicyAsync(dbContext, terms, today, cancellationToken),
            chargeDtos.Where(c => c.Status == nameof(PatientChargeStatus.Pending)).Sum(c => c.InsurerShare)));
    }
}

public sealed class AddPatientChargeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AddPatientChargeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPatientChargeCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", "The patient was not found."));

        var service = await dbContext.BillableServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.BillableServiceId, cancellationToken);

        if (service is null || !service.IsActive)
            return Result.Failure<Guid>(Error.Validation("PatientCharge.InvalidService", "The service does not exist or is not active."));

        Guid? appointmentId = null;

        if (request.EncounterId is { } encounterId)
        {
            var visitIsThePatients = await dbContext.Encounters.AsNoTracking()
                .AnyAsync(e => e.Id == encounterId && e.PatientId == request.PatientId, cancellationToken);

            if (!visitIsThePatients)
                return Result.Failure<Guid>(Error.Validation("PatientCharge.InvalidEncounter", "That visit is not this patient's."));

            appointmentId = await dbContext.Appointments.AsNoTracking()
                .Where(a => a.EncounterId == encounterId)
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var charge = PatientCharge.Capture(request.PatientId, service, request.Quantity, clock.UtcNow, request.EncounterId, appointmentId);
        await unitOfWork.Repository<PatientCharge>().AddAsync(charge, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(charge.Id);
    }
}

public sealed class VoidPatientChargeCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<VoidPatientChargeCommand, Result>
{
    public async Task<Result> Handle(VoidPatientChargeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PatientCharge>();
        var charge = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (charge is null)
            return Result.Failure(Error.NotFound("PatientCharge.NotFound", $"Charge '{request.Id}' was not found."));

        var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, request.ReasonItemId, "reason-charge-void", cancellationToken);
        if (reason.IsFailure)
            return Result.Failure(reason.FirstError);

        try
        {
            charge.Void(request.ReasonItemId, reason.Value, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PatientCharge.InvalidStatus", ex.Message));
        }

        repository.Update(charge);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class InvoicePatientChargesCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<InvoicePatientChargesCommand, Result<PatientInvoiceResultDto>>
{
    public async Task<Result<PatientInvoiceResultDto>> Handle(InvoicePatientChargesCommand request, CancellationToken cancellationToken)
    {
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.PatientId)
            .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName, p.Email })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<PatientInvoiceResultDto>(Error.NotFound("Patient.NotFound", "The patient was not found."));

        var today = Emr.Appointments.ClinicClock.LocalDate(clock.UtcNow);
        var period = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken);

        if (period is null)
            return Result.Failure<PatientInvoiceResultDto>(VisitCharges.NoOpenPeriod);

        var drafted = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var charges = await dbContext.PatientCharges
                .Where(c => request.ChargeIds.Contains(c.Id))
                .ToListAsync(ct);

            if (charges.Count != request.ChargeIds.Count || charges.Any(c => c.PatientId != request.PatientId))
                return Result.Failure<(Guid?, decimal)>(Error.Validation("PatientBilling.InvalidCharges", "Every charge must be one of this patient's."));

            if (charges.Any(c => c.Status != PatientChargeStatus.Pending))
                return Result.Failure<(Guid?, decimal)>(Error.Conflict("PatientBilling.NotPending", "Only pending charges can be invoiced."));

            // Dispensed medication the price list could not price at capture is priced now, or nothing is invoiced.
            var priced = await PharmacyChargePricing.PriceAllAsync(dbContext, charges, today, ct);

            if (priced.IsFailure)
                return Result.Failure<(Guid?, decimal)>(priced.FirstError);

            // The insurer's shares are claimed from the payer later; the patient is invoiced for the rest.
            var terms = await InsuranceSplitter.TermsForAsync(dbContext, request.PatientId, ct);
            var splits = await InsuranceSplitter.SplitAsync(dbContext, terms, charges, ct);
            var insurerAmount = splits.Values.Sum(s => s.InsurerShare);

            decimal PatientShareOf(PatientCharge charge) => charge.Amount - (splits.GetValueOrDefault(charge.Id)?.InsurerShare ?? 0);

            if (charges.All(c => PatientShareOf(c) <= 0))
            {
                foreach (var charge in charges)
                {
                    charge.MarkInvoiced(null, splits.GetValueOrDefault(charge.Id));
                    unitOfWork.Repository<PatientCharge>().Update(charge);
                }

                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success<(Guid?, decimal)>((null, insurerAmount));
            }

            var customer = await dbContext.Customers.FirstOrDefaultAsync(c => c.PatientId == request.PatientId, ct);

            if (customer is null)
            {
                customer = Customer.ForPatient(patient.Id, patient.Mrn, $"{patient.FirstName} {patient.LastName}".Trim(), patient.Email);
                await unitOfWork.Repository<Customer>().AddAsync(customer, ct);
                await unitOfWork.SaveChangesAsync(ct);
            }

            var serviceIds = charges.Select(c => c.BillableServiceId).OfType<Guid>().ToList();
            var revenueAccounts = await dbContext.BillableServices.AsNoTracking()
                .Where(s => serviceIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.RevenueAccountId, ct);

            // Medication lines carry the dispensed item and the patient-charge tax code; services post to their own revenue account.
            var medicationTaxCodeId = (await PharmacyChargePricing.PolicyAsync(dbContext, ct))?.DefaultTaxCodeId;

            // A self-pay charge is invoiced as charged; an insured one as one unit of the patient's share.
            var billed = charges
                .Where(c => PatientShareOf(c) > 0)
                .OrderBy(c => c.ChargedAt)
                .ToList();

            var lines = billed
                .Select(c =>
                {
                    var revenueAccountId = c.BillableServiceId is { } serviceId ? revenueAccounts.GetValueOrDefault(serviceId) : null;
                    var taxCodeId = c.InventoryItemId is null ? null : medicationTaxCodeId;

                    return splits.GetValueOrDefault(c.Id) is { InsurerShare: > 0 }
                        ? new SalesInvoiceLineInput(
                            c.InventoryItemId, $"{c.Description} - patient share", 1, PatientShareOf(c), null, 0m, revenueAccountId, taxCodeId, null)
                        : new SalesInvoiceLineInput(
                            c.InventoryItemId, c.Description, c.Quantity, c.UnitPrice, null, 0m, revenueAccountId, taxCodeId, null);
                })
                .ToList();

            var created = await sender.Send(
                new CreateSalesInvoiceCommand(
                    customer.Id, period.Id, today, null, null, null,
                    $"Patient {patient.Mrn} - {patient.FirstName} {patient.LastName}".Trim(), lines),
                ct);

            if (created.IsFailure)
                return Result.Failure<(Guid?, decimal)>(created.FirstError);

            foreach (var charge in charges)
            {
                // A charge the insurer covers in full is not on the patient's invoice; the others are its lines, in order.
                var lineIndex = billed.IndexOf(charge);
                charge.MarkInvoiced(
                    lineIndex >= 0 ? created.Value : null, splits.GetValueOrDefault(charge.Id), lineIndex >= 0 ? lineIndex + 1 : null);
                unitOfWork.Repository<PatientCharge>().Update(charge);
            }

            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success<(Guid?, decimal)>((created.Value, insurerAmount));
        }, cancellationToken);

        if (drafted.IsFailure)
            return Result.Failure<PatientInvoiceResultDto>(drafted.FirstError);

        var (draftId, insurerTotal) = drafted.Value;

        if (draftId is not { } invoiceId)
            return Result.Success(new PatientInvoiceResultDto(null, null, 0, false, null, insurerTotal));

        string? notPosted = null;

        // Posting is the checker side of billing's maker-checker: it runs under its own permission, so a
        // desk allowed to draft but not to post leaves a draft for someone who may.
        if (request.Post)
        {
            var posted = await sender.Send(new PostSalesInvoiceCommand(invoiceId), cancellationToken);
            notPosted = posted.IsFailure ? posted.FirstError.Message : null;
        }
        else
        {
            notPosted = "Left as a draft.";
        }

        var invoice = await dbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId, cancellationToken);

        return Result.Success(new PatientInvoiceResultDto(
            invoice.Id, invoice.Number, invoice.Amount, invoice.Status == SalesInvoiceStatus.Posted, notPosted, insurerTotal));
    }
}

public sealed class RecordPatientPaymentCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<RecordPatientPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPatientPaymentCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.SalesInvoices.AsNoTracking()
            .Join(dbContext.Customers.AsNoTracking(), i => i.CustomerId, c => c.Id, (i, c) => new { Invoice = i, c.PatientId })
            .FirstOrDefaultAsync(x => x.Invoice.Id == request.SalesInvoiceId, cancellationToken);

        if (invoice is null || invoice.PatientId != request.PatientId)
            return Result.Failure<Guid>(Error.NotFound("PatientBilling.InvoiceNotFound", "That invoice is not one of this patient's."));

        if (!PatientInvoices.IsPayable(invoice.Invoice.Status))
            return Result.Failure<Guid>(Error.Conflict("PatientBilling.InvoiceNotPosted", "Only a posted invoice can be paid. Post the draft first."));

        if (request.Amount > invoice.Invoice.Balance)
            return Result.Failure<Guid>(Error.Validation("PatientBilling.Overpayment", $"The invoice balance is {invoice.Invoice.Balance:0.00}."));

        var today = Emr.Appointments.ClinicClock.LocalDate(clock.UtcNow);
        var period = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken);

        if (period is null)
            return Result.Failure<Guid>(VisitCharges.NoOpenPeriod);

        return await sender.Send(
            new RecordCustomerPaymentCommand(
                invoice.Invoice.CustomerId, period.Id, today, request.CashAccountId, $"Payment for {invoice.Invoice.Number}",
                [new CustomerPaymentAllocationInput(invoice.Invoice.Id, request.Amount)], request.Reference),
            cancellationToken);
    }
}
