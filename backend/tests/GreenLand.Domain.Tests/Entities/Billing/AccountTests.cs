using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class AccountTests
{
    [Theory]
    [InlineData(AccountType.Asset, NormalBalance.Debit)]
    [InlineData(AccountType.Expense, NormalBalance.Debit)]
    [InlineData(AccountType.Liability, NormalBalance.Credit)]
    [InlineData(AccountType.Equity, NormalBalance.Credit)]
    [InlineData(AccountType.Revenue, NormalBalance.Credit)]
    public void NormalBalance_DerivesFromAccountType(AccountType type, NormalBalance expected)
    {
        var account = Account.Create("1000", "Test Account", type, isPostingAccount: true);

        Assert.Equal(expected, account.NormalBalance);
    }

    [Fact]
    public void Create_WithoutCode_Throws()
    {
        Assert.Throws<ArgumentException>(() => Account.Create(" ", "Cash", AccountType.Asset, isPostingAccount: true));
    }

    [Fact]
    public void Create_NonPostingHeaderAccount_HasNoParentByDefault()
    {
        var header = Account.Create("1000", "Current Assets", AccountType.Asset, isPostingAccount: false);

        Assert.False(header.IsPostingAccount);
        Assert.Null(header.ParentAccountId);
    }

    [Fact]
    public void Create_ChildAccount_StoresParent()
    {
        var header = Account.Create("1000", "Current Assets", AccountType.Asset, isPostingAccount: false);
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, parentAccountId: header.Id);

        Assert.Equal(header.Id, cash.ParentAccountId);
    }

    [Fact]
    public void Deactivate_ThenReactivate_TogglesIsActive()
    {
        var account = Account.Create("1000", "Cash", AccountType.Asset, isPostingAccount: true);

        account.Deactivate();
        Assert.False(account.IsActive);

        account.Reactivate();
        Assert.True(account.IsActive);
    }

    [Fact]
    public void Create_AsCashAccountWithCategory_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true, cashFlowCategory: CashFlowCategory.Operating));
    }

    [Fact]
    public void Create_AsCashAccount_HasNoCategory()
    {
        var account = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);

        Assert.True(account.IsCashAccount);
        Assert.Null(account.CashFlowCategory);
    }

    [Fact]
    public void Reclassify_ToCategorized_SetsCategoryAndClearsCashFlag()
    {
        var account = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        account.Reclassify(isCashAccount: false, CashFlowCategory.Operating);

        Assert.False(account.IsCashAccount);
        Assert.Equal(CashFlowCategory.Operating, account.CashFlowCategory);
    }

    [Fact]
    public void Reclassify_AsCashAccountWithCategory_Throws()
    {
        var account = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        Assert.Throws<ArgumentException>(() => account.Reclassify(isCashAccount: true, CashFlowCategory.Investing));
    }
}
