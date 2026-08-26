using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Configurable double for <see cref="IEmailService"/> -- <see cref="ShouldThrow"/> simulates a
/// bad address/unreachable SMTP server the same way a real send failure would, so tests can assert
/// <c>NotificationService.NotifyAsync</c> never lets that propagate.</summary>
public sealed class FakeEmailService : IEmailService
{
    public bool ShouldThrow { get; set; }

    public List<(string ToAddress, string Subject, string HtmlBody)> SentEmails { get; } = [];

    public Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (ShouldThrow)
            throw new InvalidOperationException("Simulated SMTP failure.");

        SentEmails.Add((toAddress, subject, htmlBody));
        return Task.CompletedTask;
    }
}
