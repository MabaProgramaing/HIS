using System.Reflection;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework("GreenLand.Application.Tests.TestDoubles.PostgresAwareTestFramework", "GreenLand.Application.Tests")]

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// The stock xunit framework plus one thing after the last test of the assembly has finished:
/// dropping the Postgres databases <see cref="PostgresFixture"/> cloned ahead of time and nobody
/// used, and its template.
///
/// xunit v2 has no assembly-level fixture, and the two obvious places are too late (HIS-047):
/// a handler on <c>AppDomain.ProcessExit</c>, and the framework's own disposal, were both observed
/// cut off within two seconds -- the host is already leaving. <c>BeforeTestAssemblyFinishedAsync</c>
/// runs before the runner is told the assembly is done, so it is waited for.
/// </summary>
public sealed class PostgresAwareTestFramework : XunitTestFramework
{
    public PostgresAwareTestFramework(IMessageSink messageSink)
        : base(messageSink)
    {
    }

    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
        new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class Executor(AssemblyName assemblyName, ISourceInformationProvider sourceInformationProvider, IMessageSink diagnosticMessageSink)
        : XunitTestFrameworkExecutor(assemblyName, sourceInformationProvider, diagnosticMessageSink)
    {
        // The same body as xunit's own, with our runner in place of XunitTestAssemblyRunner.
        protected override async void RunTestCases(IEnumerable<IXunitTestCase> testCases, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
        {
            using var runner = new Runner(TestAssembly, testCases, DiagnosticMessageSink, executionMessageSink, executionOptions);
            await runner.RunAsync();
        }
    }

    private sealed class Runner(ITestAssembly testAssembly, IEnumerable<IXunitTestCase> testCases, IMessageSink diagnosticMessageSink, IMessageSink executionMessageSink, ITestFrameworkExecutionOptions executionOptions)
        : XunitTestAssemblyRunner(testAssembly, testCases, diagnosticMessageSink, executionMessageSink, executionOptions)
    {
        protected override async Task BeforeTestAssemblyFinishedAsync()
        {
            PostgresFixture.DropWhatTheRunLeft();
            await base.BeforeTestAssemblyFinishedAsync();
        }
    }
}
