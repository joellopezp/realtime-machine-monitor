using MachineMonitor.Core;
using Microsoft.Extensions.Time.Testing;

namespace MachineMonitor.Core.Tests;

public class MachineStateTrackerTests
{
    private static readonly MachineDefinition Printer = new("IMP-01", "Impresora 1", 180, "DB1.DBW0");
    private static readonly MachineDefinition Cutter = new("COR-01", "Cortadora", 300, "DB1.DBW2");

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));
    private readonly MachineStateTracker _tracker;

    public MachineStateTrackerTests()
    {
        _tracker = new MachineStateTracker(
            [Printer, Cutter],
            new StatusThresholds { OfflineAfter = TimeSpan.FromSeconds(5) },
            _clock);
    }

    [Fact]
    public void Machines_without_readings_start_offline()
    {
        var snapshots = _tracker.GetSnapshots();

        Assert.All(snapshots, s => Assert.Equal(MachineStatus.Offline, s.Status));
        Assert.All(snapshots, s => Assert.Null(s.Rpm));
    }

    [Fact]
    public void Snapshots_keep_the_configured_machine_order()
    {
        _tracker.Record(new MachineReading(Cutter.Id, 300, _clock.GetUtcNow()));

        var ids = _tracker.GetSnapshots().Select(s => s.MachineId);

        Assert.Equal(new[] { "IMP-01", "COR-01" }, ids);
    }

    [Fact]
    public void Uses_the_latest_reading_of_each_machine()
    {
        _tracker.Record(new MachineReading(Printer.Id, 180, _clock.GetUtcNow()));
        _clock.Advance(TimeSpan.FromSeconds(1));
        _tracker.Record(new MachineReading(Printer.Id, 0, _clock.GetUtcNow()));

        var printer = _tracker.GetSnapshots().Single(s => s.MachineId == Printer.Id);

        Assert.Equal(0, printer.Rpm);
        Assert.Equal(MachineStatus.Stopped, printer.Status);
    }

    [Fact]
    public void Machine_goes_offline_when_readings_stop_arriving()
    {
        _tracker.Record(new MachineReading(Printer.Id, 180, _clock.GetUtcNow()));
        Assert.Equal(MachineStatus.Running, _tracker.GetSnapshots()[0].Status);

        _clock.Advance(TimeSpan.FromSeconds(6));

        var printer = _tracker.GetSnapshots()[0];
        Assert.Equal(MachineStatus.Offline, printer.Status);
        Assert.Equal(180, printer.Rpm); // conserva el último valor conocido
    }
}
