using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Immunizations.Commands.RecordImmunization;

public sealed class RecordImmunizationCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<RecordImmunizationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordImmunizationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var patientExists = await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == request.PatientId, cancellationToken);

        if (!patientExists)
            return Result.Failure<Guid>(Error.NotFound("Patient.NotFound", $"Patient '{request.PatientId}' was not found."));

        // Structured vaccine + route (policy §16).
        var vaccineName = request.VaccineName;
        if (request.VaccineItemId is { } vaccineItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, vaccineItemId, "vaccine", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            vaccineName = resolved.Value;
        }

        if (string.IsNullOrWhiteSpace(vaccineName))
            return Result.Failure<Guid>(Error.Validation("Immunization.VaccineRequired", "Either a vaccine reference or a vaccine name is required."));

        var route = request.Route;
        if (request.RouteItemId is { } routeItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, routeItemId, "route", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            route = resolved.Value;
        }

        // Coded dose and site (policy §1/§16). The text columns keep a readable snapshot, as for the route.
        var dose = request.Dose;
        if (request.DoseValue is { } doseValue && request.DoseUnitItemId is { } doseUnitItemId)
        {
            var unit = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, doseUnitItemId, "dose-unit", cancellationToken);
            if (unit.IsFailure)
                return Result.Failure<Guid>(unit.FirstError);
            dose = $"{doseValue.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)} {unit.Value}";
        }

        var site = request.Site;
        if (request.SiteItemId is { } siteItemId)
        {
            var resolved = await ClinicalReferenceResolver.ResolveCatalogItemNameAsync(
                dbContext, siteItemId, "anatomical-site", cancellationToken);
            if (resolved.IsFailure)
                return Result.Failure<Guid>(resolved.FirstError);
            site = resolved.Value;
        }

        var immunization = Immunization.Create(
            request.PatientId,
            vaccineName,
            currentUser.UserId.Value,
            request.AdministeredAt,
            request.VaccineItemId,
            request.DoseNumber,
            dose,
            request.RouteItemId,
            route,
            site,
            request.Manufacturer,
            request.BatchNumber,
            request.NextDoseDueOn,
            request.Notes,
            request.DoseValue,
            request.DoseUnitItemId,
            request.SiteItemId);

        await unitOfWork.Repository<Immunization>().AddAsync(immunization, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(immunization.Id);
    }
}
