using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

public sealed class EmailDeliveryStatus(IOptions<EmailSettings> options) : IEmailDeliveryStatus
{
    public bool IsConfigured => options.Value.IsConfigured;
}
