using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class EmploymentContractTests
{
    [Fact]
    public void Activate_FromDraft_Succeeds()
    {
        var contract = CreateValidContract();

        contract.Activate();

        Assert.Equal(ContractStatus.Active, contract.Status);
    }

    [Fact]
    public void SendForSignature_FromDraft_SetsPendingSignature()
    {
        var contract = CreateValidContract();

        contract.SendForSignature();

        Assert.Equal(ContractStatus.PendingSignature, contract.Status);
    }

    [Fact]
    public void SendForSignature_WhenNotDraft_Throws()
    {
        var contract = CreateValidContract();
        contract.Activate();

        Assert.Throws<InvalidOperationException>(() => contract.SendForSignature());
    }

    [Fact]
    public void Activate_FromPendingSignatureWithoutBothSignatures_Throws()
    {
        var contract = CreateValidContract();
        contract.SendForSignature();

        Assert.Throws<InvalidOperationException>(() => contract.Activate());
    }

    [Fact]
    public void Activate_FromPendingSignatureWithOnlyEmployeeSignature_Throws()
    {
        var contract = CreateValidContract();
        contract.SendForSignature();
        contract.SignByEmployee("Jane Doe", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => contract.Activate());
    }

    [Fact]
    public void Activate_FromPendingSignatureWithBothSignatures_Succeeds()
    {
        var contract = CreateValidContract();
        contract.SendForSignature();
        contract.SignByEmployee("Jane Doe", DateTimeOffset.UtcNow);
        contract.SignByHr("HR Admin", DateTimeOffset.UtcNow);

        contract.Activate();

        Assert.Equal(ContractStatus.Active, contract.Status);
    }

    [Fact]
    public void SignByEmployee_WhenNotPendingSignature_Throws()
    {
        var contract = CreateValidContract();

        Assert.Throws<InvalidOperationException>(() => contract.SignByEmployee("Jane Doe", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void SignByHr_WhenNotPendingSignature_Throws()
    {
        var contract = CreateValidContract();

        Assert.Throws<InvalidOperationException>(() => contract.SignByHr("HR Admin", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkSuperseded_FromPendingSignature_Succeeds()
    {
        var contract = CreateValidContract();
        contract.SendForSignature();

        contract.MarkSuperseded();

        Assert.Equal(ContractStatus.Superseded, contract.Status);
    }

    private static EmploymentContract CreateValidContract() =>
        EmploymentContract.Create(
            "CTR-0001", Guid.NewGuid(), Guid.NewGuid(), ContractType.Permanent,
            new DateOnly(2026, 1, 1), null, 3, 30, 5000m, 500m, 40m, null);
}
