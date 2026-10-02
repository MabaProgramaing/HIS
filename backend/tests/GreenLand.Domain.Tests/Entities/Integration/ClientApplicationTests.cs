using GreenLand.Domain.Entities.Integration;

namespace GreenLand.Domain.Tests.Entities.Integration;

public class ClientApplicationTests
{
    [Fact]
    public void Create_NormalisesScopes_SortedDistinctAndTrimmed()
    {
        var app = ClientApplication.Create("  POS  ", "  in-store  ", [" billing:b:read", "billing:a:read", "billing:b:read", ""]);

        Assert.Equal("POS", app.Name);
        Assert.Equal("in-store", app.Description);
        Assert.Equal(["billing:a:read", "billing:b:read"], app.Scopes);
        Assert.True(app.IsActive);
    }

    [Fact]
    public void Create_WithNoScopes_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClientApplication.Create("POS", null, []));
        Assert.Throws<ArgumentException>(() => ClientApplication.Create("POS", null, ["  ", ""]));
    }

    [Fact]
    public void Create_WithoutAName_Throws()
    {
        Assert.Throws<ArgumentException>(() => ClientApplication.Create("  ", null, ["billing:a:read"]));
    }

    [Fact]
    public void AScopeContainingAComma_Throws_BecauseScopesAreStoredCommaSeparated()
    {
        Assert.Throws<ArgumentException>(() => ClientApplication.Create("POS", null, ["billing:a:read,billing:b:read"]));
    }

    [Fact]
    public void Update_ReplacesScopesAndDescription()
    {
        var app = ClientApplication.Create("POS", "old", ["billing:a:read"]);

        app.Update("new", ["billing:c:read"]);

        Assert.Equal("new", app.Description);
        Assert.Equal(["billing:c:read"], app.Scopes);
    }

    [Fact]
    public void Update_CannotLeaveTheApplicationWithNoScopes()
    {
        var app = ClientApplication.Create("POS", null, ["billing:a:read"]);

        Assert.Throws<ArgumentException>(() => app.Update(null, []));
        Assert.Equal(["billing:a:read"], app.Scopes);
    }

    [Fact]
    public void DeactivateAndReactivate_Toggle()
    {
        var app = ClientApplication.Create("POS", null, ["billing:a:read"]);

        app.Deactivate();
        Assert.False(app.IsActive);

        app.Reactivate();
        Assert.True(app.IsActive);
    }
}
