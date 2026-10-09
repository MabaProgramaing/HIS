using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Vitals;

// Early-warning scoring (spec §30 aggregation) over LOADED bands. The calculator is pure
// mechanism: it reads whatever standard the hospital imported (NEWS2, a national variant) and
// says honestly which parameters it could not score — a partial observation set understates the
// score, and a nurse must be able to see that at a glance.

public sealed record EwsComponentDto(string Parameter, string Value, int Points);

public sealed record EwsResultDto(
    int Total,
    IReadOnlyList<EwsComponentDto> Components,
    IReadOnlyList<string> UnscoredParameters,
    string Source);

public sealed record PatientEwsDto(Guid VitalSignsId, DateTimeOffset RecordedAt, EwsResultDto Result);

public sealed record EarlyWarningBandDto(
    Guid Id, string Parameter, decimal? MinValue, decimal? MaxValue, string? TextValue, int Points, string Source);

public sealed record EarlyWarningBandImportRow(
    string Parameter, decimal? MinValue, decimal? MaxValue, string? TextValue, int Points);

public sealed record ImportEarlyWarningBandsCommand(string Source, IReadOnlyList<EarlyWarningBandImportRow> Rows)
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record GetEarlyWarningBandsQuery : IQuery<Result<IReadOnlyList<EarlyWarningBandDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}

public sealed record GetPatientEarlyWarningTrendQuery(Guid PatientId, int Take = 20)
    : IQuery<Result<IReadOnlyList<PatientEwsDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}

public sealed class ImportEarlyWarningBandsCommandValidator : AbstractValidator<ImportEarlyWarningBandsCommand>
{
    public ImportEarlyWarningBandsCommandValidator()
    {
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Rows).NotEmpty().WithMessage("The file has no band rows.");
    }
}

/// <summary>
/// The two labels a supplemental-oxygen band matches on. Fixed rather than catalog-driven: unlike
/// consciousness, which a hospital may score on AVPU, ACVPU or GCS, this parameter has exactly two
/// states in every early-warning system that scores it, and a band file that spelled one of them
/// differently would silently stop matching.
/// </summary>
public static class SupplementalOxygenLabels
{
    public const string Air = "Air";
    public const string Oxygen = "Oxygen";
}

