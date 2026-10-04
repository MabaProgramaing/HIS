using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Mss.Approvals;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Mss;

/// <summary>
/// The queue promised a decision the same API refuses. <c>ApproveShiftSwapRequest</c> and
/// <c>RejectShiftSwapRequest</c> both answer <c>ShiftSwapRequest.CannotApproveOwnRequest</c> to
/// anyone who is a party to the swap, and this list did not know that -- so a manager whose own
/// shift was the one being asked for saw the request sitting in her queue with two buttons that
/// could only ever fail, and nothing saying somebody else had to settle it.
/// <para>
/// On a real server because the handler orders by <c>CreatedAt</c>, a <see cref="DateTimeOffset"/>,
/// which SQLite cannot translate into ORDER BY -- the documented reason <c>PostgresFixture</c>
/// exists. The seeding is done once and shared, since each of these databases is a clone.
/// </para>
/// </summary>
public sealed class MssShiftSwapApprovalQueueTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _fixture = new();
    private readonly Guid _managerId;
    private readonly Guid _reportId;
    private readonly Guid _colleagueId;
    private readonly Guid _managerEntryId;
    private readonly Guid _reportEntryId;
    private readonly Guid _colleagueEntryId;
    private readonly Employee _manager;

    public MssShiftSwapApprovalQueueTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS-1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        position.MarkFilled();

        var shift = Shift.Create(
            facility.Id, "D12", "Day 12h", ShiftType.TwelveHour, new TimeOnly(7, 0), new TimeOnly(19, 0),
            crossesMidnight: false, breakMinutes: 45, gracePeriodMinutes: 10, minimumHours: 11m,
            maximumHours: 12m, nightWindowStart: null, nightWindowEnd: null);

        var manager = Employee(position.Id, "MGR-1", "Noura", "K");
        var report = Employee(position.Id, "EMP-1", "Sara", "H");
        var colleague = Employee(position.Id, "EMP-2", "Layla", "M");

        var period = RosterPeriod.Create(orgUnit.Id, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 14));

        _fixture.DbContext.AddRange(
            organization, facility, orgUnit, jobFamily, job, position, shift, manager, report, colleague, period);
        _fixture.DbContext.SaveChanges();

        var managerEntry = RosterEntry.Create(period.Id, manager.Id, shift.Id, new DateOnly(2026, 3, 4), null);
        var reportEntry = RosterEntry.Create(period.Id, report.Id, shift.Id, new DateOnly(2026, 3, 5), null);
        var colleagueEntry = RosterEntry.Create(period.Id, colleague.Id, shift.Id, new DateOnly(2026, 3, 6), null);

        _fixture.DbContext.AddRange(managerEntry, reportEntry, colleagueEntry);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _manager = manager;
        _managerId = manager.Id;
        _reportId = report.Id;
        _colleagueId = colleague.Id;
        _managerEntryId = managerEntry.Id;
        _reportEntryId = reportEntry.Id;
        _colleagueEntryId = colleagueEntry.Id;

        Employee Employee(Guid positionId, string number, string first, string last) =>
            Domain.Entities.Hr.Employee.Create(
                number, PersonName.Create(first, last), Gender.Female, new DateOnly(1990, 1, 1),
                new DateOnly(2020, 1, 1), EmployeeType.FullTime, positionId, 1.0m);
    }

    [RequiresPostgresFact]
    public async Task A_swap_between_two_reports_is_the_managers_to_decide()
    {
        RaiseSwap(_reportId, _reportEntryId, _colleagueId, _colleagueEntryId);

        var queue = await QueueAsync();

        var row = Assert.Single(queue);
        Assert.Equal(_reportId, row.RequesterEmployeeId);
    }

    [RequiresPostgresFact]
    public async Task A_swap_asking_for_the_managers_own_shift_is_not()
    {
        // She is the target, so both decision endpoints refuse her. Listing it would offer her a
        // choice she does not have.
        RaiseSwap(_reportId, _reportEntryId, _managerId, _managerEntryId);

        Assert.Empty(await QueueAsync());
    }

    [RequiresPostgresFact]
    public async Task One_she_cannot_decide_does_not_hide_one_she_can()
    {
        RaiseSwap(_reportId, _reportEntryId, _managerId, _managerEntryId);
        RaiseSwap(_colleagueId, _colleagueEntryId, _reportId, _reportEntryId);

        var row = Assert.Single(await QueueAsync());

        Assert.Equal(_colleagueId, row.RequesterEmployeeId);
    }

    [RequiresPostgresFact]
    public async Task A_swap_already_settled_is_not_waiting_on_anyone()
    {
        var swapId = RaiseSwap(_reportId, _reportEntryId, _colleagueId, _colleagueEntryId).Id;

        _fixture.DbContext.ShiftSwapRequests.Single(s => s.Id == swapId).Reject(_managerId, "No cover", Now);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await QueueAsync());
    }

    private ShiftSwapRequest RaiseSwap(Guid requesterId, Guid requesterEntryId, Guid targetId, Guid targetEntryId)
    {
        var swap = ShiftSwapRequest.Create(
            ShiftSwapType.Swap, requesterId, requesterEntryId, targetId, targetEntryId, "Exam");

        _fixture.DbContext.ShiftSwapRequests.Add(swap);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return swap;
    }

    private async Task<List<Application.Features.Hr.ShiftMarketplace.DTOs.ShiftSwapRequestDto>> QueueAsync()
    {
        var handler = new MssListPendingShiftSwapApprovalsQueryHandler(
            new StubTeamResolver(_manager, [_reportId, _colleagueId]), _fixture.DbContext);

        var result = await handler.Handle(new MssListPendingShiftSwapApprovalsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private sealed class StubTeamResolver(Employee manager, IReadOnlyList<Guid> reports) : ICurrentEmployeeResolver
    {
        public Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken)
            => Task.FromResult(Result.Success(manager));

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken)
            => Task.FromResult(Result.Success(new ManagerTeamContext(manager, reports)));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
