using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Application.Features.Emr.Appointments;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Insurance;

public static class InsurancePermissions
{
    public const string Manage = "billing:insurance:manage";

    public const string Claims = "billing:insurance-claims:manage";
}

// --- DTOs -----------------------------------------------------------------------------------------

public sealed record CoverageDto(string Category, decimal CoveragePercent, bool RequiresApproval);

public sealed record PayerPlanDto(
    Guid Id, Guid PayerId, string Code, string NameEn, string? NameAr, decimal VisitCopay, decimal? AnnualCap, bool IsActive,
    IReadOnlyList<CoverageDto> Coverage);

public sealed record InsurancePayerDto(
    Guid Id, string Code, string NameEn, string? NameAr, string Kind, Guid CustomerId, bool IsActive, IReadOnlyList<PayerPlanDto> Plans);

/// <summary>A patient's policy as the chart shows it, with how much of this year's ceiling is used.</summary>
public sealed record PatientInsuranceDto(
    Guid Id, Guid PlanId, string PlanCode, string Plan, string? PlanAr, Guid PayerId, string PayerCode, string Payer, string? PayerAr,
    string PayerKind, string MemberNumber, DateOnly ValidFrom, DateOnly? ValidTo, bool InForce, decimal VisitCopay, decimal? AnnualCap,
    decimal UsedThisYear, IReadOnlyList<CoverageDto> Coverage);

// --- requests -------------------------------------------------------------------------------------

/// <summary>Payers with their plans. Readable by the desk, which picks a plan for a patient.</summary>
public sealed record ListInsurancePayersQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<InsurancePayerDto>>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Read;
}

public sealed record CreateInsurancePayerCommand(string Code, string NameEn, string? NameAr, InsurancePayerKind Kind)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Manage;
}

public sealed record UpdateInsurancePayerCommand(Guid Id, string NameEn, string? NameAr, InsurancePayerKind Kind)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Manage;
}

public sealed record SetInsurancePayerActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Manage;
}

public sealed record CoverageInput(BillableServiceCategory Category, decimal CoveragePercent, bool RequiresApproval);

public sealed record CreatePayerPlanCommand(
    Guid PayerId, string Code, string NameEn, string? NameAr, decimal VisitCopay, decimal? AnnualCap, IReadOnlyList<CoverageInput> Coverage)
    : ICommand<Result<Guid>>, IRequirePermission, IPayerPlanFields
{
    public string PermissionCode => InsurancePermissions.Manage;
}

public sealed record UpdatePayerPlanCommand(
    Guid Id, string NameEn, string? NameAr, decimal VisitCopay, decimal? AnnualCap, IReadOnlyList<CoverageInput> Coverage)
    : ICommand<Result>, IRequirePermission, IPayerPlanFields
{
    public string PermissionCode => InsurancePermissions.Manage;
}

public sealed record SetPayerPlanActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => InsurancePermissions.Manage;
}

/// <summary>Enrols the patient in a plan, ending the policy they had (charges already split keep it).</summary>
public sealed record SetPatientInsuranceCommand(Guid PatientId, Guid PlanId, string MemberNumber, DateOnly ValidFrom, DateOnly? ValidTo)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

/// <summary>The patient is self-pay from now on.</summary>
public sealed record EndPatientInsuranceCommand(Guid PatientId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

/// <summary>Records (or clears, with null) the payer's prior-approval number on a pending charge.</summary>
public sealed record SetChargeApprovalCommand(Guid ChargeId, string? ApprovalNumber) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => PatientBillingPermissions.Write;
}

public interface IPayerPlanFields
{
    string NameEn { get; }

    string? NameAr { get; }

    decimal VisitCopay { get; }

    decimal? AnnualCap { get; }

    IReadOnlyList<CoverageInput> Coverage { get; }
}

// --- validators -----------------------------------------------------------------------------------

