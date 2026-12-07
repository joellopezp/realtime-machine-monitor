namespace MachineMonitor.Core;

/// <summary>Reglas del semáforo. Es una función pura para poder probarla sin PLC ni reloj real.</summary>
public static class StatusClassifier
{
    public static MachineStatus Classify(
        int? rpm,
        int nominalRpm,
        DateTimeOffset? lastReadingAt,
        DateTimeOffset now,
        StatusThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);

        if (rpm is null || lastReadingAt is null || now - lastReadingAt.Value > thresholds.OfflineAfter)
        {
            return MachineStatus.Offline;
        }

        if (rpm.Value <= thresholds.StoppedAtOrBelowRpm)
        {
            return MachineStatus.Stopped;
        }

        if (nominalRpm > 0 && rpm.Value < nominalRpm * thresholds.DegradedBelowRatio)
        {
            return MachineStatus.Degraded;
        }

        return MachineStatus.Running;
    }
}
