using GreenLand.Application.Features.Emr.Surgery.Commands;
using GreenLand.Application.Features.Emr.Surgery.Queries;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Surgery;

/// <summary>
/// The operative record is staged (spec §29): the guards that stop a case being started without
/// consent and a checklist, and stop it being signed before it has been written, are the point of
/// the model -- they are what a paper theatre list cannot enforce.
/// </summary>
public class SurgeryCaseWorkflowTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Patient _patient;
    private readonly AppUser _surgeon;

    public SurgeryCaseWorkflowTests()
    {
        _patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _surgeon = AppUser.Create("dr.rana", "hash", PersonName.Create("Rana", "Nasser"), ContactInfo.Create("rana@example.com"));
        _fixture.DbContext.Patients.Add(_patient);
        _fixture.DbContext.AppUsers.Add(_surgeon);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public void Start_IsRefusedWithoutConsentAndSafetyChecklist()
    {
        var surgeryCase = BookedCase();

        var withoutAnything = Assert.Throws<InvalidOperationException>(() => surgeryCase.Start(DateTimeOffset.UtcNow));
        Assert.Contains("consent", withoutAnything.Message, StringComparison.OrdinalIgnoreCase);

        surgeryCase.RecordPreOperative(Guid.NewGuid(), safetyChecklistCompleted: false, null, null, null, null);

        var withoutChecklist = Assert.Throws<InvalidOperationException>(() => surgeryCase.Start(DateTimeOffset.UtcNow));
        Assert.Contains("checklist", withoutChecklist.Message, StringComparison.OrdinalIgnoreCase);

        surgeryCase.RecordPreOperative(Guid.NewGuid(), safetyChecklistCompleted: true, null, null, null, null);
        surgeryCase.Start(DateTimeOffset.UtcNow);

        Assert.Equal(SurgeryCaseStatus.InTheatre, surgeryCase.Status);
    }

    [Fact]
    public void OperativeReport_CannotBeSignedBeforeItIsWritten()
    {
        var surgeryCase = ReadyForRecovery();

        var unwritten = Assert.Throws<InvalidOperationException>(
            () => surgeryCase.SignOperativeReport(_surgeon.Id, DateTimeOffset.UtcNow));
        Assert.Contains("written", unwritten.Message, StringComparison.OrdinalIgnoreCase);

        surgeryCase.RecordPostOperative(null, "Acute appendicitis", "Uneventful", "Rest", ProcedureOutcome.Successful, "Report text");
        surgeryCase.SignOperativeReport(_surgeon.Id, DateTimeOffset.UtcNow);

        Assert.Equal(SurgeryCaseStatus.Completed, surgeryCase.Status);
        Assert.NotNull(surgeryCase.ReportSignedAt);
    }

    [Fact]
    public void SignedCase_IsReadOnly()
    {
        var surgeryCase = ReadyForRecovery();
        surgeryCase.RecordPostOperative(null, null, null, null, ProcedureOutcome.Successful, "Report text");
        surgeryCase.SignOperativeReport(_surgeon.Id, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(
            () => surgeryCase.RecordPostOperative(null, null, "Changed my mind", null, null, "Rewritten"));
    }

    [Fact]
    public async Task TheatreList_ShowsOnlyCasesStillInFlight()
    {
        var booked = BookedCase();
        var cancelled = BookedCase();
        cancelled.Cancel("Patient unwell");

        _fixture.DbContext.SurgeryCases.AddRange(booked, cancelled);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetTheatreListQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetTheatreListQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var item = Assert.Single(result.Value);
        Assert.Equal(booked.Id, item.Id);
        Assert.Equal("Haddad", item.PatientLastName);
        Assert.Equal("Rana Nasser", item.PrimarySurgeonName);
        Assert.False(item.ConsentRecorded);
        Assert.False(item.SafetyChecklistCompleted);
    }

    [Fact]
    public async Task BookSurgeryCase_RejectsAnUnknownPatient()
    {
        var handler = new BookSurgeryCaseCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new BookSurgeryCaseCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, _surgeon.Id, PlannedProcedureName: "Appendicectomy"),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public void EstimatedBloodLoss_IsANumberInMillilitres_WithAReadableSnapshot()
    {
        var surgeryCase = InTheatre();

        surgeryCase.RecordIntraOperative(null, null, null, null, null, "about a lot", null, estimatedBloodLossMl: 350);

        Assert.Equal(350, surgeryCase.EstimatedBloodLossMl);
        // The number wins over any text, and the text column reads the same for old and new records.
        Assert.Equal("350 mL", surgeryCase.EstimatedBloodLoss);
        Assert.Throws<ArgumentException>(() =>
            surgeryCase.RecordIntraOperative(null, null, null, null, null, null, null, estimatedBloodLossMl: -1));
    }

    [Fact]
    public void EstimatedBloodLoss_OutsideAPlausibleRange_FailsValidation()
    {
        var command = new RecordIntraOperativeCommand(
            Guid.NewGuid(), null, null, null, null, null, null, null, EstimatedBloodLossMl: 60_000);

        Assert.False(new RecordIntraOperativeCommandValidator().Validate(command).IsValid);
    }

    private SurgeryCase InTheatre()
    {
        var surgeryCase = BookedCase();
        surgeryCase.RecordPreOperative(Guid.NewGuid(), safetyChecklistCompleted: true, null, null, null, null);
        surgeryCase.Start(DateTimeOffset.UtcNow);
        return surgeryCase;
    }

    private SurgeryCase BookedCase() => SurgeryCase.Book(
        _patient.Id, "Appendicectomy", _surgeon.Id, DateTimeOffset.UtcNow.AddHours(2), Laterality.NotApplicable);

    private SurgeryCase ReadyForRecovery()
    {
        var surgeryCase = BookedCase();
        surgeryCase.RecordPreOperative(Guid.NewGuid(), safetyChecklistCompleted: true, null, null, null, null);
        surgeryCase.Start(DateTimeOffset.UtcNow.AddMinutes(-60));
        surgeryCase.MoveToRecovery(DateTimeOffset.UtcNow);
        return surgeryCase;
    }

    public void Dispose() => _fixture.Dispose();
}
