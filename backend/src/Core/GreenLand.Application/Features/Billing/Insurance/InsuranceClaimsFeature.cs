using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomerPayments.Commands.RecordCustomerPayment;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.IssueCustomerCreditNote;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Emr.Appointments;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Insurance;

// --- DTOs -----------------------------------------------------------------------------------------

/// <summary>Insurer shares invoiced to patients but not yet in any claim, per payer.</summary>
public sealed record UnclaimedSharesDto(
    Guid PayerId, string PayerCode, string Payer, string? PayerAr, string PayerKind, int ChargeCount, decimal Amount,
    DateOnly? OldestServiceDate, DateOnly? NewestServiceDate);

public sealed record ClaimBatchDto(
    Guid Id, string Number, Guid PayerId, string PayerCode, string Payer, string? PayerAr, DateOnly PeriodFrom, DateOnly PeriodTo,
    string Status, int LineCount, decimal ClaimedAmount, decimal RejectedAmount, Guid? SalesInvoiceId, string? InvoiceNumber,
    string? InvoiceStatus, decimal AmountPaid, decimal Balance, DateTimeOffset? SubmittedAt, DateTimeOffset? SettledAt);

public sealed record ClaimLineDto(
    Guid ChargeId, Guid PatientId, string Mrn, string PatientName, string? MemberNumber, DateOnly ServiceDate, string ServiceCode,
    string Description, string? DescriptionAr, string Category, decimal Amount, decimal InsurerShare, string? ApprovalNumber,
    decimal RejectedAmount, string? RejectionReason);

public sealed record ClaimBatchDetailDto(
    ClaimBatchDto Batch, IReadOnlyList<ClaimLineDto> Lines, bool HasOpenFiscalPeriod, IReadOnlyList<CashAccountDto> CashAccounts);

public sealed record ClaimSubmitResultDto(Guid InvoiceId, string Number, decimal Amount, bool Posted, string? NotPostedReason);

// --- requests -------------------------------------------------------------------------------------

public sealed record ListUnclaimedSharesQuery : IQuery<Result<IReadOnlyList<UnclaimedSharesDto>>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

public sealed record ListClaimBatchesQuery(Guid? PayerId = null, InsuranceClaimBatchStatus? Status = null)
    : IQuery<Result<IReadOnlyList<ClaimBatchDto>>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

public sealed record GetClaimBatchQuery(Guid Id) : IQuery<Result<ClaimBatchDetailDto>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

/// <summary>Collects the payer's unclaimed insurer shares for services in the period into a new draft claim.</summary>
public sealed record CreateClaimBatchCommand(Guid PayerId, DateOnly PeriodFrom, DateOnly PeriodTo) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

/// <summary>Takes a line out of a draft claim; it can go into a later one.</summary>
public sealed record RemoveClaimLineCommand(Guid BatchId, Guid ChargeId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

/// <summary>Discards a draft claim; its lines become unclaimed again.</summary>
public sealed record DeleteClaimBatchCommand(Guid BatchId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

/// <summary>Invoices the claim to the payer's billing account (one line per charge) and posts it when allowed.</summary>
public sealed record SubmitClaimBatchCommand(Guid BatchId, bool Post = true) : ICommand<Result<ClaimSubmitResultDto>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

public sealed record ClaimRejectionInput(Guid ChargeId, decimal Amount, Guid ReasonItemId);

/// <summary>
/// Records the payer's answer: what it rejected, line by line with a coded reason. The rejected total is
/// credited back on the payer's invoice, so its balance is what the payer accepted.
/// </summary>
public sealed record SettleClaimBatchCommand(Guid BatchId, IReadOnlyList<ClaimRejectionInput> Rejections)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

/// <summary>Money received from the payer against the claim's invoice.</summary>
public sealed record RecordClaimPaymentCommand(Guid BatchId, decimal Amount, Guid CashAccountId, string? Reference = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Claims;
}

// --- validators -----------------------------------------------------------------------------------

public sealed class CreateClaimBatchCommandValidator : AbstractValidator<CreateClaimBatchCommand>
{
    public CreateClaimBatchCommandValidator()
    {
        RuleFor(x => x.PayerId).NotEmpty();
        RuleFor(x => x.PeriodTo).GreaterThanOrEqualTo(x => x.PeriodFrom).WithMessage("The period cannot end before it starts.");
    }
}

public sealed class SettleClaimBatchCommandValidator : AbstractValidator<SettleClaimBatchCommand>
{
    public SettleClaimBatchCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.Rejections).NotNull()
            .Must(r => r.Select(x => x.ChargeId).Distinct().Count() == r.Count).WithMessage("A line is listed twice.");
        RuleForEach(x => x.Rejections).ChildRules(row =>
        {
            row.RuleFor(r => r.ChargeId).NotEmpty();
            row.RuleFor(r => r.ReasonItemId).NotEmpty();
            row.RuleFor(r => r.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        });
    }
}

public sealed class RecordClaimPaymentCommandValidator : AbstractValidator<RecordClaimPaymentCommand>
{
    public RecordClaimPaymentCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.CashAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.Reference).MaximumLength(100);
    }
}

