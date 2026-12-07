using MachineMonitor.Core;
using MachineMonitor.Plc.S7;

namespace MachineMonitor.Web;

public sealed class MonitorOptions
{
    public const string SectionName = "Monitor";

    /// <summary>"Simulated" para la demo, "S7" para un PLC Siemens real.</summary>
    public string PlcMode { get; init; } = "Simulated";

    public int PollingIntervalMs { get; init; } = 1000;

    public StatusThresholds Thresholds { get; init; } = new();

    public S7Options S7 { get; init; } = new();

    public List<MachineDefinition> Machines { get; init; } = [];
}
