using FluentValidation;
using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.WebAuthn;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;
using GreenLand.Application.Tests.TestDoubles;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Tests.Features.Shared.WebAuthn;

/// <summary>
/// The first coverage of either complete-ceremony payload (HIS-184), and the reason it is worth having:
/// both commands validated a browser-supplied JSON blob with <c>.NotEmpty()</c> and nothing else, then
/// deserialized it — on the login path twice, and on the login route while <c>[AllowAnonymous]</c>.
///
/// <para>
/// <b>What the pipeline does with a parse failure, which is the whole point.</b>
/// <c>ExceptionHandlingBehavior</c> catches, <b>logs an error, and rethrows</b>, so an exception from a
/// deserialize becomes a <c>LogError</c> plus a 500. Ordinary bad input should be a 400 naming the field, and
/// nothing in the error log at all. Both halves are asserted here, because a fix that produced a 400 while
/// still logging an exception would have moved the symptom.
/// </para>
///
/// <para>
/// <b>These run through the real MediatR pipeline.</b> Validation happens in a behaviour, so a test that
/// called the handler directly would prove nothing about what an HTTP caller gets — the same mistake that let
/// HIS-182's defect sit behind a <c>RecordingSender</c>.
/// </para>
/// </summary>
public sealed class PasskeyCeremonyPayloadValidationTests : IDisposable
{
    private readonly FakeCacheService _cache = new();
    private readonly CountingWebAuthnService _webAuthn = new();
    private readonly CapturingLoggerProvider _logs = new();
    private readonly ServiceProvider _provider;
    private readonly SqliteInMemoryFixture _fixture = new();

    private const string ChallengeToken = "challenge-token-under-test";

