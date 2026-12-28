using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// Makes the test cases of an <see cref="AvaloniaTheoryAttribute"/> ones that run on the UI thread: one per row of data
/// when the rows are known before the run, else one that reads its rows when it runs.
/// </summary>
public sealed class AvaloniaTheoryDiscoverer : TheoryDiscoverer
{
    /// <inheritdoc/>
    protected override ValueTask<IReadOnlyCollection<IXunitTestCase>> CreateTestCasesForDataRow(ITestFrameworkDiscoveryOptions discoveryOptions,
        IXunitTestMethod testMethod, ITheoryAttribute theoryAttribute, ITheoryDataRow dataRow, object?[] testMethodArguments, string? index)
    {
        var d = TestIntrospectionHelper.GetTestCaseDetailsForTheoryDataRow(discoveryOptions, testMethod, theoryAttribute, dataRow, testMethodArguments, index);
        return new([new AvaloniaTestCase(d.ResolvedTestMethod, d.TestCaseDisplayName, d.UniqueID, d.Explicit, dataRow.Label,
            dataRow.DisableParallelization ?? false, d.SkipExceptions, d.SkipReason, d.SkipType, d.SkipUnless, d.SkipWhen,
            TestIntrospectionHelper.GetTraits(testMethod, dataRow), testMethodArguments, d.SourceFilePath, d.SourceLineNumber, d.Timeout)]);
    }

    /// <inheritdoc/>
    protected override ValueTask<IReadOnlyCollection<IXunitTestCase>> CreateTestCasesForTheory(ITestFrameworkDiscoveryOptions discoveryOptions,
        IXunitTestMethod testMethod, ITheoryAttribute theoryAttribute)
    {
        var d = TestIntrospectionHelper.GetTestCaseDetails(discoveryOptions, testMethod, theoryAttribute);
        if (d.SkipReason != null && d.SkipUnless == null && d.SkipWhen == null)
        {
            // Always skipped: xUnit's own case, which never runs.
            return base.CreateTestCasesForTheory(discoveryOptions, testMethod, theoryAttribute);
        }
        return new([new AvaloniaTheoryTestCase(d.ResolvedTestMethod, d.TestCaseDisplayName, d.UniqueID, d.Explicit, theoryAttribute.SkipTestWithoutData,
            d.SkipExceptions, d.SkipReason, d.SkipType, d.SkipUnless, d.SkipWhen, TestIntrospectionHelper.GetTraits(testMethod, null),
            d.SourceFilePath, d.SourceLineNumber, d.Timeout)]);
    }
}
