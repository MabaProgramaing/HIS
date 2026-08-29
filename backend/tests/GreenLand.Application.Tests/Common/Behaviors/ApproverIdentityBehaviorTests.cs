using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Gap-analysis finding (spec §33.2/§33.3): every direct HR approve/reject/decide command -- payroll runs,
/// requisitions, privilege requests, expense claims, attendance adjustments, compensation changes, leave
/// requests, overtime requests, loans, insurance enrollments, shift swaps, OPPE evaluations, probation
/// reviews, committee decisions, offers, calibration adjustments -- took its ApproverId straight from the
/// client request with no check that it was the authenticated caller's own identity. A user holding only
/// the command's plain write permission could submit any other employee's id and have the system record
/// that person as the one who approved/rejected/decided, forging the audit trail. Confirmed live: the
/// payroll run detail page literally offered an "Approving as" dropdown listing every employee in the org.
///
/// <see cref="ApproverIdentityBehavior{TRequest,TResponse}"/> closes this centrally for every command that
/// opts in via <see cref="IRequireCallerAsApprover"/>, the same opt-in-marker-interface pattern already used
/// by <see cref="AuthorizationBehaviorTests"/>'s <see cref="IRequirePermission"/>. Commands reached only by a
/// trusted in-process caller (workflow-outcome-apply handlers replaying a historical actor, MSS approval
/// wrappers resolving the acting manager) call the underlying handler directly and never go through
/// <c>ISender.Send</c>, so they never hit this behavior at all -- this suite only needs to prove the
/// behavior's own short-circuit logic, not re-verify every caller.
/// </summary>
public sealed class ApproverIdentityBehaviorTests
{
    private sealed record ApprovalGatedCommand(Guid ApproverId) : IRequest<Result>, IRequireCallerAsApprover;

    private sealed record ApprovalGatedQuery(Guid ApproverId) : IRequest<Result<string>>, IRequireCallerAsApprover;

    private sealed record PlainCommand : IRequest<Result>;

    private sealed class FakeCurrentEmployeeResolver(Result<Employee> result) : ICurrentEmployeeResolver
    {
        public Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken) =>
            Task.FromResult(result);

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("Not needed for approver-identity checks.");
    }

    private static Employee CreateEmployee(string employeeNumber) => Employee.Create(
        employeeNumber, PersonName.Create("Test", employeeNumber), Gender.Female,
        new DateOnly(1990, 1, 1), new DateOnly(2020, 1, 1), EmployeeType.FullTime, Guid.NewGuid(), 1.0m);

    private static (RequestHandlerDelegate<TResponse> Next, Func<bool> WasInvoked) SpyNext<TResponse>(TResponse response)
        where TResponse : Result
    {
        var invoked = false;

        Task<TResponse> Next(CancellationToken ct)
        {
            invoked = true;
            return Task.FromResult(response);
        }

        return (Next, () => invoked);
    }

    [Fact]
    public async Task Handle_ApproverIdMatchesCaller_InvokesNextAndReturnsItsResultUnchanged()
    {
        var caller = CreateEmployee("CALLER-1");
        var resolver = new FakeCurrentEmployeeResolver(Result.Success(caller));
        var behavior = new ApproverIdentityBehavior<ApprovalGatedCommand, Result>(resolver);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new ApprovalGatedCommand(caller.Id), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }

    [Fact]
    public async Task Handle_ApproverIdIsSomeoneElse_ReturnsForbiddenAndNeverInvokesNext()
    {
        var caller = CreateEmployee("CALLER-1");
        var someoneElse = CreateEmployee("OTHER-1");
        var resolver = new FakeCurrentEmployeeResolver(Result.Success(caller));
        var behavior = new ApproverIdentityBehavior<ApprovalGatedCommand, Result>(resolver);
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new ApprovalGatedCommand(someoneElse.Id), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Approval.ApproverMustBeCaller", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ApproverIdIsSomeoneElse_TypedResponse_ReturnsGenuinelyTypedForbiddenFailure()
    {
        var caller = CreateEmployee("CALLER-1");
        var someoneElse = CreateEmployee("OTHER-1");
        var resolver = new FakeCurrentEmployeeResolver(Result.Success(caller));
        var behavior = new ApproverIdentityBehavior<ApprovalGatedQuery, Result<string>>(resolver);
        var (next, wasInvoked) = SpyNext(Result.Success("should-never-be-seen"));

        var result = await behavior.Handle(new ApprovalGatedQuery(someoneElse.Id), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Approval.ApproverMustBeCaller", result.FirstError.Code);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public async Task Handle_CallerHasNoLinkedEmployee_PropagatesResolverFailureAndNeverInvokesNext()
    {
        var resolver = new FakeCurrentEmployeeResolver(
            Result.Failure<Employee>(Error.Validation("Ess.NoLinkedEmployee", "Your account is not linked to an employee record.")));
        var behavior = new ApproverIdentityBehavior<ApprovalGatedCommand, Result>(resolver);
        var (next, wasInvoked) = SpyNext(Result.Success());

        var result = await behavior.Handle(new ApprovalGatedCommand(Guid.NewGuid()), next, CancellationToken.None);

        Assert.False(wasInvoked());
        Assert.True(result.IsFailure);
        Assert.Equal("Ess.NoLinkedEmployee", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_RequestNotImplementingIRequireCallerAsApprover_AlwaysPassesThrough_EvenWhenResolverWouldFail()
    {
        var resolver = new FakeCurrentEmployeeResolver(
            Result.Failure<Employee>(Error.Validation("Ess.NoLinkedEmployee", "Your account is not linked to an employee record.")));
        var behavior = new ApproverIdentityBehavior<PlainCommand, Result>(resolver);
        var expected = Result.Success();
        var (next, wasInvoked) = SpyNext(expected);

        var result = await behavior.Handle(new PlainCommand(), next, CancellationToken.None);

        Assert.True(wasInvoked());
        Assert.Same(expected, result);
    }
}
