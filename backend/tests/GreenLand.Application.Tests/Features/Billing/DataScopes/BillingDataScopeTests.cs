using GreenLand.Application.Common.Services;
using GreenLand.Application.Features.Billing.DataScopes.Commands.SetBillingDataScope;
using GreenLand.Application.Features.Billing.DataScopes.Queries.ListBillingDataScopes;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.DataScopes;

/// <summary>Spec §60 Data Scope Permissions -- "User can view invoices BUT only for Hebron Branch."</summary>
public class BillingDataScopeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new();
    private readonly Guid _userId;
    private readonly Guid _branchId;
    private readonly Guid _companyId;

    public BillingDataScopeTests()
    {
        var appUser = AppUser.Create("clerk", "hash", PersonName.Create("Clerk", "Person"), ContactInfo.Create("clerk@example.com"));
        var branch = Branch.Create("HEB", "Hebron");
        var company = Company.Create("MAIN", "Main Co");

        _fixture.DbContext.AppUsers.Add(appUser);
        _fixture.DbContext.Branches.Add(branch);
        _fixture.DbContext.Companies.Add(company);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        (_userId, _branchId, _companyId) = (appUser.Id, branch.Id, company.Id);
        _user.UserId = _userId;
    }

    public void Dispose() => _fixture.Dispose();

    // ---- resolver -----------------------------------------------------------------------------------

    [Fact]
    public async Task Resolver_NoAssignment_IsUnrestricted()
    {
        var resolver = new BillingDataScopeResolver(_fixture.DbContext, _user);

        Assert.Null(await resolver.ResolveRestrictedBranchIdAsync(CancellationToken.None));
        Assert.Null(await resolver.ResolveRestrictedCompanyIdAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Resolver_WithAnAssignment_RestrictsToItsBranchAndCompany()
    {
        _fixture.DbContext.BillingDataScopes.Add(BillingDataScope.Create(_userId, _branchId, _companyId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _user.GrantedPermissions = ["billing:sales-invoices:read"]; // neither cross-branch nor cross-company granted
        var resolver = new BillingDataScopeResolver(_fixture.DbContext, _user);

        Assert.Equal(_branchId, await resolver.ResolveRestrictedBranchIdAsync(CancellationToken.None));
        Assert.Equal(_companyId, await resolver.ResolveRestrictedCompanyIdAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Resolver_HoldingCrossBranchPermission_IsNeverRestrictedOnBranch_ButStillIsOnCompany()
    {
        _fixture.DbContext.BillingDataScopes.Add(BillingDataScope.Create(_userId, _branchId, _companyId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _user.GrantedPermissions = [BillingDataScopeResolver.CrossBranchPermissionCode];
        var resolver = new BillingDataScopeResolver(_fixture.DbContext, _user);

        Assert.Null(await resolver.ResolveRestrictedBranchIdAsync(CancellationToken.None));
        Assert.Equal(_companyId, await resolver.ResolveRestrictedCompanyIdAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Resolver_AssignmentNamesOnlyOneDimension_LeavesTheOtherUnrestricted()
    {
        _fixture.DbContext.BillingDataScopes.Add(BillingDataScope.Create(_userId, _branchId, companyId: null));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _user.GrantedPermissions = ["billing:sales-invoices:read"]; // neither cross-branch nor cross-company granted
        var resolver = new BillingDataScopeResolver(_fixture.DbContext, _user);

        Assert.Equal(_branchId, await resolver.ResolveRestrictedBranchIdAsync(CancellationToken.None));
        Assert.Null(await resolver.ResolveRestrictedCompanyIdAsync(CancellationToken.None));
    }

    // ---- admin CRUD -----------------------------------------------------------------------------------

    [Fact]
    public async Task Set_ForAUserWithNoAssignmentYet_CreatesOne()
    {
        var result = await new SetBillingDataScopeCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetBillingDataScopeCommand(_userId, _branchId, _companyId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var scope = await _fixture.DbContext.BillingDataScopes.AsNoTracking().SingleAsync(s => s.UserId == _userId);
        Assert.Equal(_branchId, scope.BranchId);
        Assert.Equal(_companyId, scope.CompanyId);
    }

    [Fact]
    public async Task Set_ForAUserWithAnExistingAssignment_UpdatesItInPlace()
    {
        _fixture.DbContext.BillingDataScopes.Add(BillingDataScope.Create(_userId, _branchId, _companyId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new SetBillingDataScopeCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetBillingDataScopeCommand(_userId, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, await _fixture.DbContext.BillingDataScopes.CountAsync());
        var scope = await _fixture.DbContext.BillingDataScopes.AsNoTracking().SingleAsync(s => s.UserId == _userId);
        Assert.Null(scope.BranchId);
        Assert.Null(scope.CompanyId);
    }

    [Fact]
    public async Task Set_UnknownUser_Fails()
    {
        var result = await new SetBillingDataScopeCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetBillingDataScopeCommand(Guid.NewGuid(), _branchId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BillingDataScope.UserNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Set_DeactivatedBranch_IsRejected()
    {
        var branch = await _fixture.DbContext.Branches.FirstAsync(b => b.Id == _branchId);
        branch.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new SetBillingDataScopeCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetBillingDataScopeCommand(_userId, _branchId, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BillingDataScope.InvalidBranch", result.FirstError.Code);
    }

    [Fact]
    public async Task List_ResolvesBranchAndCompanyCodesAlongsideTheAssignment()
    {
        _fixture.DbContext.BillingDataScopes.Add(BillingDataScope.Create(_userId, _branchId, _companyId));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new ListBillingDataScopesQueryHandler(_fixture.DbContext).Handle(new ListBillingDataScopesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = Assert.Single(result.Value);
        Assert.Equal(_userId, dto.UserId);
        Assert.Equal("HEB", dto.BranchCode);
        Assert.Equal("MAIN", dto.CompanyCode);
    }
}
