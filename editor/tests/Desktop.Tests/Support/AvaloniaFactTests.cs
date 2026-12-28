using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Xunit;

namespace TerrainEditor.Desktop.Tests;

/// <summary>
/// The window tests' own attributes (Support/AvaloniaXunit): their tests run on the app's UI thread from the class made to
/// the class disposed, and xUnit's own tests beside them never do.
/// </summary>
public sealed class AvaloniaFactTests : IDisposable
{
    private static volatile int _uiThread = -1;
    private readonly int _madeOn = Environment.CurrentManagedThreadId;
    private bool _onUi;

    /// <summary>Rows xUnit cannot know before the run (an object has no serialized form).</summary>
    public static IEnumerable<TheoryDataRow<object>> RowsReadWhenItRuns() => [new(new object()), new(new object())];

    /// <summary>The class is disposed where its test ran.</summary>
    public void Dispose()
    {
        if (_onUi)
        {
            Assert.Equal(_madeOn, Environment.CurrentManagedThreadId);
        }
    }

    private static void NoteTheUiThread() => _uiThread = Environment.CurrentManagedThreadId;

    private void IsOnTheUiThread()
    {
        _onUi = true;
        Assert.NotNull(Avalonia.Application.Current);
        Dispatcher.UIThread.VerifyAccess();
        NoteTheUiThread();
        Assert.Equal(_madeOn, _uiThread);
    }

    [AvaloniaFact]
    public async Task WhatATestAwaitsResumesOnTheUiThread()
    {
        IsOnTheUiThread();
        await Task.Delay(10, TestContext.Current.CancellationToken);
        IsOnTheUiThread();
        await Task.Run(() => Assert.NotEqual(_uiThread, Environment.CurrentManagedThreadId), TestContext.Current.CancellationToken);
        IsOnTheUiThread();
    }

    [AvaloniaTheory]
    [InlineData(1, "1")]
    [InlineData(2, "2")]
    public void ARowRunsOnTheUiThread(int number, string text)
    {
        IsOnTheUiThread();
        Assert.Equal(text, number.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [AvaloniaTheory]
    [MemberData(nameof(RowsReadWhenItRuns))]
    public void ARowReadWhenItRunsIsOnTheUiThreadToo(object row)
    {
        IsOnTheUiThread();
        Assert.NotNull(row);
    }

    [Fact]
    public void XunitsOwnTestIsNotOnTheUiThread() => Assert.NotEqual(_uiThread, Environment.CurrentManagedThreadId);
}