public sealed class PayerPlanFieldsValidator : AbstractValidator<IPayerPlanFields>
{
    public PayerPlanFieldsValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(PayerPlan.MaxNameLength);
        RuleFor(x => x.NameAr).MaximumLength(PayerPlan.MaxNameLength);
        RuleFor(x => x.VisitCopay).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, true);
        RuleFor(x => x.AnnualCap).GreaterThan(0).PrecisionScale(18, 2, true).When(x => x.AnnualCap.HasValue);
        RuleFor(x => x.Coverage).NotNull()
            .Must(c => c.Select(r => r.Category).Distinct().Count() == c.Count).WithMessage("A category is listed twice.");
        RuleForEach(x => x.Coverage).ChildRules(row =>
        {
            row.RuleFor(r => r.Category).IsInEnum();
            row.RuleFor(r => r.CoveragePercent).InclusiveBetween(0, 100).PrecisionScale(5, 2, true);
        });
    }
}

public sealed class CreateInsurancePayerCommandValidator : AbstractValidator<CreateInsurancePayerCommand>
{
    public CreateInsurancePayerCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(InsurancePayer.MaxCodeLength).Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Use letters, digits, '_' or '-' only.");
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(InsurancePayer.MaxNameLength);
        RuleFor(x => x.NameAr).MaximumLength(InsurancePayer.MaxNameLength);
        RuleFor(x => x.Kind).IsInEnum();
    }
}

public sealed class UpdateInsurancePayerCommandValidator : AbstractValidator<UpdateInsurancePayerCommand>
{
    public UpdateInsurancePayerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(InsurancePayer.MaxNameLength);
        RuleFor(x => x.NameAr).MaximumLength(InsurancePayer.MaxNameLength);
        RuleFor(x => x.Kind).IsInEnum();
    }
}

public sealed class CreatePayerPlanCommandValidator : AbstractValidator<CreatePayerPlanCommand>
{
    public CreatePayerPlanCommandValidator()
    {
        RuleFor(x => x.PayerId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(PayerPlan.MaxCodeLength).Matches("^[A-Za-z0-9._-]+$")
            .WithMessage("Use letters, digits, '.', '_' or '-' only.");
        Include(new PayerPlanFieldsValidator());
    }
}

public sealed class UpdatePayerPlanCommandValidator : AbstractValidator<UpdatePayerPlanCommand>
{
    public UpdatePayerPlanCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        Include(new PayerPlanFieldsValidator());
    }
}

public sealed class SetPatientInsuranceCommandValidator : AbstractValidator<SetPatientInsuranceCommand>
{
    public SetPatientInsuranceCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.PlanId).NotEmpty();
        RuleFor(x => x.MemberNumber).NotEmpty().MaximumLength(PatientInsurance.MaxMemberNumberLength);
        RuleFor(x => x.ValidTo).GreaterThanOrEqualTo(x => x.ValidFrom).When(x => x.ValidTo.HasValue)
            .WithMessage("The policy cannot end before it starts.");
    }
}

public sealed class SetChargeApprovalCommandValidator : AbstractValidator<SetChargeApprovalCommand>
{
    public SetChargeApprovalCommandValidator()
    {
        RuleFor(x => x.ChargeId).NotEmpty();
        RuleFor(x => x.ApprovalNumber).MaximumLength(PatientCharge.MaxApprovalNumberLength);
    }
}

// --- shared ---------------------------------------------------------------------------------------

internal static class InsuranceMapping
{
    public static IReadOnlyList<CoverageDto> Coverage(PayerPlan plan) =>
    [
        .. plan.Coverage.OrderBy(c => c.Category).Select(c => new CoverageDto(c.Category.ToString(), c.CoveragePercent, c.RequiresApproval)),
    ];

    public static IEnumerable<CoverageTerms> Terms(IEnumerable<CoverageInput> rows) =>
        rows.Select(r => new CoverageTerms(r.Category, r.CoveragePercent, r.RequiresApproval));

    public static readonly Error DuplicateCode = Error.Conflict("Insurance.DuplicateCode", "Another payer or plan already uses this code.");

