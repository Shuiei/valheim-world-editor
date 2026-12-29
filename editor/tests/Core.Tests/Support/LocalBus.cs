using System.Diagnostics;
using Xunit;

namespace WorldEditor.Tests;

/// <summary>
/// A session bus of the tests' own (dbus-daemon, in a temporary folder), that starts no service: the user's bus, and
/// the password store on it, are never spoken to. Without dbus-daemon the tests skip, unless VWE_NEED_DBUS=1 (CI)
/// makes that a failure.
/// </summary>
public sealed class LocalBus : IDisposable
{
    private readonly Process? _p;
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vwe-bus-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>Starts it and reads its address.</summary>
    public LocalBus()
    {
        const string Program = "/usr/bin/dbus-daemon";
        if (!OperatingSystem.IsLinux() || !File.Exists(Program))
        {
            return;
        }
        Directory.CreateDirectory(_dir);
        string config = Path.Combine(_dir, "bus.conf");
        File.WriteAllText(config, $"""
            <!DOCTYPE busconfig PUBLIC "-//freedesktop//DTD D-Bus Bus Configuration 1.0//EN" "http://www.freedesktop.org/standards/dbus/1.0/busconfig.dtd">
            <busconfig>
              <type>session</type>
              <listen>unix:path={Path.Combine(_dir, "bus")}</listen>
              <auth>EXTERNAL</auth>
              <policy context="default">
                <allow send_destination="*" eavesdrop="true"/>
                <allow eavesdrop="true"/>
                <allow own="*"/>
              </policy>
            </busconfig>
            """);
        var start = new ProcessStartInfo(Program, ["--config-file=" + config, "--nofork", "--print-address"]) { RedirectStandardOutput = true, UseShellExecute = false };
        _p = Process.Start(start)!; // nosemgrep
        Address = _p.StandardOutput.ReadLine();
    }

    /// <summary>Its address.</summary>
    public string? Address { get; }

    /// <summary>Skips the test without dbus-daemon (fails instead when CI asks for it).</summary>
    public string Need()
    {
        const string Why = "dbus-daemon is needed";
        if (Address == null && Environment.GetEnvironmentVariable("VWE_NEED_DBUS") == "1")
        {
            Assert.Fail(Why);
        }
        Assert.SkipWhen(Address == null, Why);
        return Address!;
    }

    /// <summary>Stops the bus and deletes its folder.</summary>
    public void Dispose()
    {
        if (_p != null)
        {
            _p.Kill();
            Assert.True(_p.WaitForExit(5000), "dbus-daemon did not end within 5 s of being killed");
            _p.Dispose();
        }
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}
