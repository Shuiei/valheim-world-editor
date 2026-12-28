using System.ComponentModel;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// A test, or a theory's row, that runs on the UI thread (<see cref="AvaloniaTestCaseRunner"/>).
/// </summary>
internal sealed class AvaloniaTestCase : XunitTestCase, ISelfExecutingXunitTestCase
{
    /// <summary>For xUnit, which makes the case again from its serialized form.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [Obsolete("Called by the de-serializer")]
    public AvaloniaTestCase()
    {
    }

    /// <summary>The case xUnit's own would be, from the same details.</summary>
    public AvaloniaTestCase(IXunitTestMethod testMethod, string testCaseDisplayName, string uniqueID, bool @explicit, string? testLabel, bool disableParallelization,
        Type[]? skipExceptions, string? skipReason, Type? skipType, string? skipUnless, string? skipWhen, Dictionary<string, HashSet<string>> traits,
        object?[]? testMethodArguments, string? sourceFilePath, int? sourceLineNumber, int timeout)
        : base(testMethod, testCaseDisplayName, uniqueID, @explicit, testLabel, disableParallelization, skipExceptions, skipReason, skipType, skipUnless, skipWhen,
            traits, testMethodArguments, sourceFilePath, sourceLineNumber, timeout)
    {
    }

    /// <inheritdoc/>
    public ValueTask<RunSummary> Run(ExplicitOption explicitOption, IMessageBus messageBus, object?[] constructorArguments, ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource, ParallelMode parallelMode, ExecutionScheduler scheduler, FixtureMappingManager methodFixtureMappings) =>
        AvaloniaTestCaseRunner.RunCase(this, explicitOption, messageBus, constructorArguments, aggregator, cancellationTokenSource, parallelMode, scheduler, methodFixtureMappings);
}
