using MachineMonitor.Core;

namespace MachineMonitor.Core.Tests;

public class StatusClassifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
    private static readonly StatusThresholds Thresholds = new()
    {
        DegradedBelowRatio = 0.8,
        StoppedAtOrBelowRpm = 5,
        OfflineAfter = TimeSpan.FromSeconds(5),
    };

    [Theory]
    [InlineData(180, MachineStatus.Running)]   // 100 % de la nominal
    [InlineData(144, MachineStatus.Running)]   // justo en el 80 %
    [InlineData(143, MachineStatus.Degraded)]  // apenas debajo del 80 %
    [InlineData(6, MachineStatus.Degraded)]
    [InlineData(5, MachineStatus.Stopped)]     // en el umbral de parada
    [InlineData(0, MachineStatus.Stopped)]
    [InlineData(200, MachineStatus.Running)]   // por encima de la nominal sigue en verde
    public void Classifies_by_rpm_relative_to_nominal(int rpm, MachineStatus expected)
    {
        var status = StatusClassifier.Classify(rpm, nominalRpm: 180, lastReadingAt: Now, Now, Thresholds);

        Assert.Equal(expected, status);
    }

    [Fact]
    public void Is_offline_when_there_is_no_reading()
    {
        var status = StatusClassifier.Classify(null, 180, null, Now, Thresholds);

        Assert.Equal(MachineStatus.Offline, status);
    }

    [Fact]
    public void Is_offline_when_the_last_reading_is_stale()
    {
        var status = StatusClassifier.Classify(180, 180, Now.AddSeconds(-6), Now, Thresholds);

        Assert.Equal(MachineStatus.Offline, status);
    }

    [Fact]
    public void Is_still_online_at_exactly_the_offline_threshold()
    {
        var status = StatusClassifier.Classify(180, 180, Now.AddSeconds(-5), Now, Thresholds);

        Assert.Equal(MachineStatus.Running, status);
    }

    [Fact]
    public void Machine_without_nominal_speed_is_running_while_it_turns()
    {
        var status = StatusClassifier.Classify(50, nominalRpm: 0, Now, Now, Thresholds);

        Assert.Equal(MachineStatus.Running, status);
    }
}