    public PasskeyCeremonyPayloadValidationTests()
    {
        var services = new ServiceCollection();

        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddProvider(_logs);
            builder.SetMinimumLevel(LogLevel.Trace);
        });

        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICurrentUserService>(new FakeCurrentUserService { UserId = Guid.NewGuid() });
        services.AddSingleton<ICacheService>(_cache);
        services.AddSingleton<IWebAuthnService>(_webAuthn);
        services.AddSingleton<IAuditService>(new FakeAuditService());
        services.AddSingleton<IAuthTokenIssuer>(new FakeAuthTokenIssuer());

        services.AddValidatorsFromAssemblyContaining<CompletePasskeyLoginCommand>();

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CompletePasskeyLoginCommand).Assembly);
            cfg.AddOpenBehavior(typeof(ExceptionHandlingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    private ISender Sender => _provider.GetRequiredService<ISender>();

    /// <summary>
    /// A challenge in the cache, so the handler would get past its first check and reach the parse. Without
    /// this the command fails on the missing challenge and the test would pass for the wrong reason.
    /// </summary>
    private async Task SeedLoginChallengeAsync() =>
        await _cache.SetAsync(
            CacheKeys.PasskeyLogin(ChallengeToken),
            new PasskeyLoginChallenge(Guid.NewGuid(), "{}"),
            TimeSpan.FromMinutes(5),
            CancellationToken.None);

    private void AssertRefusedAtTheBoundary(Result result, string field)
    {
        Assert.True(result.IsFailure);

        // ValidationBehavior puts the property name in the error's Code and the message in its Message, and
        // ResultExtensions maps ErrorType.Validation to 400. Asserting the type as well as the field is the
        // difference between "a 400 naming the field" and "it failed somehow".
        Assert.Equal(field, result.FirstError.Code);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        Assert.False(string.IsNullOrWhiteSpace(result.FirstError.Message));

        // HOW "no LogError" IS CONFIRMED: the provider above is the only logging provider registered, so
        // every ILogger in the pipeline writes into it, including ExceptionHandlingBehavior's.
        Assert.Empty(_logs.Entries.Where(e => e.Level >= LogLevel.Error));

        // And the payload never reached the WebAuthn service, which is where the library's own deserialize
        // lives. Refusing at the boundary means that parse is unreachable with a body like this.
        Assert.Equal(0, _webAuthn.Calls);
    }

    [Theory]
    [InlineData("not json at all", "malformed")]
    [InlineData("[]", "a JSON array rather than an object")]
    [InlineData("{}", "an object with no id")]
    [InlineData("{\"id\":5,\"response\":{}}", "a numeric id")]
    [InlineData("{\"id\":\"AQID\"}", "no response object")]
    [InlineData("{\"id\":\"AQID\",\"response\":5}", "a numeric response")]
    [InlineData("{\"id\":\"AQID\",\"response\":{\"clientDataJSON\":\"AQID\"}}", "no authenticatorData or signature")]
    [InlineData("{\"id\":\"AQID\",\"response\":{\"clientDataJSON\":\"AQID\",\"authenticatorData\":\"AQID\",\"signature\":5}}", "a numeric signature")]
    [InlineData("{\"id\":\"!!!!\",\"response\":{\"clientDataJSON\":\"AQID\",\"authenticatorData\":\"AQID\",\"signature\":\"AQID\"}}", "an id that is not base64url")]
    public async Task AMalformedAssertion_IsRefusedWithA400NamingTheField_AndLogsNothing(string json, string why)
    {
        await SeedLoginChallengeAsync();

        var result = await Sender.Send(new CompletePasskeyLoginCommand(ChallengeToken, json, "203.0.113.7", "agent"));

        AssertRefusedAtTheBoundary(result, nameof(CompletePasskeyLoginCommand.AssertionResponseJson));

        // The reason is in the message, so an operator reading the 400 learns which part was wrong -- the
        // theory's own description is not asserted, it is here to name the case in the test output.
        Assert.False(string.IsNullOrWhiteSpace(why));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{}")]
    [InlineData("{\"id\":\"AQID\",\"response\":{\"clientDataJSON\":\"AQID\"}}")]
    [InlineData("{\"id\":\"AQID\",\"response\":{\"clientDataJSON\":\"AQID\",\"attestationObject\":7}}")]
    public async Task AMalformedAttestation_IsRefusedTheSameWay_ThoughThisRouteNeedsASignedInCaller(string json)
    {
        // The task called registration the milder twin because it is not anonymous. Measured, it was the
        // WORSE of the two: its handler catches only InvalidOperationException, and a malformed body throws
        // JsonException inside the service -- straight past that catch, into ExceptionHandlingBehavior, out
        // as a 500. The login handler, by contrast, already wrapped its own parse in catch (Exception).
        var result = await Sender.Send(new CompletePasskeyRegistrationCommand(json, "My laptop"));

        AssertRefusedAtTheBoundary(result, nameof(CompletePasskeyRegistrationCommand.AttestationResponseJson));
    }

    [Fact]
    public async Task AWellFormedAssertion_ReachesTheHandler_SoTheCheckRefusesShapesAndNotCeremonies()
    {
        // The other direction, and the one that would catch an over-strict validator: a payload shaped like
        // what a browser actually sends must get through the boundary. It then fails on the ceremony itself
        // (the credential id matches no stored credential), which is a different refusal with a different
        // error -- and that is the correct outcome for a body that is readable but not valid.
        await SeedLoginChallengeAsync();

        var browserShaped =
            "{\"id\":\"AQIDBA\",\"rawId\":\"AQIDBA\",\"type\":\"public-key\","
            + "\"response\":{\"clientDataJSON\":\"eyJhIjoxfQ\",\"authenticatorData\":\"AQIDBA\","
            + "\"signature\":\"AQIDBA\",\"userHandle\":null}}";

        var result = await Sender.Send(new CompletePasskeyLoginCommand(ChallengeToken, browserShaped, null, null));

        Assert.True(result.IsFailure);
        Assert.NotEqual(nameof(CompletePasskeyLoginCommand.AssertionResponseJson), result.FirstError.Code);
        Assert.Equal("WebAuthn.InvalidChallenge", result.FirstError.Code);

        // Still nothing in the error log: an unknown credential is ordinary input too.
        Assert.Empty(_logs.Entries.Where(e => e.Level >= LogLevel.Error));
    }

    [Fact]
    public void TheReaderTheValidatorUsesIsTheReaderTheHandlerUses()
    {
        // Stated as a test because it is the property that keeps this fix from relocating the failure: if the
        // validator accepted an id the handler could not decode, a body would pass validation and still
        // throw. Both call WebAuthnResponseReader.TryReadAssertion, so the decoded id is the same bytes.
        const string json =
            "{\"id\":\"AQIDBA\",\"response\":{\"clientDataJSON\":\"AQID\",\"authenticatorData\":\"AQID\",\"signature\":\"AQID\"}}";

        Assert.True(WebAuthnResponseReader.TryReadAssertion(json, out var credentialId, out var error));
        Assert.Null(error);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, credentialId);
    }

    /// <summary>
    /// Counts calls rather than verifying anything: the assertion that matters is that a refused payload
    /// never gets here, because this is where the Fido2 library's own deserialize lives in production.
    /// </summary>
    private sealed class CountingWebAuthnService : IWebAuthnService
    {
        public int Calls { get; private set; }

        public string BeginRegistration(Guid userId, string username, string displayName, IReadOnlyList<byte[]> excludeCredentialIds) =>
            throw new NotSupportedException("Not reached by these tests.");

        public Task<WebAuthnRegistrationResult> CompleteRegistrationAsync(
            string optionsJson, string attestationResponseJson, CancellationToken cancellationToken = default)
        {
            Calls++;
            throw new InvalidOperationException("Not reached by these tests.");
        }

        public string BeginAssertion(IReadOnlyList<byte[]> allowedCredentialIds) =>
            throw new NotSupportedException("Not reached by these tests.");

        public Task<WebAuthnAssertionResult> CompleteAssertionAsync(
            string optionsJson, string assertionResponseJson, byte[] storedPublicKey, long storedSignCount,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            throw new InvalidOperationException("Not reached by these tests.");
        }
    }

    /// <summary>The only logging provider in the container, so "nothing was logged as an error" is checkable.</summary>
    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Capturing(Entries);

        public void Dispose()
        {
        }

        private sealed class Capturing(List<(LogLevel Level, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (entries)
                    entries.Add((logLevel, formatter(state, exception)));
            }
        }
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
