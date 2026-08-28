using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Patients.DTOs;
using MediatR;

namespace GreenLand.Application.Features.Emr.Patients.Queries.GetPatientChartContext;

public sealed record GetPatientChartContextQuery(Guid PatientId) : IRequest<Result<PatientChartContextDto>>;