/// <summary>Pure scoring over active bands. Shared by the chart trend, the ICU board and anything else that shows a score.</summary>
public static class EarlyWarningCalculator
{
    public static EwsResultDto Compute(VitalSigns vitals, IReadOnlyList<EarlyWarningBand> activeBands)
    {
        var components = new List<EwsComponentDto>();
        var unscored = new List<string>();

        foreach (var group in activeBands.GroupBy(b => b.Parameter))
        {
            var (numericValue, textValue) = Extract(vitals, group.Key);

            if (numericValue is null && textValue is null)
            {
                unscored.Add($"{group.Key} (not recorded)");
                continue;
            }

            var band = numericValue is { } value
                ? group.FirstOrDefault(b => (!b.MinValue.HasValue || value >= b.MinValue.Value)
                    && (!b.MaxValue.HasValue || value <= b.MaxValue.Value))
                : group.FirstOrDefault(b => string.Equals(b.TextValue, textValue, StringComparison.OrdinalIgnoreCase));

            if (band is null)
            {
                unscored.Add($"{group.Key} (no band covers '{numericValue?.ToString("0.##") ?? textValue}')");
                continue;
            }

            components.Add(new EwsComponentDto(
                group.Key.ToString(),
                numericValue?.ToString("0.##") ?? textValue!,
                band.Points));
        }

        return new EwsResultDto(
            components.Sum(c => c.Points),
            components,
            unscored,
            activeBands.Count > 0 ? activeBands[0].Source : string.Empty);
    }

    private static (decimal? Numeric, string? Text) Extract(VitalSigns vitals, EarlyWarningParameter parameter) => parameter switch
    {
        EarlyWarningParameter.RespiratoryRate => (vitals.RespiratoryRate, null),
        EarlyWarningParameter.OxygenSaturation => (vitals.OxygenSaturation, null),
        EarlyWarningParameter.SystolicBloodPressure => (vitals.SystolicBloodPressure, null),
        EarlyWarningParameter.HeartRate => (vitals.HeartRate, null),
        EarlyWarningParameter.TemperatureCelsius => (vitals.TemperatureCelsius, null),
        EarlyWarningParameter.Consciousness => (null, vitals.ConsciousnessScore),
        // Null stays null so the score reports "not recorded" rather than quietly scoring the
        // patient as breathing air — see VitalSigns.IsOnSupplementalOxygen.
        EarlyWarningParameter.SupplementalOxygen => (null, vitals.IsOnSupplementalOxygen switch
        {
            true => SupplementalOxygenLabels.Oxygen,
            false => SupplementalOxygenLabels.Air,
            null => null,
        }),
        _ => (null, null),
    };
}

public sealed class ImportEarlyWarningBandsCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ImportEarlyWarningBandsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ImportEarlyWarningBandsCommand request, CancellationToken cancellationToken)
    {
        var bands = new List<EarlyWarningBand>();
        var errors = new List<string>();

        foreach (var (row, index) in request.Rows.Select((row, index) => (row, index + 1)))
        {
            if (!Enum.TryParse<EarlyWarningParameter>(row.Parameter, ignoreCase: true, out var parameter))
            {
                errors.Add($"Row {index}: unknown parameter '{row.Parameter}'. Known: {string.Join(", ", Enum.GetNames<EarlyWarningParameter>())}.");
                continue;
            }

            try
            {
                bands.Add(EarlyWarningBand.Create(parameter, row.MinValue, row.MaxValue, row.TextValue, row.Points, request.Source));
            }
            catch (ArgumentException ex)
            {
                errors.Add($"Row {index}: {ex.Message}");
            }
        }

        if (errors.Count > 0)
            return Result.Failure<int>(Error.Validation("EarlyWarning.ImportRejected", string.Join(" ", errors)));

        // One coherent standard at a time: a successful import supersedes the whole active set.
        var active = await dbContext.EarlyWarningBands.Where(b => b.IsActive).ToListAsync(cancellationToken);

        foreach (var band in active)
            band.Deactivate();

        dbContext.EarlyWarningBands.AddRange(bands);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(bands.Count);
    }
}

public sealed class GetEarlyWarningBandsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetEarlyWarningBandsQuery, Result<IReadOnlyList<EarlyWarningBandDto>>>
{
    public async Task<Result<IReadOnlyList<EarlyWarningBandDto>>> Handle(GetEarlyWarningBandsQuery request, CancellationToken cancellationToken)
    {
        var bands = await dbContext.EarlyWarningBands.AsNoTracking()
            .Where(b => b.IsActive)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<EarlyWarningBandDto>>(bands
            .OrderBy(b => b.Parameter)
            .ThenBy(b => b.MinValue ?? decimal.MinValue)
            .Select(b => new EarlyWarningBandDto(
                b.Id, b.Parameter.ToString(), b.MinValue, b.MaxValue, b.TextValue, b.Points, b.Source))
            .ToList());
    }
}

public sealed class GetPatientEarlyWarningTrendQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPatientEarlyWarningTrendQuery, Result<IReadOnlyList<PatientEwsDto>>>
{
    public async Task<Result<IReadOnlyList<PatientEwsDto>>> Handle(GetPatientEarlyWarningTrendQuery request, CancellationToken cancellationToken)
    {
        var bands = await dbContext.EarlyWarningBands.AsNoTracking()
            .Where(b => b.IsActive)
            .ToListAsync(cancellationToken);

        if (bands.Count == 0)
            return Result.Success<IReadOnlyList<PatientEwsDto>>([]);

        var vitals = (await dbContext.VitalSigns.AsNoTracking()
                .Where(v => v.PatientId == request.PatientId && v.EnteredInErrorAt == null)
                .ToListAsync(cancellationToken))
            .OrderByDescending(v => v.RecordedAt)
            .Take(Math.Clamp(request.Take, 1, 100))
            .ToList();

        return Result.Success<IReadOnlyList<PatientEwsDto>>(vitals
            .Select(v => new PatientEwsDto(v.Id, v.RecordedAt, EarlyWarningCalculator.Compute(v, bands)))
            .ToList());
    }
}
