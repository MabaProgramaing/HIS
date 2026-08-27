using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed class FakeEmailService : IEmailService
{
    public List<(string To, string Subject, string HtmlBody)> Sent { get; } = [];

    /// <summary>When set, SendAsync throws to simulate a provider outage.</summary>
    public Exception? NextFailure { get; set; }

    public Task SendAsync(string toAddress, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        if (NextFailure is not null)
            throw NextFailure;

        Sent.Add((toAddress, subject, htmlBody));
        return Task.CompletedTask;
    }
}
