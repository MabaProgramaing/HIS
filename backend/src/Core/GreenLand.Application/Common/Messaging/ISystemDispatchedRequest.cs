namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// A request only a hosted service or scheduler sends -- never an endpoint. It carries no
/// <see cref="IRequirePermission"/> because there is no caller to check: the authorization behaviour
/// would reject it as unauthenticated. Declaring it is what keeps the "every request carries a
/// permission" guard honest: a request is one or the other, and one that is neither fails the guard.
/// An HTTP-facing entry point for the same work wraps it in its own permission-gated command (see
/// <c>RequestReservationExpirySweepCommand</c>).
/// </summary>
public interface ISystemDispatchedRequest;
