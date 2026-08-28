using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class BankAccountTests
{
    private static BankAccount CreateBankAccount() =>
        BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011223344", Guid.NewGuid(), "IL620108000000099999999", "FNBKUS33");

    [Fact]
    public void Create_ValidBankAccount_SetsAllFieldsAndStartsActive()
    {
        var glAccountId = Guid.NewGuid();
        var bankAccount = BankAccount.Create("bnk1", " Main Operating Account ", " First National ", " 0011223344 ", glAccountId, " IBAN123 ", " SWIFT1 ");

        Assert.Equal("BNK1", bankAccount.Code);
        Assert.Equal("Main Operating Account", bankAccount.Name);
        Assert.Equal("First National", bankAccount.BankName);
        Assert.Equal("0011223344", bankAccount.AccountNumber);
        Assert.Equal("IBAN123", bankAccount.Iban);
        Assert.Equal("SWIFT1", bankAccount.Swift);
        Assert.Equal(glAccountId, bankAccount.GlAccountId);
        Assert.True(bankAccount.IsActive);
    }

    [Fact]
    public void Create_WithoutIbanOrSwift_LeavesThemNull()
    {
        var bankAccount = BankAccount.Create("BNK1", "Main", "First National", "0011", Guid.NewGuid());

        Assert.Null(bankAccount.Iban);
        Assert.Null(bankAccount.Swift);
    }

    [Fact]
    public void Create_EmptyCode_Throws() =>
        Assert.Throws<ArgumentException>(() => BankAccount.Create("", "Main", "First National", "0011", Guid.NewGuid()));

    [Fact]
    public void Create_EmptyGlAccountId_Throws() =>
        Assert.Throws<ArgumentException>(() => BankAccount.Create("BNK1", "Main", "First National", "0011", Guid.Empty));

    [Fact]
    public void Deactivate_ActiveBankAccount_SetsIsActiveFalse()
    {
        var bankAccount = CreateBankAccount();

        bankAccount.Deactivate();

        Assert.False(bankAccount.IsActive);
    }

    [Fact]
    public void Reactivate_DeactivatedBankAccount_SetsIsActiveTrue()
    {
        var bankAccount = CreateBankAccount();
        bankAccount.Deactivate();

        bankAccount.Reactivate();

        Assert.True(bankAccount.IsActive);
    }
}
