using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An append-only comment on an <see cref="HrTicket"/>, posted by either the requesting employee or an HR agent.</summary>
public sealed class TicketComment : AuditableEntity
{
    public Guid TicketId { get; private set; }

    /// <summary>The commenter's employee record, when they have one -- see <see cref="AuthorName"/> for the always-present display name.</summary>
    public Guid? AuthorEmployeeId { get; private set; }

    public string AuthorName { get; private set; } = null!;

    public string Body { get; private set; } = null!;

    private TicketComment()
    {
    }

    public static TicketComment Create(Guid ticketId, Guid? authorEmployeeId, string authorName, string body)
    {
        if (ticketId == Guid.Empty)
            throw new ArgumentException("Ticket is required.", nameof(ticketId));

        if (string.IsNullOrWhiteSpace(authorName))
            throw new ArgumentException("Author name is required.", nameof(authorName));

        if (string.IsNullOrWhiteSpace(body))
            throw new ArgumentException("Comment body is required.", nameof(body));

        return new TicketComment
        {
            TicketId = ticketId,
            AuthorEmployeeId = authorEmployeeId,
            AuthorName = authorName.Trim(),
            Body = body.Trim()
        };
    }
}
