using System.Net;
using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Features.Integrations.Webhooks;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// The server makes webhook requests from inside the network, so an address an administrator types must never
/// reach the server itself, the private network or a cloud metadata endpoint.
/// </summary>
public class WebhookUrlPolicyTests
{
    [Theory]
    [InlineData("https://example.com/hooks")]
    [InlineData("https://hooks.shop.example.co.uk:8443/in?x=1")]
    [InlineData("https://93.184.216.34/hook")]
    [InlineData("HTTPS://Example.COM/Hook")]
    [InlineData("https://[2606:2800:220:1:248:1893:25c8:1946]/hook")]
    public void APublicHttpsAddress_IsAccepted(string url)
    {
        Assert.Null(WebhookUrlPolicy.Validate(url, allowLocalTargets: false));
    }

    [Theory]
    [InlineData("http://example.com/hooks")]
    [InlineData("ftp://example.com/hooks")]
    [InlineData("file:///etc/passwd")]
    [InlineData("gopher://example.com")]
    [InlineData("example.com/hooks")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void AnythingButAnAbsoluteHttpsUrl_IsRefused(string? url)
    {
        Assert.NotNull(WebhookUrlPolicy.Validate(url, allowLocalTargets: false));
    }

    [Theory]
    [InlineData("https://127.0.0.1/hook")]
    [InlineData("https://127.1/hook")]
    [InlineData("https://0.0.0.0/hook")]
    [InlineData("https://10.0.0.5/hook")]
    [InlineData("https://172.16.0.1/hook")]
    [InlineData("https://172.31.255.255/hook")]
    [InlineData("https://192.168.1.1/hook")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    [InlineData("https://100.64.0.1/hook")]
    [InlineData("https://198.18.0.1/hook")]
    [InlineData("https://224.0.0.1/hook")]
    [InlineData("https://255.255.255.255/hook")]
    [InlineData("https://[::1]/hook")]
    [InlineData("https://[fe80::1]/hook")]
    [InlineData("https://[fc00::1]/hook")]
    [InlineData("https://[fd12:3456::1]/hook")]
    [InlineData("https://[::ffff:127.0.0.1]/hook")]
    [InlineData("https://[::ffff:10.1.2.3]/hook")]
    [InlineData("https://2130706433/hook")]
    [InlineData("https://0x7f000001/hook")]
    public void AnAddressOnAPrivateOrReservedRange_IsRefused_HoweverItIsWritten(string url)
    {
        Assert.NotNull(WebhookUrlPolicy.Validate(url, allowLocalTargets: false));
    }

    [Theory]
    [InlineData("https://localhost/hook")]
    [InlineData("https://LOCALHOST:9000/hook")]
    [InlineData("https://intranet/hook")]
    [InlineData("https://db/hook")]
    [InlineData("https://printer.local/hook")]
    [InlineData("https://vault.internal/hook")]
    [InlineData("https://api.corp/hook")]
    [InlineData("https://foo.localhost/hook")]
    public void AnInternalOnlyName_IsRefused(string url)
    {
        Assert.NotNull(WebhookUrlPolicy.Validate(url, allowLocalTargets: false));
    }

    [Fact]
    public void CredentialsInTheUrl_AreRefused_AndSoIsAnOverlongOne()
    {
        Assert.NotNull(WebhookUrlPolicy.Validate("https://user:pass@example.com/hook", allowLocalTargets: false));
        Assert.NotNull(WebhookUrlPolicy.Validate("https://example.com/" + new string('a', 2100), allowLocalTargets: false));
    }

    /// <summary>The development switch exists so a receiver can run on this machine; it must not be a general bypass.</summary>
    [Fact]
    public void TheDevelopmentSwitch_AllowsHttpAndLocalTargets_ButNotCredentialsOrOtherSchemes()
    {
        Assert.Null(WebhookUrlPolicy.Validate("http://localhost:9911/hook", allowLocalTargets: true));
        Assert.Null(WebhookUrlPolicy.Validate("http://127.0.0.1:9911/hook", allowLocalTargets: true));
        Assert.NotNull(WebhookUrlPolicy.Validate("ftp://localhost/hook", allowLocalTargets: true));
        Assert.NotNull(WebhookUrlPolicy.Validate("http://u:p@localhost/hook", allowLocalTargets: true));
        Assert.NotNull(WebhookUrlPolicy.Validate("not a url", allowLocalTargets: true));
    }

    [Theory]
    [InlineData("93.184.216.34", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("172.15.255.255", true)]
    [InlineData("172.32.0.0", true)]
    [InlineData("100.63.255.255", true)]
    [InlineData("100.128.0.0", true)]
    [InlineData("2606:2800:220:1:248:1893:25c8:1946", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.255.255.255", false)]
    [InlineData("172.16.0.0", false)]
    [InlineData("172.31.0.1", false)]
    [InlineData("192.168.0.1", false)]
    [InlineData("169.254.0.1", false)]
    [InlineData("100.64.0.0", false)]
    [InlineData("100.127.255.255", false)]
    [InlineData("0.0.0.1", false)]
    [InlineData("239.255.255.250", false)]
    [InlineData("::", false)]
    [InlineData("::1", false)]
    [InlineData("fe80::abcd", false)]
    [InlineData("fec0::1", false)]
    [InlineData("ff02::1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("64:ff9b::a00:1", false)]
    [InlineData("::ffff:192.168.0.1", false)]
    public void IsPublicAddress_ClassifiesTheBoundaries(string address, bool expectedPublic)
    {
        Assert.Equal(expectedPublic, WebhookUrlPolicy.IsPublicAddress(IPAddress.Parse(address)));
    }
}

public class WebhookSignerTests
{
    private static WebhookSigner Signer(string? key = "0123456789abcdef0123456789abcdef-server-key") =>
        new(Options.Create(new WebhookOptions { SigningKey = key }));

    [Fact]
    public void ASecret_IsStableForTheSameSubscriptionAndVersion()
    {
        var id = Guid.NewGuid();

        Assert.Equal(Signer().DeriveSecret(id, 1), Signer().DeriveSecret(id, 1));
    }

    [Fact]
    public void ASecret_DiffersBySubscription_ByVersion_AndByServerKey()
    {
        var id = Guid.NewGuid();
        var baseline = Signer().DeriveSecret(id, 1);

        Assert.NotEqual(baseline, Signer().DeriveSecret(Guid.NewGuid(), 1));
        Assert.NotEqual(baseline, Signer().DeriveSecret(id, 2));
        Assert.NotEqual(baseline, Signer("a-completely-different-server-signing-key-0000").DeriveSecret(id, 1));
    }

    [Fact]
    public void ASecret_HasTheDocumentedShape_AndNeverContainsTheServerKey()
    {
        var secret = Signer().DeriveSecret(Guid.NewGuid(), 1);

        Assert.StartsWith(WebhookSigner.SecretPrefix, secret);
        Assert.Matches("^whsec_[A-Za-z0-9_-]{43}$", secret);
        Assert.DoesNotContain("server-key", secret);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too-short")]
    public void WithoutAUsableServerKey_NothingIsSigned(string? key)
    {
        var signer = Signer(key);

        Assert.False(signer.IsConfigured);
        Assert.Throws<InvalidOperationException>(() => signer.DeriveSecret(Guid.NewGuid(), 1));
    }

    /// <summary>The receiver's side of the contract: HMAC-SHA256 over "{timestamp}.{body}", hex, prefixed v1=.</summary>
    [Fact]
    public void ASignature_IsWhatAReceiverRecomputes()
    {
        const string body = "{\"id\":\"1\",\"type\":\"billing.sales-invoice.posted\"}";
        const long timestamp = 1_790_000_000;
        var secret = Signer().DeriveSecret(Guid.NewGuid(), 1);

        var expected = "v1=" + Convert.ToHexString(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"))).ToLowerInvariant();

        Assert.Equal(expected, WebhookSigner.Sign(secret, timestamp, body));
    }

    [Fact]
    public void ASignature_ChangesWithTheBody_TheTimestamp_AndTheSecret()
    {
        var baseline = WebhookSigner.Sign("s1", 100, "{}");

        Assert.NotEqual(baseline, WebhookSigner.Sign("s1", 100, "{ }"));
        Assert.NotEqual(baseline, WebhookSigner.Sign("s1", 101, "{}"));
        Assert.NotEqual(baseline, WebhookSigner.Sign("s2", 100, "{}"));
    }
}
