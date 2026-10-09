using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.GrowthCharts;

// Paediatric growth charts (spec §46). The measurements come from the vitals the ward already
// records; the percentile curves come from whatever standard the hospital LOADS -- WHO or national,
// imported as reference data, never typed from memory and never hardcoded. A chart with no loaded
// reference shows the child's own trajectory and says the curves are missing, which is the honest
// rendering of an unconfigured system.

public sealed record GrowthPointDto(int AgeMonths, decimal Value, DateTimeOffset RecordedAt);

public sealed record GrowthCurvePointDto(int AgeMonths, decimal P3, decimal P15, decimal P50, decimal P85, decimal P97);

public sealed record GrowthChartDto(
    string Measure,
    string Sex,
    int AgeMonthsNow,
    IReadOnlyList<GrowthPointDto> Measurements,
    IReadOnlyList<GrowthCurvePointDto> ReferenceCurves,
    string? ReferenceSource);

public sealed record GetGrowthChartQuery(Guid PatientId, GrowthMeasure Measure)
    : IQuery<Result<GrowthChartDto>>, IRequirePermission
{
    public string PermissionCode => "emr:vitals:read";
}

public sealed class GetGrowthChartQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetGrowthChartQuery, Result<GrowthChartDto>>
{
    public async Task<Result<GrowthChartDto>> Handle(GetGrowthChartQuery request, CancellationToken cancellationToken)
    {
        var patient = await dbContext.Patients.AsNoTracking()
            .Where(p => p.Id == request.PatientId)
            .Select(p => new { p.DateOfBirth, p.BiologicalSex })
            .FirstOrDefaultAsync(cancellationToken);

        if (patient is null)
            return Result.Failure<GrowthChartDto>(Error.NotFound("GrowthChart.PatientNotFound", "Patient not found."));

        var vitals = await dbContext.VitalSigns.AsNoTracking()
            .Where(v => v.PatientId == request.PatientId && v.EnteredInErrorAt == null)
            .Select(v => new { v.RecordedAt, v.WeightKg, v.HeightCm })
            .ToListAsync(cancellationToken);

        var birth = patient.DateOfBirth.ToDateTime(TimeOnly.MinValue);

        var measurements = vitals
            .Select(v => new
            {
                v.RecordedAt,
                AgeMonths = MonthsBetween(birth, v.RecordedAt.UtcDateTime),
                Value = ValueFor(request.Measure, v.WeightKg, v.HeightCm),
            })
            .Where(v => v.Value is not null && v.AgeMonths >= 0)
            .OrderBy(v => v.RecordedAt)
            .Select(v => new GrowthPointDto(v.AgeMonths, v.Value!.Value, v.RecordedAt))
            .ToList();

        var curves = await dbContext.GrowthReferences.AsNoTracking()
            .Where(r => r.IsActive && r.Measure == request.Measure && r.Sex == patient.BiologicalSex)
            .OrderBy(r => r.AgeMonths)
            .ToListAsync(cancellationToken);

        var ageNow = MonthsBetween(birth, dateTimeProvider.UtcNow.UtcDateTime);

        return Result.Success(new GrowthChartDto(
            request.Measure.ToString(),
            patient.BiologicalSex.ToString(),
            ageNow,
            measurements,
            curves.Select(r => new GrowthCurvePointDto(r.AgeMonths, r.P3, r.P15, r.P50, r.P85, r.P97)).ToList(),
            curves.FirstOrDefault()?.Source));
    }

    private static decimal? ValueFor(GrowthMeasure measure, decimal? weightKg, decimal? heightCm) => measure switch
    {
        GrowthMeasure.WeightForAge => weightKg,
        GrowthMeasure.HeightForAge => heightCm,
        GrowthMeasure.BmiForAge => weightKg is { } w && heightCm is > 0
            ? Math.Round(w / ((heightCm.Value / 100m) * (heightCm.Value / 100m)), 1)
            : null,
        // Head circumference is not on the vitals model; the measure exists for reference loads only.
        _ => null,
    };

    private static int MonthsBetween(DateTime from, DateTime to) =>
        Math.Max(-1, (to.Year - from.Year) * 12 + to.Month - from.Month - (to.Day < from.Day ? 1 : 0));
}