// --- shared ---------------------------------------------------------------------------------------

public static class InsuranceClaims
{
    public const string RejectionCatalog = "reason-claim-rejection";

    /// <summary>Where a charge's insurer share stands, for the chart: null when there is none.</summary>
    public static string? StatusOf(PatientCharge charge, InsuranceClaimBatchStatus? batchStatus)
    {
        if (charge.Status != PatientChargeStatus.Invoiced || charge.InsurerShare <= 0)
            return null;

        return batchStatus switch
        {
            null => "Unclaimed",
            InsuranceClaimBatchStatus.Draft => "InClaim",
            InsuranceClaimBatchStatus.Submitted => "Claimed",
            _ when charge.ClaimRejectedAmount >= charge.InsurerShare => "Rejected",
            _ when charge.ClaimRejectedAmount > 0 => "PartlyRejected",
            _ => "Accepted",
        };
    }

    /// <summary>
    /// A claim's invoice was cancelled or voided: the claim is a draft again, to be corrected and resubmitted.
    /// A settled claim has a credit note on its invoice and cannot be handed back.
    /// </summary>
    public static async Task HandBackAsync(
        IApplicationDbContext dbContext, IUnitOfWork unitOfWork, Guid salesInvoiceId, CancellationToken cancellationToken)
    {
        var batch = await dbContext.InsuranceClaimBatches.FirstOrDefaultAsync(b => b.SalesInvoiceId == salesInvoiceId, cancellationToken);

        if (batch is null)
            return;

        batch.Reopen();
        unitOfWork.Repository<InsuranceClaimBatch>().Update(batch);
    }

    internal static async Task<ClaimBatchDto?> BatchAsync(IApplicationDbContext dbContext, Guid id, CancellationToken cancellationToken) =>
        (await BatchesAsync(dbContext, dbContext.InsuranceClaimBatches.AsNoTracking().Where(b => b.Id == id), cancellationToken)).FirstOrDefault();

    internal static async Task<List<ClaimBatchDto>> BatchesAsync(
        IApplicationDbContext dbContext, IQueryable<InsuranceClaimBatch> query, CancellationToken cancellationToken)
    {
        var rows = await query
            .Join(dbContext.InsurancePayers.AsNoTracking(), b => b.PayerId, p => p.Id, (b, p) => new { Batch = b, p.Code, p.NameEn, p.NameAr })
            .GroupJoin(dbContext.SalesInvoices.AsNoTracking(), x => x.Batch.SalesInvoiceId, i => i.Id, (x, i) => new { x, i })
            .SelectMany(x => x.i.DefaultIfEmpty(), (x, i) => new { x.x.Batch, x.x.Code, x.x.NameEn, x.x.NameAr, Invoice = i })
            .ToListAsync(cancellationToken);

        var ids = rows.Select(r => r.Batch.Id).ToList();
        var lines = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.ClaimBatchId != null && ids.Contains(c.ClaimBatchId.Value))
            .GroupBy(c => c.ClaimBatchId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count(), Amount = g.Sum(c => c.InsurerShare) })
            .ToDictionaryAsync(g => g.Id, cancellationToken);

        return
        [
            .. rows.Select(r =>
            {
                var b = r.Batch;
                var line = lines.GetValueOrDefault(b.Id);
                return new ClaimBatchDto(
                    b.Id, b.Number, b.PayerId, r.Code, r.NameEn, r.NameAr, b.PeriodFrom, b.PeriodTo, b.Status.ToString(),
                    line?.Count ?? 0, b.Status == InsuranceClaimBatchStatus.Draft ? line?.Amount ?? 0 : b.ClaimedAmount, b.RejectedAmount,
                    b.SalesInvoiceId, r.Invoice?.Number, r.Invoice?.Status.ToString(), r.Invoice?.AmountPaid ?? 0, r.Invoice?.Balance ?? 0,
                    b.SubmittedAt, b.SettledAt);
            })
            .OrderByDescending(b => b.PeriodTo).ThenBy(b => b.Number),
        ];
    }

    internal static Error NotFound(Guid id) => Error.NotFound("InsuranceClaim.NotFound", $"Claim '{id}' was not found.");
}

