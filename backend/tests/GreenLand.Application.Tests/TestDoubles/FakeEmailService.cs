using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Configurable double for <see cref="IEmailService"/> -- <see cref="ShouldThrow"/>/<see cref="NextFailure"/>
/// simulate a bad address/unreachable SMTP server the same way a real send failure would, so tests can
/// assert <c>NotificationService.NotifyAsync</c> never lets that propagate. Two equivalent property sets
/// (<see cref="SentEmails"/>/<see cref="Sent"/>, <see cref="ShouldThrow"/>/<see cref="NextFailure"/>) are
/// kept side by side because HR's and the Workflow platform's tests were each written against one name.</summary>
public sealed class FakeEmailService : IEmailService
{
    public bool ShouldThrow { get; set; }

    /// <summary>When set, SendAsync throws this instead of the generic exception <see cref="ShouldThrow"/> raises.</summary>
    public Exception? NextFailure { get; set; }

    public List<(string ToAddress, string Subject, string HtmlBody)> SentEmails { get; } = [];

    public List<(string To, string Subject, string HtmlBody)> Sent => SentEmails;

    public Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (NextFailure is not null)
            throw NextFailure;

        if (ShouldThrow)
            throw new InvalidOperationException("Simulated SMTP failure.");

        SentEmails.Add((toAddress, subject, htmlBody));
        return Task.CompletedTask;
    }
}