// --- Reference import --------------------------------------------------------

public sealed record GrowthReferenceImportRow(
    string Sex, string Measure, int AgeMonths, decimal P3, decimal P15, decimal P50, decimal P85, decimal P97);

public sealed record ImportGrowthReferenceCommand(
    string Source,
    IReadOnlyList<GrowthReferenceImportRow> Rows) : ICommand<Result<GrowthReferenceImportResultDto>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:manage";
}

public sealed record GrowthReferenceImportResultDto(bool Applied, int RowCount, IReadOnlyList<string> Errors);

public sealed class ImportGrowthReferenceCommandValidator : AbstractValidator<ImportGrowthReferenceCommand>
{
    public ImportGrowthReferenceCommandValidator()
    {
        RuleFor(x => x.Source).NotEmpty().MaximumLength(200)
            .WithMessage("The standard's name (e.g. WHO Child Growth Standards 2006) is required.");
        RuleFor(x => x.Rows).NotEmpty().WithMessage("The file contains no rows.");
    }
}

public sealed class ImportGrowthReferenceCommandHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ImportGrowthReferenceCommand, Result<GrowthReferenceImportResultDto>>
{
    public async Task<Result<GrowthReferenceImportResultDto>> Handle(
        ImportGrowthReferenceCommand request, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var references = new List<GrowthReference>();

        for (var index = 0; index < request.Rows.Count; index++)
        {
            var row = request.Rows[index];

            if (!Enum.TryParse<BiologicalSex>(row.Sex, ignoreCase: true, out var sex))
            {
                errors.Add($"Row {index + 1}: unknown sex '{row.Sex}'.");
                continue;
            }

            if (!Enum.TryParse<GrowthMeasure>(row.Measure, ignoreCase: true, out var measure))
            {
                errors.Add($"Row {index + 1}: unknown measure '{row.Measure}'.");
                continue;
            }

            try
            {
                references.Add(GrowthReference.Create(
                    sex, measure, row.AgeMonths, row.P3, row.P15, row.P50, row.P85, row.P97, request.Source));
            }
            catch (ArgumentException exception)
            {
                errors.Add($"Row {index + 1}: {exception.Message}");
            }
        }

        // All-or-nothing: half a growth standard misclassifies half the ward.
        if (errors.Count > 0)
            return Result.Success(new GrowthReferenceImportResultDto(false, 0, errors));

        // The measures/sexes this file carries supersede the previous load for exactly those series.
        var seriesKeys = references.Select(r => (r.Sex, r.Measure)).Distinct().ToList();

        foreach (var (sex, measure) in seriesKeys)
        {
            foreach (var existing in await dbContext.GrowthReferences
                .Where(r => r.IsActive && r.Sex == sex && r.Measure == measure)
                .ToListAsync(cancellationToken))
            {
                existing.Deactivate();
            }
        }

        dbContext.GrowthReferences.AddRange(references);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new GrowthReferenceImportResultDto(true, references.Count, []));
    }
}

public sealed record GrowthReferenceStatusDto(string Sex, string Measure, int RowCount, string Source);

/// <summary>Which series are loaded -- so the admin screen can say plainly what is missing.</summary>
public sealed record GetGrowthReferenceStatusQuery : IQuery<Result<IReadOnlyList<GrowthReferenceStatusDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:reference-data:read";
}

public sealed class GetGrowthReferenceStatusQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetGrowthReferenceStatusQuery, Result<IReadOnlyList<GrowthReferenceStatusDto>>>
{
    public async Task<Result<IReadOnlyList<GrowthReferenceStatusDto>>> Handle(
        GetGrowthReferenceStatusQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.GrowthReferences.AsNoTracking()
            .Where(r => r.IsActive)
            .GroupBy(r => new { r.Sex, r.Measure, r.Source })
            .Select(g => new { g.Key.Sex, g.Key.Measure, g.Key.Source, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<GrowthReferenceStatusDto>>(rows
            .OrderBy(r => r.Measure).ThenBy(r => r.Sex)
            .Select(r => new GrowthReferenceStatusDto(r.Sex.ToString(), r.Measure.ToString(), r.Count, r.Source))
            .ToList());
    }
}
