using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class NumberingSequenceTests
{
    [Fact]
    public void Create_Valid_StartsAtStartingValue()
    {
        var sequence = NumberingSequence.Create(Guid.NewGuid(), NumberingSequenceType.EmployeeNumber, "EMP-", 5);

        Assert.Equal(1, sequence.NextValue);
        Assert.True(sequence.IsActive);
    }

    [Fact]
    public void Create_WithCustomStartingValue_UsesIt()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.RequisitionNumber, "REQ-", 4, startingValue: 100);

        Assert.Equal(100, sequence.NextValue);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Create_WithInvalidPadding_Throws(int padding)
    {
        Assert.Throws<ArgumentException>(() => NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", padding));
    }

    [Fact]
    public void Create_WithZeroStartingValue_Throws()
    {
        Assert.Throws<ArgumentException>(() => NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 5, startingValue: 0));
    }

    [Fact]
    public void GenerateNext_FormatsWithPrefixAndPadding()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 5);

        var number = sequence.GenerateNext();

        Assert.Equal("EMP-00001", number);
    }

    [Fact]
    public void GenerateNext_IncrementsNextValueOnEachCall()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 3);

        var first = sequence.GenerateNext();
        var second = sequence.GenerateNext();
        var third = sequence.GenerateNext();

        Assert.Equal("EMP-001", first);
        Assert.Equal("EMP-002", second);
        Assert.Equal("EMP-003", third);
        Assert.Equal(4, sequence.NextValue);
    }

    [Fact]
    public void GenerateNext_WithZeroPadding_OmitsLeadingZeros()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.PayrollBatchNumber, "BATCH-", 0, startingValue: 7);

        var number = sequence.GenerateNext();

        Assert.Equal("BATCH-7", number);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesIsActive()
    {
        var sequence = NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 5);

        sequence.Deactivate();
        Assert.False(sequence.IsActive);

        sequence.Activate();
        Assert.True(sequence.IsActive);
    }
}
