using Xunit.Sdk;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// Makes the test case of an <see cref="AvaloniaFactAttribute"/> one that runs on the UI thread.
/// </summary>
public sealed class AvaloniaFactDiscoverer : FactDiscoverer
{
    /// <inheritdoc/>
    protected override IXunitTestCase CreateTestCase(ITestFrameworkDiscoveryOptions discoveryOptions, IXunitTestMethod testMethod, IFactAttribute factAttribute)
    {
        var d = TestIntrospectionHelper.GetTestCaseDetails(discoveryOptions, testMethod, factAttribute);
        return new AvaloniaTestCase(d.ResolvedTestMethod, d.TestCaseDisplayName, d.UniqueID, d.Explicit, null, false,
            d.SkipExceptions, d.SkipReason, d.SkipType, d.SkipUnless, d.SkipWhen, TestIntrospectionHelper.GetTraits(testMethod, null),
            null, d.SourceFilePath, d.SourceLineNumber, d.Timeout);
    }
}
