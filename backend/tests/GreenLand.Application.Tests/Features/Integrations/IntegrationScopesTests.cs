using GreenLand.Application.Features.Integrations;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// An API key is a long-lived secret in someone else's configuration, so what it may be granted is
/// deliberately narrower than what a person may hold.
/// </summary>
public class IntegrationScopesTests
{
    [Theory]
    [InlineData("billing:sales-invoices:read")]
    [InlineData("billing:sales-invoices:write")]
    [InlineData("billing:sales-invoices:post")]
    [InlineData("billing:customer-payments:write")]
    [InlineData("billing:customers:read")]
    public void OrdinaryBillingPermissions_AreGrantable(string code)
    {
        Assert.True(IntegrationScopes.IsGrantable(code));
    }

    [Theory]
    [InlineData("billing:journal-entries:approve")]
    [InlineData("billing:journal-entries:reverse")]
    [InlineData("billing:fiscal-years:reopen")]
    [InlineData("billing:fiscal-periods:reopen")]
    [InlineData("billing:purchase-invoices:override-match")]
    [InlineData("billing:suppliers:set-status")]
    [InlineData("billing:customer-payments:cancel")]
    [InlineData("billing:supplier-payments:cancel")]
    public void PermissionsThatKeepAPersonInTheLoop_AreNotGrantable(string code)
    {
        Assert.False(IntegrationScopes.IsGrantable(code));
    }

    [Theory]
    [InlineData("integrations:client-applications:read")]
    [InlineData("integrations:client-applications:manage-keys")]
    [InlineData("admin:users:create")]
    [InlineData("inventory:items:read")]
    [InlineData("hr:employees:read")]
    [InlineData("emr:patients:read")]
    [InlineData("module:billing")]
    [InlineData("")]
    public void AnythingOutsideBilling_IsNotGrantable(string code)
    {
        Assert.False(IntegrationScopes.IsGrantable(code));
    }

    /// <summary>A prefix match must not be fooled by a lookalike.</summary>
    [Theory]
    [InlineData("Billing:customers:read")]
    [InlineData("billingx:customers:read")]
    [InlineData("xbilling:customers:read")]
    public void Lookalikes_AreNotGrantable(string code)
    {
        Assert.False(IntegrationScopes.IsGrantable(code));
    }
}
