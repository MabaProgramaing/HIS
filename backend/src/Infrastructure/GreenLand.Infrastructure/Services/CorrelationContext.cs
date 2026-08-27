using GreenLand.Application.Common.Integration;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Reads the correlation id from the inbound <c>X-Correlation-Id</c> header (the frontend's
/// correlationIdInterceptor stamps every request with one). Falls back to a fresh id per scope when
/// the header is absent or unparseable, so an event always carries a usable correlation value.
/// Scoped — one value for the lifetime of a request.
/// </summary>
public sealed class CorrelationContext : ICorrelationContext
{
    public const string HeaderName = "X-Correlation-Id";

    public CorrelationContext(IHttpContextAccessor httpContextAccessor)
    {
        var header = httpContextAccessor.HttpContext?.Request.Headers[HeaderName].ToString();
        CorrelationId = Guid.TryParse(header, out var parsed) ? parsed : Guid.CreateVersion7();

        var causation = httpContextAccessor.HttpContext?.Request.Headers["X-Causation-Id"].ToString();
        CausationId = Guid.TryParse(causation, out var parsedCausation) ? parsedCausation : null;
    }

    public Guid CorrelationId { get; }

    public Guid? CausationId { get; }
}
