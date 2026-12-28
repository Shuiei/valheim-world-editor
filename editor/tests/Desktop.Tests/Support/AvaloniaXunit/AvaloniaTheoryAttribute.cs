using System.Runtime.CompilerServices;
using Xunit;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// A test with data, run on the headless app's UI thread as <see cref="AvaloniaFactAttribute"/>'s are.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
[XunitTestCaseDiscoverer(typeof(AvaloniaTheoryDiscoverer))]
public sealed class AvaloniaTheoryAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
    : TheoryAttribute(sourceFilePath, sourceLineNumber);
