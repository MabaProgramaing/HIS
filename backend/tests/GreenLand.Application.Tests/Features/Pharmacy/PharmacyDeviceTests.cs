using GreenLand.Application.Features.Pharmacy.Devices;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.ValueObjects;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The device adapter contract (spec §43; HIS-115).
///
/// <para>
/// The load-bearing assertion in this file is that <b>dispatched is not done</b>. Everything else —
/// the replay guard, the timeout sweep, the late acknowledgement — exists to keep that true when the
/// machine misbehaves.
/// </para>
/// </summary>
public class PharmacyDeviceTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly SimulatorPharmacyDeviceAdapter _simulator = new();

    private readonly List<string> _scratchDirectories = [];

    private PharmacyDeviceDispatcher Dispatcher(params IPharmacyDeviceAdapter[] adapters) =>
        new(_fixture.DbContext, _fixture.UnitOfWork,
            adapters.Length == 0 ? [_simulator] : adapters,
            _currentUser, _clock, NullLogger<PharmacyDeviceDispatcher>.Instance);

    private RegisterPharmacyDeviceCommandHandler Register() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private AcknowledgePharmacyDeviceCommandCommandHandler Acknowledge() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock);

    private ReconcilePharmacyDeviceCommandsCommandHandler Reconcile() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _clock);

    // ---- Dispatched is not done ------------------------------------------------------------------

    [Fact]
    public async Task ADispatchedCommand_IsNotComplete_UntilTheDeviceSaysSo()
    {
        var deviceId = await RegisterSimulatorAsync();

        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "^XA^FO^XZ", "DISP-1", CancellationToken.None);

        Assert.True(sent.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var dispatched = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync(c => c.Id == sent.Value);

        Assert.Equal(PharmacyDeviceCommandStatus.Dispatched, dispatched.Status);
        Assert.False(dispatched.IsComplete);
        Assert.Equal(1, dispatched.AttemptCount);
        Assert.Equal("SIM-DISP-1", dispatched.DeviceReference);

        var acknowledged = await Acknowledge().Handle(
            new AcknowledgePharmacyDeviceCommandCommand(deviceId, "DISP-1", "JOB-42"), CancellationToken.None);

        Assert.True(acknowledged.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var done = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync(c => c.Id == sent.Value);

        Assert.Equal(PharmacyDeviceCommandStatus.Acknowledged, done.Status);
        Assert.True(done.IsComplete);
        Assert.Equal("JOB-42", done.DeviceReference);
    }

    /// <summary>The simulator deliberately does not acknowledge for the device. It is not the device.</summary>
    [Fact]
    public async Task TheSimulator_TakesTheCommandAndDoesNotAcknowledgeItsOwnWork()
    {
        var deviceId = await RegisterSimulatorAsync();

        await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "SIM-1", CancellationToken.None);

        var handed = Assert.Single(_simulator.Sent);
        Assert.Equal("PrintLabel", handed.CommandType);
        Assert.Equal("payload", handed.Payload);
        Assert.Equal("SIM-1", handed.CorrelationKey);

        _fixture.DbContext.ChangeTracker.Clear();

        var command = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync();
        Assert.False(command.IsComplete);
    }

    // ---- Replay ----------------------------------------------------------------------------------

    /// <summary>A user pressing the button twice must not produce two labels.</summary>
    [Fact]
    public async Task TheSameCorrelationKeyTwice_ReturnsTheFirstCommandAndSendsNothingAgain()
    {
        var deviceId = await RegisterSimulatorAsync();

        var first = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "REPLAY-1", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "REPLAY-1", CancellationToken.None);

        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value, second.Value);

        // The device saw it once.
        Assert.Single(_simulator.Sent);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1, await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task TheSameKeyOnADifferentDevice_IsADifferentCommand()
    {
        var first = await RegisterSimulatorAsync("SIM-A");
        var second = await RegisterSimulatorAsync("SIM-B");

        await Dispatcher().DispatchAsync(first, "PrintLabel", "payload", "SHARED", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await Dispatcher().DispatchAsync(second, "PrintLabel", "payload", "SHARED", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(2, await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().CountAsync());
    }

    // ---- Timeout ---------------------------------------------------------------------------------

    [Fact]
    public async Task ADispatchedCommandNobodyAcknowledged_TimesOutAfterTheDeviceWindow()
    {
        var deviceId = await RegisterSimulatorAsync(timeoutSeconds: 60);

        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "TIMEOUT-1", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        // Inside the window: nothing moves.
        _clock.UtcNow = _clock.UtcNow.AddSeconds(30);
        var early = await Reconcile().Handle(new ReconcilePharmacyDeviceCommandsCommand(), CancellationToken.None);

        Assert.Equal(0, early.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        // Past it: it becomes TimedOut, which is not Failed.
        _clock.UtcNow = _clock.UtcNow.AddSeconds(60);
        var late = await Reconcile().Handle(new ReconcilePharmacyDeviceCommandsCommand(), CancellationToken.None);

        Assert.Equal(1, late.Value);
        _fixture.DbContext.ChangeTracker.Clear();

        var command = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync(c => c.Id == sent.Value);

        Assert.Equal(PharmacyDeviceCommandStatus.TimedOut, command.Status);
        Assert.True(command.NeedsAttention);
        Assert.False(command.IsComplete);
        Assert.Contains("60 seconds", command.LastError);
    }

    /// <summary>
    /// The machine did the thing, just slowly. A record that still said "timed out" would send
    /// somebody to look at a job that had already finished.
    /// </summary>
    [Fact]
    public async Task AnAcknowledgementAfterATimeout_IsAcceptedAndClearsIt()
    {
        var deviceId = await RegisterSimulatorAsync(timeoutSeconds: 60);

        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "LATE-1", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _clock.UtcNow = _clock.UtcNow.AddSeconds(120);
        await Reconcile().Handle(new ReconcilePharmacyDeviceCommandsCommand(), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var acknowledged = await Acknowledge().Handle(
            new AcknowledgePharmacyDeviceCommandCommand(deviceId, "LATE-1"), CancellationToken.None);

        Assert.True(acknowledged.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var command = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync(c => c.Id == sent.Value);

        Assert.Equal(PharmacyDeviceCommandStatus.Acknowledged, command.Status);
        Assert.True(command.IsComplete);
        Assert.False(command.NeedsAttention);
        Assert.Null(command.LastError);
    }

    /// <summary>A device that answers twice is being careful, not wrong.</summary>
    [Fact]
    public async Task AcknowledgingTwice_IsAccepted_AndTheFirstOneStands()
    {
        var deviceId = await RegisterSimulatorAsync();

        await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "DOUBLE-ACK", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await Acknowledge().Handle(
            new AcknowledgePharmacyDeviceCommandCommand(deviceId, "DOUBLE-ACK", "FIRST"), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        var firstAt = (await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync()).AcknowledgedAt;

        _clock.UtcNow = _clock.UtcNow.AddMinutes(5);

        var second = await Acknowledge().Handle(
            new AcknowledgePharmacyDeviceCommandCommand(deviceId, "DOUBLE-ACK", "SECOND"), CancellationToken.None);

        Assert.True(second.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var command = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync();

        Assert.Equal(firstAt, command.AcknowledgedAt);
        Assert.Equal("FIRST", command.DeviceReference);
    }

    // ---- Refusals --------------------------------------------------------------------------------

    [Fact]
    public async Task ADeviceThatRefuses_LeavesAFailedCommandWithTheReason()
    {
        var deviceId = await RegisterSimulatorAsync();
        _simulator.RejectWith = "Out of labels.";

        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "REFUSED-1", CancellationToken.None);

        Assert.True(sent.IsFailure);
        Assert.Equal("PharmacyDeviceCommand.Rejected", sent.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // The row exists either way: it is what a person goes and looks at.
        var command = await _fixture.DbContext.PharmacyDeviceCommands.AsNoTracking().FirstAsync();

        Assert.Equal(PharmacyDeviceCommandStatus.Failed, command.Status);
        Assert.Equal("Out of labels.", command.LastError);
        Assert.True(command.NeedsAttention);
        Assert.False(command.IsComplete);
    }

    [Fact]
    public async Task ADeviceWithNoAdapterForItsTransport_SaysSoRatherThanFailingQuietly()
    {
        var deviceId = await RegisterDeviceAsync("FILE-1", PharmacyDeviceTransport.FileDrop, NewScratchDirectory());

        // Only the simulator adapter is registered.
        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "NO-ADAPTER", CancellationToken.None);

        Assert.True(sent.IsFailure);
        Assert.Equal("PharmacyDevice.NoAdapter", sent.FirstError.Code);
        Assert.Contains("IPharmacyDeviceAdapter", sent.FirstError.Message);
    }

    [Fact]
    public async Task AnInactiveDevice_TakesNothing()
    {
        var deviceId = await RegisterSimulatorAsync();

        var deactivated = await new SetPharmacyDeviceActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SetPharmacyDeviceActiveCommand(deviceId, false), CancellationToken.None);

        Assert.True(deactivated.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var sent = await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "INACTIVE", CancellationToken.None);

        Assert.True(sent.IsFailure);
        Assert.Equal("PharmacyDevice.Inactive", sent.FirstError.Code);
        Assert.Empty(_simulator.Sent);
    }

    [Fact]
    public async Task ATransportThatNeedsAnEndpoint_IsRefusedWithoutOne()
    {
        var result = await Register().Handle(
            new RegisterPharmacyDeviceCommand(
                null, "NOWHERE", "Printer with no address", PharmacyDeviceKind.LabelPrinter,
                PharmacyDeviceTransport.FileDrop),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PharmacyDevice.Invalid", result.FirstError.Code);
    }

    // ---- The file-drop reference adapter ---------------------------------------------------------

    /// <summary>
    /// The reference implementation, exercised for real against a scratch directory. It writes a file
    /// and says the device took it — not that it printed, which only the acknowledgement can say.
    /// </summary>
    [Fact]
    public async Task TheFileDropAdapter_WritesThePayload_AndTheSameKeyTwiceWritesOneFile()
    {
        var directory = NewScratchDirectory();
        var deviceId = await RegisterDeviceAsync("FILE-1", PharmacyDeviceTransport.FileDrop, directory);

        var adapter = new FileDropPharmacyDeviceAdapter(NullLogger<FileDropPharmacyDeviceAdapter>.Instance);

        var sent = await Dispatcher(adapter).DispatchAsync(deviceId, "PrintLabel", "^XA^XZ", "FILE-KEY-1", CancellationToken.None);

        Assert.True(sent.IsSuccess);

        var files = Directory.GetFiles(directory);
        var file = Assert.Single(files);
        Assert.Equal("^XA^XZ", await File.ReadAllTextAsync(file));

        _fixture.DbContext.ChangeTracker.Clear();

        // The replay guard means the adapter is never asked a second time.
        await Dispatcher(adapter).DispatchAsync(deviceId, "PrintLabel", "^XA^XZ", "FILE-KEY-1", CancellationToken.None);

        Assert.Single(Directory.GetFiles(directory));
    }

    /// <summary>A correlation key is caller-supplied text; it does not get to choose a path.</summary>
    [Fact]
    public async Task TheFileDropAdapter_DoesNotLetACorrelationKeyEscapeItsDirectory()
    {
        var directory = NewScratchDirectory();
        var deviceId = await RegisterDeviceAsync("FILE-2", PharmacyDeviceTransport.FileDrop, directory);

        var adapter = new FileDropPharmacyDeviceAdapter(NullLogger<FileDropPharmacyDeviceAdapter>.Instance);

        var sent = await Dispatcher(adapter).DispatchAsync(
            deviceId, "PrintLabel", "payload", "../escaped", CancellationToken.None);

        Assert.True(sent.IsSuccess);

        // The property that matters is containment, not the absence of dots: a file literally named
        // "...escaped" is harmless, a file written to the parent directory is not.
        var file = Assert.Single(Directory.GetFiles(directory));
        Assert.Equal(
            Path.GetFullPath(directory),
            Path.GetFullPath(Path.GetDirectoryName(file)!));
    }

    // ---- Reading ---------------------------------------------------------------------------------

    [Fact]
    public async Task TheDeviceList_CountsWhatIsInFlightAndWhatNeedsALook()
    {
        var deviceId = await RegisterSimulatorAsync(timeoutSeconds: 60);

        await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "IN-FLIGHT", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _simulator.RejectWith = "Jammed.";
        await Dispatcher().DispatchAsync(deviceId, "PrintLabel", "payload", "BROKEN", CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new PharmacyDevicesQueryHandler(_fixture.DbContext)
            .Handle(new PharmacyDevicesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var device = Assert.Single(result.Value);
        Assert.Equal(1, device.InFlightCommands);
        Assert.Equal(1, device.CommandsNeedingAttention);
        Assert.NotNull(device.LastDispatchAt);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private Task<Guid> RegisterSimulatorAsync(string code = "SIM-1", int timeoutSeconds = 120) =>
        RegisterDeviceAsync(code, PharmacyDeviceTransport.Simulator, null, timeoutSeconds);

    private async Task<Guid> RegisterDeviceAsync(
        string code, PharmacyDeviceTransport transport, string? endpoint, int timeoutSeconds = 120)
    {
        await EnsureUserAsync();

        var result = await Register().Handle(
            new RegisterPharmacyDeviceCommand(
                null, code, $"Device {code}", PharmacyDeviceKind.LabelPrinter, transport, endpoint,
                null, "Acme", timeoutSeconds),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    /// <summary>A command is attributed to whoever asked for it, and the foreign key is enforced.</summary>
    private async Task EnsureUserAsync()
    {
        if (await _fixture.DbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == _currentUser.UserId))
            return;

        var user = AppUser.Create(
            "tech", "hash", PersonName.Create("Tam", "Tech"), ContactInfo.Create("tech@example.test"));

        _fixture.DbContext.AppUsers.Add(user);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = user.Id;
    }

    private string NewScratchDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "his-device-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        _scratchDirectories.Add(path);

        return path;
    }

    public void Dispose()
    {
        _fixture.Dispose();

        foreach (var directory in _scratchDirectories)
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // A scratch directory that will not go is not a test failure.
            }
        }

        GC.SuppressFinalize(this);
    }
}