// --- handlers -------------------------------------------------------------------------------------

public sealed class ListUnclaimedSharesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListUnclaimedSharesQuery, Result<IReadOnlyList<UnclaimedSharesDto>>>
{
    public async Task<Result<IReadOnlyList<UnclaimedSharesDto>>> Handle(ListUnclaimedSharesQuery request, CancellationToken cancellationToken)
    {
        var shares = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.Status == PatientChargeStatus.Invoiced && c.InsurerShare > 0 && c.ClaimBatchId == null && c.InsurancePayerId != null)
            .Select(c => new { PayerId = c.InsurancePayerId!.Value, c.InsurerShare, c.ChargedAt })
            .ToListAsync(cancellationToken);

        var payerIds = shares.Select(s => s.PayerId).Distinct().ToList();
        var payers = await dbContext.InsurancePayers.AsNoTracking().Where(p => payerIds.Contains(p.Id)).ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<UnclaimedSharesDto>>(
        [
            .. payers.OrderBy(p => p.Code).Select(p =>
            {
                var mine = shares.Where(s => s.PayerId == p.Id).Select(s => new { s.InsurerShare, Date = ClinicClock.LocalDate(s.ChargedAt) }).ToList();
                return new UnclaimedSharesDto(
                    p.Id, p.Code, p.NameEn, p.NameAr, p.Kind.ToString(), mine.Count, mine.Sum(s => s.InsurerShare),
                    mine.Min(s => (DateOnly?)s.Date), mine.Max(s => (DateOnly?)s.Date));
            }),
        ]);
    }
}

public sealed class ListClaimBatchesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClaimBatchesQuery, Result<IReadOnlyList<ClaimBatchDto>>>
{
    public async Task<Result<IReadOnlyList<ClaimBatchDto>>> Handle(ListClaimBatchesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InsuranceClaimBatches.AsNoTracking();

        if (request.PayerId is { } payerId)
            query = query.Where(b => b.PayerId == payerId);

        if (request.Status is { } status)
            query = query.Where(b => b.Status == status);

        return Result.Success<IReadOnlyList<ClaimBatchDto>>(await InsuranceClaims.BatchesAsync(dbContext, query, cancellationToken));
    }
}

public sealed class GetClaimBatchQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetClaimBatchQuery, Result<ClaimBatchDetailDto>>
{
    public async Task<Result<ClaimBatchDetailDto>> Handle(GetClaimBatchQuery request, CancellationToken cancellationToken)
    {
        var batch = await InsuranceClaims.BatchAsync(dbContext, request.Id, cancellationToken);

        if (batch is null)
            return Result.Failure<ClaimBatchDetailDto>(InsuranceClaims.NotFound(request.Id));

        var rows = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.ClaimBatchId == request.Id)
            .Join(dbContext.Patients.AsNoTracking(), c => c.PatientId, p => p.Id,
                (c, p) => new { Charge = c, p.Mrn, p.Name.FirstName, p.Name.LastName })
            .Join(dbContext.BillableServices.AsNoTracking(), x => x.Charge.BillableServiceId, s => s.Id,
                (x, s) => new { x.Charge, x.Mrn, x.FirstName, x.LastName, s.Code, s.NameAr })
            .GroupJoin(dbContext.PatientInsurances.AsNoTracking(), x => x.Charge.PatientInsuranceId, p => p.Id, (x, p) => new { x, p })
            .SelectMany(x => x.p.DefaultIfEmpty(), (x, p) => new { x.x, MemberNumber = p == null ? null : p.MemberNumber })
            .ToListAsync(cancellationToken);

        var lines = rows
            .Select(r => new ClaimLineDto(
                r.x.Charge.Id, r.x.Charge.PatientId, r.x.Mrn, $"{r.x.FirstName} {r.x.LastName}".Trim(), r.MemberNumber,
                ClinicClock.LocalDate(r.x.Charge.ChargedAt), r.x.Code, r.x.Charge.Description, r.x.NameAr, r.x.Charge.Category.ToString(),
                r.x.Charge.Amount, r.x.Charge.InsurerShare, r.x.Charge.ApprovalNumber, r.x.Charge.ClaimRejectedAmount, r.x.Charge.ClaimRejectionReason))
            .OrderBy(l => l.ServiceDate).ThenBy(l => l.Mrn)
            .ToList();

