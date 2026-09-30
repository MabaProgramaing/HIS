using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Billing.Quotations;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.Quotation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>Quotation approval (spec §16) is definition-driven, like sales-order approval: with no published
/// definition sending a quotation sends it; with one, the quotation waits until the workflow approves it.</summary>
public class QuotationApprovalWorkflowTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly AppUser _seller;
    private readonly AppUser _manager;
    private readonly Guid _customerId;

    public QuotationApprovalWorkflowTests()
    {
        _seller = AppUser.Create("seller", "hash", PersonName.Create("Omar", "Zaid"), ContactInfo.Create("omar@example.com"));
        _manager = AppUser.Create("manager", "hash", PersonName.Create("Mona", "Said"), ContactInfo.Create("mona@example.com"));
        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);

        _fixture.DbContext.AppUsers.AddRange(_seller, _manager);
        // Billing documents are numbered per fiscal year (DocumentNumberGenerator), so the quotation dated
        // 2026-03-02 below needs a year that covers it.
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _customerId = customer.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private void PublishDefinition()
    {
        var definition = WorkflowDefinition.Create(QuotationWorkflowCodes.DefinitionCode, "Quotation approval", "billing", "Quotation", null);
        var version = WorkflowDefinitionVersion.Create(definition.Id, 1, $$$"""
            {
              "start": "managerApproval",
              "steps": [
                {
                  "key": "managerApproval", "type": "Approval",
                  "taskTitle": "Approve quotation {{number}}",
                  "assignee": { "resolver": "SpecificUser", "userId": "{{{_manager.Id}}}" },
                  "next": "done"
                },
                { "key": "done", "type": "Terminal", "outcome": "Completed" }
              ]
            }
            """, null);
        version.Publish(_manager.Id, DateTimeOffset.UtcNow);

        _fixture.DbContext.PlatformWorkflowDefinitions.Add(definition);
        _fixture.DbContext.WorkflowDefinitionVersions.Add(version);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Quotation> SentQuotationAsync()
    {
        var created = await new CreateQuotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateQuotationCommand(_customerId, new DateOnly(2026, 3, 2), new DateOnly(2026, 4, 1), "Offer",
                [new SalesInvoiceLineInput(null, "Installation", 1m, 500m, null, 0m, null, null, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var quotation = await _fixture.DbContext.Quotations.Include(q => q.Lines).FirstAsync(q => q.Id == created.Value);
        quotation.Send(DateTimeOffset.UtcNow);
        quotation.ClearDomainEvents();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return quotation;
    }

    private Task SendNotificationAsync(Quotation quotation) =>
        new StartQuotationWorkflowHandler(
                _fixture.DbContext, new FakeCurrentUserService { UserId = _seller.Id }, _clock,
                new WorkflowEngine(_fixture.DbContext, _clock), NullLogger<StartQuotationWorkflowHandler>.Instance)
            .Handle(new DomainEventNotification<QuotationSentDomainEvent>(
                new QuotationSentDomainEvent(quotation.Id, quotation.Number, quotation.Revision, quotation.CustomerId, quotation.Total)), CancellationToken.None);

    [Fact]
    public async Task WithoutAPublishedDefinition_SendingSendsTheQuotation()
    {
        var quotation = await SentQuotationAsync();

        await SendNotificationAsync(quotation);

        var stored = await _fixture.DbContext.Quotations.AsNoTracking().FirstAsync(q => q.Id == quotation.Id);
        Assert.Equal(QuotationStatus.Sent, stored.Status);
        Assert.Empty(_fixture.DbContext.PlatformWorkflowInstances);
    }

    [Fact]
    public async Task WithAPublishedDefinition_TheQuotationWaitsForApproval_AndApprovalSendsIt()
    {
        PublishDefinition();
        var quotation = await SentQuotationAsync();

        await SendNotificationAsync(quotation);
        _fixture.DbContext.ChangeTracker.Clear();

        var pending = await _fixture.DbContext.Quotations.AsNoTracking().FirstAsync(q => q.Id == quotation.Id);
        Assert.Equal(QuotationStatus.PendingApproval, pending.Status);
        Assert.Null(pending.SentAt);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking().SingleAsync();
        await new ApplyQuotationOutcomeHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApplyQuotationOutcomeHandler>.Instance)
            .Handle(new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                new WorkflowInstanceCompletedDomainEvent(instance.Id, QuotationWorkflowCodes.DefinitionCode, QuotationWorkflowCodes.SourceModule, QuotationWorkflowCodes.EntityType, instance.SourceEntityId)),
                CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var approved = await _fixture.DbContext.Quotations.AsNoTracking().FirstAsync(q => q.Id == quotation.Id);
        Assert.Equal(QuotationStatus.Sent, approved.Status);
        Assert.NotNull(approved.SentAt);
    }
}
