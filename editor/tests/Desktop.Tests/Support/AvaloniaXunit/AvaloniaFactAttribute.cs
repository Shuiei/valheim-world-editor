using System.Runtime.CompilerServices;
using Xunit;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

/// <summary>
/// A test that runs on the headless app's UI thread, where what it awaits resumes too. It stands in for the attribute
/// of the Avalonia.Headless.XUnit package, which refuses xUnit 4 (its xunit.v3.extensibility.core stops before 4.0.0).
/// It keeps the package's namespace and name: once the package takes xUnit 4, this folder goes and nothing else changes.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
// Not XunitTestCaseDiscoverer<T>: another attribute type, it would add to the one FactAttribute has, not replace it, and
// xUnit would take that one (the test would run off the UI thread).
[XunitTestCaseDiscoverer(typeof(AvaloniaFactDiscoverer))]
public sealed class AvaloniaFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1)
    : FactAttribute(sourceFilePath, sourceLineNumber);