        var today = ClinicClock.LocalDate(clock.UtcNow);
        var hasOpenPeriod = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken) is not null;
        var cashAccounts = await dbContext.Accounts.AsNoTracking()
            .Where(a => a.IsCashAccount && a.IsActive && a.IsPostingAccount)
            .OrderBy(a => a.Code)
            .Select(a => new CashAccountDto(a.Id, a.Code, a.Name))
            .ToListAsync(cancellationToken);

        return Result.Success(new ClaimBatchDetailDto(batch, lines, hasOpenPeriod, cashAccounts));
    }
}

public sealed class CreateClaimBatchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateClaimBatchCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateClaimBatchCommand request, CancellationToken cancellationToken)
    {
        var payer = await dbContext.InsurancePayers.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PayerId, cancellationToken);

        if (payer is null)
            return Result.Failure<Guid>(Error.NotFound("InsurancePayer.NotFound", "The payer was not found."));

        // Dates are compared in the clinic's calendar, after loading: a service belongs to the day it was given.
        var candidates = await dbContext.PatientCharges
            .Where(c => c.InsurancePayerId == payer.Id && c.Status == PatientChargeStatus.Invoiced && c.InsurerShare > 0 && c.ClaimBatchId == null)
            .ToListAsync(cancellationToken);

        var lines = candidates
            .Where(c => ClinicClock.LocalDate(c.ChargedAt) is var date && date >= request.PeriodFrom && date <= request.PeriodTo)
            .ToList();

        if (lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("InsuranceClaim.Empty", "There are no unclaimed insurer shares for this payer in that period."));

        var prefix = $"CLM-{payer.Code}-{request.PeriodTo:yyyyMM}";
        var taken = await dbContext.InsuranceClaimBatches.AsNoTracking().CountAsync(b => b.Number.StartsWith(prefix), cancellationToken);
        var batch = InsuranceClaimBatch.Open(payer.Id, taken == 0 ? prefix : $"{prefix}-{taken + 1}", request.PeriodFrom, request.PeriodTo);

        await unitOfWork.Repository<InsuranceClaimBatch>().AddAsync(batch, cancellationToken);

        foreach (var charge in lines)
        {
            charge.AddToClaim(batch.Id);
            unitOfWork.Repository<PatientCharge>().Update(charge);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(Error.Conflict("InsuranceClaim.Concurrent", "Another claim was created at the same time. Try again."));
        }

        return Result.Success(batch.Id);
    }
}

