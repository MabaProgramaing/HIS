namespace GreenLand.Application.Features.Hr.Documents.DTOs;

public sealed record EmployeeDocumentFileDto(Stream Content, string FileName, string ContentType);
