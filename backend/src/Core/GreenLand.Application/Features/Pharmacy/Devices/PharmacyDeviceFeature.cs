using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Devices;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record PharmacyDeviceDto(
    Guid Id,
    string Code,
    string Name,
    PharmacyDeviceKind Kind,
    PharmacyDeviceTransport Transport,
    string? Endpoint,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    string? VendorName,
    int AcknowledgementTimeoutSeconds,
    bool IsActive,
    DateTimeOffset? LastDispatchAt,
    DateTimeOffset? LastAcknowledgementAt,
    int InFlightCommands,
    int CommandsNeedingAttention);

public sealed record PharmacyDeviceCommandDto(
    Guid Id,
    Guid PharmacyDeviceId,
    string DeviceCode,
    string CommandType,
    string CorrelationKey,
    PharmacyDeviceCommandStatus Status,
    string? DeviceReference,
    DateTimeOffset RequestedAt,
    DateTimeOffset? DispatchedAt,
    DateTimeOffset? AcknowledgedAt,
    int AttemptCount,
    string? LastError,
    bool IsComplete,
    bool NeedsAttention);

// ---- The dispatcher ------------------------------------------------------------------------------

/// <summary>
/// Sends one command to one device and writes down what happened (spec §43).
///
/// <para>
/// The seam every caller uses. A label print, a cabinet restock and a carousel pick all go through
/// here, so there is exactly one place that knows a dispatched command is not a finished one.
/// </para>
/// </summary>
public interface IPharmacyDeviceDispatcher
{
    Task<Result<Guid>> DispatchAsync(
        Guid pharmacyDeviceId,
        string commandType,
        string payload,
        string correlationKey,
        CancellationToken cancellationToken);
}

public sealed class PharmacyDeviceDispatcher(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IEnumerable<IPharmacyDeviceAdapter> adapters,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    ILogger<PharmacyDeviceDispatcher> logger) : IPharmacyDeviceDispatcher
{
    public async Task<Result<Guid>> DispatchAsync(
        Guid pharmacyDeviceId,
        string commandType,
        string payload,
        string correlationKey,
        CancellationToken cancellationToken)
    {
        var device = await dbContext.PharmacyDevices
            .FirstOrDefaultAsync(d => d.Id == pharmacyDeviceId, cancellationToken);

        if (device is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyDevice.NotFound", "That device is not registered."));

        if (!device.IsActive)
            return Result.Failure<Guid>(Error.Conflict("PharmacyDevice.Inactive", $"Device '{device.Code}' is not in service."));

        // The replay guard. A caller that retries -- because its own request timed out, because a user
        // pressed the button twice -- gets the command it already made, not a second label.
        var existing = await dbContext.PharmacyDeviceCommands
            .FirstOrDefaultAsync(c => c.PharmacyDeviceId == device.Id && c.CorrelationKey == correlationKey, cancellationToken);

        if (existing is not null)
            return Result.Success(existing.Id);

        var adapter = adapters.FirstOrDefault(a => a.Transport == device.Transport);

        if (adapter is null)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "PharmacyDevice.NoAdapter",
                $"No adapter is registered for the '{device.Transport}' transport. Implement IPharmacyDeviceAdapter and register it."));
        }

        PharmacyDeviceCommand command;

        try
        {
            command = PharmacyDeviceCommand.Queue(
                device.Id, commandType, payload, correlationKey, clock.UtcNow, currentUser.UserId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyDeviceCommand.Invalid", ex.Message));
        }

        dbContext.PharmacyDeviceCommands.Add(command);

        var dispatch = new PharmacyDeviceDispatch(
            device.Id, device.Code, device.Kind, device.Endpoint, command.CommandType, command.Payload, command.CorrelationKey);

        DeviceDispatchResult result;

        try
        {
            result = await adapter.SendAsync(dispatch, cancellationToken);
        }
        catch (Exception ex)
        {
            // A device that throws is a failed command, not a failed request. The row is what a person
            // goes and looks at, so it has to be written either way.
            logger.LogError(ex, "Device {DeviceCode} threw while taking command {CorrelationKey}.", device.Code, correlationKey);
            result = DeviceDispatchResult.Rejected(ex.Message);
        }

        if (result.Accepted)
        {
            command.MarkDispatched(clock.UtcNow, result.DeviceReference);
            device.RecordDispatch(clock.UtcNow);
        }
        else
        {
            command.MarkFailed(clock.UtcNow, result.Error ?? "The device rejected the command.");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return result.Accepted
            ? Result.Success(command.Id)
            : Result.Failure<Guid>(Error.Conflict("PharmacyDeviceCommand.Rejected", command.LastError!));
    }
}