public sealed class RemoveClaimLineCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RemoveClaimLineCommand, Result>
{
    public async Task<Result> Handle(RemoveClaimLineCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.InsuranceClaimBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(InsuranceClaims.NotFound(request.BatchId));

        if (batch.Status != InsuranceClaimBatchStatus.Draft)
            return Result.Failure(Error.Conflict("InsuranceClaim.NotDraft", "Lines can only be taken out of a draft claim."));

        var charge = await dbContext.PatientCharges.FirstOrDefaultAsync(c => c.Id == request.ChargeId && c.ClaimBatchId == request.BatchId, cancellationToken);

        if (charge is null)
            return Result.Failure(Error.NotFound("InsuranceClaim.LineNotFound", "That charge is not in this claim."));

        charge.RemoveFromClaim();
        unitOfWork.Repository<PatientCharge>().Update(charge);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class DeleteClaimBatchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeleteClaimBatchCommand, Result>
{
    public async Task<Result> Handle(DeleteClaimBatchCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.InsuranceClaimBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure(InsuranceClaims.NotFound(request.BatchId));

        if (batch.Status != InsuranceClaimBatchStatus.Draft)
            return Result.Failure(Error.Conflict("InsuranceClaim.NotDraft", "Only a draft claim can be discarded."));

        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            foreach (var charge in await dbContext.PatientCharges.Where(c => c.ClaimBatchId == request.BatchId).ToListAsync(ct))
            {
                charge.RemoveFromClaim();
                unitOfWork.Repository<PatientCharge>().Update(charge);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await unitOfWork.Repository<InsuranceClaimBatch>().SoftDeleteAsync(request.BatchId, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}

public sealed class SubmitClaimBatchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<SubmitClaimBatchCommand, Result<ClaimSubmitResultDto>>
{
    private const int MaxLineDescription = 300;

    public async Task<Result<ClaimSubmitResultDto>> Handle(SubmitClaimBatchCommand request, CancellationToken cancellationToken)
    {
        var today = ClinicClock.LocalDate(clock.UtcNow);
        var period = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken);

        if (period is null)
            return Result.Failure<ClaimSubmitResultDto>(VisitCharges.NoOpenPeriod);

        var drafted = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var batch = await dbContext.InsuranceClaimBatches.FirstOrDefaultAsync(b => b.Id == request.BatchId, ct);

            if (batch is null)
                return Result.Failure<Guid>(InsuranceClaims.NotFound(request.BatchId));

            if (batch.Status != InsuranceClaimBatchStatus.Draft)
                return Result.Failure<Guid>(Error.Conflict("InsuranceClaim.NotDraft", "This claim was already submitted."));

            var payer = await dbContext.InsurancePayers.AsNoTracking().FirstAsync(p => p.Id == batch.PayerId, ct);

            var lines = await dbContext.PatientCharges.AsNoTracking()
                .Where(c => c.ClaimBatchId == batch.Id)
                .Join(dbContext.Patients.AsNoTracking(), c => c.PatientId, p => p.Id, (c, p) => new { Charge = c, p.Mrn })
                .Join(dbContext.BillableServices.AsNoTracking(), x => x.Charge.BillableServiceId, s => s.Id,
                    (x, s) => new { x.Charge, x.Mrn, s.RevenueAccountId })
                .ToListAsync(ct);

            if (lines.Count == 0)
                return Result.Failure<Guid>(Error.Validation("InsuranceClaim.Empty", "The claim has no lines."));

            var invoiceLines = lines
                .OrderBy(l => l.Charge.ChargedAt).ThenBy(l => l.Mrn)
                .Select(l =>
                {
                    var approval = l.Charge.ApprovalNumber is { } number ? $" | approval {number}" : string.Empty;
                    var text = $"{ClinicClock.LocalDate(l.Charge.ChargedAt):yyyy-MM-dd} | MRN {l.Mrn} | {l.Charge.Description}{approval}";
                    return new SalesInvoiceLineInput(
                        null, text.Length > MaxLineDescription ? text[..MaxLineDescription] : text, 1, l.Charge.InsurerShare, null, 0m,
                        l.RevenueAccountId, null, null);
                })
                .ToList();

            var created = await sender.Send(
                new CreateSalesInvoiceCommand(
                    payer.CustomerId, period.Id, today, null, null, null,
                    $"Insurance claim {batch.Number} - {payer.NameEn} - {batch.PeriodFrom:yyyy-MM-dd} to {batch.PeriodTo:yyyy-MM-dd}",
                    invoiceLines),
                ct);

            if (created.IsFailure)
                return Result.Failure<Guid>(created.FirstError);

            batch.Submit(created.Value, lines.Sum(l => l.Charge.InsurerShare), clock.UtcNow);
            unitOfWork.Repository<InsuranceClaimBatch>().Update(batch);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(created.Value);
        }, cancellationToken);

        if (drafted.IsFailure)
            return Result.Failure<ClaimSubmitResultDto>(drafted.FirstError);

        string? notPosted = "Left as a draft.";

        // As for the patient's invoice: posting is billing's checker step, under its own permission.
        if (request.Post)
        {
            var posted = await sender.Send(new PostSalesInvoiceCommand(drafted.Value), cancellationToken);
            notPosted = posted.IsFailure ? posted.FirstError.Message : null;
        }

        var invoice = await dbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == drafted.Value, cancellationToken);

        return Result.Success(new ClaimSubmitResultDto(
            invoice.Id, invoice.Number, invoice.Amount, invoice.Status == SalesInvoiceStatus.Posted, notPosted));
    }
}

public sealed class SettleClaimBatchCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<SettleClaimBatchCommand, Result>
{
    public async Task<Result> Handle(SettleClaimBatchCommand request, CancellationToken cancellationToken)
    {
        var today = ClinicClock.LocalDate(clock.UtcNow);

        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var batch = await dbContext.InsuranceClaimBatches.FirstOrDefaultAsync(b => b.Id == request.BatchId, ct);

            if (batch is null)
                return Result.Failure(InsuranceClaims.NotFound(request.BatchId));

            if (batch.Status != InsuranceClaimBatchStatus.Submitted || batch.SalesInvoiceId is not { } invoiceId)
                return Result.Failure(Error.Conflict("InsuranceClaim.NotSubmitted", "Only a submitted claim can be settled."));

            var invoice = await dbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId, ct);

