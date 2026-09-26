using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Infrastructure.Services;
using GreenLand.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Common;

/// <summary>
/// A clinical audit row can say <b>from where</b> and <b>in which session</b>, not only <b>who</b>
/// (HIS-153).
///
/// <para>
/// <b>What was there before.</b> <c>AuditEvents</c> has had an <c>IpAddress</c> column all along, and
/// <b>five of forty files filled it</b> — four login handlers and the CSV export filter — because each
/// had the address threaded through its own command. Everything else passed nothing. So the trail could
/// say where a <em>spreadsheet download</em> came from and not where a <em>patient's chart</em> was
/// opened from. There was no session column at all.
/// </para>
///
/// <para>
/// <b>Why the fix is in the service and not at the call sites.</b> Forty files were never going to be
/// kept in step by remembering, and the forty-first would have had the same hole — which is exactly
/// what HIS-152 warned would happen when it adds five FHIR audit calls. <c>AuditService</c> now fills
/// both from the request in flight unless the caller passes them explicitly.
/// </para>
/// </summary>
public class AuditProvenanceTests : IDisposable
{
    // Own connection and options rather than SqliteInMemoryFixture, because the behaviour under test
    // depends on AuditService opening its OWN context and disposing it -- that is how an audit row
    // survives the rollback of the operation it describes. A factory handing back a single shared
    // context disposes the caller's; the first run of these tests proved it, with three
    // ObjectDisposedExceptions. Sharing the CONNECTION instead gives the real semantics.
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ApplicationDbContext> _options;

    private const string ClientAddress = "203.0.113.47";
    private static readonly Guid Session = Guid.Parse("5e551011-0000-0000-0000-000000000001");

    // ---- The service fills provenance from the caller in flight ------------------------------------

    public AuditProvenanceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;

        using var setup = new ApplicationDbContext(_options);
        setup.Database.EnsureCreated();
    }

    private AuditService Service(ICurrentUserService currentUser) =>
        new(new PerCallContextFactory(_options), currentUser);

    private async Task<AuditEvent> TheRecordedRowAsync()
    {
        await using var reader = new ApplicationDbContext(_options);
        return await reader.AuditEvents.SingleAsync();
    }

    [Fact]
    public async Task AnOrdinaryClinicalRow_CarriesTheOriginAndSession_WithoutTheCallSiteAskingForThem()
    {
        var actor = Guid.NewGuid();

        await Service(new FakeCurrentUserService { UserId = actor, SessionId = Session, IpAddress = ClientAddress })
            .RecordAsync(
                ClinicalAuditEventTypes.PatientChartViewed, AuditResults.Success,
                actorUserId: actor, patientId: Guid.NewGuid());

        var row = await TheRecordedRowAsync();

        Assert.Equal(ClientAddress, row.IpAddress);
        Assert.Equal(Session, row.SessionId);
    }

    [Fact]
    public async Task AnExplicitAddress_WinsOverTheAmbientOne()
    {
        // This is what keeps the four authentication handlers correct. They record the address of an
        // attempt made before anyone is authenticated, threaded through their own command; the ambient
        // value must not overwrite it.
        await Service(new FakeCurrentUserService { IpAddress = "10.0.0.9" })
            .RecordAsync(AuditEventTypes.LoginFailed, AuditResults.Failure, ipAddress: ClientAddress);

        var row = await TheRecordedRowAsync();

        Assert.Equal(ClientAddress, row.IpAddress);
    }

    [Fact]
    public async Task OutsideAnHttpRequest_BothAreNull_WhichIsTheHonestAnswer()
    {
        // A background sweep or a seeder was not "accessed from" anywhere. An empty column says that; a
        // fabricated one would not.
        await Service(new FakeCurrentUserService())
            .RecordAsync(AuditEventTypes.LoginSucceeded, AuditResults.Success);

        var row = await TheRecordedRowAsync();

        Assert.Null(row.IpAddress);
        Assert.Null(row.SessionId);
    }

    // ---- Where the address comes from, and where it must not come from -----------------------------

    [Fact]
    public void TheAccessor_ReadsTheConnectionAddress_WhichIsWhatTheProxyMiddlewareRewrote()
    {
        // ForwardedHeadersMiddleware runs first (Program.cs) and, for a request that arrived through a
        // proxy in the configured trust list, has already replaced Connection.RemoteIpAddress with the
        // client address. Reading it here therefore records the CLIENT, not the proxy.
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ClientAddress);

        Assert.Equal(ClientAddress, Accessor(context).IpAddress);
    }

    [Fact]
    public void TheAccessor_IgnoresAnXForwardedForHeaderItWasNotToldToTrust()
    {
        // The load-bearing test. Parsing X-Forwarded-For by hand would let a caller choose what the
        // audit trail says about them, which is WORSE than recording nothing: a null column is visibly
        // empty, a forged one is quietly wrong. Nothing in our code reads that header — only ASP.NET's
        // own middleware does, and only for a peer in the trust list, which this synthetic request is
        // not, since no middleware ran over it at all.
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("198.51.100.10");
        context.Request.Headers["X-Forwarded-For"] = "1.2.3.4";

        Assert.Equal("198.51.100.10", Accessor(context).IpAddress);
    }

    [Fact]
    public void AnIPv4MappedIPv6Address_IsNormalised_SoOneClientIsNotTwoStringsInTheTrail()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("::ffff:203.0.113.47");

        Assert.Equal(ClientAddress, Accessor(context).IpAddress);
    }

    [Fact]
    public void WithNoHttpContextAtAll_TheAddressIsNull_RatherThanThrowing()
    {
        // MediatR handlers run from background services too. An audit call must not become the thing
        // that brings a sweep down.
        Assert.Null(Accessor(httpContext: null).IpAddress);
    }

    // ---- The column itself -------------------------------------------------------------------------

    [Fact]
    public void TheSessionId_IsCarriedOntoTheRow()
    {
        var row = AuditEvent.Create(
            ClinicalAuditEventTypes.SensitivePatientChartAccessed, AuditResults.Success, sessionId: Session);

        Assert.Equal(Session, row.SessionId);
    }

    // ---- Harness -----------------------------------------------------------------------------------

    private static CurrentUserService Accessor(HttpContext? httpContext)
    {
        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        return new CurrentUserService(accessor, new ClientNetworkContextResolver(accessor));
    }

    /// <summary>A real context per call, over the shared in-memory connection — what the production
    /// <c>AddDbContextFactory</c> registration does.</summary>
    private sealed class PerCallContextFactory(DbContextOptions<ApplicationDbContext> options)
        : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
    }

    public void Dispose() => _connection.Dispose();
}