    /// <summary>The policy as the chart shows it: its terms and this year's use of the ceiling.</summary>
    public static async Task<PatientInsuranceDto?> PolicyAsync(
        IApplicationDbContext dbContext, InsuranceTerms? terms, DateOnly today, CancellationToken cancellationToken)
    {
        if (terms is null)
            return null;

        var (policy, plan, payer) = terms;

        var accepted = await dbContext.PatientCharges.AsNoTracking()
            .Where(c => c.PatientInsuranceId == policy.Id && c.Status == PatientChargeStatus.Invoiced)
            .Select(c => new { c.ChargedAt, Accepted = c.InsurerShare - c.ClaimRejectedAmount })
            .ToListAsync(cancellationToken);

        return new PatientInsuranceDto(
            policy.Id, plan.Id, plan.Code, plan.NameEn, plan.NameAr, payer.Id, payer.Code, payer.NameEn, payer.NameAr, payer.Kind.ToString(),
            policy.MemberNumber, policy.ValidFrom, policy.ValidTo, terms.InForce && policy.CoversDate(today), plan.VisitCopay, plan.AnnualCap,
            accepted.Where(c => ClinicClock.LocalDate(c.ChargedAt).Year == today.Year).Sum(c => c.Accepted),
            Coverage(plan));
    }
}

// --- handlers: payers and plans -------------------------------------------------------------------

public sealed class ListInsurancePayersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInsurancePayersQuery, Result<IReadOnlyList<InsurancePayerDto>>>
{
    public async Task<Result<IReadOnlyList<InsurancePayerDto>>> Handle(ListInsurancePayersQuery request, CancellationToken cancellationToken)
    {
        var payers = await dbContext.InsurancePayers.AsNoTracking()
            .Where(p => request.IncludeInactive || p.IsActive)
            .ToListAsync(cancellationToken);

        var payerIds = payers.Select(p => p.Id).ToList();
        var plans = await dbContext.PayerPlans.AsNoTracking().Include(p => p.Coverage)
            .Where(p => payerIds.Contains(p.PayerId) && (request.IncludeInactive || p.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<InsurancePayerDto>>(
        [
            .. payers.OrderBy(p => p.Kind).ThenBy(p => p.Code).Select(p => new InsurancePayerDto(
                p.Id, p.Code, p.NameEn, p.NameAr, p.Kind.ToString(), p.CustomerId, p.IsActive,
                [
                    .. plans.Where(plan => plan.PayerId == p.Id).OrderBy(plan => plan.Code).Select(plan => new PayerPlanDto(
                        plan.Id, plan.PayerId, plan.Code, plan.NameEn, plan.NameAr, plan.VisitCopay, plan.AnnualCap, plan.IsActive,
                        InsuranceMapping.Coverage(plan))),
                ])),
        ]);
    }
}

/// <summary>A payer comes with its own billing account (<c>INS-{code}</c>), which its claims are invoiced to.</summary>
public sealed class CreateInsurancePayerCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateInsurancePayerCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInsurancePayerCommand request, CancellationToken cancellationToken)
    {
        var customerCode = InsurancePayer.CustomerCodeFor(request.Code);

        if (await dbContext.Customers.AsNoTracking().AnyAsync(c => c.Code == customerCode, cancellationToken))
            return Result.Failure<Guid>(Error.Conflict("Insurance.CustomerExists", $"A billing account '{customerCode}' already exists."));

        var customer = Customer.Create(customerCode, request.NameEn, null, creditLimit: 0, paymentTermsDays: 30);
        var payer = InsurancePayer.Create(request.Code, request.NameEn, request.NameAr, request.Kind, customer.Id);

        await unitOfWork.Repository<Customer>().AddAsync(customer, cancellationToken);
        await unitOfWork.Repository<InsurancePayer>().AddAsync(payer, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(InsuranceMapping.DuplicateCode);
        }

        return Result.Success(payer.Id);
    }
}