            if (invoice.Status is SalesInvoiceStatus.Draft)
                return Result.Failure(Error.Conflict("InsuranceClaim.InvoiceNotPosted", $"Post the claim's invoice {invoice.Number} before settling it."));

            var charges = await dbContext.PatientCharges.Where(c => c.ClaimBatchId == batch.Id).ToDictionaryAsync(c => c.Id, ct);

            if (request.Rejections.Any(r => !charges.ContainsKey(r.ChargeId)))
                return Result.Failure(Error.Validation("InsuranceClaim.LineNotFound", "Every rejected line must be one of this claim's."));

            foreach (var rejection in request.Rejections)
            {
                var reason = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(dbContext, rejection.ReasonItemId, InsuranceClaims.RejectionCatalog, ct);
                if (reason.IsFailure)
                    return Result.Failure(reason.FirstError);

                try
                {
                    charges[rejection.ChargeId].RejectClaim(rejection.Amount, rejection.ReasonItemId, reason.Value);
                }
                catch (ArgumentException ex)
                {
                    return Result.Failure(Error.Validation("InsuranceClaim.InvalidRejection", ex.Message));
                }

                unitOfWork.Repository<PatientCharge>().Update(charges[rejection.ChargeId]);
            }

            var rejected = request.Rejections.Sum(r => decimal.Round(r.Amount, 2));

            if (rejected > 0)
            {
                if (!PatientInvoices.IsPayable(invoice.Status) || rejected > invoice.Balance)
                    return Result.Failure(Error.Validation(
                        "InsuranceClaim.RejectionExceedsBalance",
                        $"The payer has already been credited or has paid all but {invoice.Balance:0.00} of invoice {invoice.Number}."));

                var period = await VisitCharges.OpenPeriodAsync(dbContext, today, ct);

                if (period is null)
                    return Result.Failure(VisitCharges.NoOpenPeriod);

                // The rejected part is written off the payer's invoice, so its balance is what the payer accepted.
                var credited = await sender.Send(
                    new IssueCustomerCreditNoteCommand(invoiceId, rejected, period.Id, today, $"Rejected on insurance claim {batch.Number}"), ct);

                if (credited.IsFailure)
                    return Result.Failure(credited.FirstError);
            }

            batch.Settle(rejected, clock.UtcNow);
            unitOfWork.Repository<InsuranceClaimBatch>().Update(batch);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}

public sealed class RecordClaimPaymentCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, ISender sender)
    : IRequestHandler<RecordClaimPaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordClaimPaymentCommand request, CancellationToken cancellationToken)
    {
        var batch = await dbContext.InsuranceClaimBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == request.BatchId, cancellationToken);

        if (batch is null)
            return Result.Failure<Guid>(InsuranceClaims.NotFound(request.BatchId));

        if (batch.SalesInvoiceId is not { } invoiceId)
            return Result.Failure<Guid>(Error.Conflict("InsuranceClaim.NotSubmitted", "Submit the claim before recording the payer's payment."));

        var invoice = await dbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == invoiceId, cancellationToken);

        if (!PatientInvoices.IsPayable(invoice.Status))
            return Result.Failure<Guid>(Error.Conflict("InsuranceClaim.InvoiceNotPayable", $"Invoice {invoice.Number} is {invoice.Status} and cannot take a payment."));

        if (request.Amount > invoice.Balance)
            return Result.Failure<Guid>(Error.Validation("InsuranceClaim.Overpayment", $"The claim's balance is {invoice.Balance:0.00}."));

        var today = ClinicClock.LocalDate(clock.UtcNow);
        var period = await VisitCharges.OpenPeriodAsync(dbContext, today, cancellationToken);

        if (period is null)
            return Result.Failure<Guid>(VisitCharges.NoOpenPeriod);

        return await sender.Send(
            new RecordCustomerPaymentCommand(
                invoice.CustomerId, period.Id, today, request.CashAccountId, $"Payment for insurance claim {batch.Number}",
                [new CustomerPaymentAllocationInput(invoice.Id, request.Amount)], request.Reference),
            cancellationToken);
    }
}
