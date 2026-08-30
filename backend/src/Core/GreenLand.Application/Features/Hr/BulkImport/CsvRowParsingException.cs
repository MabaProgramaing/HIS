namespace GreenLand.Application.Features.Hr.BulkImport;

/// <summary>Thrown by <see cref="CsvRowParser"/> when one CSV cell can't be read as the type a row mapper
/// needs -- caught once at the top of each mapper's method and turned into a failed
/// <see cref="Common.Models.Result{T}"/> for that row, so a malformed cell fails only its own row rather than
/// aborting the whole import.</summary>
public sealed class CsvRowParsingException(string message) : Exception(message);