// ---- Registering devices -------------------------------------------------------------------------

public sealed record RegisterPharmacyDeviceCommand(
    Guid? Id,
    string Code,
    string Name,
    PharmacyDeviceKind Kind,
    PharmacyDeviceTransport Transport,
    string? Endpoint = null,
    Guid? PharmacyLocationId = null,
    string? VendorName = null,
    int AcknowledgementTimeoutSeconds = 120)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:devices:govern";

    public string EntityName => "PharmacyDevice";

    public string? EntityId => Id?.ToString();
}

public sealed class RegisterPharmacyDeviceCommandValidator : AbstractValidator<RegisterPharmacyDeviceCommand>
{
    public RegisterPharmacyDeviceCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        // An endpoint is optional -- a simulator has none -- but one that is given has to be a URL this
        // server can POST to (HIS-166). The rule is PharmacyDeviceEndpoint's, not a second opinion about it,
        // so the save path and the dispatch path cannot disagree about what is dispatchable.
        RuleFor(x => x.Endpoint)
            .MaximumLength(PharmacyDeviceEndpoint.MaxLength)
            .Custom((endpoint, context) =>
            {
                if (string.IsNullOrWhiteSpace(endpoint))
                    return;

                if (!PharmacyDeviceEndpoint.TryParse(endpoint, out _, out var error))
                    context.AddFailure(nameof(RegisterPharmacyDeviceCommand.Endpoint), error!);
            });
        RuleFor(x => x.VendorName).MaximumLength(200);
        RuleFor(x => x.AcknowledgementTimeoutSeconds).InclusiveBetween(1, 86400);
    }
}

public sealed class RegisterPharmacyDeviceCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterPharmacyDeviceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterPharmacyDeviceCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var duplicate = await dbContext.PharmacyDevices.AsNoTracking()
            .AnyAsync(d => d.Code == code && (request.Id == null || d.Id != request.Id), cancellationToken);

        if (duplicate)
            return Result.Failure<Guid>(Error.Conflict("PharmacyDevice.Duplicate", $"A device coded '{code}' is already registered."));

        try
        {
            if (request.Id is { } id)
            {
                var existing = await dbContext.PharmacyDevices.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

                if (existing is null)
                    return Result.Failure<Guid>(Error.NotFound("PharmacyDevice.NotFound", "That device is not registered."));

                existing.Update(
                    request.Name, request.Endpoint, request.PharmacyLocationId, request.VendorName,
                    request.AcknowledgementTimeoutSeconds);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Success(existing.Id);
            }

            var device = PharmacyDevice.Register(
                code, request.Name, request.Kind, request.Transport, request.Endpoint,
                request.PharmacyLocationId, request.VendorName, request.AcknowledgementTimeoutSeconds);

            await unitOfWork.Repository<PharmacyDevice>().AddAsync(device, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Success(device.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("PharmacyDevice.Invalid", ex.Message));
        }
    }
}

public sealed record SetPharmacyDeviceActiveCommand(Guid Id, bool IsActive)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:devices:govern";

    public string EntityName => "PharmacyDevice";

    public string? EntityId => Id.ToString();
}

public sealed class SetPharmacyDeviceActiveCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SetPharmacyDeviceActiveCommand, Result>
{
    public async Task<Result> Handle(SetPharmacyDeviceActiveCommand request, CancellationToken cancellationToken)
    {
        var device = await dbContext.PharmacyDevices.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (device is null)
            return Result.Failure(Error.NotFound("PharmacyDevice.NotFound", "That device is not registered."));

        if (request.IsActive)
            device.Activate();
        else
            device.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Sending, and being told it worked -----------------------------------------------------------

public sealed record SendPharmacyDeviceCommandCommand(
    Guid PharmacyDeviceId,
    string CommandType,
    string Payload,
    string CorrelationKey) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:devices:dispatch";

    public string EntityName => "PharmacyDeviceCommand";

    public string? EntityId => PharmacyDeviceId.ToString();
}

public sealed class SendPharmacyDeviceCommandCommandValidator : AbstractValidator<SendPharmacyDeviceCommandCommand>
{
    public SendPharmacyDeviceCommandCommandValidator()
    {
        RuleFor(x => x.PharmacyDeviceId).NotEmpty();
        RuleFor(x => x.CommandType).NotEmpty().MaximumLength(64);
        RuleFor(x => x.CorrelationKey).NotEmpty().MaximumLength(128);
    }
}

public sealed class SendPharmacyDeviceCommandCommandHandler(IPharmacyDeviceDispatcher dispatcher)
    : IRequestHandler<SendPharmacyDeviceCommandCommand, Result<Guid>>
{
    public Task<Result<Guid>> Handle(SendPharmacyDeviceCommandCommand request, CancellationToken cancellationToken) =>
        dispatcher.DispatchAsync(
            request.PharmacyDeviceId, request.CommandType, request.Payload, request.CorrelationKey, cancellationToken);
}

/// <summary>
/// The device says it did the thing (spec §43). Addressed by correlation key rather than by our id,
/// because the key is what the device was given and is the only handle it reliably has.
/// </summary>
public sealed record AcknowledgePharmacyDeviceCommandCommand(
    Guid PharmacyDeviceId,
    string CorrelationKey,
    string? DeviceReference = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:devices:acknowledge";

    public string EntityName => "PharmacyDeviceCommand";

    public string? EntityId => CorrelationKey;
}

public sealed class AcknowledgePharmacyDeviceCommandCommandValidator
    : AbstractValidator<AcknowledgePharmacyDeviceCommandCommand>
{
    public AcknowledgePharmacyDeviceCommandCommandValidator()
    {
        RuleFor(x => x.PharmacyDeviceId).NotEmpty();
        RuleFor(x => x.CorrelationKey).NotEmpty().MaximumLength(128);
        RuleFor(x => x.DeviceReference).MaximumLength(128);
    }
}

public sealed class AcknowledgePharmacyDeviceCommandCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : IRequestHandler<AcknowledgePharmacyDeviceCommandCommand, Result>
{
    public async Task<Result> Handle(
        AcknowledgePharmacyDeviceCommandCommand request, CancellationToken cancellationToken)
    {
        var command = await dbContext.PharmacyDeviceCommands
            .FirstOrDefaultAsync(
                c => c.PharmacyDeviceId == request.PharmacyDeviceId && c.CorrelationKey == request.CorrelationKey,
                cancellationToken);

        if (command is null)
        {
            return Result.Failure(Error.NotFound(
                "PharmacyDeviceCommand.NotFound",
                "No command with that correlation key was sent to this device."));
        }

        // A late acknowledgement on a timed-out command is deliberately accepted: the machine did the
        // thing, just slowly, and a record that still said "timed out" would send somebody to look at
        // a job that had already finished.
        var changed = command.Acknowledge(clock.UtcNow, request.DeviceReference);

        if (changed)
        {
            var device = await dbContext.PharmacyDevices.FirstOrDefaultAsync(d => d.Id == request.PharmacyDeviceId, cancellationToken);
            device?.RecordAcknowledgement(clock.UtcNow);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}

// ---- Reconciliation ------------------------------------------------------------------------------

public sealed record ReconcilePharmacyDeviceCommandsCommand : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:devices:dispatch";
}

/// <summary>
/// The sweep that stops "sent" quietly becoming "fine" (spec §43).
///
/// <para>
/// Every dispatched command whose device window has closed without an acknowledgement becomes
/// <see cref="PharmacyDeviceCommandStatus.TimedOut"/> — a state that is deliberately not
/// <see cref="PharmacyDeviceCommandStatus.Failed"/>, because the label may well have printed and what
/// is actually true is that nobody knows.
/// </para>
/// </summary>
public sealed class ReconcilePharmacyDeviceCommandsCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : IRequestHandler<ReconcilePharmacyDeviceCommandsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        ReconcilePharmacyDeviceCommandsCommand request, CancellationToken cancellationToken)
    {
        var inFlight = await dbContext.PharmacyDeviceCommands
            .Where(c => c.Status == PharmacyDeviceCommandStatus.Dispatched)
            .ToListAsync(cancellationToken);

        if (inFlight.Count == 0)
            return Result.Success(0);

        var deviceIds = inFlight.Select(c => c.PharmacyDeviceId).Distinct().ToList();

        var timeouts = await dbContext.PharmacyDevices.AsNoTracking()
            .Where(d => deviceIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.AcknowledgementTimeoutSeconds, cancellationToken);

        var now = clock.UtcNow;
        var timedOut = 0;

        foreach (var command in inFlight)
        {
            if (!timeouts.TryGetValue(command.PharmacyDeviceId, out var seconds))
                continue;

            if (command.TimeOut(seconds, now))
                timedOut++;
        }

