using GreenLand.Application.Features.Hr.Candidates.Queries.FindDuplicateCandidates;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Candidates;

/// <summary>
/// P1 gap-analysis finding (docs/backend/HR/2026-08-28-hr-spec-gap-analysis-and-execution-plan.md):
/// no duplicate-detection existed for HR candidates, despite the exact pattern already existing for
/// EMR patients (<c>Emr.Patients.FindDuplicateCandidatesQueryHandler</c>), which this mirrors.
/// </summary>
public sealed class FindDuplicateCandidatesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _candidateId;

    private static Candidate CreateCandidate(
        string candidateNumber, string firstName, string lastName, string email, string? phone,
        DateOnly? dateOfBirth, string? nationalId) =>
        Candidate.Create(
            candidateNumber, PersonName.Create(firstName, lastName), email, phone, dateOfBirth, Gender.Female,
            nationality: null, nationalId: nationalId, passportNumber: null, currentEmployer: null, currentJobTitle: null,
            currentSalary: null, expectedSalary: null, noticePeriodDays: null, availabilityDate: null, specialty: null,
            skillsSummary: null, licensesSummary: null, certificationsSummary: null,
            recruitmentSource: RecruitmentSource.JobBoard, referredByEmployeeId: null, notes: null);

    public FindDuplicateCandidatesQueryHandlerTests()
    {
        var candidate = CreateCandidate("CAN-0001", "Amina", "Haddad", "amina.haddad@example.com", "0791234567", new DateOnly(1990, 1, 1), "9901012345");
        _fixture.DbContext.Candidates.Add(candidate);
        _candidateId = candidate.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task FindDuplicates_ByExistingCandidateId_ScoresNationalIdMatchAsCertain()
    {
        var duplicate = CreateCandidate("CAN-0002", "Amina", "H.", "different@example.com", "0700000000", new DateOnly(1985, 5, 5), "9901012345");
        var unrelated = CreateCandidate("CAN-0003", "Sara", "Ali", "sara.ali@example.com", "0799999999", new DateOnly(1992, 3, 3), "1234567890");
        _fixture.DbContext.Candidates.AddRange(duplicate, unrelated);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new FindDuplicateCandidatesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateCandidatesQuery(_candidateId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var top = Assert.Single(result.Value, c => c.CandidateId == duplicate.Id);
        Assert.Equal(1.0m, top.Score);
        Assert.Contains("NationalId", top.MatchedOn);
        Assert.DoesNotContain(result.Value, c => c.CandidateId == unrelated.Id);
    }

    [Fact]
    public async Task FindDuplicates_PreRegistrationProbe_MatchesEmail()
    {
        var handler = new FindDuplicateCandidatesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(
            new FindDuplicateCandidatesQuery(Email: "amina.haddad@example.com"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value);
        Assert.Equal(_candidateId, candidate.CandidateId);
        Assert.Contains("Email", candidate.MatchedOn);
    }

    [Fact]
    public async Task FindDuplicates_NoIdentifyingFieldsSupplied_ReturnsEmpty()
    {
        var handler = new FindDuplicateCandidatesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new FindDuplicateCandidatesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