public sealed class UpdateInsurancePayerCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateInsurancePayerCommand, Result>
{
    public async Task<Result> Handle(UpdateInsurancePayerCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsurancePayer>();
        var payer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (payer is null)
            return Result.Failure(Error.NotFound("InsurancePayer.NotFound", $"Payer '{request.Id}' was not found."));

        payer.Update(request.NameEn, request.NameAr, request.Kind);
        repository.Update(payer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetInsurancePayerActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetInsurancePayerActiveCommand, Result>
{
    public async Task<Result> Handle(SetInsurancePayerActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsurancePayer>();
        var payer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (payer is null)
            return Result.Failure(Error.NotFound("InsurancePayer.NotFound", $"Payer '{request.Id}' was not found."));

        if (request.IsActive)
            payer.Activate();
        else
            payer.Deactivate();

        repository.Update(payer);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class CreatePayerPlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreatePayerPlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePayerPlanCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.InsurancePayers.AsNoTracking().AnyAsync(p => p.Id == request.PayerId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PayerPlan.InvalidPayer", "The payer does not exist."));

        var plan = PayerPlan.Create(
            request.PayerId, request.Code, request.NameEn, request.NameAr, request.VisitCopay, request.AnnualCap,
            InsuranceMapping.Terms(request.Coverage));

        await unitOfWork.Repository<PayerPlan>().AddAsync(plan, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(InsuranceMapping.DuplicateCode);
        }

        return Result.Success(plan.Id);
    }
}

/// <summary>New terms apply to charges invoiced from now on; charges already split keep their shares.</summary>
public sealed class UpdatePayerPlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<UpdatePayerPlanCommand, Result>
{
    public async Task<Result> Handle(UpdatePayerPlanCommand request, CancellationToken cancellationToken)
    {
        var plan = await dbContext.PayerPlans.Include(p => p.Coverage).FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("PayerPlan.NotFound", $"Plan '{request.Id}' was not found."));

        var existing = plan.Coverage.ToHashSet();
        plan.Update(request.NameEn, request.NameAr, request.VisitCopay, request.AnnualCap, InsuranceMapping.Terms(request.Coverage));

        // A category newly covered is a new row: added to its own set, so it is inserted rather than
        // taken for an existing row of the loaded plan.
        foreach (var row in plan.Coverage.Where(r => !existing.Contains(r)))
            await unitOfWork.Repository<PayerPlanCoverage>().AddAsync(row, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetPayerPlanActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetPayerPlanActiveCommand, Result>
{
    public async Task<Result> Handle(SetPayerPlanActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayerPlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("PayerPlan.NotFound", $"Plan '{request.Id}' was not found."));

        if (request.IsActive)
            plan.Activate();
        else
            plan.Deactivate();

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// --- handlers: the patient's policy ---------------------------------------------------------------

public sealed class SetPatientInsuranceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetPatientInsuranceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SetPatientInsuranceCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken))
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", "The patient was not found."));

        var plan = await dbContext.PayerPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken);

        if (plan is null || !plan.IsActive
            || !await dbContext.InsurancePayers.AsNoTracking().AnyAsync(p => p.Id == plan.PayerId && p.IsActive, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("PatientInsurance.InvalidPlan", "The plan does not exist or is not active."));

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                // The old policy is ended in its own save, so the one-active-policy index never sees two.
                var current = await dbContext.PatientInsurances.Where(p => p.PatientId == request.PatientId && p.IsActive).ToListAsync(ct);

                foreach (var old in current)
                {
                    old.End();
                    unitOfWork.Repository<PatientInsurance>().Update(old);
                }

                if (current.Count > 0)
                    await unitOfWork.SaveChangesAsync(ct);

                var policy = PatientInsurance.Create(request.PatientId, plan, request.MemberNumber, request.ValidFrom, request.ValidTo);
                await unitOfWork.Repository<PatientInsurance>().AddAsync(policy, ct);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success(policy.Id);
            }, cancellationToken);
        }
        catch (UniqueConstraintViolationException)
        {
            return Result.Failure<Guid>(Error.Conflict("PatientInsurance.Concurrent", "The patient's insurance was changed at the same time. Reload and try again."));
        }
    }
}

public sealed class EndPatientInsuranceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<EndPatientInsuranceCommand, Result>
{
    public async Task<Result> Handle(EndPatientInsuranceCommand request, CancellationToken cancellationToken)
    {
        var current = await dbContext.PatientInsurances.Where(p => p.PatientId == request.PatientId && p.IsActive).ToListAsync(cancellationToken);

        if (current.Count == 0)
            return Result.Failure(Error.NotFound("PatientInsurance.NotFound", "The patient has no active insurance."));

        foreach (var policy in current)
        {
            policy.End();
            unitOfWork.Repository<PatientInsurance>().Update(policy);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class SetChargeApprovalCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetChargeApprovalCommand, Result>
{
    public async Task<Result> Handle(SetChargeApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PatientCharge>();
        var charge = await repository.GetByIdAsync(request.ChargeId, cancellationToken);

        if (charge is null)
            return Result.Failure(Error.NotFound("PatientCharge.NotFound", $"Charge '{request.ChargeId}' was not found."));

        try
        {
            charge.SetApprovalNumber(request.ApprovalNumber);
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
