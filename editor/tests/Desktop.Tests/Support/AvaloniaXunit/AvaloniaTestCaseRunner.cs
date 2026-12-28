using Avalonia.Threading;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// xUnit's runner of a test case, with each test (its class made, the test, what runs before and after it, its class
/// disposed) run on the UI thread of the assembly's headless app (AvaloniaTestApplication in TestApp.cs).
/// </summary>
internal sealed class AvaloniaTestCaseRunner : XunitTestCaseRunner
{
    private static readonly AvaloniaTestCaseRunner OnUiThread = new();

    /// <summary>
    /// Runs a case's tests on the UI thread, with what xUnit gives a case that runs itself.
    /// </summary>
    internal static async ValueTask<RunSummary> RunCase(IXunitTestCase testCase, ExplicitOption explicitOption, IMessageBus messageBus, object?[] constructorArguments,
        ExceptionAggregator aggregator, CancellationTokenSource cancellationTokenSource, ParallelMode parallelMode, ExecutionScheduler scheduler,
        FixtureMappingManager methodFixtureMappings)
    {
        var tests = await aggregator.RunAsync(testCase.CreateTests, []);
        if (aggregator.ToException() is { } error)
        {
            // The tests could not be made (a theory's data threw): said here, as xUnit does for its own cases, for the
            // runner has no test to say it of. A theory without data that asks to be skipped says so by an exception too.
            return error.Message.StartsWith(DynamicSkipToken.Value, StringComparison.Ordinal)
                ? XunitRunnerHelper.SkipTestCases(messageBus, cancellationTokenSource, [testCase], error.Message[DynamicSkipToken.Value.Length..])
                : XunitRunnerHelper.FailTestCases(messageBus, cancellationTokenSource, [testCase], error);
        }
        return await OnUiThread.Run(testCase, tests, messageBus, aggregator, cancellationTokenSource, parallelMode, scheduler,
            testCase.TestCaseDisplayName, testCase.SkipReason, explicitOption, constructorArguments, methodFixtureMappings);
    }

    /// <inheritdoc/>
    protected override async ValueTask<RunSummary> RunTest(XunitTestCaseRunnerContext ctxt, IXunitTest test)
    {
        var session = HeadlessUnitTestSession.GetOrStartForAssembly(test.TestMethod.TestClass.Class.Assembly);
        var run = session.Dispatch(async () =>
        {
            var summary = await base.RunTest(ctxt, test);
            Dispatcher.UIThread.RunJobs();
            return summary;
        }, ctxt.CancellationTokenSource.Token);
        // The session ends its task on the UI thread, and an await would go on there: xUnit would run the next tests on
        // it, the ones that are not Avalonia's too. The rest goes on from the thread pool instead.
        return await run.ContinueWith(t => t, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
    }
}