        if (timedOut > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(timedOut);
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record PharmacyDevicesQuery(bool IncludeInactive = false, PharmacyDeviceKind? Kind = null)
    : IQuery<Result<IReadOnlyList<PharmacyDeviceDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:devices:read";
}

public sealed class PharmacyDevicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyDevicesQuery, Result<IReadOnlyList<PharmacyDeviceDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyDeviceDto>>> Handle(
        PharmacyDevicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyDevices.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(d => d.IsActive);

        if (request.Kind is { } kind)
            query = query.Where(d => d.Kind == kind);

        var devices = await query.ToListAsync(cancellationToken);

        if (devices.Count == 0)
            return Result.Success<IReadOnlyList<PharmacyDeviceDto>>([]);

        var deviceIds = devices.Select(d => d.Id).ToList();

        var counts = await dbContext.PharmacyDeviceCommands.AsNoTracking()
            .Where(c => deviceIds.Contains(c.PharmacyDeviceId))
            .Select(c => new { c.PharmacyDeviceId, c.Status })
            .ToListAsync(cancellationToken);

        var locationIds = devices.Select(d => d.PharmacyLocationId).OfType<Guid>().Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var dtos = devices
            .OrderBy(d => d.Code, StringComparer.OrdinalIgnoreCase)
            .Select(device => new PharmacyDeviceDto(
                device.Id,
                device.Code,
                device.Name,
                device.Kind,
                device.Transport,
                device.Endpoint,
                device.PharmacyLocationId,
                device.PharmacyLocationId is { } locationId ? locations.GetValueOrDefault(locationId) : null,
                device.VendorName,
                device.AcknowledgementTimeoutSeconds,
                device.IsActive,
                device.LastDispatchAt,
                device.LastAcknowledgementAt,
                counts.Count(c => c.PharmacyDeviceId == device.Id && c.Status == PharmacyDeviceCommandStatus.Dispatched),
                counts.Count(c => c.PharmacyDeviceId == device.Id
                                  && (c.Status == PharmacyDeviceCommandStatus.Failed
                                      || c.Status == PharmacyDeviceCommandStatus.TimedOut))))
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyDeviceDto>>(dtos);
    }
}

public sealed record PharmacyDeviceCommandsQuery(
    Guid? PharmacyDeviceId = null, bool NeedingAttentionOnly = false, int Limit = 100)
    : IQuery<Result<IReadOnlyList<PharmacyDeviceCommandDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:devices:read";
}

public sealed class PharmacyDeviceCommandsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<PharmacyDeviceCommandsQuery, Result<IReadOnlyList<PharmacyDeviceCommandDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyDeviceCommandDto>>> Handle(
        PharmacyDeviceCommandsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyDeviceCommands.AsNoTracking().AsQueryable();

        if (request.PharmacyDeviceId is { } deviceId)
            query = query.Where(c => c.PharmacyDeviceId == deviceId);

        if (request.NeedingAttentionOnly)
        {
            query = query.Where(c => c.Status == PharmacyDeviceCommandStatus.Failed
                                     || c.Status == PharmacyDeviceCommandStatus.TimedOut);
        }

        // Materialised before ordering: the test suite runs on SQLite, which will not order by a
        // DateTimeOffset.
        var commands = (await query.ToListAsync(cancellationToken))
            .OrderByDescending(c => c.RequestedAt)
            .Take(request.Limit <= 0 ? 100 : request.Limit)
            .ToList();

        if (commands.Count == 0)
            return Result.Success<IReadOnlyList<PharmacyDeviceCommandDto>>([]);

        var deviceIds = commands.Select(c => c.PharmacyDeviceId).Distinct().ToList();
        var devices = await dbContext.PharmacyDevices.AsNoTracking()
            .Where(d => deviceIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Code, cancellationToken);

        var dtos = commands.Select(command => new PharmacyDeviceCommandDto(
            command.Id,
            command.PharmacyDeviceId,
            devices.GetValueOrDefault(command.PharmacyDeviceId) ?? string.Empty,
            command.CommandType,
            command.CorrelationKey,
            command.Status,
            command.DeviceReference,
            command.RequestedAt,
            command.DispatchedAt,
            command.AcknowledgedAt,
            command.AttemptCount,
            command.LastError,
            command.IsComplete,
            command.NeedsAttention)).ToList();

        return Result.Success<IReadOnlyList<PharmacyDeviceCommandDto>>(dtos);
    }
}
